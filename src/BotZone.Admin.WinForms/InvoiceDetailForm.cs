using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

/// <summary>The invoice sheet of the invoice page, in a window of its own for the pages that open one invoice (orders, returns, refunds).</summary>
internal sealed class InvoiceDetailForm : Form
{
    private readonly ApiClient api;
    private readonly Guid invoiceId;
    private readonly InvoiceSheet sheet=new("invoiceDialogSheet");
    private readonly EmptyPanel empty=new("invoiceDialogEmpty");
    private readonly Button export, openOrder, close;
    private CancellationTokenSource? cancellation;
    private Task? activeLoad;
    private long generation;
    private bool openingOrder;
    public InvoiceDetailDto? CurrentInvoice{get;private set;}

    public InvoiceDetailForm(ApiClient api,Guid invoiceId)
    {
        this.api=api;this.invoiceId=invoiceId;Text="Hóa đơn";StartPosition=FormStartPosition.CenterParent;AutoScaleMode=AutoScaleMode.Dpi;Size=new Size(980,780);MinimumSize=new Size(620,460);BackColor=Ui.Surface;
        export=Ui.Button("Xuất PDF / Excel",async(_,_)=>await ExportAsync(),true);export.Name="invoiceDialogExport";export.Enabled=false;
        openOrder=Ui.Button("Mở đơn",async(_,_)=>await OpenOrderAsync());openOrder.Name="invoiceDialogOpenOrder";openOrder.Enabled=false;
        close=Ui.Button("Đóng",(_,_)=>Close());CancelButton=close;
        empty.Set("Đang tải hóa đơn…","");empty.Visible=true;sheet.Visible=false;
        Controls.AddRange([sheet,empty,openOrder,export,close]);
        Layout+=(_,_)=>Arrange();
        Shown+=async(_,_)=>await LoadAsync();FormClosed+=(_,_)=>cancellation?.Cancel();Ui.Prepare(this);
    }
    private void Arrange()
    {
        var pad=this.S(8);var foot=this.S(60);var c=ClientSize;
        sheet.SetBounds(pad,pad,Math.Max(0,c.Width-pad*2),Math.Max(0,c.Height-foot-pad));empty.Bounds=sheet.Bounds;
        var x=c.Width-this.S(22);
        foreach(var b in new[]{close,export,openOrder}){var s=Kit.Fit(b);x-=s.Width;b.SetBounds(x,c.Height-foot+(foot-s.Height)/2,s.Width,s.Height);x-=this.S(8);}
    }
    public Task LoadAsync()=>activeLoad is {IsCompleted:false}?activeLoad:activeLoad=LoadCoreAsync();
    private async Task LoadCoreAsync()
    {
        cancellation?.Cancel();cancellation?.Dispose();cancellation=new();var token=cancellation.Token;var current=++generation;
        try
        {
            var data=await api.GetAsync<InvoiceDetailDto>("api/invoices/"+invoiceId,token);if(IsDisposed||current!=generation)return;CurrentInvoice=data;
            Text="Hóa đơn "+data.Invoice.InvoiceNo;sheet.Set(data,keepPlace:true);sheet.Visible=true;empty.Visible=false;
            var orderNo=data.Invoice.OrderNo;openOrder.Text=openOrder.AccessibleName=orderNo.Length==0?"Mở đơn":"Mở đơn "+(orderNo.Length>26?orderNo[..10]+"…"+orderNo[^12..]:orderNo);
            export.Enabled=openOrder.Enabled=true;Arrange();sheet.Focus();
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(!IsDisposed&&current==generation){sheet.Visible=CurrentInvoice is not null;empty.Visible=CurrentInvoice is null;empty.Set("Chưa mở được hóa đơn",Ui.Error(ex),"Thử lại",()=>_=LoadAsync());}}
    }
    private async Task OpenOrderAsync()
    {
        if(CurrentInvoice is null||openingOrder)return;openingOrder=true;
        try{using var form=new OrderDetailForm(api,CurrentInvoice.Invoice.OrderId.ToString());await form.ShowDialogAsync(this);}catch(Exception ex){if(!IsDisposed)Ui.ShowError(this,ex);}finally{openingOrder=false;}
    }
    private async Task ExportAsync()
    {
        if(CurrentInvoice is null)return;using var busy=Ui.Busy(export,"Đang xuất…");await ExportFlow.RunAsync(this,api,new ExportRequest{InvoiceId=invoiceId,Kind="detail",Formats=["xlsx","pdf"]},$"Hóa đơn {CurrentInvoice.Invoice.InvoiceNo} · giá trị {Ui.Money(CurrentInvoice.Invoice.GrandTotalVnd)}");
    }
    protected override void Dispose(bool disposing){if(disposing){var pending=cancellation;cancellation=null;pending?.Cancel();pending?.Dispose();}base.Dispose(disposing);}
}

internal static class FinancePanels
{
    internal static Control Fields(params (string Label,string Value)[] fields)
    {
        var table=new TableLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=2,RowCount=0,Padding=new Padding(16),BackColor=Color.White};table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,70));
        foreach(var(label,value)in fields){var row=table.RowCount++;table.RowStyles.Add(new RowStyle(SizeType.AutoSize));var caption=Ui.Label(label);caption.ForeColor=Ui.Muted;table.Controls.Add(caption,0,row);table.Controls.Add(Ui.FrameInput(new TextBox{ReadOnly=true,Text=value,AccessibleName=label,Multiline=value.Length>95,Height=value.Length>95?70:30,Dock=DockStyle.Top,Margin=new Padding(0,0,0,12)}),1,row);}return table;
    }
    internal static Control Selector(string label,string selected,Action<string> changed,params (string Key,string Label,Func<Control> Body)[] sections)
    {
        var host=new Panel{Dock=DockStyle.Fill};var panel=new Panel{Dock=DockStyle.Fill,Padding=new Padding(8)};var choices=Ui.Bar();var buttons=new Dictionary<string,BzButton>();choices.AccessibleName=label;panel.Controls.Add(host);panel.Controls.Add(choices);
        void Render(string key){changed(key);foreach(var pair in buttons)pair.Value.Primary=pair.Key==key;foreach(Control control in host.Controls.Cast<Control>().ToArray())control.Dispose();host.Controls.Clear();var body=sections.First(s=>s.Key==key).Body();body.Dock=DockStyle.Fill;host.Controls.Add(body);Ui.Pulse(host);}
        foreach(var section in sections){var button=(BzButton)Ui.Button(section.Label,(_,_)=>Render(section.Key));buttons.Add(section.Key,button);choices.Controls.Add(button);}Render(sections.Any(s=>s.Key==selected)?selected:sections[0].Key);return panel;
    }
    internal static async Task<bool> ChooseColumnsAsync(IWin32Window owner,DataGridView grid,string title,string[] required,string[]? excluded=null)
    {
        try
        {
            using var form=new Form{Text=title,Size=new Size(520,540),MinimumSize=new Size(420,380),StartPosition=FormStartPosition.CenterParent};var choices=new CheckedListBox{Dock=DockStyle.Fill,CheckOnClick=true,BorderStyle=BorderStyle.None,AccessibleName="Các cột hiển thị"};var columns=grid.Columns.Cast<DataGridViewColumn>().Where(c=>excluded is null||!excluded.Contains(c.Name)).ToArray();foreach(var column in columns)choices.Items.Add(column.HeaderText+(required.Contains(column.Name)?" *":""),column.Visible||required.Contains(column.Name));choices.ItemCheck+=(_,e)=>{if(required.Contains(columns[e.Index].Name))e.NewValue=CheckState.Checked;};
            var hint=Ui.Label(required.Length>0?"* Cột bắt buộc luôn được giữ.":"");hint.ForeColor=Ui.Muted;hint.Visible=required.Length>0;
            var apply=Ui.Button("&Áp dụng",(_,_)=>{if(columns.Length>0&&!columns.Where((column,index)=>required.Contains(column.Name)||choices.GetItemChecked(index)).Any()){hint.Text="Chọn ít nhất một cột để hiển thị.";hint.ForeColor=Ui.Danger;hint.Visible=true;choices.Focus();return;}for(var i=0;i<columns.Length;i++)columns[i].Visible=required.Contains(columns[i].Name)||choices.GetItemChecked(i);form.DialogResult=DialogResult.OK;form.Close();},true);var close=Ui.Button("Hủy",(_,_)=>form.Close());form.AcceptButton=apply;form.CancelButton=close;var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(24)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(Ui.PageHeader(title,""),0,0);layout.Controls.Add(choices,0,1);layout.Controls.Add(hint,0,2);layout.Controls.Add(Ui.Bar(apply,close),0,3);form.Controls.Add(layout);Ui.Prepare(form);return await form.ShowDialogAsync(grid.FindForm()??owner)==DialogResult.OK;
        }
        catch(Exception ex){Ui.ShowError(owner,ex);return false;}
    }
    internal static async Task OpenAsync(IWin32Window owner,string title,Control body)
    {
        try{using var form=new Form{Text=title,Size=new Size(960,620),MinimumSize=new Size(620,440),StartPosition=FormStartPosition.CenterParent};var close=Ui.Button("Đóng",(_,_)=>form.Close());form.CancelButton=close;var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(24)};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));layout.Controls.Add(Ui.PageHeader(title,""),0,0);body.Dock=DockStyle.Fill;layout.Controls.Add(body,0,1);layout.Controls.Add(Ui.Bar(close),0,2);form.Controls.Add(layout);Ui.Prepare(form);await form.ShowDialogAsync(owner);}catch(Exception ex){Ui.ShowError(owner,ex);}
    }
}
