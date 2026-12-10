using System.Collections;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    // Module 22 (D66–D69), read only. Every policy card against api/admin/data/settings (values, version, last change),
    // the history column against each saved version, the in-place editor (prefill, preview, gate, validation, cancel)
    // without sending anything, the conflict rules and the payload that keeps the other policies, at both window sizes.
    // Real saves and conflicts between two sessions belong to the clone runs in docs/ux-audit/acceptance/22-settings.md.
    private async Task SettingsChecks(ApiClient api,Form main)
    {
        var view=admin.GetType("BotZone.Admin.WinForms.SettingsView")!;
        object? S(string name,params object?[] args)=>view.GetMethod(name,Static)!.Invoke(null,args);
        var policies=((IEnumerable)view.GetField("Policies",Static)!.GetValue(null)!).Cast<object>().ToList();
        object Policy(string kind)=>policies.Single(p=>(string)Property(p,"Kind")! ==kind);
        static string Text(JsonElement row,string key)=>row.ValueKind==JsonValueKind.Object&&row.TryGetProperty(key,out var v)&&v.ValueKind!=JsonValueKind.Null?(v.ValueKind==JsonValueKind.String?v.GetString()!:v.ToString()):"";
        static string N(string raw)=>long.Parse(raw,CultureInfo.InvariantCulture).ToString("N0",CultureInfo.GetCultureInfo("vi-VN"));
        static string Day(string at)=>DateTimeOffset.Parse(at,CultureInfo.InvariantCulture).ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy");
        string Field(string key,JsonElement value,string field)=>key=="exchangeRateVnd"?(value.ValueKind==JsonValueKind.String?value.GetString()!:value.ToString()):Text(value,field);
        var commerceFields=new[]{"shippingVnd","freeShippingVnd","returnDays","pointsPerVnd","pointValueVnd","maxPointsPercent"};
        string[] Fields(string key)=>key=="exchangeRateVnd"?["exchangeRateVnd"]:commerceFields;

        // ── Rules shared with the server (ValidateSetting), the conflict decision and the payload ──
        string? Problem(string f,string v)=>(string?)S("Problem",f,v);
        Check("settings-clean-strips-separators-and-units",(string)S("Clean","35.000 ₫")! =="35000"&&(string)S("Clean"," 14 ngày")! =="14");
        var limits=new (string Field,string Value,bool Ok)[]{("shippingVnd","0",true),("shippingVnd","1.000.000.000",true),("shippingVnd","1000000001",false),("pointsPerVnd","0",false),("pointValueVnd","1",true),
            ("maxPointsPercent","0",true),("maxPointsPercent","100",true),("maxPointsPercent","101",false),("returnDays","0",false),("returnDays","1",true),("returnDays","365",true),("returnDays","366",false),
            ("exchangeRateVnd","9.999.999",true),("exchangeRateVnd","10000000",false),("exchangeRateVnd","0",false),("shippingVnd","",false),("shippingVnd","-5",false),("shippingVnd","abc",false)};
        var wrongLimits=limits.Where(x=>(Problem(x.Field,x.Value) is null)!=x.Ok).Select(x=>new{x.Field,x.Value,x.Ok,problem=Problem(x.Field,x.Value)}).ToList();
        Check("settings-limits-match-server",wrongLimits.Count==0,wrongLimits);
        Check("settings-reason-limits",S("ReasonProblem","")is not null&&S("ReasonProblem","abcd")is not null&&S("ReasonProblem","abcde")is null&&S("ReasonProblem",new string('x',2001))is not null);
        Dictionary<string,string> D(params (string,string)[] items)=>items.ToDictionary(x=>x.Item1,x=>x.Item2);
        string[] Clash(Dictionary<string,string> origin,Dictionary<string,string> theirs,Dictionary<string,string> typed)=>(string[])S("Clashes",Policy("shipping"),origin,theirs,typed)!;
        var opened=D(("shippingVnd","30000"),("freeShippingVnd","2000000"));
        Check("settings-other-policy-change-is-no-conflict",Clash(opened,opened,D(("shippingVnd","35.000"),("freeShippingVnd","2.000.000"))).Length==0);
        Check("settings-same-field-other-value-conflicts",Clash(opened,D(("shippingVnd","32000"),("freeShippingVnd","2000000")),D(("shippingVnd","35.000"),("freeShippingVnd","2.000.000"))).SequenceEqual(["shippingVnd"]));
        Check("settings-same-value-saved-elsewhere-is-no-conflict",Clash(opened,D(("shippingVnd","35000"),("freeShippingVnd","2000000")),D(("shippingVnd","35.000"),("freeShippingVnd","2.000.000"))).Length==0);
        Check("settings-untouched-field-changed-elsewhere-conflicts-only-if-typed-differs",Clash(opened,D(("shippingVnd","30000"),("freeShippingVnd","2500000")),D(("shippingVnd","35.000"),("freeShippingVnd","2.000.000"))).SequenceEqual(["freeShippingVnd"]));
        var sample=(object)S("Parse",JsonSerializer.SerializeToElement(new{id="commerce",version=7,value=new{returnDays=14,shippingVnd="30000",pointsPerVnd="100000",pointValueVnd="1200",freeShippingVnd="2000000",maxPointsPercent=5},history=Array.Empty<object>()}))!;
        var shipped=JsonSerializer.SerializeToElement(S("Payload",Policy("shipping"),sample,D(("shippingVnd","35.000"),("freeShippingVnd","2.500.000")))!);
        Check("settings-payload-replaces-only-its-policy",Text(shipped,"shippingVnd")=="35000"&&Text(shipped,"freeShippingVnd")=="2500000"&&shipped.TryGetProperty("returnDays",out var days)&&days.ValueKind==JsonValueKind.Number&&Text(shipped,"returnDays")=="14"&&Text(shipped,"pointValueVnd")=="1200"&&Text(shipped,"maxPointsPercent")=="5"&&shipped.EnumerateObject().Count()==6,shipped.ToString());
        var points=JsonSerializer.SerializeToElement(S("Payload",Policy("points"),sample,D(("pointsPerVnd","100.000"),("pointValueVnd","1.500"),("maxPointsPercent","7")))!);
        Check("settings-payload-keeps-number-types",points.TryGetProperty("maxPointsPercent",out var cap)&&cap.ValueKind==JsonValueKind.Number&&Text(points,"maxPointsPercent")=="7"&&points.TryGetProperty("pointValueVnd",out var worth)&&worth.ValueKind==JsonValueKind.String&&Text(points,"shippingVnd")=="30000",points.ToString());

        // ── The page against the server ──
        var data=await api.GetAsync<JsonElement>("api/admin/data/settings?page=1&pageSize=20");
        var rows=data.GetProperty("rows").EnumerateArray().Select(x=>x.Clone()).ToDictionary(x=>Text(x,"id"));
        Check("settings-fixture-has-history",rows.TryGetValue("commerce",out var commerceRow)&&commerceRow.GetProperty("history").GetArrayLength()>1&&rows.ContainsKey("exchangeRateVnd"),rows.Keys);
        JsonElement? Previous(JsonElement row,JsonElement revision)
        {
            if(revision.TryGetProperty("previous",out var p)&&p.ValueKind!=JsonValueKind.Null)return p;
            var number=revision.GetProperty("version_no").GetInt32();
            foreach(var older in row.GetProperty("history").EnumerateArray())if(older.GetProperty("version_no").GetInt32()==number-1)return older.GetProperty("value");
            return null;
        }
        List<string> Changed(string key,JsonElement row,JsonElement revision)=>Previous(row,revision) is { } before?Fields(key).Where(f=>Field(key,before,f)!=Field(key,revision.GetProperty("value"),f)).ToList():[];
        bool Idle(Control page)=>(bool)Property(page,"HasLoaded")!&&!(bool)Property(Field<object>(page,"Status"),"IsBusy")!;
        async Task<Control> Open()
        {
            await Call(main,"NavigateAsync","settings",null);
            await Until(()=>Property(main,"CurrentPage") is Control p&&p.GetType().Name=="SettingsView"&&Idle(p),"Settings page did not load.");
            await Settle(); return (Control)Property(main,"CurrentPage")!;
        }
        static Rectangle In(Control root,Control c)=>root.RectangleToClient(c.RectangleToScreen(c.ClientRectangle));
        var start=requests.Entries.Count();

        foreach(var wide in new[]{true,false})
        {
            var size=wide?"wide":"compact";
            Fit(main,wide);await Foreground(main);
            var page=await Open();
            Check("settings-no-table-or-raw-keys-"+size,!Desc(page).OfType<DataGridView>().Any()&&!Desc(page).OfType<Label>().Any(l=>l.Visible&&l.Text is "commerce" or "exchangeRateVnd"));
            Check("settings-not-outdated-"+size,!(bool)Property(page,"Outdated")!);
            var history=(Control)Property(page,"History")!;var historyCard=Desc(page).Single(c=>c.Name=="settingsHistory");
            Check("settings-history-placement-"+size,(bool)Property(page,"Wide")! ==wide&&(wide?historyCard.Parent==page:historyCard.Parent!=page),new{historyParent=historyCard.Parent?.GetType().Name,page.Width,page.DeviceDpi});
            var cards=((IEnumerable)Property(page,"Cards")!).Cast<Control>().ToList();
            var wrong=new List<object>();
            foreach(var card in cards)
            {
                var policy=Property(card,"Policy")!;var key=(string)Property(policy,"Key")!;var kind=(string)Property(policy,"Kind")!;var fields=(string[])Property(policy,"Fields")!;
                var row=rows[key];var values=(IReadOnlyDictionary<string,string>)Property(Property(card,"Diagram")!,"Values")!;
                foreach(var f in fields)if(values.GetValueOrDefault(f)!=Field(key,row.GetProperty("value"),f))wrong.Add(new{kind,f,shown=values.GetValueOrDefault(f),server=Field(key,row.GetProperty("value"),f)});
                if((string)Property(card,"Pill")! !=$"Bản {row.GetProperty("version").GetInt32()}")wrong.Add(new{kind,pill=Property(card,"Pill")});
                var last=row.GetProperty("history").EnumerateArray().FirstOrDefault(r=>Changed(key,row,r).Any(fields.Contains));
                var expected=last.ValueKind==JsonValueKind.Object?$"Đổi {Day(Text(last,"changed_at"))} · {Text(last,"changed_by")}":null;
                var note=(string)Property(card,"NoteText")!;
                if(expected is not null?note!=expected:!note.StartsWith("Không đổi",StringComparison.Ordinal))wrong.Add(new{kind,note,expected});
                var edit=(Button)Property(card,"EditButton")!;if(!edit.Visible||!edit.Enabled||edit.Name!="edit_"+kind)wrong.Add(new{kind,edit=edit.Name,edit.Enabled});
            }
            Check("settings-cards-match-server-"+size,cards.Count==4&&wrong.Count==0,wrong);
            // History: one entry per saved version of the four policies, newest first, each saying what changed.
            var entries=((IEnumerable)Property(history,"Entries")!).Cast<object>().ToList();
            var expectedVersions=new[]{"commerce","exchangeRateVnd"}.Where(rows.ContainsKey).SelectMany(k=>rows[k].GetProperty("history").EnumerateArray().Select(r=>(k,r))).ToList();
            var historyWrong=new List<object>();
            foreach(var (key,revision) in expectedVersions)
            {
                var number=revision.GetProperty("version_no").GetInt32();
                var entry=entries.SingleOrDefault(e=>(string)Property(e,"Key")! ==key&&(int)Property(e,"Version")! ==number);
                if(entry is null){historyWrong.Add(new{key,number,missing=true});continue;}
                var changed=Changed(key,rows[key],revision);var lines=((IEnumerable<string>)Property(entry,"Lines")!).ToList();
                var reason=Text(revision,"reason");
                var ok=(bool)Property(entry,"Changed")! ==(changed.Count>0)&&(changed.Count==0?lines.Count==1:lines.Count==changed.Count)&&(string)Property(entry,"Reason")! ==reason&&(string)Property(entry,"By")! ==Text(revision,"changed_by");
                var before=Previous(rows[key],revision);
                foreach(var f in changed){var a=Field(key,before!.Value,f);var b=Field(key,revision.GetProperty("value"),f);if(!lines.Any(l=>l.Contains(f is "returnDays" or "maxPointsPercent"?a:N(a))&&l.Contains(f is "returnDays" or "maxPointsPercent"?b:N(b))))ok=false;}
                if(!ok)historyWrong.Add(new{key,number,lines,changed,reason});
            }
            var whens=entries.Select(e=>(DateTimeOffset?)Property(e,"At")??DateTimeOffset.MinValue).ToList();
            Check("settings-history-every-version-"+size,entries.Count==expectedVersions.Count&&historyWrong.Count==0,new{entries=entries.Count,expected=expectedVersions.Count,wrong=historyWrong.Take(5)});
            Check("settings-history-newest-first-"+size,whens.Zip(whens.Skip(1)).All(x=>x.First>=x.Second));
            Check("settings-cards-inside-page-"+size,cards.All(c=>c.Parent is not null&&c.Width>0&&c.Right<=c.Parent.ClientSize.Width+1)&&(!wide||In(page,historyCard).Left>=cards.Max(c=>In(page,c).Right)));
            await Capture(main,"settings-"+size);

            // ── The editor in place: opened on the saved values, a live preview, nothing sent ──
            var shipping=cards.Single(c=>(string)Property(Property(c,"Policy")!,"Kind")! =="shipping");
            ((Button)Property(shipping,"EditButton")!).PerformClick();await Settle();
            T Get<T>(string name)=>(T)Property(shipping,name)!;
            TextBox Box(string f)=>(TextBox)shipping.GetType().GetMethod("Box",Instance)!.Invoke(shipping,[f])!;
            string Hint(string f)=>(string)shipping.GetType().GetMethod("Hint",Instance)!.Invoke(shipping,[f])!;
            var commerce=rows["commerce"].GetProperty("value");
            Check("settings-editor-opens-in-place-"+size,Get<bool>("Editing")&&Property(page,"Editing") is not null&&shipping.Width>=cards.Max(c=>c.Width));
            Check("settings-editor-prefills-saved-values-"+size,Box("shippingVnd").Text==N(Text(commerce,"shippingVnd"))&&Box("freeShippingVnd").Text==N(Text(commerce,"freeShippingVnd")),new{ship=Box("shippingVnd").Text,free=Box("freeShippingVnd").Text});
            Check("settings-editor-shows-only-its-fields-"+size,!Desc(shipping).Any(c=>c.Name is "pointsPerVnd" or "returnDays" or "exchangeRateVnd"));
            Check("settings-other-cards-locked-while-editing-"+size,cards.Where(c=>c!=shipping).All(c=>!((Button)Property(c,"EditButton")!).Enabled));
            Check("settings-save-off-until-changed-"+size,!Get<Button>("SaveButton").Enabled&&Get<string>("Gate")=="Chưa đổi gì để lưu.",Get<string>("Gate"));
            var target=(long.Parse(Text(commerce,"shippingVnd"),CultureInfo.InvariantCulture)+5000).ToString(CultureInfo.InvariantCulture);
            Box("shippingVnd").Text=N(target);await Settle();
            var preview=(IReadOnlyDictionary<string,string>)Property(Get<object>("Diagram"),"Values")!;
            Check("settings-preview-follows-typing-"+size,preview["shippingVnd"]==target&&Get<string>("Changes").Contains(N(target))&&Get<string>("Changes").Contains(N(Text(commerce,"shippingVnd"))),new{preview=preview["shippingVnd"],changes=Get<string>("Changes")});
            Check("settings-save-needs-reason-"+size,!Get<Button>("SaveButton").Enabled&&Get<string>("Gate")=="Cần lý do để lưu.",Get<string>("Gate"));
            Get<TextBox>("ReasonBox").Text="Kiểm tra trình sửa";await Settle();
            Check("settings-save-ready-with-reason-"+size,Get<Button>("SaveButton").Enabled&&Get<Button>("SaveButton").Text=="Lưu bản mới");
            Box("freeShippingVnd").Text="abc";await Settle();
            Check("settings-invalid-number-blocks-save-"+size,!Get<Button>("SaveButton").Enabled&&Hint("freeShippingVnd")=="Nhập một số."&&((IReadOnlyDictionary<string,string>)Property(Get<object>("Diagram"),"Values")!)["freeShippingVnd"]==Text(commerce,"freeShippingVnd"),Hint("freeShippingVnd"));
            var editorInside=Desc(shipping).Where(c=>c.Visible&&c.Parent==shipping).All(c=>shipping.ClientRectangle.Contains(c.Bounds));
            Check("settings-editor-controls-inside-card-"+size,editorInside,Desc(shipping).Where(c=>c.Visible&&c.Parent==shipping&&!shipping.ClientRectangle.Contains(c.Bounds)).Select(c=>new{c.Name,c.Bounds,card=shipping.ClientRectangle}).Take(5));
            await Capture(main,"settings-editor-"+size);
            Get<Button>("CancelButton").PerformClick();await Settle();
            var back=(IReadOnlyDictionary<string,string>)Property(Get<object>("Diagram"),"Values")!;
            Check("settings-cancel-restores-"+size,!Get<bool>("Editing")&&Property(page,"Editing") is null&&back["shippingVnd"]==Text(commerce,"shippingVnd")&&cards.All(c=>((Button)Property(c,"EditButton")!).Enabled));
        }
        Check("settings-walk-sends-nothing",!requests.Entries.Skip(start).Any(e=>e.Path.Contains("commands",StringComparison.OrdinalIgnoreCase)));
        Fit(main,true);
    }
}
