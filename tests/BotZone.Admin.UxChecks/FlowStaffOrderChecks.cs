using System.Drawing.Imaging;
using System.Text.Json;
using BotZone.Admin.WinForms;

// Business-flow suite, layer U for D156 and D157. It WRITES on the e2e clone only: the owner makes an order promotion
// with three steps and a product promotion on the promotions page, then places an order for a customer who walked in,
// and reads the result back through the API. Ids are merged into test-results/business-flows/ux-flows.json.
internal sealed partial class Harness
{
    private async Task FlowStaffOrderChecks(ApiClient owner, Form main)
    {
        var root = Environment.GetEnvironmentVariable("BOTZONE_REPO_ROOT") ?? Directory.GetCurrentDirectory();
        var env = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".tmp", "e2e", "env.json")).TrimStart('﻿')).RootElement;
        var url = Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        if (env.GetProperty("database").GetString() != "botzone_baseline_test_e2e" || new Uri(url).Port != new Uri(env.GetProperty("apiUrl").GetString()!).Port || new Uri(url).Port == 5080)
            throw new InvalidOperationException("--flows-stafforder runs only against the e2e clone started by tests/business-flows/env/start-env.ps1.");
        var flowsFile = Path.GetFullPath(Environment.GetEnvironmentVariable("BOTZONE_FLOWS_JSON") ?? Path.Combine(root, "test-results", "business-flows", "ux-flows.json"));
        var ids = new[] { "ADM-12-U-002", "ADM-12-U-003", "ADM-02-U-007", "ADM-02-U-008", "ADM-11-U-002" };

        async Task Wait(Func<bool> condition, string failure, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!condition()) { if (DateTime.UtcNow > until) throw new TimeoutException(failure); await Task.Delay(50); } }
        void Snap(Form form, string name)
        {
            using var bitmap = new Bitmap(form.Width, form.Height); form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size));
            bitmap.Save(Path.Combine(Program.Output, "flow-" + name + ".png"), ImageFormat.Png);
        }
        async Task<Control> Navigate(string key)
        {
            await Call(main, "NavigateAsync", key, null);
            await Wait(() => Property(main, "CurrentPage") is Control p && (bool)Property(p, "HasLoaded")! && !(bool)Property(Field<object>(p, "Status"), "IsBusy")!, key + " did not load.");
            await Settle();
            return (Control)Property(main, "CurrentPage")!;
        }
        static void Pick(Control combo, string value) { var c = (ComboBox)combo; for (var i = 0; i < c.Items.Count; i++) if ((string)c.Items[i]!.GetType().GetProperty("Value")!.GetValue(c.Items[i])! == value) { c.SelectedIndex = i; return; } throw new InvalidOperationException("No choice " + value + " in " + c.Name); }
        T Named<T>(Control root, string name) where T : Control => Desc(root).OfType<T>().First(c => c.Name == name);
        void Expect(bool ok, string what, object? got = null) { if (!ok) throw new InvalidOperationException(what + (got is null ? "" : " · got: " + got)); }
        async Task Run(string id, Func<Task<object?>> body)
        {
            try { Flow(id, true, await body()); }
            catch (Exception ex) { Flow(id, false, ex.GetType().Name + ": " + ex.Message); foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f.Name == "orderCreateForm").ToList()) { Snap(f, "failed-" + id); f.GetType().GetField("completed", Instance)!.SetValue(f, true); f.Close(); } }
        }

        var tag = DateTime.UtcNow.ToString("HHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var products = (await owner.GetAsync<JsonElement>("api/admin/data/products?q=&page=1&pageSize=100")).GetProperty("rows").EnumerateArray().Where(p => FlowText(p, "business_status") == "active").ToList();
        var goods = products.SelectMany(p => p.GetProperty("variants").EnumerateArray().Select(v => (Product: p, Variant: v))).Where(x => int.Parse(FlowText(x.Variant, "available")) is >= 8 and < 100 && long.Parse(FlowText(x.Variant, "priceVnd")) is > 5_000_000 and < 30_000_000)
            .OrderByDescending(x => int.Parse(FlowText(x.Variant, "available"))).First();
        var productId = FlowText(goods.Product, "id"); var sku = FlowText(goods.Variant, "sku"); var price = long.Parse(FlowText(goods.Variant, "priceVnd")); var stock = int.Parse(FlowText(goods.Variant, "available"));
        var view = await Navigate("promotions");
        Control FieldOf(string key) => (Control)view.GetType().GetMethod("Field", Instance)!.Invoke(view, [key])!;
        var createButton = (Button)Property(view, "CreateButton")!; var saveButton = (Button)Property(view, "SaveButton")!;
        async Task<JsonElement> Promotion(string code) => (await owner.GetAsync<JsonElement>("api/admin/data/promotions?q=" + code + "&page=1&pageSize=100")).GetProperty("rows").EnumerateArray().Single(r => FlowText(r, "code_normalized") == code);
        try
        {
            Snap(main, "promotions-list");
            // Three steps, typed as a person would; the lower step is refused until it is corrected.
            await Run("ADM-12-U-002", async () =>
            {
                createButton.PerformClick(); await Wait(() => Property(view, "Editing") is not null, "The editor did not open."); await Settle();
                Pick(FieldOf("kind"), "order"); await Settle();
                var code = FieldOf("code").Text; Expect(code.StartsWith("HD-", StringComparison.Ordinal), "An internal code is suggested", code);
                FieldOf("name").Text = "Mua càng nhiều giảm càng sâu " + tag; Pick(FieldOf("type"), "fixed");
                var tiers = (Control)Property(view, "Tiers")!; var add = (Button)Property(tiers, "AddButton")!;
                add.PerformClick(); add.PerformClick(); await Settle();
                (string Min, string Value)[] typed = [("10.000.000", "300.000"), ("25.000.000", "200.000"), ("50.000.000", "3.000.000")];
                for (var i = 0; i < 3; i++) { Named<TextBox>(tiers, "tierMin" + i).Text = typed[i].Min; Named<TextBox>(tiers, "tierValue" + i).Text = typed[i].Value; }
                FieldOf("reason").Text = "Chương trình thử theo mức hóa đơn."; await Settle();
                var refused = (string)Property(tiers, "HintText")!; Expect(!saveButton.Enabled && refused.Contains("Mức 2", StringComparison.Ordinal), "A step that takes off less is refused", refused);
                Snap(main, "promotions-order-refused");
                Named<TextBox>(tiers, "tierValue1").Text = "1.000.000"; await Settle(); Expect(saveButton.Enabled, "The corrected steps can be saved", Property(tiers, "HintText"));
                Snap(main, "promotions-order-edit");
                saveButton.PerformClick(); await Wait(() => Property(view, "Editing") is null, "The promotion was not saved: " + Property(view, "NoticeText"), 40); await Settle(); await Settle();
                Snap(main, "promotions-order-saved");
                var row = await Promotion(code); var version = row.GetProperty("versions")[0];
                Expect(FlowText(row, "kind") == "order" && FlowText(version, "min_purchase_vnd") == "10000000" && version.GetProperty("tiers").GetArrayLength() == 2, "Three steps are stored", version.ToString());
                return new { code, tiers = version.GetProperty("tiers").ToString() };
            });
            await Run("ADM-12-U-003", async () =>
            {
                createButton.PerformClick(); await Wait(() => Property(view, "Editing") is not null, "The editor did not open."); await Settle();
                Pick(FieldOf("kind"), "product"); await Settle();
                var code = FieldOf("code").Text; Expect(code.StartsWith("SP-", StringComparison.Ordinal), "An internal code is suggested", code);
                FieldOf("name").Text = "Giảm giá " + FlowText(goods.Product, "name"); Pick(FieldOf("type"), "percentage"); FieldOf("value").Text = "10"; FieldOf("cap").Text = "2.000.000"; FieldOf("reason").Text = "Chương trình thử theo sản phẩm."; await Settle();
                Expect(!saveButton.Enabled, "Goods must be picked first");
                var picker = (Control)Property(view, "IncludePicker")!; Pick((Control)Property(picker, "KindBox")!, "product"); await Settle(); Pick((Control)Property(picker, "ItemBox")!, productId); ((Button)Property(picker, "AddButton")!).PerformClick(); await Settle();
                Expect(saveButton.Enabled, "With goods picked it can be saved", Property(view, "GateText")); Snap(main, "promotions-product-edit");
                saveButton.PerformClick(); await Wait(() => Property(view, "Editing") is null, "The promotion was not saved: " + Property(view, "NoticeText"), 40); await Settle(); await Settle();
                Snap(main, "promotions-product-saved");
                var row = await Promotion(code); Expect(FlowText(row, "kind") == "product", "Stored as a product promotion", row.ToString());
                return new { code };
            });

            // The customer walks in: added by name and phone, the quantity is typed, and the price is theirs.
            var phone = "09" + DateTime.UtcNow.ToString("ddHHmmss", System.Globalization.CultureInfo.InvariantCulture); var orderId = "";
            async Task<(Control Page, Form Form)> OpenCreate(Func<Task<Control>> go)
            {
                var page = await go(); await Wait(() => Application.OpenForms.Cast<Form>().Any(f => f.Name == "orderCreateForm" && f.Visible), "The order form did not open."); await Settle();
                return (page, Application.OpenForms.Cast<Form>().Single(f => f.Name == "orderCreateForm"));
            }
            object Option(Form form, string code) => ((System.Collections.IEnumerable)form.GetType().GetMethod("Find", Instance)!.Invoke(form, [code])!).Cast<object>().First();
            async Task Priced(Form form) { await Wait(() => !(bool)Property(form, "Pricing")!, "The server did not price the order."); await Settle(); }
            await Run("ADM-02-U-007", async () =>
            {
                var (page, form) = await OpenCreate(async () => { var p = await Navigate("orders"); Named<Button>(p, "createOrder").PerformClick(); return p; });
                Snap(form, "order-empty");
                Expect(!(bool)Property(form, "CanSubmit")!, "Nothing to send yet");
                var pick = Named<TextBox>(form, "orderCustomerPick"); pick.Text = phone; await Settle();
                Named<Button>(form, "orderNewCustomerButton").PerformClick(); await Settle();
                Expect(Named<TextBox>(form, "orderNewPhone").Text == phone, "The phone typed in the search is carried over"); Named<TextBox>(form, "orderNewName").Text = "Trần Thị Khách Quầy"; await Settle(); Snap(form, "order-new-customer");
                await Call(form, "SaveCustomerAsync"); await Settle(); Expect((string)Property(form, "CustomerName")! == "Trần Thị Khách Quầy", "The new customer is chosen", Property(form, "Message"));
                Named<TextBox>(form, "orderProductPick").Text = sku; await Settle(); Snap(form, "order-pick-product");
                form.GetType().GetMethod("Add", Instance)!.Invoke(form, [Option(form, sku)]); var quantity = Named<TextBox>(form, "orderQuantity"); quantity.Text = (stock + 1).ToString(System.Globalization.CultureInfo.InvariantCulture); await Settle();
                Expect(!(bool)Property(form, "CanSubmit")! && ((string)Property(form, "Message")!).Contains("chỉ còn", StringComparison.Ordinal), "More than the stock is refused", Property(form, "Message"));
                quantity.Text = "3"; await Priced(form);
                Expect(!(bool)Property(form, "CanSubmit")! && ((string)Property(form, "Message")!).Contains("Địa chỉ giao", StringComparison.Ordinal), "The address is asked for", Property(form, "Message"));
                Named<TextBox>(form, "orderProvince").Text = "Hồ Chí Minh"; Named<TextBox>(form, "orderWard").Text = "Bến Thành"; Named<TextBox>(form, "orderAddressLine").Text = "12 Lê Lợi"; await Settle();
                Snap(form, "order-ready"); Expect((bool)Property(form, "CanSubmit")!, "The order can be placed", Property(form, "Message"));
                var total = (long)Property(form, "Total")!; Named<Button>(form, "submitOrder").PerformClick(); await Wait(() => form.IsDisposed || !form.Visible, "The order was not placed: " + (form.IsDisposed ? "" : Property(form, "Message")), 40);
                await Wait(() => Property(page, "ActiveDetail") is Form, "The new order did not open."); await Settle(); await Settle(); await Settle(); Snap(main, "order-placed");
                orderId = (string)Property(form, "OrderId")!; var order = await owner.GetAsync<JsonElement>("api/orders/" + orderId); var head = order.GetProperty("order");
                Expect(FlowText(head, "order_status") == "pending" && FlowText(head, "total_vnd") == total.ToString(System.Globalization.CultureInfo.InvariantCulture) && FlowText(order, "placedBy").Length > 0, "The order waits for approval at the price shown", head.ToString());
                var kinds = order.GetProperty("promotions").EnumerateArray().Select(p => FlowText(p, "kind")).ToList(); Expect(kinds.Contains("product") && kinds.Contains("order"), "Both automatic promotions apply", string.Join(",", kinds));
                return new { total, placedBy = FlowText(order, "placedBy"), kinds };
            });
            // A known customer: found by a phone typed with spaces, their saved address is offered.
            await Run("ADM-02-U-008", async () =>
            {
                var page = await Navigate("orders"); if (Property(page, "ActiveDetail") is Form open) { open.Close(); await Wait(() => Property(page, "ActiveDetail") is null, "The order detail did not close."); await Settle(); }
                var (_, form) = await OpenCreate(async () => { Named<Button>(page, "createOrder").PerformClick(); await Task.Yield(); return page; });
                var spaced = phone[..4] + " " + phone[4..7] + " " + phone[7..]; var found = ((System.Collections.IEnumerable)form.GetType().GetMethod("FindPeople", Instance)!.Invoke(form, [spaced])!).Cast<object>().ToList();
                Expect(found.Count == 1, "The phone finds one customer however it is typed", found.Count); Named<TextBox>(form, "orderCustomerPick").Text = spaced; await Settle(); Snap(form, "order-find-customer");
                form.GetType().GetMethod("Choose", Instance)!.Invoke(form, [found[0]]); await Settle(); await Settle();
                form.GetType().GetMethod("Add", Instance)!.Invoke(form, [Option(form, sku)]); await Priced(form); Snap(form, "order-saved-address");
                Expect((bool)Property(form, "CanSubmit")!, "The saved address is enough", Property(form, "Message"));
                Pick(Named<ComboBox>(form, "orderMethod"), "banking"); await Settle(); Named<Button>(form, "submitOrder").PerformClick(); await Wait(() => form.IsDisposed || !form.Visible, "The order was not placed.", 40);
                var order = (await owner.GetAsync<JsonElement>("api/orders/" + (string)Property(form, "OrderId")!)).GetProperty("order"); Expect(FlowText(order, "payment_method") == "banking", "Paid by transfer", order.ToString());
                await Wait(() => Property(page, "ActiveDetail") is Form, "The new order did not open."); ((Form)Property(page, "ActiveDetail")!).Close(); await Settle();
                return new { found = found.Count };
            });
            await Run("ADM-11-U-002", async () =>
            {
                var customerId = FlowText((await owner.GetAsync<JsonElement>("api/orders/" + orderId)).GetProperty("order"), "customer_id");
                var page = await Navigate("customers"); await Call(page, "FocusAsync", customerId); await Settle(); Snap(main, "customer-order-button");
                var (_, form) = await OpenCreate(async () => { Named<Button>(page, "customerCreateOrder").PerformClick(); await Task.Yield(); return page; });
                await Settle(); Expect((string)Property(form, "CustomerName")! == "Trần Thị Khách Quầy", "The customer of the file is chosen", Property(form, "CustomerName")); form.Close();
                return new { customerId };
            });
        }
        finally
        {
            foreach (var id in ids.Where(id => !flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id))) Flow(id, false, "Not reached.");
            var kept = new List<JsonElement>();
            if (File.Exists(flowsFile)) try { kept = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(flowsFile)) ?? []; } catch { kept = []; }
            Directory.CreateDirectory(Path.GetDirectoryName(flowsFile)!);
            File.WriteAllText(flowsFile, JsonSerializer.Serialize(kept.Where(e => !ids.Contains(FlowText(e, "id"))).Cast<object>().Concat(flows), new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
