using System.Drawing.Imaging;
using System.Windows.Forms;

// Read-only picture tour: opens the statistics and report pages as the owner and saves each one with
// Form.DrawToBitmap (no mouse or keyboard input), for reviewing layout against whatever data the API holds.
// Pages to open are listed in BOTZONE_SNAP ("key" or "key:tab"), e.g. "reports:0,reports:1,operational_reports".
internal sealed partial class Harness
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint SendMessage(nint hWnd, int msg, nint wParam, nint lParam);
    private async Task SnapPages(Form main)
    {
        var plan = (Environment.GetEnvironmentVariable("BOTZONE_SNAP") ?? "overview,reports:0,reports:1,reports:2,operational_reports").Split(',', StringSplitOptions.RemoveEmptyEntries);
        foreach (var step in plan)
        {
            var parts = step.Split(':');
            try
            {
                // "record:orders:<id>" opens one record (its detail page) instead of a page.
                if (parts[0] == "record") await (Task)main.GetType().GetMethod("OpenRecordAsync", Instance)!.Invoke(main, [parts[1], parts[2]])!;
                else await (Task)main.GetType().GetMethod("NavigateAsync", Instance)!.Invoke(main, [parts[0], null])!;
                var until = DateTime.UtcNow.AddSeconds(40);
                while (DateTime.UtcNow < until && !(Property(main, "CurrentPage") is Control p && (bool)(p.GetType().GetProperty("HasLoaded", Instance)?.GetValue(p) ?? true))) await Task.Delay(150);
                if (parts.Length > 1 && parts[0] != "record" && Property(main, "CurrentPage") is Control page && page.Controls.Cast<Control>().SelectMany(Descend).OfType<TabControl>().FirstOrDefault() is TabControl tabs)
                    tabs.SelectedIndex = int.Parse(parts[1]);
                await Task.Delay(int.TryParse(Environment.GetEnvironmentVariable("BOTZONE_SNAP_WAIT"), out var wait) ? wait : 2500);
                // "reports:2:month": pick a grain on the product page, then send wheel messages (no real input) and record whether it scrolls.
                if (parts.Length > 2 && parts[0] != "record" && Property(main, "CurrentPage") is Control current && current.Controls.Cast<Control>().SelectMany(Descend).FirstOrDefault(c => c.Name == "productStats") is ScrollableControl stats)
                {
                    var grain = stats.Controls.Cast<Control>().Single(c => c.Name == "productGrain");
                    grain.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(grain, [parts[2], true]);
                    await Task.Delay(wait > 0 ? wait : 2500);
                    var probe = new List<object>();
                    foreach (var target in new[] { "productRanking", "productHeadline", "productChart", "productStats" })
                    {
                        var c = target == "productStats" ? stats : stats.Controls.Cast<Control>().SelectMany(Descend).Single(x => x.Name == target);
                        stats.AutoScrollPosition = Point.Empty; await Task.Delay(100);
                        var at = c.PointToScreen(new Point(c.Width / 2, Math.Min(c.Height / 2, 20)));
                        for (var i = 0; i < 3; i++) SendMessage(c.Handle, 0x020A, (nint)((-120) << 16), (nint)((at.Y << 16) | (at.X & 0xFFFF)));
                        await Task.Delay(150);
                        probe.Add(new { target, scrolled = -stats.AutoScrollPosition.Y });
                    }
                    var table = stats.Controls.Cast<Control>().SelectMany(Descend).Single(x => x.Name == "productTableCard");
                    var chartCard = stats.Controls.Cast<Control>().SelectMany(Descend).Single(x => x.Name == "productChartCard");
                    File.WriteAllText(Path.Combine(Program.Output, "wheel-" + step.Replace(':', '-') + ".json"), System.Text.Json.JsonSerializer.Serialize(new { client = stats.ClientSize.ToString(), min = stats.AutoScrollMinSize.ToString(), display = stats.DisplayRectangle.ToString(), vmax = stats.VerticalScroll.Maximum, vvisible = stats.VerticalScroll.Visible, form = main.Size.ToString(), table = table.Bounds.ToString(), chart = chartCard.Bounds.ToString(), probe }));
                    stats.AutoScrollPosition = new Point(0, stats.AutoScrollMinSize.Height); await Task.Delay(300);
                    using (var low = new Bitmap(main.Width, main.Height)) { main.DrawToBitmap(low, new Rectangle(Point.Empty, main.Size)); low.Save(Path.Combine(Program.Output, "snap-" + step.Replace(':', '-') + "-bottom.png"), ImageFormat.Png); }
                    stats.AutoScrollPosition = Point.Empty;
                }
                using var bitmap = new Bitmap(main.Width, main.Height);
                main.DrawToBitmap(bitmap, new Rectangle(Point.Empty, main.Size));
                bitmap.Save(Path.Combine(Program.Output, "snap-" + (parts[0] == "record" ? "record-" + parts[1] : step.Replace(':', '-')) + ".png"), ImageFormat.Png);
                // A statistics tab taller than the window is also saved scrolled to its end.
                if (Property(main, "CurrentPage") is Control shown && shown.Controls.Cast<Control>().SelectMany(Descend).OfType<ScrollableControl>().FirstOrDefault(c => c.Name.EndsWith("Stats") && c.Visible && c.VerticalScroll.Visible) is { } tall)
                {
                    tall.AutoScrollPosition = new Point(0, tall.AutoScrollMinSize.Height); await Task.Delay(300);
                    using (var low = new Bitmap(main.Width, main.Height)) { main.DrawToBitmap(low, new Rectangle(Point.Empty, main.Size)); low.Save(Path.Combine(Program.Output, "snap-" + step.Replace(':', '-') + "-end.png"), ImageFormat.Png); }
                    tall.AutoScrollPosition = Point.Empty;
                }
                Check("snap-" + step, true);
            }
            catch (Exception ex) { Check("snap-" + step, false, ex.ToString()); }
        }
        static IEnumerable<Control> Descend(Control c) => new[] { c }.Concat(c.Controls.Cast<Control>().SelectMany(Descend));
    }
}
