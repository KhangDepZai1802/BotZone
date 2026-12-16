using System.Collections;
using System.Data;
using System.Reflection;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    private static object? Invoke(object value,string name,params object?[] args)=>value.GetType().GetMethod(name,Instance)!.Invoke(value,args);
    private static async Task Until(Func<bool> condition,string failure){for(var i=0;i<150;i++){if(condition())return;await Task.Delay(80);}throw new InvalidOperationException(failure);}
    private async Task<Form> OpenCommand(Control page,Button button,Form owner,string name)
    {
        Check(name+"-enabled",button.Enabled);if(!button.Enabled)throw new InvalidOperationException(name+" is disabled.");
        button.PerformClick();await Until(()=>Application.OpenForms.Cast<Form>().Any(f=>f.GetType().Name=="NativeCommandForm"),name+" did not open in one click.");
        var form=Application.OpenForms.Cast<Form>().Single(f=>f.GetType().Name=="NativeCommandForm");await Foreground(form);await Capture(form,name);return form;
    }
    private async Task Workflows(ApiClient api,Form main)
    {
        await OverviewDialogs(main);
        await Call(main,"NavigateAsync","overview",null);var overview=(Control)Property(main,"CurrentPage")!;
        var response=await api.GetAsync<JsonElement>("api/admin/overview");var byState=response.GetProperty("orders").EnumerateArray().ToDictionary(x=>x.GetProperty("order_status").GetString()!,x=>x.GetProperty("count").GetInt32());
        foreach(var state in new[]{"pending","reconciliation","confirmed","handed_off"})
        {
            var stage=overview.Controls.Find("openStage_"+state,true).OfType<Button>().Single();
            Check("overview-stage-count-"+state,(string?)Property(stage,"Value")==byState.GetValueOrDefault(state).ToString("N0",System.Globalization.CultureInfo.GetCultureInfo("vi-VN")));
        }
        var waitingCount=0;
        // A Care swap the owner approved is the warehouse's step (D16): it stays an owner decision only while nothing of the
        // same version is left to hand over, which process_warranty then refuses.
        static bool OwnerCare(JsonElement x)=>!(x.TryGetProperty("approved",out var a)&&a.ValueKind==JsonValueKind.True)||!(x.TryGetProperty("available",out var n)&&n.ValueKind==JsonValueKind.Number&&n.GetInt64()>0);
        foreach(var (module,field,value) in new[]{("stock_adjustments","status","requested"),("purchases","status","draft"),("returns","state","inspected"),("warranty","state","replace")})
            for(var number=1;;number++)
            {
                var batch=await api.GetAsync<JsonElement>($"api/admin/data/{module}?page={number}&pageSize=100");
                waitingCount+=batch.GetProperty("rows").EnumerateArray().Count(x=>x.GetProperty(field).GetString()==value&&(module!="warranty"||OwnerCare(x)));
                if(number*100>=batch.GetProperty("totalCount").GetInt32())break;
            }
        var decisionRows=Field<DataGridView>(overview,"decisions");
        Check("overview-lists-every-decision-of-these-modules",decisionRows.Rows.Cast<DataGridViewRow>().Count(r=>new[]{"stock_adjustments","purchases","returns","warranty"}.Contains(((string)Property(r.Tag!,"Key")!).Split(':')[0]))==waitingCount,new{waitingCount});
        Check("overview-decision-tile-matches-list",(string?)Property(overview.Controls.Find("openDecisions",true).Single(),"Value")==decisionRows.Rows.Count.ToString());
        // Open orders are the shop's work as well (D155): every order waiting to be handed over is listed, and only open orders are.
        var waitingOrders=new List<string>();var openOrders=new HashSet<string>();
        foreach(var state in new[]{"pending","reconciliation","confirmed","handed_off"})
            foreach(var x in (await api.GetAsync<JsonElement>($"api/admin/data/orders?q={state}&page=1&pageSize=100")).GetProperty("rows").EnumerateArray().Where(x=>x.GetProperty("order_status").GetString()==state))
            { openOrders.Add(x.GetProperty("id").GetString()!);if(state=="confirmed")waitingOrders.Add(x.GetProperty("id").GetString()!); }
        var listedOrders=decisionRows.Rows.Cast<DataGridViewRow>().Select(r=>((string)Property(r.Tag!,"Key")!).Split(':')).Where(k=>k[0]=="orders").Select(k=>k[1]).ToList();
        Check("overview-lists-orders-waiting-handoff",waitingOrders.All(listedOrders.Contains)&&listedOrders.All(openOrders.Contains),new{waiting=waitingOrders.Count,listed=listedOrders.Count});
        Check("overview-cannot-decide-in-place",!Desc(overview).OfType<CheckBox>().Any());
        if(decisionRows.Rows.Count>0)
        {
            var chosen=(string)Property(decisionRows.Rows[decisionRows.Rows.Count-1].Tag!,"Key")!;decisionRows.CurrentCell=decisionRows.Rows[decisionRows.Rows.Count-1].Cells[0];
            Invoke(decisionRows,"ProcessDialogKey",Keys.Enter);var parts=chosen.Split(':');
            await Until(()=>Field<string?>(main,"currentKey")==parts[0]&&Property(main,"CurrentPage") is Control p&&(p.GetType().Name=="ModuleView"&&Field<DataGridView>(p,"grid").CurrentRow?.DataBoundItem is DataRowView row&&Convert.ToString(row["id"])==parts[1]||p.GetType().Name=="StockCountsView"&&(string?)Property(p,"SelectedId")==parts[1]||p.GetType().Name=="ReturnsView"&&Property(p,"Shown") is {} shownCase&&(string?)Property(shownCase,"Id")==parts[1]||p.GetType().Name=="RefundsView"&&Property(p,"Shown") is {} refundCase&&((IReadOnlyList<JsonElement>)Property(refundCase,"Refunds")!).Any(r=>r.GetProperty("id").GetString()==parts[1])||p.GetType().Name=="OrdersView"&&Property(p,"ActiveDetail") is {} orderPage&&Property(orderPage,"Facts") is {} orderFacts&&(string?)Property(orderFacts,"Id")==parts[1]),"Decision did not open its own record.");
            Check("overview-decision-opens-its-record",true,new{module=parts[0]});await Capture(main,"overview-decision-record");
            await Call(main,"NavigateAsync","overview",null);Check("overview-decision-kept-on-return",decisionRows.CurrentRow is {} kept&&(string)Property(kept.Tag!,"Key")! == chosen);
        }
        overview.Controls.Find("openStage_handed_off",true).OfType<Button>().Single().PerformClick();
        await Until(()=>Property(main,"CurrentPage") is Control p&&p.GetType().Name=="OrdersView"&&(bool)Property(p,"HasLoaded")!,"Stage did not open orders.");
        var orders=(Control)Property(main,"CurrentPage")!;
        await Until(()=>!(bool)Property(orders,"NeedsQueueLoad")!,"Stage orders did not load.");
        var staged=((System.Collections.IEnumerable)Property(Field<Control>(orders,"journal"),"Orders")!).Cast<object>().ToList();
        Check("overview-stage-filters-the-selected-status",(string?)Property(orders,"ActiveState")=="handed_off"&&staged.Count>0&&staged.All(o=>(string)Property(o,"State")! =="handed_off"));
        // D17: one row per model; the owner's actions sit on the model's panel and act on the version picked there.
        await Call(main,"NavigateAsync","catalogue",null);var catalogue=(Control)Property(main,"CurrentPage")!;
        Check("catalogue-is-product-page",catalogue.GetType().Name=="ProductsView");
        Check("catalogue-direct-actions",new[]{"productAdd","productAddVersion","productLaunch","productStatus","productCompat","productPrice"}.All(name=>Desc(catalogue).OfType<Button>().Any(b=>b.Name==name)));
        Check("catalogue-no-action-picker",!Desc(catalogue).OfType<ComboBox>().Any(c=>c.AccessibleName=="Thao tác theo quyền"));
        var models=await api.GetAsync<JsonElement>("api/admin/data/products?page=1&pageSize=100");
        var model=models.GetProperty("rows").EnumerateArray().OrderByDescending(x=>x.GetProperty("variants").GetArrayLength()).First();
        var modelId=model.GetProperty("id").GetString()!;var last=model.GetProperty("variants").EnumerateArray().Last();
        await (Task)Invoke(catalogue,"FocusAsync",modelId)!;await Settle();
        var versionTable=(Control)Desc(catalogue).Single(c=>c.Name=="productVersions");
        Check("catalogue-picks-a-version",(bool)Invoke(versionTable,"SelectKey",last.GetProperty("id").GetString()!)!,new{sku=last.GetProperty("sku").GetString(),versions=model.GetProperty("variants").GetArrayLength()});await Settle();
        var beforeWrites=requests.Entries.Count(x=>x.Path=="/api/commands");
        using(var edit=await OpenCommand(catalogue,Desc(catalogue).OfType<Button>().Single(b=>b.Name=="productPrice"),main,"catalogue-edit-direct"))
        {
            var context=Field<IDictionary>(edit,"context");var price=edit.Controls.Find("priceVnd",true).OfType<TextBox>().Single();
            Check("catalogue-action-keeps-variant-id",Convert.ToString(context["variantId"])==last.GetProperty("id").GetString());
            Check("catalogue-action-prefills-selected-price",price.Text==last.GetProperty("priceVnd").GetString());edit.Close();
        }
        await Foreground(main);
        using(var create=await OpenCommand(catalogue,Desc(catalogue).OfType<Button>().Single(b=>b.Name=="productAddVersion"),main,"catalogue-add-variant-direct"))
        {
            var context=Field<IDictionary>(create,"context");Check("new-variant-prefills-selected-product",Convert.ToString(context["productId"])==modelId);create.Close();
        }
        await Foreground(main);await Call(main,"NavigateAsync","settings",null);var settings=(Control)Property(main,"CurrentPage")!;
        Check("settings-cards-have-no-table",!Desc(settings).OfType<DataGridView>().Any());
        Check("settings-no-raw-setting-keys",!Desc(settings).OfType<Label>().Any(l=>l.Text is "commerce" or "exchangeRateVnd"));
        {
            // D66: each policy is edited in place; the editor opens on the saved values and shows only its own fields.
            var responseSettings=await api.GetAsync<JsonElement>("api/admin/data/settings?page=1&pageSize=20");var source=responseSettings.GetProperty("rows").EnumerateArray().Single(x=>x.GetProperty("id").GetString()=="commerce");
            foreach(var section in new[]{"shipping","returns","points","currency"})
            {
                Desc(settings).OfType<Button>().Single(b=>b.Name=="edit_"+section).PerformClick();await Settle();
                var card=Desc(settings).Single(c=>c.Name=="policy_card_"+section);
                var own=section switch{"shipping"=>new[]{"shippingVnd","freeShippingVnd"},"returns"=>["returnDays"],"points"=>["pointsPerVnd","pointValueVnd","maxPointsPercent"],_=>["exchangeRateVnd"]};
                var boxes=Desc(card).OfType<TextBox>().Where(t=>t.Visible&&t.Name!="settingsReason").Select(t=>t.Name).ToHashSet();
                Check("settings-section-"+section,boxes.SetEquals(own),boxes);
                if(section=="shipping")Check("settings-preserves-current-policy",Desc(card).OfType<TextBox>().Single(t=>t.Name=="shippingVnd").Text.Replace(".","")==source.GetProperty("value").GetProperty("shippingVnd").ToString());
                Desc(card).OfType<Button>().Single(b=>b.Name=="settingsCancel").PerformClick();await Settle();
            }
        }
        await Foreground(main);await Call(main,"NavigateAsync","reports",null);var report=(Control)Property(main,"CurrentPage")!;var chart=Field<Control>(report,"chart");var reportGrid=Field<DataGridView>(report,"grid");
        Check("invoice-report-opens-as-chart",chart.Visible&&!reportGrid.Visible);
        var binding=Field<BindingSource>(report,"binding");if(binding.Count>1){Invoke(chart,"SelectRow",1);Check("chart-selection-matches-source-row",binding.Position==1);}
        Desc(report).OfType<Button>().Single(b=>b.Name=="chartTable").PerformClick();Check("table-one-click-switch",reportGrid.Visible&&!chart.Visible);
        Desc(report).OfType<Button>().Single(b=>b.Name=="chartLine").PerformClick();Check("chart-one-click-switch",chart.Visible&&!reportGrid.Visible);
        var samples=new[]{("Bars",new[]{-10m,0m,20m}), ("Line",new[]{-10m,0m,20m}), ("Donut",new[]{0m,0m,0m})};
        foreach(var (kind,values) in samples)
        {
            using var form=new Form{Text="Chart edge cases",Size=new Size(700,460),StartPosition=FormStartPosition.CenterScreen};var visual=(Control)Create("InsightChart");visual.Dock=DockStyle.Fill;form.Controls.Add(visual);
            var enumType=admin.GetType("BotZone.Admin.WinForms.InsightKind")!;visual.GetType().GetProperty("Kind",Instance)!.SetValue(visual,Enum.Parse(enumType,kind));
            var pointType=admin.GetType("BotZone.Admin.WinForms.InsightPoint")!;var array=Array.CreateInstance(pointType,values.Length);for(var i=0;i<values.Length;i++)array.SetValue(Create("InsightPoint","Mục "+(i+1),values[i],null,null),i);
            Invoke(visual,"SetPoints",array,"Kiểm tra giá trị âm và bằng không","₫");form.Show();await Foreground(form);Invoke(visual,"SelectRow",values.Length-1);await Capture(form,"chart-edge-"+kind.ToLowerInvariant());Check("chart-keeps-signed-values-"+kind,((IEnumerable)Property(visual,"Points")!).Cast<object>().Select(p=>(decimal)Property(p,"Value")!).SequenceEqual(values));form.Close();
        }
        await Foreground(main);Check("opening-and-cancelling-actions-does-not-write",requests.Entries.Count(x=>x.Path=="/api/commands")==beforeWrites);
        await WarrantyRules(api,main);await OtherRoles(main);
    }
    private async Task WarrantyRules(ApiClient api,Form main)
    {
        var type=admin.GetType("BotZone.Admin.WinForms.ModuleActions")!;var actions=((IEnumerable)type.GetMethod("For",Static)!.Invoke(null,["warranty"])!).Cast<object>().ToList();
        Check("warranty-actions-do-not-ask-for-a-second-action",actions.All(a=>!((IEnumerable)Property(a,"Fields")!).Cast<object>().Any(f=>(string?)Property(f,"Key")=="action")));
        var row=JsonSerializer.SerializeToElement(new{id=Guid.NewGuid(),variant_id=Guid.NewGuid(),state="repairing"});var available=type.GetMethod("Available",Static)!;
        var relevant=actions.Where(a=>((IEnumerable)Property(a,"Roles")!).Cast<string>().Contains("warehouse_staff")).ToList();
        var steps=new List<string>();foreach(var a in relevant){var context=(IDictionary)((Delegate)Property(a,"Context")!).DynamicInvoke(row)!;if((bool)available.Invoke(null,[a,row])!)steps.Add((string)context["action"]!);}
        Check("warranty-repairing-offers-complete-or-unrepairable",steps.Order().SequenceEqual(new[]{"repaired","unrepairable"}.Order()));
        var replace=actions.Single(a=>((IEnumerable)Property(a,"Roles")!).Cast<string>().Contains("warehouse_staff")&&(string?)((IDictionary)((Delegate)Property(a,"Context")!).DynamicInvoke(row)!)["action"]=="replace");
        var fields=((IEnumerable)Property(replace,"Fields")!).Cast<object>().Select(f=>(string)Property(f,"Key")!).ToArray();Check("replacement-still-asks-for-device-or-lot",fields.Contains("replacementUnitId")&&fields.Contains("replacementLotId"));
        await Task.CompletedTask;
    }
    private async Task OtherRoles(Form owner)
    {
        owner.Hide();
        try
        {
            foreach(var role in new[]{"warehouse","order","content"})
            {
                using var api=new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL")??"http://127.0.0.1:5080");var actor=await api.LoginAsync((role=="order"?"nv01":role)+"@botzone.local",Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")??"BotZoneDemo!2026");
                using var main=(Form)Create("MainForm",api,actor,false);main.Show();Fit(main,true);await Foreground(main);
                var modules=role=="warehouse"?new[]{"overview","purchases","warranty","operational_reports"}:role=="order"?new[]{"orders","returns","trade_ins","warranty","reports"}:new[]{"overview","catalogue","landing","media"};
                foreach(var module in modules){await Call(main,"NavigateAsync",module,null);await Settle();var page=(Control)Property(main,"CurrentPage")!;Check(role+"-"+module+"-loads",!(bool)Property(page,"HasLoadError")!);await Capture(main,role+"-"+module);if(role=="warehouse")Check(role+"-"+module+"-no-owner-approval",!Desc(page).OfType<Button>().Any(b=>b.Name=="action_approve_purchase"));}
                main.Close();await Until(()=>main.IsDisposed,"Role window did not finish closing.");Check(role+"-close-ends-session",api.Actor is null);
            }
        }
        finally{owner.Show();await Foreground(owner);}
    }
}
