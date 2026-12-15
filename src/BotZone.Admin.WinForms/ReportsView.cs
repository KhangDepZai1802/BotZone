using System.Globalization;
using System.Text.Json;
using BotZone.Contracts;

namespace BotZone.Admin.WinForms;

internal sealed class ReportsView : PageView
{
    private readonly ComboBox grouping=Ui.Combo(new("period","Theo thời gian"),new("staff","Theo nhân viên"),new("product","Theo sản phẩm"));
    private readonly ComboBox granularity=Ui.Combo(new("month","Tháng"),new("quarter","Quý"),new("year","Năm"));
    private readonly ComboBox metric=Ui.Combo(new("issued","Giá trị hóa đơn"),new("adjustments","Điều chỉnh giảm"),new("net","Sau điều chỉnh"),new("receipts","Tiền đã thu"),new("refunds","Tiền đã hoàn"));
    private readonly ComboBox productLevel=Ui.Combo(new("model","Mẫu sản phẩm"),new("sku","Mã phiên bản"));
    private readonly ComboBox dimension=Ui.Combo(new Choice("","Tất cả đối tượng"));
    private readonly DateTimePicker from=new BzDateTimePicker(){Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Value=new DateTime(2023,1,1),Width=180};
    private readonly DateTimePicker to=new BzDateTimePicker(){Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Value=DateTime.UtcNow.AddHours(7).Date,Width=180};
    private readonly DataGridView grid=Ui.Grid();
    private readonly BindingSource binding=new();
    private readonly Label total=Ui.Label("—");
    private readonly Label drillHint=new(){Name="drillHint",AutoSize=true,UseMnemonic=false,ForeColor=Ui.Muted,Font=Kit.Small,Margin=new Padding(12,32,0,0),AccessibleRole=AccessibleRole.StaticText};
    private readonly TabControl views=Ui.Tabs();
    private readonly Button export,advanced;
    private readonly CheckBox showChart=new(){Text="Biểu đồ",AutoSize=true,Checked=true};
    private readonly ReportBars chart=new(){Dock=DockStyle.Fill,Kind=InsightKind.Line};
    private readonly Action<InvoiceQuery> drillDown;
    private InvoiceStatisticsResult? result;
    private FilterNode? filter;
    private ReportRequest? loadedRequest;
    private long dimensionsGeneration;
    private string loadedProductLevel="model";
    private CancellationTokenSource? dimensionsCancellation;
    private bool dimensionsLoaded;
    private HashSet<string>? selectedColumns;
    // Tabs 0–2 are the statistics pages (over time, by staff, by product); tab 3 is the free report with its own dates and metrics.
    private readonly ProductStatsPanel?[] stats=new ProductStatsPanel?[3];
    private bool focusingProduct,quiet;
    internal ProductStatsPanel? Products=>stats[2];
    internal ProductStatsPanel? Current=>views.SelectedIndex is >=0 and <=2?stats[views.SelectedIndex]:null;
    private const int Custom=3;

    public ReportsView(ApiClient api,Action<InvoiceQuery> drillDown):base(api)
    {
        this.drillDown=drillDown;Dock=DockStyle.Fill;
        foreach(var col in new[]{("Period","Kỳ"),("DimensionName","Đối tượng"),("InvoiceCount","Số hóa đơn"),("Quantity","Số lượng hàng"),("TotalVnd","Giá trị"),("CashDemoVnd","Tiền đã thu"),("StoreCreditVnd","Số dư mua hàng")})Ui.Column(grid,col.Item1,col.Item2,col.Item1=="DimensionName"?220:150);
        grid.DataSource=binding;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        grid.CellFormatting+=(_,e)=>
        {
            if(e.ColumnIndex<0)return;var property=grid.Columns[e.ColumnIndex].DataPropertyName;
            if(e.Value is string s&&property.EndsWith("Vnd")){e.Value=Ui.Money(s);e.FormattingApplied=true;}
            else if(property=="Period"&&e.Value is string period&&DateTime.TryParse(period,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)){e.Value=result?.Granularity=="year"?date.ToString("yyyy"):result?.Granularity=="quarter"?$"Quý {(date.Month-1)/3+1}/{date.Year}":date.ToString("MM/yyyy");e.FormattingApplied=true;}
        };
        var apply=Ui.Button("&Áp dụng",async(_,_)=>await RefreshAsync());export=Ui.Button("&Xuất báo cáo",async(_,_)=>await ExportAsync(),true);export.Enabled=false;
        advanced=Ui.Button("Lọc tập hóa đơn",async(_,_)=>await AdvancedAsync());
        granularity.Width=140;metric.Width=240;grouping.Width=210;productLevel.Width=150;dimension.Width=260;
        var productField=Ui.Field("Cấp sản phẩm",productLevel);var dimensionField=Ui.Field("Đối tượng",dimension);productField.Visible=dimensionField.Visible=false;
        var extra=Ui.Bar(Ui.Field("Nhóm kỳ",granularity),productField,dimensionField,advanced);extra.Visible=false;extra.BackColor=Color.White;extra.Padding=new Padding(12,4,12,8);
        Button? more=null;more=Ui.Button("Thêm bộ lọc",(_,_)=>{extra.Visible=!extra.Visible;more!.Text=extra.Visible?"Thu gọn bộ lọc":"Thêm bộ lọc";Ui.Pulse(extra);});
        apply.Anchor=more.Anchor=advanced.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
        var filters=Ui.Bar(Ui.Field("Nhóm theo",grouping),Ui.Field("Từ ngày",from),Ui.Field("Đến ngày",to),Ui.Field("Chỉ tiêu",metric),apply,more);filters.BackColor=Color.White;filters.Padding=new Padding(12,8,12,4);
        total.Font=new Font("Segoe UI",16,FontStyle.Bold);total.ForeColor=Ui.Primary;total.Padding=new Padding(12);total.Margin=new Padding(0,8,0,8);
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=5,Padding=new Padding(12),AutoScroll=true};panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(var i=0;i<3;i++)panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));panel.Controls.Add(filters,0,0);panel.Controls.Add(extra,0,1);var lineMode=(BzButton)Ui.Button("Đường",(_,_)=>{chart.Kind=InsightKind.Line;showChart.Checked=true;});var barMode=(BzButton)Ui.Button("Thanh",(_,_)=>{chart.Kind=InsightKind.Bars;showChart.Checked=true;});var tableMode=(BzButton)Ui.Button("Bảng",(_,_)=>showChart.Checked=false);
        lineMode.Name="chartLine";barMode.Name="chartBars";tableMode.Name="chartTable";lineMode.AccessibleName="Biểu đồ đường";barMode.AccessibleName="Biểu đồ thanh";tableMode.AccessibleName="Bảng số liệu";
        void MarkMode(){lineMode.Primary=showChart.Checked&&chart.Kind==InsightKind.Line;barMode.Primary=showChart.Checked&&chart.Kind==InsightKind.Bars;tableMode.Primary=!showChart.Checked;lineMode.Enabled=Ui.Selected(grouping)=="period";}
        foreach(var button in new[]{lineMode,barMode,tableMode})button.Click+=(_,_)=>MarkMode();showChart.CheckedChanged+=(_,_)=>MarkMode();views.SelectedIndexChanged+=(_,_)=>MarkMode();MarkMode();
        var modes=Ui.Bar(total,lineMode,barMode,tableMode,drillHint);panel.Controls.Add(modes,0,2);
        grid.Visible=false;var dataHost=new Panel{Dock=DockStyle.Fill,MinimumSize=new Size(0,300)};dataHost.Controls.Add(grid);dataHost.Controls.Add(chart);panel.Controls.Add(dataHost,0,3);panel.Controls.Add(Status,0,4);
        var actions=Ui.MenuButton("Thao tác",("Mở hóa đơn nguồn",Drill),("Cột hiển thị",async()=>{if(views.SelectedIndex<Custom){Ui.ShowInformation(FindForm(),"Cột hiển thị","Bảng thống kê luôn hiện đủ các kỳ và cột Tổng. Chọn tab Tùy chỉnh để tự chọn cột.");return;}if(await FinancePanels.ChooseColumnsAsync(FindForm()!,grid,"Cột báo cáo",result?.GroupBy=="period"?["Period","TotalVnd"]:["Period","TotalVnd","DimensionName"],result?.GroupBy=="period"?["DimensionName"]:[])){selectedColumns=grid.Columns.Cast<DataGridViewColumn>().Where(c=>c.Visible).Select(c=>c.Name).ToHashSet();ConfigureColumns();}}),("Thông tin báo cáo",ShowReportInfo));
        foreach(var title in new[]{"Theo thời gian","Theo nhân viên","Theo sản phẩm","Tùy chỉnh"})views.TabPages.Add(new TabPage(title));views.TabPages[Custom].Controls.Add(panel);
        var layout=new Panel{Dock=DockStyle.Fill};layout.Controls.Add(views);layout.Controls.Add(Ui.PageHeader("Thống kê hóa đơn",api.Actor?.Role=="order_staff"?"Dữ liệu của tôi":"",export,actions));Controls.Add(layout);
        views.SelectedIndexChanged+=async(_,_)=>{if(views.SelectedTab is null||quiet)return;if(views.SelectedIndex<Custom){if(!focusingProduct)await ShowStatsAsync(views.SelectedIndex);return;}export.Enabled=result is not null;if(result is null)await RefreshAsync();};
        // The free report groups by time, staff or product as chosen; the line chart is for time only.
        grouping.SelectedIndexChanged+=async(_,_)=>{var g=Ui.Selected(grouping);chart.Kind=g=="period"?InsightKind.Line:InsightKind.Bars;showChart.Checked=true;productField.Visible=g=="product";dimensionField.Visible=g!="period";if(g!="period"&&!extra.Visible){extra.Visible=true;more.Text="Thu gọn bộ lọc";}MarkMode();if(quiet)return;await LoadDimensionsAsync();if(!IsDisposed)await RefreshAsync();};
        productLevel.SelectedIndexChanged+=async(_,_)=>{await LoadDimensionsAsync();if(!IsDisposed)Status.Text="Đã đổi cấp sản phẩm. Chọn Áp dụng để cập nhật.";};
        showChart.CheckedChanged+=(_,_)=>{chart.Visible=showChart.Checked;grid.Visible=!showChart.Checked;if(showChart.Checked){chart.SelectRow(binding.Position);chart.BringToFront();}Ui.Pulse(dataHost);};
        chart.RowSelected+=index=>{if(index>=0&&index<binding.Count)binding.Position=index;};chart.RowActivated+=Drill;
        grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Drill();};grid.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.Handled=e.SuppressKeyPress=true;Drill();}};
        foreach(var input in new Control[]{metric,granularity,dimension,from,to}){if(input is ComboBox combo)combo.SelectedIndexChanged+=(_,_)=>{if(result is not null)Status.Text="Có thay đổi chưa áp dụng.";};else if(input is DateTimePicker date)date.ValueChanged+=(_,_)=>{if(result is not null)Status.Text="Có thay đổi chưa áp dụng.";};}
        SizeChanged+=(_,_)=>{var scale=DeviceDpi/96f;var compact=ClientSize.Height/scale<600;dataHost.MinimumSize=new Size(0,(int)(260*scale));var fontSize=compact?12:16;if(Math.Abs(total.Font.SizeInPoints-fontSize)>.1){var old=total.Font;total.Font=new Font("Segoe UI Semibold",fontSize);old.Dispose();}total.Padding=new Padding(compact?4:12);total.Margin=new Padding(0,compact?2:8,0,compact?2:8);foreach(var input in new Control[]{from,to,metric}){var width=(int)((input==metric?(compact?170:240):(compact?145:180))*scale);if(input.Parent is InputSurface frame&&frame.Parent is TableLayoutPanel field){frame.MinimumSize=new Size(width,0);field.MinimumSize=new Size(width,0);field.Width=width;frame.PerformLayout();}}};
        Status.TextChanged+=(_,_)=>Status.Visible=!string.IsNullOrWhiteSpace(Status.Text);ConfigureColumns();
    }
    private void ConfigureColumns()
    {
        var group=result?.GroupBy??Ui.Selected(grouping);
        foreach(DataGridViewColumn column in grid.Columns)
        {
            var core=column.Name is "Period" or "InvoiceCount" or "TotalVnd"||column.Name=="DimensionName"&&group!="period";
            column.Visible=column.Name=="DimensionName"?group!="period":selectedColumns?.Contains(column.Name)??core;column.AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
            column.FillWeight=column.Name switch{"DimensionName"=>40,"Period"=>25,"TotalVnd"=>30,_=>15};column.DefaultCellStyle.Alignment=column.Name.EndsWith("Vnd")?DataGridViewContentAlignment.MiddleRight:column.Name is "InvoiceCount" or "Quantity"?DataGridViewContentAlignment.MiddleCenter:DataGridViewContentAlignment.MiddleLeft;
        }
    }
    // Each statistics tab is its own page on the same statistics read: over time, by staff and by product.
    private ProductStatsPanel Stats(int index)
    {
        if(stats[index] is {} made)return made;
        made=new ProductStatsPanel(Api,drillDown,(StatsSubject)index);views.TabPages[index].Controls.Add(made);stats[index]=made;return made;
    }
    private async Task ShowStatsAsync(int index){var page=Stats(index);export.Enabled=true;await page.RefreshAsync();if(page.HasLoaded&&!IsDisposed)MarkLoaded();}
    internal async Task ShowProductAsync(string productId,int year)
    {
        var page=Stats(2);export.Enabled=true;
        focusingProduct=true;try{views.SelectedIndex=2;}finally{focusingProduct=false;}
        await page.FocusProductAsync(productId,year);if(page.HasLoaded&&!IsDisposed)MarkLoaded();
    }
    /// <summary>Opened from another page with its own dates and metric: those go to the free report.</summary>
    internal async Task ShowPeriodAsync(DateTime first,DateTime last,string chosen)
    {
        quiet=true;try{views.SelectedIndex=Custom;}finally{quiet=false;}
        from.Value=first;to.Value=last;for(var i=0;i<metric.Items.Count;i++)if(metric.Items[i] is Choice c&&c.Value==chosen){metric.SelectedIndex=i;break;}
        await RefreshAsync();
    }
    private ReportRequest Request()=>new(){Query=new InvoiceQuery{FromInclusive=from.Value.Date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),ToExclusive=to.Value.Date.AddDays(1).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),Filter=filter},GroupBy=Ui.Selected(grouping),Granularity=Ui.Selected(granularity),Metric=Ui.Selected(metric),DimensionId=string.IsNullOrEmpty(Ui.Selected(dimension))?null:Ui.Selected(dimension),ProductLevel=Ui.Selected(productLevel)};
    public override async Task RefreshAsync()
    {
        if(views.SelectedIndex<Custom){await ShowStatsAsync(Math.Max(0,views.SelectedIndex));return;}
        Deactivate();if(!dimensionsLoaded){await LoadDimensionsAsync();if(IsDisposed||Parent is null)return;}
        if(from.Value.Date>to.Value.Date){Status.Text="Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.";Status.ForeColor=Ui.Danger;to.Focus();return;}
        var request=Request();var label=(metric.SelectedItem as Choice)?.Label??request.Metric;
        await LoadLatestAsync(token=>Api.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices",request,token),data=>{var position=binding.Position;result=data;loadedRequest=request;loadedProductLevel=request.ProductLevel;binding.DataSource=data.Rows;if(position>=0&&position<data.Rows.Count)binding.Position=position;ConfigureColumns();total.Text=$"{label} · {Ui.Money(data.TotalVnd)}";chart.SetData(data,label);if(showChart.Checked)chart.SelectRow(binding.Position);export.Enabled=true;drillHint.Text=DrillHint(data);Status.Text=data.Rows.Count==0?"Không có dữ liệu trong kỳ.":"";});
    }
    private async Task AdvancedAsync()
    {
        using var busy=Ui.Busy(advanced,"Đang tải…");try{var lookups=await Api.GetAsync<JsonElement>("api/admin/lookups");if(IsDisposed)return;using var dialog=new FilterDialog(filter,lookups);if(await dialog.ShowDialogAsync(FindForm()??(IWin32Window)this)==DialogResult.OK&&!IsDisposed){filter=dialog.Filter;advanced.Text=filter is null?"Lọc tập hóa đơn":"Lọc tập hóa đơn · Đang dùng";await RefreshAsync();}}catch(Exception ex){if(!IsDisposed){Status.Text=Ui.Error(ex);Status.ForeColor=Ui.Danger;}}
    }
    private async Task LoadDimensionsAsync()
    {
        dimensionsCancellation?.Cancel();dimensionsCancellation?.Dispose();dimensionsCancellation=new();var token=dimensionsCancellation.Token;var current=++dimensionsGeneration;
        dimensionsLoaded=true;dimension.Items.Clear();dimension.Items.Add(new Choice("","Tất cả đối tượng"));dimension.SelectedIndex=0;dimension.Enabled=Ui.Selected(grouping)!="period";productLevel.Enabled=Ui.Selected(grouping)=="product";
        if(!dimension.Enabled)return;if(Ui.Selected(grouping)=="staff"&&Api.Actor is {Role:"order_staff"} actor){dimension.Items.Clear();dimension.Items.Add(new Choice(actor.Id,actor.Name+" · Dữ liệu của tôi"));dimension.SelectedIndex=0;dimension.Enabled=false;return;}
        var key=Ui.Selected(grouping)=="staff"?"staff":Ui.Selected(productLevel)=="sku"?"variants":"products";
        try{var lookups=await Api.GetAsync<JsonElement>("api/admin/lookups",token);if(current!=dimensionsGeneration||IsDisposed)return;foreach(var item in Ui.Rows(lookups,key))dimension.Items.Add(new Choice(Ui.Text(item,"id"),Ui.Text(item,"name","sku")));}catch(OperationCanceledException){}catch(Exception ex){if(current==dimensionsGeneration&&!IsDisposed)Status.Text=Ui.Error(ex);}
    }
    private void ShowReportInfo()
    {
        if(views.SelectedIndex<Custom){Current?.ShowInfo();return;}
        if(loadedRequest is not {} request||result is null)return;
        Ui.ShowInformation(FindForm(),"Thông tin báo cáo",$"{MetricDefinition(request.Metric)}.\n\nKỳ: {request.Query.FromInclusive} → trước {request.Query.ToExclusive} (giờ Việt Nam).\n{FilterDialog.Describe(request.Query.Filter)}.\n\n{result.Rows.Count} dòng · Dữ liệu đọc lúc {Ui.VietDate(result.ReadAt)}.\nSố dư mua hàng là nguồn thanh toán; các cột kiểm tra tiền thu có trong Cột hiển thị.");
    }
    private async Task ExportAsync()
    {
        if(views.SelectedIndex<Custom){if(Current is {} page)await page.ExportAsync(export);return;}
        if(loadedRequest is not {} r||result is null)return;using var busy=Ui.Busy(export,"Đang xuất…");await ExportFlow.RunAsync(FindForm()!,Api,new ExportRequest{Kind="report",Formats=["xlsx","pdf"],Query=r.Query,GroupBy=r.GroupBy,Granularity=r.Granularity,Metric=r.Metric,DimensionId=r.DimensionId,ProductLevel=r.ProductLevel},$"{r.Query.FromInclusive} → trước {r.Query.ToExclusive} · Tổng đang xem {Ui.Money(result.TotalVnd)}.");
    }
    private void Drill()
    {
        if(views.SelectedIndex<Custom){Current?.OpenSelected();return;}
        if(binding.Current is not InvoiceStatisticDto row||result is null)return;
        if(result.Metric!="issued"){Status.Text="Mở hóa đơn nguồn áp dụng cho chỉ tiêu giá trị phát hành.";return;}
        if(result.GroupBy=="product"&&loadedProductLevel=="sku"){Status.Text="Chọn cấp Mẫu sản phẩm trong Thêm bộ lọc để mở tập hóa đơn nguồn.";return;}
        var start=DateTime.TryParse(row.Period,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date:from.Value.Date;var end=result.Granularity=="year"?start.AddYears(1):start.AddMonths(result.Granularity=="quarter"?3:1);
        FilterNode? rowFilter=result.GroupBy=="staff"&&row.DimensionId is not null?new InvoiceRuleFilter("responsibleStaffId","=",JsonSerializer.SerializeToElement(row.DimensionId)):result.GroupBy=="product"&&Guid.TryParse(row.DimensionId,out var product)?new InvoiceProductFilter(product,"contains"):null;
        var currentFilter=loadedRequest?.Query.Filter;if(currentFilter is not null&&rowFilter is not null)rowFilter=new InvoiceGroupFilter("AND",[currentFilter,rowFilter]);else rowFilter??=currentFilter;
        // The statistics read counts an order staff member's own invoices only (responsible_staff_id); the invoice list reads more,
        // so the source list carries that condition too, or it would not add up to the figure it was opened from (F17).
        if(Api.Actor is {Role:"order_staff"} me&&result.GroupBy!="staff"){FilterNode mine=new InvoiceRuleFilter("responsibleStaffId","=",JsonSerializer.SerializeToElement(me.Id));rowFilter=rowFilter is null?mine:new InvoiceGroupFilter("AND",[mine,rowFilter]);}
        var lower=new DateTimeOffset(DateTime.SpecifyKind(start,DateTimeKind.Unspecified),TimeSpan.FromHours(7));var upper=new DateTimeOffset(DateTime.SpecifyKind(end,DateTimeKind.Unspecified),TimeSpan.FromHours(7));var reportFrom=DateTimeOffset.Parse(result.FromInclusive,CultureInfo.InvariantCulture);var reportTo=DateTimeOffset.Parse(result.ToExclusive,CultureInfo.InvariantCulture);if(lower<reportFrom)lower=reportFrom;if(upper>reportTo)upper=reportTo;
        drillDown(new InvoiceQuery{Filter=rowFilter,FromInclusive=lower.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz",CultureInfo.InvariantCulture),ToExclusive=upper.ToString("yyyy-MM-ddTHH:mm:ss.ffffffzzz",CultureInfo.InvariantCulture)});
    }
    protected override void Dispose(bool disposing){if(disposing){var active=dimensionsCancellation;dimensionsCancellation=null;active?.Cancel();active?.Dispose();grouping.Dispose();showChart.Dispose();binding.Dispose();}base.Dispose(disposing);}
    // Says on the page, before anyone tries, whether a figure opens its invoices and with which scope.
    private string DrillHint(InvoiceStatisticsResult data)=>data.Metric!="issued"?"Mở hóa đơn nguồn chỉ có ở chỉ tiêu Giá trị hóa đơn: chỉ tiêu này tính theo ngày chứng từ giảm hoặc ngày giao dịch.":data.GroupBy=="product"&&loadedProductLevel=="sku"?"Chọn cấp Mẫu sản phẩm để mở hóa đơn nguồn.":"Bấm đúp một kỳ để mở hóa đơn của kỳ đó"+(Api.Actor?.Role=="order_staff"?" · chỉ hóa đơn do tôi phụ trách":"")+".";
    private static string MetricDefinition(string metric)=>metric switch{"adjustments"=>"Điều chỉnh giảm theo ngày chứng từ giảm, không viết lại kỳ phát hành gốc","net"=>"Ròng phát sinh kỳ = phát hành trong kỳ trừ điều chỉnh trong kỳ; có thể âm","receipts"=>"Tiền đã thu theo giao dịch hoàn tất; tách tiền khách trả và số dư mua hàng","refunds"=>"Tiền đã hoàn theo giao dịch hoàn tất, khác chứng từ điều chỉnh",_=>"Giá trị hóa đơn phát hành theo ngày hóa đơn; sản phẩm tính riêng giá trị dòng"};
}

internal sealed class ReportBars : InsightChart
{
    internal void SetData(InvoiceStatisticsResult result,string metric)
    {
        string Period(string period)=>DateTime.TryParse(period,CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?result.Granularity=="year"?date.ToString("yyyy"):result.Granularity=="quarter"?$"Quý {(date.Month-1)/3+1}/{date.Year}":date.ToString("MM/yyyy"):period;
        SetPoints(result.Rows.Select(row=>new InsightPoint(result.GroupBy=="period"?Period(row.Period):row.DimensionName+" · "+Period(row.Period),decimal.TryParse(row.TotalVnd,NumberStyles.Number,CultureInfo.InvariantCulture,out var amount)?amount:0)),metric,"₫");
    }
}
