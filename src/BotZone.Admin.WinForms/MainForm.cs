using BotZone.Contracts;
namespace BotZone.Admin.WinForms;

internal sealed class MainForm : Form
{
    private readonly ApiClient api;
    private Actor actor;
    private readonly TableLayoutPanel layout=new(){Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};
    private readonly FlowLayoutPanel navigation=new(){Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(10),BackColor=Ui.NavSurface};
    private readonly Panel content=new(){Dock=DockStyle.Fill,BackColor=Ui.Paper,Padding=new Padding(2)};
    private readonly Label heading=Ui.Label("Không gian cửa hàng");
    private readonly ToolStripStatusLabel connection=new(){Spring=true,TextAlign=ContentAlignment.MiddleLeft};
    private readonly ToolStripStatusLabel identity=new();
    private readonly FlowLayoutPanel sessionBanner;
    private bool sessionExpired,recovering;
    internal bool SessionNeedsRecovery=>sessionExpired;
    private readonly Dictionary<string,PageView> pages=new();
    private readonly Dictionary<string,BzButton> buttons=new();
    private readonly Dictionary<string,BzButton> groups=new();
    private string openGroup="operations";
    private bool compactNavigation;
    private readonly ToolTip tips=new();
    private readonly ComboBox quick=new BzComboBox(){DropDownStyle=ComboBoxStyle.DropDownList,Width=300,AccessibleName="Đi đến chức năng · Ctrl+K"};
    private readonly BrandMark brandLabel=new();
    private readonly Label accountLabel=Ui.Label("");
    private readonly Panel sideHeader=new(){Dock=DockStyle.Fill,BackColor=Ui.NavSurface,Padding=new Padding(20,24,12,16)};
    private readonly FlowLayoutPanel sideFooter=new(){Dock=DockStyle.Fill,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,FlowDirection=FlowDirection.TopDown,WrapContents=false,BackColor=Ui.NavSurface,Padding=new Padding(12)};
    private bool resizingNav;
    private readonly BusyLabel loading=new(){AutoSize=true,ForeColor=Ui.Muted,Padding=new Padding(20,0,0,0)};
    /// <summary>Set when a sidebar item is chosen with Enter or Space: the reader stays in the sidebar. Any other way of opening a page moves the focus into it.</summary>
    private bool sidebarKeyboard;
    private bool closing,loggedOut,building;private readonly bool showNavigationErrors;private long navigationGeneration;private CancellationTokenSource? navigationCancellation;private string? currentKey;
    internal PageView? CurrentPage{get;private set;}
    public MainForm(ApiClient api,Actor actor,bool initializeOnShow=true)
    {
        this.api=api;this.actor=actor;showNavigationErrors=initializeOnShow;Text="BotZone — Quản trị cửa hàng";Ui.Prepare(this);Size=new Size(1366,768);MinimumSize=new Size(800,480);StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,224));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var sidebar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Ui.NavSurface,Margin=Padding.Empty};sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute,90));sidebar.RowStyles.Add(new RowStyle(SizeType.Percent,100));sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));brandLabel.ForeColor=Ui.Ink;brandLabel.Dock=DockStyle.Fill;sideHeader.Controls.Add(brandLabel);sidebar.Controls.Add(sideHeader,0,0);sidebar.Controls.Add(navigation,0,1);sidebar.Controls.Add(sideFooter,0,2);layout.Controls.Add(sidebar,0,0);
        var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,BackColor=Ui.Paper,Margin=Padding.Empty};main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.AutoSize));main.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var top=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=3,RowCount=1,BackColor=Ui.Surface,Padding=new Padding(24,12,24,10),Margin=Padding.Empty};top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));heading.ForeColor=Ui.Muted;heading.Anchor=AnchorStyles.Left;top.Controls.Add(heading,0,0);top.Controls.Add(loading,1,0);top.Controls.Add(Ui.FrameInput(quick),2,0);
        sessionBanner=Ui.Bar(Ui.Label("Phiên đã hết hạn. Bản nháp vẫn được giữ."),Ui.Button("Đăng nhập lại",async(_,_)=>await RecoverSessionAsync(),true));sessionBanner.Name="sessionRecoveryBanner";sessionBanner.Padding=new Padding(24,10,16,4);sessionBanner.BackColor=Ui.Soft;sessionBanner.Visible=false;
        main.Controls.Add(top,0,0);main.Controls.Add(sessionBanner,0,1);main.Controls.Add(content,0,2);layout.Controls.Add(main,1,0);var status=new StatusStrip{BackColor=Ui.Paper,SizingGrip=true};status.Items.Add(connection);status.Items.Add(identity);layout.Controls.Add(status,0,1);layout.SetColumnSpan(status,2);Controls.Add(layout);BuildNavigation();api.SessionExpired+=SessionExpired;
        navigation.SizeChanged+=(_,_)=>ResizeNavigation();Resize+=(_,_)=>ResizeNavigation();Shown+=(_,_)=>ResizeNavigation();quick.SelectionChangeCommitted+=async(_,_)=>{if(!building&&quick.SelectedItem is Choice c)await NavigateAsync(c.Value);};
        if(initializeOnShow)Shown+=async(_,_)=>await NavigateAsync(actor.Role=="order_staff"?"orders":"overview");
        KeyDown+=async(_,e)=>{if(e.Control&&e.KeyCode==Keys.K){e.SuppressKeyPress=true;quick.Focus();quick.DroppedDown=true;}else if(e.KeyCode==Keys.F5&&CurrentPage is not null&&CurrentPage.CanLeave()){e.Handled=true;await CurrentPage.RefreshAsync();}};
        FormClosing+=async(_,e)=>{if(loggedOut)return;e.Cancel=true;if(closing)return;if(pages.Values.Any(p=>p.HasPendingWrite)&&MessageBox.Show(this,"Một thao tác ghi đang chờ kết quả. Đóng ứng dụng không hủy giao dịch tại máy chủ. Hãy đối chiếu hồ sơ khi mở lại. Tiếp tục đóng?","Thao tác đang xử lý",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;if(pages.Values.Any(p=>!p.CanClose()))return;closing=true;navigationCancellation?.Cancel();foreach(var page in pages.Values)page.Deactivate();connection.Text="Đang kết thúc phiên…";try{await api.LogoutAsync();}catch(Exception ex){connection.Text=Ui.Error(ex);}finally{loggedOut=true;Close();}};
    }
    private void BuildNavigation()
    {
        building=true;foreach(Control c in navigation.Controls.Cast<Control>().ToArray())c.Dispose();navigation.Controls.Clear();buttons.Clear();groups.Clear();quick.Items.Clear();
        foreach(Control c in sideFooter.Controls.Cast<Control>().ToArray())if(c!=accountLabel)c.Dispose();sideFooter.Controls.Clear();accountLabel.Text=actor.Name+"\n"+RoleLabel(actor.Role);accountLabel.ForeColor=Ui.NavMuted;accountLabel.Font=new Font("Segoe UI",9);sideFooter.Controls.Add(accountLabel);
        var allowed=Modules.Where(x=>x.Roles.Contains(actor.Role)).ToArray();
        foreach(var group in new[]{("home","Tổng quan","overview"),("operations","Đơn & thanh toán","orders"),("goods","Hàng hóa","catalogue"),("care","Khách & hậu mãi","customers"),("reports","Báo cáo","reports"),("content","Nội dung","landing"),("system","Cửa hàng","settings")})
        {
          var modules=allowed.Where(x=>GroupOf(x.Key)==group.Item1).ToArray();if(modules.Length==0)continue;
          if(group.Item1!="home"){
            var groupKey=group.Item1;var groupButton=(BzButton)Ui.Button(group.Item2,(_,_)=>OpenGroup(groupKey));groupButton.Name="navGroup_"+groupKey;groupButton.Navigation=true;groupButton.NavigationLevel=1;groupButton.IconKey=group.Item3;groupButton.AutoSize=false;groupButton.MinimumSize=new Size(0,32);groupButton.Height=34;groupButton.Font=new Font("Segoe UI Semibold",9.25f);groupButton.Margin=new Padding(0,14,0,4);groupButton.Tag=group.Item2;groupButton.AccessibleName=group.Item2;navigation.Controls.Add(groupButton);groups[groupKey]=groupButton;tips.SetToolTip(groupButton,group.Item2);
          }
          foreach(var module in modules){
            var title=module.Key=="overview"?actor.Role switch{"warehouse_staff"=>"Công việc kho","content_staff"=>"Việc nội dung",_=>"Tổng quan"}:module.Key=="landing"&&actor.Role=="owner"?"Nội dung · chỉ xem":module.Title;
            var b=(BzButton)Ui.Button(title,async(_,_)=>await NavigateAsync(module.Key));b.Name="navModule_"+module.Key;b.Navigation=true;b.NavigationLevel=module.Key=="overview"?0:2;b.IconKey=module.Key;b.MinimumSize=new Size(0,36);b.AutoSize=false;b.Height=40;b.TextAlign=ContentAlignment.MiddleLeft;b.Tag=title;b.AccessibleName=title;b.Margin=new Padding(0,0,0,3);b.Font=new Font("Segoe UI",10);b.PreviewKeyDown+=(_,e)=>{if(e.KeyCode is Keys.Enter or Keys.Space)sidebarKeyboard=true;};b.MouseDown+=(_,_)=>sidebarKeyboard=false;navigation.Controls.Add(b);buttons[module.Key]=b;tips.SetToolTip(b,title);quick.Items.Add(new Choice(module.Key,title));
          }
        }
        var logout=(BzButton)Ui.Button("Đăng xuất",(_,_)=>Close());logout.Navigation=true;logout.IconKey="logout";logout.MinimumSize=new Size(0,36);logout.AutoSize=false;logout.Height=40;logout.Tag="Đăng xuất";logout.AccessibleName="Đăng xuất";sideFooter.Controls.Add(logout);tips.SetToolTip(logout,"Đăng xuất");identity.Text=actor.Name+" · "+RoleLabel(actor.Role);building=false;ResizeNavigation();
    }
    internal Task NavigateAsync(string key,InvoiceQuery? query=null) => NavigateCoreAsync(key, query);

    private async Task NavigateCoreAsync(string key, InvoiceQuery? query, string? queueState = null)
    {
        if(CurrentPage?.CanLeave()==false)return;
        var requested=Modules.FirstOrDefault(x=>x.Key==key);if(requested is null||!requested.Roles.Contains(actor.Role))throw new ApiException(403,"FORBIDDEN","Bạn không có quyền mở module này.");
        navigationCancellation?.Cancel();navigationCancellation?.Dispose();navigationCancellation=new();var token=navigationCancellation.Token;var generation=++navigationGeneration;var keepSidebar=sidebarKeyboard&&buttons.TryGetValue(key,out var chosen)&&chosen.Focused;sidebarKeyboard=false;SelectNav(key);loading.Text="Đang mở…";loading.IsBusy=true;
        try
        {
            var fresh=await api.SessionAsync(token);if(generation!=navigationGeneration||IsDisposed)return;
            if(fresh is null)throw new ApiException(401,"AUTH_REQUIRED","Phiên đã hết hạn. Chọn Đăng nhập lại để tiếp tục; bản nháp vẫn được giữ.");
            if(fresh.Role!=actor.Role){actor=fresh;foreach(var p in pages.Values)p.Dispose();pages.Clear();CurrentPage=null;BuildNavigation();}
            if(!requested.Roles.Contains(actor.Role))throw new ApiException(403,"FORBIDDEN","Quyền đã thay đổi. Bạn không được mở module này.");
            CurrentPage?.Deactivate();if(!keepSidebar&&content.ContainsFocus)ActiveControl=null;content.Controls.Clear();
            if((query is not null || queueState is not null) && pages.Remove(key,out var previous))previous.Dispose();
            if(!pages.TryGetValue(key,out var page))
            {
                page=key switch{
                    "overview" when actor.Role=="warehouse_staff"=>new WarehouseHomeView(api,actor,OpenRecordAsync,filter=>{_=OpenInventoryAsync(filter);}),
                    "overview" when actor.Role=="order_staff"=>new OrderQueueView(api,OpenOrdersAsync),
                    "orders" when actor.Role is "owner" or "order_staff" && queueState is {Length:>0}=>new OrdersView(api,queueState),
                    "invoices"=>new InvoicesView(api,query),"customers"=>new CustomersView(api,OpenRecordAsync,k=>Modules.Any(m=>m.Key==k&&m.Roles.Contains(actor.Role))),"reports"=>new ReportsView(api,q=>{_=NavigateAsync("invoices",q);}),"operational_reports"=>new OperationalReportsView(api,actor,(product,year)=>{_=OpenProductPeriodsAsync(product,year);},OpenRecordAsync),"orders"=>new OrdersView(api),"landing"=>new LandingView(api,actor),"overview" when actor.Role=="content_staff"=>new ContentHomeView(api,k=>{_=NavigateAsync(k);},async section=>{await NavigateAsync("landing");if(CurrentPage is LandingView landing)landing.SelectSection(section);}),"settings"=>new SettingsView(api),"staff"=>new StaffView(api,actor),"media"=>new MediaView(api,actor,async(section,field)=>{await NavigateAsync("landing");if(CurrentPage is LandingView landing)landing.ShowMedia(section,field);}),"promotions"=>new PromotionsView(api,actor),"audit"=>new AuditView(api,actor,OpenRecordAsync,k=>Modules.Any(m=>m.Key==k&&m.Roles.Contains(actor.Role))),"inventory"=>new InventoryView(api,actor,k=>{_=NavigateAsync(k);},OpenRecordAsync),"stock_adjustments"=>new StockCountsView(api,actor,k=>{_=NavigateAsync(k);},(variant,lot)=>{_=OpenInventoryAsync("all",variant,lot);}),"payments"=>new PaymentsView(api,actor,k=>{_=NavigateAsync(k);},id=>OpenRecordAsync("orders",id),id=>OpenRecordAsync("refunds",id)),"refunds"=>new RefundsView(api,actor,OpenRecordAsync,OpenPaymentAsync),"returns"=>new ReturnsView(api,actor,k=>{_=NavigateAsync(k);},OpenRecordAsync),"warranty"=>new CareView(api,actor,OpenRecordAsync),"trade_ins"=>new TradeInView(api,actor,OpenRecordAsync),"purchases"=>new PurchasesView(api,actor,(variant,lot)=>{_=OpenInventoryAsync("all",variant,lot);}),"overview"=>new OverviewView(api,q=>{_=NavigateAsync("invoices",q);},(first,last,metric)=>{_=OpenReportAsync(first,last,metric);},state=>{_=OpenOrdersAsync(state,null);},OpenRecordAsync,(filter,id)=>{_=OpenInventoryAsync(filter,id);}),"catalogue"=>new ProductsView(api,actor,variant=>{_=OpenInventoryAsync("all",variant);}),"categories"=>new CategoriesView(api,OpenRecordAsync),"suppliers"=>new SuppliersView(api,actor,OpenRecordAsync,CreatePurchaseForAsync),_=>new ModuleView(api,actor,key)};pages[key]=page;
                if(page is OrdersView ordersPage&&actor.Role is "owner" or "order_staff")ordersPage.OpenPayment=OpenPaymentAsync;
                if(page is CustomersView customersPage&&actor.Role is "owner" or "order_staff")customersPage.CreateOrder=CreateOrderForAsync;
            }
            CurrentPage=page;currentKey=key;heading.Text=RoleLabel(actor.Role)+"  /  "+requested.Title;page.Dock=DockStyle.Fill;content.Controls.Add(page);SelectNav(key);if(!keepSidebar)FocusPage(page);Ui.Pulse(content);connection.Text="Đã kết nối";
            if(!page.HasLoaded||page.HasLoadError||page is MediaView or StaffView or CategoriesView or SuppliersView or CustomersView or OverviewView or OrderQueueView or WarehouseHomeView or InventoryView or StockCountsView or PaymentsView or ReturnsView or CareView or TradeInView or PurchasesView or ProductsView or AuditView or OrdersView { NeedsQueueLoad: true })await page.RefreshAsync();
            // A page often enables its search box or list only after the first read: try again once it has loaded, unless the reader has moved on.
            if(!keepSidebar&&generation==navigationGeneration&&!IsDisposed&&CurrentPage==page&&!page.ContainsFocus&&(ActiveControl is null||!ContainsFocus||navigation.ContainsFocus&&!buttons.Values.Any(b=>b.Focused&&b.Selected)))FocusPage(page);
        }
        catch(OperationCanceledException){}
        catch(Exception ex){if(generation!=navigationGeneration||IsDisposed)return;connection.Text=Ui.Error(ex);SelectNav(currentKey);if(!showNavigationErrors)throw;}
        finally{if(generation==navigationGeneration&&!IsDisposed){loading.IsBusy=false;loading.Text="";}}
    }
    private async Task OpenOrdersAsync(string state,string? id)
    {
        await NavigateCoreAsync("orders",null,state);if(!IsDisposed&&id is not null&&currentKey=="orders"&&CurrentPage is OrdersView orders)await orders.OpenOrder(id);
    }
    // From an order: the payments page, on the attempt (or the order itself) that can take this order's money.
    private async Task OpenPaymentAsync(string orderId)
    {
        await NavigateAsync("payments");if(!IsDisposed&&currentKey=="payments"&&CurrentPage is PaymentsView payments)await payments.FocusOrderAsync(orderId);
    }
    private async Task OpenReportAsync(DateTime first,DateTime last,string metric)
    {
        await NavigateAsync("reports");if(!IsDisposed&&CurrentPage is ReportsView report)await report.ShowPeriodAsync(first,last,metric);
    }
    // From the best sellers of 18: the product tab of 17 with that product picked, ranked like 18 (quantity after returns).
    private async Task OpenProductPeriodsAsync(string productId,int year)
    {
        await NavigateAsync("reports");if(!IsDisposed&&currentKey=="reports"&&CurrentPage is ReportsView report)await report.ShowProductAsync(productId,year);
    }
    // From the customer file: the orders page with the create form open on that customer (D157).
    private async Task CreateOrderForAsync(string customerId)
    {
        await NavigateAsync("orders");if(!IsDisposed&&currentKey=="orders"&&CurrentPage is OrdersView orders)await orders.CreateForAsync(customerId);
    }
    // From the supplier file (08): the purchases page with the create form open on that supplier.
    private async Task CreatePurchaseForAsync(string supplierId)
    {
        await NavigateAsync("purchases");if(!IsDisposed&&currentKey=="purchases"&&CurrentPage is PurchasesView purchases)await purchases.CreateForAsync(supplierId);
    }
    private async Task OpenInventoryAsync(string filter,string variantId="",string lotId="")
    {
        await NavigateAsync("inventory");if(!IsDisposed&&CurrentPage is InventoryView inventory)inventory.Reveal(variantId,filter,lotId);
    }
    private async Task OpenRecordAsync(string module,string id)
    {
        await NavigateAsync(module);if(IsDisposed||currentKey!=module)return;
        if(CurrentPage is ModuleView records)await records.FocusRecordAsync(id);else if(CurrentPage is CustomersView customers)await customers.FocusAsync(id);else if(CurrentPage is CategoriesView groups)await groups.FocusAsync(id);else if(CurrentPage is SuppliersView vendors)await vendors.FocusAsync(id);else if(CurrentPage is MediaView media)await media.FocusAsync(id);else if(CurrentPage is StaffView staffPage)await staffPage.FocusAsync(id);else if(CurrentPage is StockCountsView counts)await counts.FocusAsync(id);else if(CurrentPage is PaymentsView payments)await payments.FocusAsync(id);else if(CurrentPage is ReturnsView returns)await returns.FocusAsync(id);else if(CurrentPage is RefundsView refunds)await refunds.FocusAsync(id);else if(CurrentPage is CareView care)await care.FocusAsync(id);else if(CurrentPage is TradeInView trades)await trades.FocusAsync(id);else if(CurrentPage is PurchasesView purchases)await purchases.FocusAsync(id);else if(CurrentPage is ProductsView products)await products.FocusAsync(id);else if(CurrentPage is PromotionsView promotions)await promotions.FocusAsync(id);else if(CurrentPage is OrdersView orders)await orders.OpenOrder(id);
    }
    private void SessionExpired(object? sender,EventArgs e)
    {
        if(IsDisposed||Disposing||!IsHandleCreated)return;
        var version=api.SessionVersion;
        try{BeginInvoke((Action)(()=>{if(IsDisposed||recovering||closing||version!=api.SessionVersion)return;sessionExpired=true;sessionBanner.Visible=true;connection.Text="Cần đăng nhập lại";}));}catch(InvalidOperationException){}
    }
    internal async Task RecoverSessionAsync()
    {
        if(recovering||closing||IsDisposed)return;recovering=true;
        navigationCancellation?.Cancel();++navigationGeneration;loading.IsBusy=false;loading.Text="";
        foreach(var page in pages.Values)page.Deactivate();
        try
        {
            using var dialog=new SessionRecoveryForm(api,actor);
            if(await dialog.ShowDialogAsync(this)!=DialogResult.OK||dialog.RestoredActor is not {} fresh||IsDisposed)return;
            var changed=fresh.Id!=actor.Id||fresh.Role!=actor.Role;actor=fresh;sessionExpired=false;sessionBanner.Visible=false;connection.Text="Đã kết nối · Nội dung đang nhập được giữ";
            if(changed)
            {
                foreach(var page in pages.Values)page.Dispose();pages.Clear();content.Controls.Clear();CurrentPage=null;currentKey=null;BuildNavigation();
                await NavigateAsync(actor.Role=="order_staff"?"orders":"overview");
                connection.Text="Quyền đã thay đổi · Giao diện đã được cập nhật";
            }
            else{accountLabel.Text=actor.Name+"\n"+RoleLabel(actor.Role);identity.Text=actor.Name+" · "+RoleLabel(actor.Role);}
        }
        finally{recovering=false;}
    }
    /// <summary>
    /// Puts the focus inside a page that was just opened, so it never falls back to the first sidebar item when the control
    /// that opened it (a button on the previous page, the Ctrl+K box) goes away. The page may name its own first control;
    /// otherwise the first search or text box in tab order, then the first list; with none, the window itself holds the
    /// focus and no ring shows anywhere.
    /// </summary>
    internal void FocusPage(PageView page)
    {
        if(page.IsDisposed||!page.Visible)return;
        static bool Usable(Control c)=>c.Visible&&c.Enabled&&c.CanSelect&&c.CanFocus;
        var target=page.FirstFocus is {} named&&Usable(named)?named:null;
        if(target is null){var all=new List<Control>();for(Control? c=page.GetNextControl(page,true);c is not null&&page.Contains(c);c=page.GetNextControl(c,true))if(Usable(c))all.Add(c);target=all.FirstOrDefault(c=>c is TextBoxBase{ReadOnly:false})??all.FirstOrDefault(c=>c is DataGridView||c.AccessibleRole is AccessibleRole.List or AccessibleRole.Table or AccessibleRole.Outline);}
        if(target is not null)target.Focus();else ActiveControl=null;
    }
    private void SelectNav(string? key){foreach(var pair in buttons)pair.Value.Selected=pair.Key==key;if(key is not null&&GroupOf(key)!="home")openGroup=GroupOf(key);building=true;for(var i=0;i<quick.Items.Count;i++)if(quick.Items[i] is Choice c&&c.Value==key)quick.SelectedIndex=i;building=false;UpdateGroupVisibility();}
    private static string GroupOf(string key)=>key switch{"overview"=>"home","orders" or "invoices" or "payments"=>"operations","categories" or "catalogue" or "inventory" or "suppliers" or "purchases" or "stock_adjustments"=>"goods","customers" or "promotions" or "returns" or "refunds" or "trade_ins" or "warranty"=>"care","reports" or "operational_reports"=>"reports","landing" or "media"=>"content",_=>"system"};
    private void OpenGroup(string key)
    {
        if(!compactNavigation){openGroup=openGroup==key?"":key;UpdateGroupVisibility();return;}
        var menu=new BzContextMenu{ShowCheckMargin=true};
        foreach(var module in Modules.Where(x=>GroupOf(x.Key)==key&&x.Roles.Contains(actor.Role))){var item=new ToolStripMenuItem(buttons[module.Key].Tag as string){Checked=currentKey==module.Key,Padding=new Padding(12,7,12,7)};item.Click+=async(_,_)=>await NavigateAsync(module.Key);menu.Items.Add(item);}
        var source=groups[key];source.ContextMenuStrip=menu;menu.Closed+=(_,_)=>{if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)(()=>{if(!source.IsDisposed&&ReferenceEquals(source.ContextMenuStrip,menu))source.ContextMenuStrip=null;menu.Dispose();}));else menu.Dispose();};menu.Show(source,new Point(source.Width,0));
    }
    private void UpdateGroupVisibility()
    {
        navigation.SuspendLayout();
        foreach(var pair in buttons)pair.Value.Visible=pair.Key=="overview"||(!compactNavigation&&GroupOf(pair.Key)==openGroup);
        foreach(var pair in groups)
        {
            var button=pair.Value;button.Text=button.Tag as string??"";button.Expanded=!compactNavigation&&openGroup==pair.Key;
            button.Selected=compactNavigation&&buttons.Any(module=>module.Value.Selected&&GroupOf(module.Key)==pair.Key);
            button.AccessibleDescription=compactNavigation?"Mở menu chức năng":button.Expanded?"Thu gọn nhóm chức năng":"Mở nhóm chức năng";
        }
        navigation.ResumeLayout();
    }
    private void ResizeNavigation()
    {
        if(resizingNav||layout.ColumnStyles.Count==0)return;resizingNav=true;
        try{var compact=ClientSize.Width*96/Math.Max(96,DeviceDpi)<1120;compactNavigation=compact;layout.ColumnStyles[0].Width=(compact?64:224)*DeviceDpi/96f;layout.PerformLayout();navigation.Padding=new Padding(compact?4:10,8,compact?4:10,8);sideHeader.Padding=new Padding(compact?10:20,20,compact?10:20,16);brandLabel.IconOnly=compact;brandLabel.Invalidate();accountLabel.Visible=!compact;sideFooter.Padding=new Padding(compact?4:12);
        foreach(var b in navigation.Controls.OfType<BzButton>().Concat(sideFooter.Controls.OfType<BzButton>())){b.Width=Math.Max(38,b.Parent!.ClientSize.Width-b.Parent.Padding.Horizontal-2);b.Text=b.Tag as string??b.Text;b.IconOnly=compact;b.TextAlign=ContentAlignment.MiddleLeft;b.Padding=new Padding(compact?2:10,4,compact?2:10,4);b.Invalidate();}UpdateGroupVisibility();}
        finally{resizingNav=false;}
    }
    private static string ShortName(string text)=>text switch{"Tổng quan"=>"TQ","Công việc kho"=>"CV","Việc nội dung"=>"ND","Đơn hàng"=>"ĐH","Hóa đơn"=>"HĐ","Đăng xuất"=> "↪",_=>string.Concat(text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x=>char.ToUpper(x[0])))};
    internal static string RoleLabel(string role)=>role switch{"owner"=>"Chủ cửa hàng","order_staff"=>"Xử lý đơn","warehouse_staff"=>"Nhân viên kho","content_staff"=>"Nhân viên nội dung",_=>role};
    protected override void Dispose(bool disposing){if(disposing){api.SessionExpired-=SessionExpired;navigationCancellation?.Cancel();navigationCancellation?.Dispose();navigationCancellation=null;foreach(var p in pages.Values)p.Dispose();pages.Clear();tips.Dispose();}base.Dispose(disposing);}
    private sealed record Module(string Key,string Title,string[] Roles);
    /// <summary>Every page and the roles that open it, in menu order (21 shows what a role change opens and closes).</summary>
    internal static IReadOnlyList<(string Key,string Title,string[] Roles)> ModuleAccess=>Modules.Select(m=>(m.Key,m.Title,m.Roles)).ToList();
    private static readonly Module[] Modules=[new("overview","Tổng quan",["owner","order_staff","warehouse_staff","content_staff"]),new("orders","Đơn hàng",["owner","order_staff","warehouse_staff"]),new("invoices","Hóa đơn",["owner","order_staff"]),new("reports","Thống kê hóa đơn",["owner","order_staff"]),new("operational_reports","Báo cáo hoạt động",["owner","order_staff","warehouse_staff"]),new("categories","Nhóm sản phẩm",["owner"]),new("catalogue","Sản phẩm & phiên bản",["owner","order_staff","warehouse_staff","content_staff"]),new("inventory","Kho & thiết bị",["owner","warehouse_staff"]),new("suppliers","Nhà cung cấp",["owner","warehouse_staff"]),new("purchases","Nhập hàng",["owner","warehouse_staff"]),new("stock_adjustments","Kiểm kê / điều chỉnh",["owner","warehouse_staff"]),new("payments","Thanh toán",["owner","order_staff"]),new("returns","Trả hàng",["owner","order_staff","warehouse_staff"]),new("refunds","Hoàn tiền",["owner","order_staff"]),new("trade_ins","Thu cũ & số dư",["owner","order_staff","warehouse_staff"]),new("warranty","BotZone Care",["owner","order_staff","warehouse_staff"]),new("customers","Khách hàng / điểm",["owner","order_staff"]),new("promotions","Khuyến mãi",["owner","order_staff","content_staff"]),new("landing","Nội dung trang chủ",["owner","content_staff"]),new("media","Ảnh & tài nguyên",["owner","content_staff"]),new("staff","Nhân viên / quyền",["owner"]),new("settings","Cài đặt cửa hàng",["owner"]),new("audit","Nhật ký",["owner","order_staff","warehouse_staff","content_staff"])];
}
