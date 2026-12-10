using System.Collections;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    private async Task InventoryLabelChecks(ApiClient api,Form main)
    {
        const string url="api/admin/reports/operations?kind=inventory&from=2024-01-01&to=2027-01-01&q=";
        var report=await api.GetAsync<JsonElement>(url);
        var rows=report.GetProperty("rows").EnumerateArray().ToList();
        Check("inventory-api-includes-product-names",rows.Count>0&&rows.All(r=>!string.IsNullOrWhiteSpace(r.GetProperty("product_name").GetString())));
        var sample=rows.First();var name=sample.GetProperty("product_name").GetString()!;var sku=sample.GetProperty("sku").GetString()!;
        foreach(var term in new[]{name,sku})
        {
            var filtered=await api.GetAsync<JsonElement>(url+Uri.EscapeDataString(term));
            Check("inventory-search-"+term,filtered.GetProperty("rows").EnumerateArray().Any(r=>r.GetProperty("id").ToString()==sample.GetProperty("id").ToString()));
        }
        await Call(main,"NavigateAsync","operational_reports",null);await Settle();
        var page=(Control)Property(main,"CurrentPage")!;
        await Call(page,"SelectReportAsync","inventory");
        // The stock board (D51): one line per SKU, product name first and SKU under it, quantities summed over the lots.
        await Until(()=>Property(page,"Board") is {} board&&board.GetType().Name=="StockBoard","The stock board did not show.");
        var stock=Property(page,"Board")!;var lines=((IEnumerable)Property(stock,"Lines")!).Cast<object>().ToList();
        static object? P(object value,string name)=>value.GetType().GetProperty(name)!.GetValue(value);
        Check("inventory-board-names-primary-sku-secondary",lines.Count>0&&lines.All(l=>rows.Any(r=>r.GetProperty("sku").GetString()==(string?)P(l,"Sku")&&r.GetProperty("product_name").GetString()==(string?)P(l,"Name"))));
        Check("inventory-board-totals-still-per-sku",lines.All(l=>(int)P(l,"Available")! == rows.Where(r=>r.GetProperty("sku").GetString()==(string?)P(l,"Sku")).Sum(r=>r.GetProperty("available").GetInt32())));
        var stockGrid=Field<DataGridView>(stock,"grid");var first=stockGrid.Rows.Cast<DataGridViewRow>().FirstOrDefault();
        Check("inventory-board-row-name-then-sku",first?.Cells["name"].Value is {} cell&&(string?)P(cell,"Main")==(string?)P(lines[0],"Name")&&((string?)P(cell,"Sub")??"").StartsWith((string)P(lines[0],"Sku")!,StringComparison.Ordinal));
        foreach(var wide in new[]{true,false})
        {
            Fit(main,wide);await Foreground(main);await Settle();
            await Capture(main,wide?"inventory-product-names-wide":"inventory-product-names-compact");
        }
        var view=Field<object>(page,"view");view.GetType().GetMethod("Select",Instance,[typeof(string),typeof(bool)])!.Invoke(view,["table",true]);await Settle();
        var grid=Field<DataGridView>(page,"grid");
        Check("inventory-table-shows-name-before-sku",grid.Visible&&grid.Columns["product_name"] is {Visible:true} productColumn&&grid.Columns["sku"] is {Visible:true} skuColumn&&productColumn.DisplayIndex<skuColumn.DisplayIndex);
        await Capture(main,"inventory-product-names-table");
        view.GetType().GetMethod("Select",Instance,[typeof(string),typeof(bool)])!.Invoke(view,["board",true]);await Settle();
        // Two variants with the same name must remain separate; lots of one SKU must add up.
        var fixture=new[]{new{product_name="iPhone 16",sku="PHONE-128",available=2},new{product_name="iPhone 16",sku="PHONE-128",available=3},new{product_name="iPhone 16",sku="PHONE-256",available=7}}
            .Select(r=>JsonSerializer.SerializeToElement(r)).ToList();
        var group=stock.GetType().GetMethod("Group",Static)!;var grouped=((IEnumerable)group.Invoke(null,[fixture])!).Cast<object>().ToList();
        Check("same-named-variants-not-merged",grouped.Count==2&&grouped.All(p=>(string?)P(p,"Name")=="iPhone 16"));
        Check("multiple-lots-still-summed",grouped.Any(p=>(string?)P(p,"Sku")=="PHONE-128"&&(int)P(p,"Available")! == 5));
        Check("empty-inventory-board",!((IEnumerable)group.Invoke(null,[new List<JsonElement>()])!).Cast<object>().Any());
        await Call(page,"RefreshAsync");
        using var warehouse=new ApiClient(Environment.GetEnvironmentVariable("BOTZONE_API_URL")??"http://127.0.0.1:5080");
        await warehouse.LoginAsync("warehouse@botzone.local",Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")??"BotZoneDemo!2026");
        var warehouseReport=await warehouse.GetAsync<JsonElement>(url);
        Check("warehouse-gets-names-without-costs",warehouseReport.GetProperty("rows").EnumerateArray().All(r=>r.TryGetProperty("product_name",out _)&&!r.TryGetProperty("unit_cost_vnd",out _)&&!r.TryGetProperty("stock_value_vnd",out _)));
        await warehouse.LogoutAsync();
    }
}
