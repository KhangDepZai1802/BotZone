using System.Data;
using System.Text.Json;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

internal sealed partial class Harness
{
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
        foreach(var wide in new[]{true,false})
        {
            Fit(main,wide);await Foreground(main);await Call(main,"NavigateAsync","orders",null);await Settle();
            var page=(Control)Property(main,"CurrentPage")!;var grid=Field<DataGridView>(page,"grid");
            if(grid.Rows.Count==0)throw new InvalidOperationException("Orders are required for the workspace review.");
            await Call(page,"PreviewAsync");
            var workspace=Field<TableLayoutPanel>(page,"work");var items=Field<DataGridView>(page,"itemGrid");var preview=Field<Panel>(page,"previewPanel");
            Check("three-regions-visible-"+wide,grid.Visible&&items.Visible&&preview.Visible&&workspace.GetColumnSpan(grid)==2);
            Check("workspace-within-page-"+wide,page.ClientRectangle.Contains(page.RectangleToClient(workspace.RectangleToScreen(workspace.ClientRectangle))));
            Check("inline-actions-visible-"+wide,grid.Columns["QuickApprove"]!.Visible&&grid.Columns["OpenDetail"]!.Visible);
            Check("selected-order-items-loaded-"+wide,items.Rows.Count>0);
            var detailsButton=Field<Button>(page,"detail");
            Check("detail-action-inside-preview-"+wide,preview.RectangleToScreen(preview.ClientRectangle).Contains(detailsButton.RectangleToScreen(detailsButton.ClientRectangle)));
            Check("item-rows-have-room-"+wide,items.ClientSize.Height>=items.ColumnHeadersHeight+items.RowTemplate.Height);
            await Capture(main,wide?"orders-three-region-wide":"orders-three-region-compact");
            grid.Sort(grid.Columns["order_no"]!,System.ComponentModel.ListSortDirection.Ascending);await Call(page,"PreviewAsync");
            Check("row-action-survives-sort-"+wide,Convert.ToString(grid.Rows[0].Cells["OpenDetail"].FormattedValue)=="Chi tiết");
            Field<Button>(page,"detail").PerformClick();await Until(()=>Property(page,"ActiveDetail") is not null,"Detail did not open.");
            var detail=(Form)Property(page,"ActiveDetail")!;await Until(()=>Property(detail,"CurrentState") is not null,"Detail did not load.");
            Check("details-remain-separate-from-workspace-"+wide,!Field<Panel>(page,"listHost").Visible);
            detail.Close();await Until(()=>Property(page,"ActiveDetail") is null,"Back did not restore workspace.");await Settle();
            Field<TextBox>(page,"search").Text="__no_such_order__";await Settle();
            Check("empty-filter-clears-preview-"+wide,items.Rows.Count==0&&!Field<Button>(page,"confirm").Enabled);
            Field<TextBox>(page,"search").Clear();await Settle();
        }
        await Call(main,"NavigateAsync","invoices",null);await Settle();
        var invoices=Property(main,"CurrentPage")!;var result=(InvoiceListResult)Property(invoices,"CurrentResult")!;
        if(result.Items.Count>0)
        {
            main.Hide();using var invoice=(Form)Create("InvoiceDetailForm",api,result.Items[0].Id);invoice.Show();await Call(invoice,"LoadAsync");Fit(invoice,true);await Foreground(invoice);
            Check("retail-invoice-shows-order-customer-date",Desc(invoice).OfType<Label>().Any(label=>label.Text.Contains("HÓA ĐƠN BÁN LẺ")&&label.Text.Contains("Điện thoại:")&&label.Text.Contains("Mã đơn:")));
            await Capture(invoice,"retail-invoice-native",true);invoice.Close();main.Show();await Foreground(main);
        }
    }
}
