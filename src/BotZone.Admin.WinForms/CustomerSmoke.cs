using System.Drawing.Imaging;

namespace BotZone.Admin.WinForms;

/// <summary>Opens the customer page as the owner and as order staff, reads the first profile and saves one picture per timeline group.</summary>
internal static class CustomerSmoke
{
    internal static async Task RunAsync(ApiClient owner,string output,List<object> checks,CancellationToken token)
    {
        await Check(owner);
        using var staff=new ApiClient(owner.BaseUri.ToString());await staff.LoginAsync("nv01@botzone.local",Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")??"BotZoneDemo!2026",token);
        try{await Check(staff);}finally{await staff.LogoutAsync(token);}
        async Task Check(ApiClient api)
        {
            using var main=new MainForm(api,api.Actor!,false);main.Show();await main.NavigateAsync("customers");
            if(main.CurrentPage is not CustomersView page||page.HasLoadError)throw new InvalidOperationException("Customer page failed: "+main.CurrentPage?.StatusMessage);
            if(page.Rows.Count==0)throw new InvalidOperationException("Customer page shows no customers.");
            var limit=DateTime.UtcNow.AddSeconds(25);while((page.ShownId.Length==0||page.LoadingProfile)&&DateTime.UtcNow<limit)await Task.Delay(50,token);
            if(page.ShownId.Length==0||page.HasLoadError)throw new InvalidOperationException("Customer profile did not load: "+page.StatusMessage);
            var groups=Descendants(page).OfType<SegmentTabs>().Single(x=>x.Name=="customerTimelineFilter");var counts=new Dictionary<string,int>();
            foreach(var segment in groups.Items)
            {
                groups.Select(segment.Key);page.PerformLayout();page.Refresh();await Task.Delay(70,token);counts[segment.Key]=page.TimelineEvents.Count(e=>segment.Key=="all"||e.Group==segment.Key);
                using var bitmap=new Bitmap(main.Width,main.Height);main.DrawToBitmap(bitmap,new Rectangle(Point.Empty,main.Size));bitmap.Save(Path.Combine(output,api.Actor!.Role+"-customer-"+segment.Key+".png"),ImageFormat.Png);
            }
            checks.Add(new{test="native-customer-list-profile",pass=true,role=api.Actor!.Role,customers=page.Rows.Count,events=counts,status=page.StatusMessage,deviceDpi=page.DeviceDpi});
            main.Dispose();
        }
        static IEnumerable<Control> Descendants(Control control){foreach(Control child in control.Controls){yield return child;foreach(var descendant in Descendants(child))yield return descendant;}}
    }
}
