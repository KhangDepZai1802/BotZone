using System.ComponentModel;
using System.Data;
using System.Runtime.InteropServices;
using System.Text.Json;
using BotZone.Admin.WinForms;

internal sealed partial class Harness
{
    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern IntPtr SendGridMessage(IntPtr window, uint message, IntPtr state, IntPtr position);

    // Run on a seeded test API with two lots of the same variant, two variants
    // of one product, and two Care claims for the same variant on their first pages.
    private async Task InventorySelectionChecks(ApiClient owner, Form ownerForm)
    {
        async Task<Control> OpenPage(Form main, string module)
        {
            await Call(main, "NavigateAsync", module, null);
            var page = (Control)Property(main, "CurrentPage")!;
            if ((bool)Property(page, "HasLoadError")!) throw new InvalidOperationException("Load failed: " + module);
            return page;
        }

        // D17: two versions of one model, in that model's versions table: each row, and a header sort, keep the pick.
        async Task CheckVersionSelection(Form main)
        {
            var page = await OpenPage(main, "catalogue");
            var rows = (await owner.GetAsync<JsonElement>("api/admin/data/products?page=1&pageSize=100")).GetProperty("rows").EnumerateArray();
            var model = rows.FirstOrDefault(x => x.GetProperty("variants").GetArrayLength() >= 2);
            if (model.ValueKind != JsonValueKind.Object) throw new InvalidOperationException("Need a model with two versions.");
            await (Task)Invoke(page, "FocusAsync", model.GetProperty("id").GetString()!)!;
            var grid = (DataGridView)Desc(page).Single(c => c.Name == "productVersions");
            string? Picked() => Property(page, "SelectedVersionId") as string;
            string RowKey(DataGridViewRow row) => (string)Property(row.Tag!, "Key")!;
            var mismatches = 0;
            foreach (DataGridViewRow row in grid.Rows)
            {
                grid.CurrentCell = row.Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                if (Picked() != RowKey(row)) mismatches++;
            }
            Check("catalogue-each-version-row", mismatches == 0 && grid.Rows.Count == model.GetProperty("variants").GetArrayLength(), new { rows = grid.Rows.Count, mismatches });
            foreach (var id in model.GetProperty("variants").EnumerateArray().Take(2).Select(v => v.GetProperty("id").GetString()!))
            {
                grid.CurrentCell = grid.Rows.Cast<DataGridViewRow>().Single(r => RowKey(r) == id).Cells.Cast<DataGridViewCell>().First(c => c.Visible);
                var headerColumn = grid.Columns["Price"]!;
                var bounds = grid.GetCellDisplayRectangle(headerColumn.Index, -1, true);
                var center = (IntPtr)(((bounds.Top + bounds.Height / 2) << 16) | (bounds.Left + bounds.Width / 2));
                var oldOrder = grid.SortedColumn == headerColumn ? grid.SortOrder : SortOrder.None;
                SendGridMessage(grid.Handle, 0x0201, (IntPtr)1, center); // WM_LBUTTONDOWN on the header
                SendGridMessage(grid.Handle, 0x0202, IntPtr.Zero, center);
                Check("catalogue-version-click-header", grid.SortedColumn == headerColumn && grid.SortOrder != oldOrder && RowKey(grid.CurrentRow!) == id && Picked() == id);
                var before = Field<object>(page, "all");
                Invoke(main, "OnKeyDown", new KeyEventArgs(Keys.F5));
                await Until(() => !ReferenceEquals(before, Field<object>(page, "all")), "F5 did not reload the products page.");
                Check("catalogue-version-after-f5", RowKey(grid.CurrentRow!) == id && Picked() == id);
            }
        }

        // BotZone Care has its own page since module 16, a shelf of devices since D36. Two devices of one variant on one
        // level: the case shown must follow the chosen tile through a search that narrows the shelf, clearing it, and an F5
        // reload. (The list's header sort went with the list; a search is the shelf's way of reordering what is shown.)
        async Task CheckCareSelection(Form main)
        {
            var read = await owner.GetAsync<JsonElement>("api/admin/data/warranty?pageSize=100");
            var variants = read.GetProperty("rows").EnumerateArray().ToDictionary(x => x.GetProperty("id").GetString()!, x => x.GetProperty("variant_id").GetString()!);
            var page = await OpenPage(main, "warranty");
            var shelf = Desc(page).Single(c => c.Name == "careShelf");
            var search = Desc(page).OfType<TextBox>().Single(t => t.Name == "careSearch");
            static string Key(object x) => (string)Property(x, "Key")!;
            List<string> Shelf() => ((System.Collections.IEnumerable)Property(shelf, "Tiles")!).Cast<object>().Select(Key).ToList();
            string Current() => Property(shelf, "Current") is { } tile ? Key(tile) : "";
            string Shown() => Property(page, "Shown") is { } shown ? (string)Property(shown, "Id")! : "";
            string[]? pair = null;
            var mismatches = 0;
            var total = 0;
            foreach (var part in new[] { "open", "done" })
            {
                Desc(page).OfType<RadioButton>().Single(r => r.Name == "segment_" + part && r.Parent?.Name == "careScope").Checked = true;
                await Settle();
                foreach (var key in Shelf())
                {
                    Invoke(shelf, "SelectKey", key, true);
                    await Settle();
                    total++;
                    if (Shown() != key || Current() != key) mismatches++;
                }
                if (pair is not null) continue;
                foreach (var level in ((System.Collections.IEnumerable)Property(shelf, "Levels")!).Cast<object>())
                {
                    pair = ((System.Collections.IEnumerable)Property(level, "Tiles")!).Cast<object>().Select(Key).GroupBy(k => variants.GetValueOrDefault(k, ""))
                        .FirstOrDefault(g => g.Key.Length > 0 && g.Count() >= 2)?.Take(2).ToArray();
                    if (pair is not null) break;
                }
                if (pair is not null) break;
            }
            if (pair is null) throw new InvalidOperationException("Need two Care cases of one variant on one shelf level.");
            Check("warranty-each-bound-row", mismatches == 0 && total > 0, new { total, mismatches });
            foreach (var id in pair)
            {
                Invoke(shelf, "SelectKey", id, true);
                await Settle();
                var product = (string)Property(Property(page, "Shown")!, "Product")!;
                search.Text = product;
                await Settle();
                Check("warranty-selection-after-search", Current() == id && Shown() == id && Shelf().Count > 1, new { id, product, current = Current(), shown = Shown(), tiles = Shelf().Count });
                search.Text = "";
                await Settle();
                Check("warranty-selection-after-clear", Current() == id && Shown() == id, new { id, current = Current(), shown = Shown() });
                var before = Field<object>(page, "all");
                Invoke(main, "OnKeyDown", new KeyEventArgs(Keys.F5));
                await Until(() => !ReferenceEquals(before, Field<object>(page, "all")), "F5 did not reload BotZone Care");
                await Settle();
                Check("warranty-selection-after-f5", Current() == id && Shown() == id);
            }
        }

        // The warehouse screen: one row per variant, the lots of the selected variant, then a count form for one exact lot.
        async Task CheckInventory(ApiClient client, Form main)
        {
            var page = await OpenPage(main, "inventory");
            var items = Field<DataGridView>(page, "items");
            var lots = Field<DataGridView>(page, "dLots");
            static string Key(DataGridViewRow row) => (string)Property(row.Tag!, "Key")!;
            static string Main(DataGridViewRow row, string column) => (string)Property(row.Cells[column].Value!, "Main")!;
            static int Number(string text) => int.Parse(text.Replace(".", ""));
            void Select(DataGridView grid, string key) => grid.CurrentCell = grid.Rows.Cast<DataGridViewRow>().Single(r => Key(r) == key).Cells.Cast<DataGridViewCell>().First(c => c.Visible);

            var source = new List<JsonElement>();
            for (var number = 1; ; number++)
            {
                var batch = await client.GetAsync<JsonElement>($"api/admin/data/inventory?page={number}&pageSize=100");
                source.AddRange(batch.GetProperty("rows").EnumerateArray());
                if (number * 100 >= batch.GetProperty("totalCount").GetInt32()) break;
            }
            var byVariant = source.GroupBy(r => r.GetProperty("variant_id").GetString()!).ToDictionary(g => g.Key, g => g.ToList());
            int Sum(List<JsonElement> rows, string field) => rows.Sum(r => int.Parse(r.GetProperty(field).ToString()));
            var mismatches = new List<string>();
            foreach (var variant in items.Rows.Cast<DataGridViewRow>().Select(Key).ToList())
            {
                Select(items, variant);
                var row = items.CurrentRow!;
                var expected = byVariant.GetValueOrDefault(variant) ?? [];
                if (!lots.Rows.Cast<DataGridViewRow>().Select(Key).ToHashSet().SetEquals(expected.Select(r => r.GetProperty("id").GetString()!))) mismatches.Add("lots " + variant);
                if (Number(Main(row, "OnHand")) != Sum(expected, "qty_on_hand")) mismatches.Add("on hand " + variant);
            }
            Check("inventory-each-variant-shows-its-lots-and-total", mismatches.Count == 0 && items.Rows.Count > 0, new { variants = items.Rows.Count, lots = source.Count, mismatches });

            var pair = byVariant.First(g => g.Value.Count >= 2 && items.Rows.Cast<DataGridViewRow>().Any(r => Key(r) == g.Key));
            foreach (var lot in pair.Value.Take(2))
            {
                var id = lot.GetProperty("id").GetString()!;
                var name = id == pair.Value[0].GetProperty("id").GetString() ? "lot-first" : "lot-second";
                items.Sort(items.Columns[0], ListSortDirection.Descending);
                Select(items, pair.Key);
                Select(lots, id);
                Invoke(main, "OnKeyDown", new KeyEventArgs(Keys.F5));
                await Settle();
                await Until(() => !(bool)Property(Field<object>(page, "Status"), "IsBusy")!, "F5 did not finish.");
                Check(name + "-kept-after-sort-and-f5", Key(items.CurrentRow!) == pair.Key && Key(lots.CurrentRow!) == id);
                var action = page.Controls.Find("action_request_stock_adjustment", true).OfType<Button>().Single();
                action.PerformClick();
                await Until(() => Property(page, "ActiveCount") is Form { Visible: true }, name + " did not open from the inventory page.");
                var form = (Form)Property(page, "ActiveCount")!;
                await Settle();
                using (var bitmap = new Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
                    bitmap.Save(Path.Combine(Program.Output, name + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                captures.Add(new { name, deviceDpi = form.DeviceDpi, method = "Form.DrawToBitmap", form.Width, form.Height });
                var target = Field<object>(form, "lot");
                Check(name + "-target-and-label", (string?)Property(target, "Id") == id && Desc(form).OfType<Label>().Any(l => l.Visible && l.Text.Contains(id[..8], StringComparison.OrdinalIgnoreCase) && l.Text.Contains(lot.GetProperty("sku").GetString()!)));
                Check(name + "-owned-by-inventory", form.Owner == main);
                var reason = Desc(form).OfType<TextBox>().Single(c => c.Name == "reason");
                Check(name + "-reason-fully-visible", VisibleBounds(reason) == reason.RectangleToScreen(reason.ClientRectangle));
                Check(name + "-nothing-to-send-yet", !form.Controls.Find("submitCount", true).Single().Enabled);
                ((Button)form.CancelButton!).PerformClick();
                await Until(() => Property(page, "ActiveCount") is null && main.Enabled && action.Enabled, "Lot form did not return to inventory.");
                Check(name + "-cancel-keeps-row", Key(items.CurrentRow!) == pair.Key && Key(lots.CurrentRow!) == id);
            }

            // A scanned serial must lead to that device and to its own lot.
            var lookups = await client.GetAsync<JsonElement>("api/admin/lookups");
            var unit = lookups.GetProperty("inventoryUnits").EnumerateArray().First(u => u.GetProperty("custody_status").GetString() == "available");
            var serial = unit.GetProperty("name").GetString()!;
            page.Controls.Find("inventorySearch", true).OfType<TextBox>().Single().Text = serial;
            await Settle();
            page.Controls.Find("segment_devices", true).OfType<RadioButton>().Single().Checked = true;
            await Settle();
            var devices = Field<DataGridView>(page, "devices");
            Check("serial-search-finds-the-device", devices.Rows.Count == 1 && Key(devices.Rows[0]) == unit.GetProperty("id").GetString(), new { rows = devices.Rows.Count });
            page.Controls.Find("action_request_stock_adjustment", true).OfType<Button>().Single().PerformClick();
            await Until(() => Property(page, "ActiveCount") is Form { Visible: true }, "Count did not open from the device.");
            var deviceForm = (Form)Property(page, "ActiveCount")!;
            Check("device-count-targets-its-lot", (string?)Property(Field<object>(deviceForm, "lot"), "Id") == unit.GetProperty("lotId").GetString());
            ((Button)deviceForm.CancelButton!).PerformClick();
            await Until(() => Property(page, "ActiveCount") is null, "Device count did not close.");
            Check("warehouse-sees-no-cost", !Desc(page).Any(c => c.Visible && c.Text.Contains('₫')) && !source[0].TryGetProperty("unit_cost_vnd", out _));
        }

        var ownerPage = await OpenPage(ownerForm, "inventory");
        Check("owner-reads-inventory-without-request-action", !Desc(ownerPage).Any(c => c.Name == "action_request_stock_adjustment"));
        await owner.GetAsync<JsonElement>("api/admin/data/inventory?pageSize=1");
        await CheckVersionSelection(ownerForm);
        await CheckCareSelection(ownerForm);
        ownerForm.Hide();

        var password = Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD")
            ?? throw new InvalidOperationException("Set BOTZONE_SMOKE_PASSWORD for the test profiles.");
        foreach (var (email, role) in new[] { ("warehouse", "warehouse_staff"), ("nv01", "order_staff"), ("content", "content_staff") })
        {
            using var api = new ApiClient(owner.BaseUri.AbsoluteUri);
            var actor = await api.LoginAsync(email + "@botzone.local", password);
            using var main = (Form)Create("MainForm", api, actor, false);
            main.Show();
            Fit(main, true);
            await Settle();
            Check(role + "-inventory-menu", Nav(main, "buttons").Any(n => n.Key == "inventory") == (role == "warehouse_staff"));
            try
            {
                await api.GetAsync<JsonElement>("api/admin/data/inventory?pageSize=1");
                Check(role + "-inventory-read", role == "warehouse_staff");
            }
            catch (ApiException ex) when (ex.Status == 403) { Check(role + "-inventory-forbidden", role != "warehouse_staff"); }
            if (role == "warehouse_staff") await CheckInventory(api, main);
            main.Hide();
            await api.LogoutAsync();
        }
    }
}
