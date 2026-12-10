using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

internal sealed partial class Harness
{
    // Module 02 (D60–D64), read only. The order journal: the 200 newest orders day by day, every state with its count over
    // all orders, the code search over every order the role may see (F02), the chosen order beside the list, and the
    // same page for order staff and the warehouse (no money, its own default group).
    private async Task OrderWorkspaceChecks(ApiClient api,Form main)
    {
        var approval=admin.GetType("BotZone.Admin.WinForms.OrdersView")!.GetMethod("ApprovalIssue",Static)!;
        string? Issue(string method,string state,string expiry,long due,long paid)=>
            (string?)approval.Invoke(null,[JsonSerializer.SerializeToElement(new{order=new{order_status=state,payment_method=method,expires_at=expiry},units=new[]{new{cash_planned_vnd=due}},receipts=new[]{new{tender_kind="cash_demo",amount_vnd=paid}}})]);
        var future=DateTimeOffset.UtcNow.AddHours(1).ToString("O");var past=DateTimeOffset.UtcNow.AddMinutes(-1).ToString("O");
        Check("cod-can-be-approved-before-collection",Issue("cod","pending",future,100,0) is null);
        Check("prepayment-cannot-be-approved-with-shortfall",Issue("banking","pending",future,100,99) is not null);
        Check("exact-prepayment-can-be-approved",Issue("visa","pending",future,100,100) is null);
        Check("expired-order-cannot-be-approved",Issue("cod","pending",past,100,0) is not null);
        Check("confirmed-order-cannot-be-approved-twice",Issue("cod","confirmed",future,100,0) is not null);

        var password=Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")??"BotZoneDemo!2026";
        static List<object> Listed(Control page)=>((IEnumerable)Property(Field<Control>(page,"journal"),"Orders")!).Cast<object>().ToList();
        static HashSet<string> Codes(Control page)=>Listed(page).Select(o=>(string)Property(o,"Code")!).ToHashSet();
        static TextBox Box(Control page)=>(TextBox)Property(Field<Control>(page,"search"),"Box")!;
        static string Text(JsonElement row,string key)=>row.TryGetProperty(key,out var v)&&v.ValueKind!=JsonValueKind.Null?v.ToString():"";
        bool Idle(Control page)=>(bool)Property(page,"HasLoaded")!&&!(bool)Property(Field<object>(page,"Status"),"IsBusy")!;
        async Task<List<JsonElement>> Everything(ApiClient client)
        {
            var rows=new List<JsonElement>();
            for(var number=1;;number++){var batch=await client.GetAsync<JsonElement>($"api/admin/data/orders?page={number}&pageSize=100");rows.AddRange(batch.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()));if(number*100>=batch.GetProperty("totalCount").GetInt32())break;}
            return rows.Where(x=>Text(x,"order_status")!="building").ToList();
        }
        async Task<Control> Open(Form form)
        {
            await Call(form,"NavigateAsync","orders",null);
            await Until(()=>Property(form,"CurrentPage") is Control p&&p.GetType().Name=="OrdersView"&&Idle(p)&&!(bool)Property(p,"NeedsQueueLoad")!,"Orders page did not load.");
            await Settle();
            return (Control)Property(form,"CurrentPage")!;
        }
        async Task Type(Control page,string text)
        {
            Box(page).Text=text;
            if(text.Trim().Length>=3)await Until(()=>((ValueTuple<string,bool>)Property(page,"Search")!).Item1==text.Trim()&&Idle(page),"Code search did not finish: "+text);
            await Settle();
        }
        async Task Pick(Control page,string key)
        {
            await Call(page,"SelectStateAsync",key);
            await Until(()=>(string?)Property(page,"ActiveState")==key&&!(bool)Property(page,"NeedsQueueLoad")!&&Idle(page),"State did not load: "+key);
            await Settle();
        }
        List<string> Cut(Control journal)=>Enumerable.Range(0,((IEnumerable)Property(journal,"Orders")!).Cast<object>().Count())
            .SelectMany(i=>((IReadOnlyList<string>)Invoke(journal,"Clipped",i)!).Select(c=>i+":"+c)).ToList();
        static object Part(object parts,int item)=>parts.GetType().GetField("Item"+item)!.GetValue(parts)!;

        var recent=(await api.GetAsync<JsonElement>("api/orders")).GetProperty("orders").EnumerateArray().Select(x=>x.Clone()).ToList();
        var recentIds=recent.Select(x=>Text(x,"id")).ToHashSet();
        var all=await Everything(api);
        var counts=(await api.GetAsync<JsonElement>("api/admin/overview")).GetProperty("orders").EnumerateArray().ToDictionary(x=>Text(x,"order_status"),x=>x.GetProperty("count").GetInt32());
        Check("fixture-more-than-200-orders",recent.Count==200&&all.Count>200,new{recent=recent.Count,all=all.Count});

        // ── Owner: the journal at both window sizes ──
        foreach(var wide in new[]{true,false})
        {
            var size=wide?"wide":"compact";
            Fit(main,wide);await Foreground(main);
            var page=await Open(main);
            if((string?)Property(page,"ActiveState")!="")await Pick(page,"");
            var journal=Field<Control>(page,"journal");var states=Field<Control>(page,"states");var preview=Field<Control>(page,"preview");
            var stacked=Field<bool>(page,"stacked");
            Check("orders-regions-"+size,journal.Visible&&states.Visible&&(wide?!stacked&&!(bool)Property(states,"Collapsed")!&&preview.Visible:stacked&&(bool)Property(states,"Collapsed")!&&!preview.Visible),new{stacked,deviceDpi=page.DeviceDpi,page.Width});
            var inside=new[]{journal,states,preview}.Where(c=>c.Visible).All(c=>page.ClientRectangle.Contains(page.RectangleToClient(c.RectangleToScreen(c.ClientRectangle))));
            Check("orders-regions-inside-page-"+size,inside);
            var listed=Listed(page);
            Check("recent-is-the-200-newest-"+size,Codes(page).SetEquals(recent.Select(x=>Text(x,"order_no")))&&listed.Count==recent.Count,new{listed=listed.Count});
            var times=listed.Select(o=>(DateTimeOffset?)Property(o,"Created")).ToList();
            Check("recent-newest-first-"+size,times.Zip(times.Skip(1)).All(x=>x.First>=x.Second));
            var days=listed.Select(o=>(DateTime)Property(o,"Day")!).Distinct().Count();
            Check("one-heading-per-day-"+size,(int)Property(journal,"DayCount")! ==days,new{days});
            var cut=Cut(journal);
            Check("no-clipped-line-"+size,cut.Count==0,cut.Take(8));
            await Capture(main,"orders-journal-"+size);
            if(wide)
            {
                var totals=Enumerable.Range(0,listed.Count).Count(i=>((Rectangle)Part(Invoke(journal,"Parts",(Rectangle)Invoke(journal,"RowBounds",i)!)!,7)).Width>0);
                Check("wide-every-line-shows-its-total",totals==listed.Count,new{totals,lines=listed.Count});
                await Until(()=>(string?)Property(preview,"OrderId")==(string?)Property(journal,"SelectedKey")&&Property(preview,"Data") is not null,"Preview did not follow the chosen order.");
                Check("preview-follows-chosen-order",(string?)Property(preview,"State")==(string)Property(Property(journal,"Current")!,"State")!);
                var second=(string)Property(listed[1],"Id")!;
                Invoke(journal,"SelectKey",second,true);
                await Until(()=>(string?)Property(preview,"OrderId")==second&&Property(preview,"Data") is not null,"Preview did not follow a new choice.");
                Check("preview-follows-a-new-choice",true);
            }
            else
            {
                // Narrow: the order opens over the journal and "← Sổ đơn" comes back to the same line.
                var chosen=(string)Property(listed[2],"Id")!;
                Invoke(journal,"SelectKey",chosen,true);await Call(page,"OpenAsync");await Settle();
                Check("compact-order-opens-over-journal",preview.Visible&&!journal.Visible&&(bool)Property(page,"DetailOpen")!);
                await Until(()=>Property(preview,"Data") is not null,"Compact preview did not load.");
                await Capture(main,"orders-compact-order");
                Desc(preview).OfType<Button>().Single(b=>b.Name=="orderPreviewBack").PerformClick();await Settle();
                Check("compact-back-keeps-line",journal.Visible&&!preview.Visible&&(string?)Property(journal,"SelectedKey")==chosen);
            }
        }
        Fit(main,true);await Foreground(main);
        var owner=await Open(main);var ownerJournal=Field<Control>(owner,"journal");var ownerStates=Field<Control>(owner,"states");

        // ── F02: an order outside the newest 200 is found by its code ──
        var outside=all.Where(x=>!recentIds.Contains(Text(x,"id"))).OrderBy(x=>Text(x,"created_at")).First();
        var code=Text(outside,"order_no");
        await Type(owner,code);
        var expected=all.Where(x=>Text(x,"order_no").Contains(code,StringComparison.OrdinalIgnoreCase)).Select(x=>Text(x,"order_no")).ToHashSet();
        Check("f02-finds-order-outside-newest-200",Codes(owner).Contains(code)&&!recent.Any(x=>Text(x,"order_no")==code),new{code,created=Text(outside,"created_at")});
        Check("f02-search-lists-exactly-the-matching-codes",Codes(owner).SetEquals(expected),new{expected=expected.Count,listed=Codes(owner).Count});
        Check("f02-search-spans-every-state",Property(ownerStates,"Selected") is null&&Field<Control>(owner,"listCard").GetType().GetProperty("Note",Instance)!.GetValue(Field<Control>(owner,"listCard")) is string note&&note.Contains("toàn bộ đơn"));
        await Capture(main,"orders-search-outside-200");
        // A short part of a code: every match in all orders, newest first, by day.
        var tail=code.Length>=4?code[^4..]:code;
        await Type(owner,tail);
        var tailExpected=all.Where(x=>Text(x,"order_no").Contains(tail,StringComparison.OrdinalIgnoreCase)).Select(x=>Text(x,"order_no")).ToHashSet();
        Check("f02-part-of-code-matches-all-orders",Codes(owner).SetEquals(tailExpected),new{tail,expected=tailExpected.Count,listed=Codes(owner).Count});
        // The server also matches a state or a date; only codes count.
        await Type(owner,"handed");
        var decoy=all.Where(x=>Text(x,"order_no").Contains("handed",StringComparison.OrdinalIgnoreCase)).Select(x=>Text(x,"order_no")).ToHashSet();
        Check("f02-state-words-do-not-match-orders",Codes(owner).SetEquals(decoy),new{listed=Codes(owner).Count,decoy=decoy.Count});
        // Under three characters nothing is sent: the newest orders answer.
        var before=requests.Entries.Length;
        Box(owner).Text="DE";await Task.Delay(900);await Settle();
        Check("f02-two-characters-filter-newest-only",requests.Entries.Skip(before).All(x=>!x.Path.StartsWith("/api/admin/data/orders"))&&Codes(owner).SetEquals(recent.Select(x=>Text(x,"order_no")).Where(x=>x.Contains("DE",StringComparison.OrdinalIgnoreCase))));
        await Type(owner,"ZZ-KHONG-CO-DON-NAY");
        var empty=Field<Control>(owner,"empty");
        Check("f02-no-match-says-searched-everything",empty.Visible&&(string)Property(empty,"TitleText")! =="Không có đơn mang mã này"&&Listed(owner).Count==0);
        await Capture(main,"orders-search-nothing");
        // Open the old order from the search, come back to the same search and line.
        await Type(owner,code);
        var id=Text(outside,"id");Invoke(ownerJournal,"SelectKey",id,true);
        await Call(owner,"OpenAsync");
        await Until(()=>Property(owner,"ActiveDetail") is Form f&&Property(f,"CurrentState") is string,"Old order did not open.");
        var detail=(Form)Property(owner,"ActiveDetail")!;
        Check("f02-old-order-opens",(string?)Property(detail,"CurrentState")==Text(outside,"order_status")&&!ownerJournal.Visible&&!ownerStates.Visible);
        await Capture(main,"orders-old-order-detail");
        detail.Close();
        await Until(()=>Property(owner,"ActiveDetail") is null&&ownerJournal.Visible&&Idle(owner),"Back did not restore the journal.");
        Check("back-keeps-search-and-line",Box(owner).Text==code&&(string?)Property(ownerJournal,"SelectedKey")==id&&Codes(owner).Contains(code));
        await Call(main,"NavigateAsync","catalogue",null);await Call(main,"NavigateAsync","orders",null);await Settle();
        Check("module-return-keeps-search-and-line",ReferenceEquals(Property(main,"CurrentPage"),owner)&&Box(owner).Text==code&&(string?)Property(ownerJournal,"SelectedKey")==id);
        Box(owner).Clear();await Settle();
        Check("clearing-search-returns-to-newest",(string?)Property(ownerStates,"Selected")==""&&Codes(owner).SetEquals(recent.Select(x=>Text(x,"order_no"))));

        // ── States: counts over all orders, and every order of the state ──
        foreach(var item in ((IEnumerable)Property(ownerStates,"Items")!).Cast<object>().Select(x=>(string)Property(x,"Key")!).Where(k=>k.Length>0).ToList())
        {
            Check("state-count-"+item,(int?)Invoke(ownerStates,"Count",item)==counts.GetValueOrDefault(item),new{shown=Invoke(ownerStates,"Count",item),overview=counts.GetValueOrDefault(item)});
            await Pick(owner,item);
            var want=all.Where(x=>Text(x,"order_status")==item).Select(x=>Text(x,"order_no")).ToHashSet();
            Check("state-lists-every-order-"+item,Codes(owner).SetEquals(want)&&Listed(owner).All(o=>(string)Property(o,"State")! ==item),new{want=want.Count,listed=Codes(owner).Count,older=want.Count(c=>!recent.Any(r=>Text(r,"order_no")==c))});
            if(item=="pending")
            {
                var rows=Listed(owner);
                var heights=Enumerable.Range(0,rows.Count).Select(i=>((Rectangle)Invoke(ownerJournal,"RowBounds",i)!).Height).ToList();
                var chips=Enumerable.Range(0,rows.Count).Select(i=>(Rectangle)Part(Invoke(ownerJournal,"Parts",(Rectangle)Invoke(ownerJournal,"RowBounds",i)!)!,5)).ToList();
                Check("pending-lines-carry-quick-approval",rows.Count>0&&chips.All(c=>c.Width>0)&&heights.All(h=>h>60*ownerJournal.DeviceDpi/96),new{heights});
                await Capture(main,"orders-state-pending");
            }
            if(item=="handed_off")await Capture(main,"orders-state-handed-off");
        }
        await Pick(owner,"");

        // ── Order staff: same scope and counts, quick approval ──
        main.Hide();
        foreach(var account in new[]{"nv01","warehouse"})
        {
            using var client=new ApiClient(api.BaseUri.AbsoluteUri);
            var actor=await client.LoginAsync(account+"@botzone.local",password);
            using var form=(Form)Create("MainForm",client,actor,false);
            form.Show();Fit(form,true);await Foreground(form);
            var page=await Open(form);var journal=Field<Control>(page,"journal");var states=Field<Control>(page,"states");var preview=Field<Control>(page,"preview");
            var theirs=await Everything(client);
            var keys=((IEnumerable)Property(states,"Items")!).Cast<object>().Select(x=>(string)Property(x,"Key")!).Where(k=>k.Length>0).ToList();
            if(actor.Role=="order_staff")
            {
                var their=(await client.GetAsync<JsonElement>("api/admin/overview")).GetProperty("orders").EnumerateArray().ToDictionary(x=>Text(x,"order_status"),x=>x.GetProperty("count").GetInt32());
                Check("staff-counts-equal-overview",keys.All(k=>(int?)Invoke(states,"Count",k)==their.GetValueOrDefault(k)));
                Check("staff-opens-on-newest",(string?)Property(page,"ActiveState")==""&&Field<bool>(journal,"approve"));
            }
            else
            {
                Check("warehouse-opens-on-handoff",(string?)Property(page,"ActiveState")=="confirmed"&&Codes(page).SetEquals(theirs.Where(x=>Text(x,"order_status")=="confirmed").Select(x=>Text(x,"order_no"))));
                Check("warehouse-counts-equal-state-totals",keys.All(k=>(int?)Invoke(states,"Count",k)==theirs.Count(x=>Text(x,"order_status")==k)));
                Check("warehouse-sees-no-money",!Field<bool>(journal,"money")&&!Field<bool>(journal,"approve")
                    &&Enumerable.Range(0,Listed(page).Count).All(i=>((Rectangle)Part(Invoke(journal,"Parts",(Rectangle)Invoke(journal,"RowBounds",i)!)!,7)).IsEmpty)
                    &&!Desc(preview).Any(c=>c.Visible&&c.Text.Contains('₫')),new{rows=Listed(page).Count});
                Check("warehouse-no-clipped-line",Cut(journal).Count==0,Cut(journal).Take(8));
            }
            await Capture(form,"orders-"+account);
            await Type(page,code);
            Check(account+"-finds-order-outside-newest-200",Codes(page).Contains(code)&&Codes(page).SetEquals(theirs.Where(x=>Text(x,"order_no").Contains(code,StringComparison.OrdinalIgnoreCase)).Select(x=>Text(x,"order_no"))));
            if(actor.Role=="warehouse_staff")await Capture(form,"orders-warehouse-search");
            form.Hide();
            await client.LogoutAsync();
        }
        main.Show();Fit(main,true);
    }
}
