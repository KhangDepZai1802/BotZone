using System.Collections;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

// Business-flow suite, batch 4 (admin after-sales), layer U. Like --flows-goods this mode WRITES: it drives the real
// WinForms pages as the owner, order staff and warehouse staff on the e2e clone only, and merges its entries into
// test-results/business-flows/ux-flows.json. Every product it sells is its own draft product opened in English only,
// every promotion code is its own, and the customer is a new account, so nothing it counts is shared.
internal sealed partial class Harness
{
    private async Task FlowAfterSalesChecks(ApiClient owner, Form ownerMain)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        var root = Environment.GetEnvironmentVariable("BOTZONE_REPO_ROOT") ?? Directory.GetCurrentDirectory();
        var env = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".tmp", "e2e", "env.json")).TrimStart('﻿')).RootElement;
        var webUrl = env.GetProperty("webUrl").GetString()!;
        const string database = "botzone_baseline_test_e2e";
        if (env.GetProperty("database").GetString() != database || new Uri(Url()).Port != new Uri(env.GetProperty("apiUrl").GetString()!).Port || new[] { 5080, 3000 }.Contains(new Uri(webUrl).Port))
            throw new InvalidOperationException("--flows-aftersales runs only against the e2e clone started by tests/business-flows/env/start-env.ps1.");
        var flowsFile = Path.GetFullPath(Environment.GetEnvironmentVariable("BOTZONE_FLOWS_JSON") ?? Path.Combine(root, "test-results", "business-flows", "ux-flows.json"));
        var ids = new[] { "ADM-12-U-001", "ADM-13-U-001", "ADM-13-U-002", "ADM-13-U-003", "ADM-14-U-001", "ADM-15-U-001", "ADM-15-U-002", "ADM-15-U-003", "ADM-16-U-001", "ADM-16-U-002", "ADM-16-U-003", "ADM-16-U-004", "ADM-16-U-005" };

        async Task Wait(Func<bool> condition, string failure, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!condition()) { if (DateTime.UtcNow > until) throw new TimeoutException(failure); await Task.Delay(100); } }
        async Task WaitAsync(Func<Task<bool>> condition, string failure, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!await condition()) { if (DateTime.UtcNow > until) throw new TimeoutException(failure); await Task.Delay(300); } }
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        void Snap(Form form, string name)
        {
            try { using var bitmap = new Bitmap(form.Width, form.Height); form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(Path.Combine(Program.Output, "flow-" + name + ".png"), ImageFormat.Png); }
            catch (Exception ex) { checks.Add(new { name = "snap-" + name, pass = true, data = ex.Message }); }
        }
        async Task<Control> Navigate(Form main, string key)
        {
            await (Task)main.GetType().GetMethod("NavigateAsync", Instance)!.Invoke(main, [key, null])!;
            await Wait(() => Property(main, "CurrentPage") is Control p && Idle(p), key + " did not load.");
            await Settle();
            return (Control)Property(main, "CurrentPage")!;
        }
        bool Is(Form f, string name) => f.Name == name || f.GetType().Name == name;
        void Discard(Form f) { try { f.GetType().GetField("dirty", Instance)?.SetValue(f, false); f.Close(); } catch { } }
        async Task CloseDialogs() { foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f.Visible && new[] { "NativeCommandForm", "tradeInspectForm", "tradeQuoteForm" }.Any(n => Is(f, n))).ToList()) Discard(f); await Settle(); }
        // Opens a record on a page; a read still in flight can make the first FocusAsync miss a new record.
        async Task Show(Control page, string id)
        {
            for (var attempt = 0; ; attempt++)
            {
                await Call(page, "FocusAsync", id);
                if (Property(page, "Shown") is { } s && (string)Property(s, "Id")! == id) { await Settle(); return; }
                if (attempt >= 8) throw new TimeoutException("Record " + id + " was not shown.");
                await Task.Delay(700); await Call(page, "RefreshAsync"); await Wait(() => Idle(page), "Refresh did not finish.");
            }
        }
        async Task Run(string id, Func<Task<object?>> body)
        {
            await CloseDialogs();
            try { var detail = await body(); if (!flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id)) Flow(id, true, detail); }
            catch (Exception ex) { Flow(id, false, ex.GetType().Name + ": " + ex.Message); }
        }
        string Message(Control page) => (string)Property(page, "StatusMessage")!;
        string Key() => Guid.NewGuid().ToString();
        async Task<List<JsonElement>> Rows(ApiClient a, string module, string q) => (await a.GetAsync<JsonElement>($"api/admin/data/{module}?q={Uri.EscapeDataString(q)}&page=1&pageSize=100")).GetProperty("rows").EnumerateArray().ToList();
        async Task<JsonElement> One(ApiClient a, string module, string q, Func<JsonElement, bool> pick) => (await Rows(a, module, q)).Where(pick).ToList() is { Count: 1 } one ? one[0] : throw new InvalidOperationException($"Not exactly one {module} row for {q}.");
        async Task<JsonElement> ById(string module, string id) => await One(owner, module, id, r => FlowText(r, "id") == id);
        async Task<Form> Opened(Button button, string name)
        {
            await Wait(() => button.Visible && button.Enabled, button.Name + " " + button.Text + " is not available.");
            button.PerformClick();
            await Wait(() => Application.OpenForms.Cast<Form>().Any(f => Is(f, name) && f.Visible), button.Text + " did not open " + name + ".");
            await Settle();
            return Application.OpenForms.Cast<Form>().Single(f => Is(f, name) && f.Visible);
        }
        void Pick(object tabs, string key) => tabs.GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(tabs, [key, true]);
        void Choose(ComboBox box, string value) { foreach (var item in box.Items) if ((string?)Property(item, "Value") == value) { box.SelectedItem = item; return; } throw new InvalidOperationException("No choice " + value + " in " + box.Name); }
        // Presses the page's own action button after the note is typed, then waits for the server to show the change.
        async Task Press(Control page, Button button, string note, Func<Task<bool>> done, string what)
        {
            Field<TextBox>(page, "pNote").Text = note;
            await Settle();
            await Wait(() => button.Visible && button.Enabled, button.Text + " is not available for " + what + ": " + Message(page));
            button.PerformClick();
            await WaitAsync(done, what + " did not reach the server: " + Message(page), 45);
            await Wait(() => Idle(page), "The page did not settle after " + what + ".");
            await Settle();
        }
        // Time travel for a Care plan, the same statement as tests/business-flows/fixtures/clock.ts, on the e2e clone only.
        void CareStartedYesterday(string entitlementId)
        {
            if (!Guid.TryParse(entitlementId, out _)) throw new InvalidOperationException("Bad entitlement id");
            var sql = "UPDATE warranty_entitlements SET ends_on=ends_on-(starts_on-((now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date - 1)),starts_on=((now() AT TIME ZONE 'Asia/Ho_Chi_Minh')::date - 1) WHERE id='" + entitlementId + "' AND starts_on IS NOT NULL RETURNING id";
            var start = new ProcessStartInfo("docker") { WorkingDirectory = root, RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var arg in new[] { "compose", "exec", "-T", "db", "psql", "-U", "postgres", "-d", database, "-v", "ON_ERROR_STOP=1", "-qAtc", sql }) start.ArgumentList.Add(arg);
            using var process = Process.Start(start)!;
            var output = process.StandardOutput.ReadToEnd(); var error = process.StandardError.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0 || !output.Contains(entitlementId, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Care window not moved: " + output + error);
        }

        // ── Fixtures, through the API: a customer, staff sessions, and products of the flow's own ──
        var tag = DateTime.UtcNow.ToString("MMddHHmmss", CultureInfo.InvariantCulture);
        using var orderApi = new ApiClient(Url()); var orderActor = await orderApi.LoginAsync("nv01@botzone.local", Password());
        using var warehouseApi = new ApiClient(Url()); var warehouseActor = await warehouseApi.LoginAsync("warehouse@botzone.local", Password());
        using var contentApi = new ApiClient(Url()); await contentApi.LoginAsync("content@botzone.local", Password());
        var email = $"e2e-as-{tag}-{Environment.ProcessId}@botzone.local";
        var name = "Khách hậu mãi UI " + tag;
        using var customer = new WebActor(webUrl);
        using (var anon = new WebActor(webUrl)) await anon.Post("api/auth/register", new { name, email, phone = "0901234567", password = "FlowTest!2026" });
        await customer.Post("api/auth/login", new { email, password = "FlowTest!2026", clientType = "web" });
        var sentLink = await customer.Post("api/auth/resend-verification", new { next = "/vi/account" });
        var link = System.Web.HttpUtility.ParseQueryString(new Uri(new Uri("http://x"), sentLink.GetProperty("verificationHref").GetString()!).Query);
        await customer.Post("api/auth/verify-email", new { userId = link["userId"], token = link["token"] });
        async Task<JsonElement> Do(string command, object input) => await customer.Post("api/commands", new { command, key = Guid.NewGuid(), input });
        async Task<JsonElement> Account() => await customer.Get("api/account");

        var accessories = FlowText((await Rows(owner, "categories", "ACCESSORIES")).Single(r => FlowText(r, "code") == "ACCESSORIES"), "id");
        var demoSupplier = FlowText((await Rows(owner, "suppliers", "DEMO-SUPPLIER")).Single(r => FlowText(r, "code") == "DEMO-SUPPLIER"), "id");
        async Task<(string ProductId, string VariantId, string Sku, string LotId, List<string> Serials)> Sellable(string suffix, bool serialized, string careFee)
        {
            var code = "E2EAS" + tag + suffix;
            var nameEn = "E2E after-sales " + tag + suffix;
            var product = await owner.CommandAsync("create_product", new { categoryId = accessories, modelCode = code, slug = "e2e-as-" + tag + "-" + suffix.ToLowerInvariant(), nameVi = "Hậu mãi UI " + tag + suffix, nameEn, sourceUrl = "https://example.com/e2e/as" + tag }, Key());
            var productId = FlowText(product, "id");
            var variant = await owner.CommandAsync("create_variant", new { productId, sku = "E2E-AS-" + tag + suffix, options = new { color = "Đen" }, priceVnd = "990000", trackingMode = serialized ? "serialized" : "quantity", standardWarrantyMonths = 12, careFeeVnd = careFee }, Key());
            var variantId = FlowText(variant, "id");
            await contentApi.CommandAsync("update_translation", new { productId, locale = "en", name = nameEn, description = "English text written by the e2e suite.", seoTitle = nameEn, contentStatus = "published" }, Key());
            await owner.CommandAsync("update_product_status", new { productId, businessStatus = "active" }, Key());
            var made = await warehouseApi.CommandAsync("create_purchase", new { supplierId = demoSupplier, items = new[] { new { variantId, quantity = 3, unitCostVnd = "500000" } } }, Key());
            var line = FlowText((await One(owner, "purchases", FlowText(made, "code"), r => FlowText(r, "code") == FlowText(made, "code"))).GetProperty("lines").EnumerateArray().Single(), "id");
            await owner.CommandAsync("approve_purchase", new { purchaseId = FlowText(made, "purchaseId") }, Key());
            var serials = serialized ? Enumerable.Range(1, 3).Select(i => $"AS-{tag}{suffix}-{i}").ToList() : [];
            object item = serialized ? new { purchaseOrderItemId = line, quantity = 3, serials } : new { purchaseOrderItemId = line, quantity = 3 };
            var lot = (await warehouseApi.CommandAsync("receive_goods", new { purchaseId = FlowText(made, "purchaseId"), items = new[] { item } }, Key())).GetProperty("lotIds")[0].GetString()!;
            return (productId, variantId, FlowText(variant, "sku"), lot, serials);
        }
        // COD order of one unit placed by the customer, confirmed, handed off, delivered and paid: completed.
        async Task<string> Delivered(string variantId, bool care)
        {
            var items = new[] { new { variantId, quantity = 1, care } };
            var quote = await customer.Post("api/quote", new { items, points = 0, creditVnd = "0", promotionCode = "" });
            var placed = await Do("place_order", new { items, points = 0, creditVnd = "0", promotionCode = "", quoteHash = FlowText(quote, "quoteHash"), address = new { recipient = name, phone = "0901234567", province = "Hồ Chí Minh", ward = "Bến Thành", addressLine = "123 Đường Kiểm Thử", country = "VN" }, method = "cod", saveAddress = false });
            var orderId = FlowText(placed, "orderId");
            await orderApi.CommandAsync("confirm_order", new { orderId }, Key());
            await warehouseApi.CommandAsync("handoff", new { orderId }, Key());
            await orderApi.CommandAsync("shipment_event", new { orderId, status = "in_transit" }, Key());
            await orderApi.CommandAsync("shipment_event", new { orderId, status = "delivered" }, Key());
            var started = await orderApi.CommandAsync("start_payment", new { orderId }, Key());
            var attempt = started.TryGetProperty("attempt", out var a) && a.ValueKind == JsonValueKind.Object ? a : started;
            var attemptId = FlowText(attempt, "attemptId") is { Length: > 0 } x ? x : FlowText(attempt, "id");
            var amount = new[] { "requestedAmountVnd", "requested_amount_vnd", "amountVnd" }.Select(k => FlowText(attempt, k)).First(v => v.Length > 0);
            await orderApi.CommandAsync("record_payment", new { attemptId, outcome = "success", amountVnd = amount }, Key());
            var state = FlowText((await owner.GetAsync<JsonElement>("api/orders/" + orderId)).GetProperty("order"), "order_status");
            if (state != "completed") throw new InvalidOperationException("Fixture order is " + state);
            return orderId;
        }

        var goods = await Sellable("R", false, "");
        var returnOrder = await Delivered(goods.VariantId, false);
        var detail = await customer.Get("api/orders/" + returnOrder);
        var productLine = detail.GetProperty("items").EnumerateArray().First(i => FlowText(i, "line_type") == "product");
        var unit = detail.GetProperty("units").EnumerateArray().First(u => FlowText(u, "order_item_id") == FlowText(productLine, "id"));
        var returnId = FlowText(await Do("request_return", new { orderId = returnOrder, reason = "defective", evidenceIds = Array.Empty<string>(), items = new[] { new { orderItemId = FlowText(productLine, "id"), unitIds = new[] { FlowText(unit, "id") } } } }), "returnId");

        var model = (await customer.Get("api/catalogue?locale=vi")).GetProperty("products").EnumerateArray()
            .SelectMany(p => p.GetProperty("variants").EnumerateArray().Select(v => (Product: FlowText(p, "id"), Variant: FlowText(v, "id"), Sku: FlowText(v, "sku")))).Single(x => x.Sku == "P13-DEMO");
        var tradeId = FlowText(await Do("request_trade_in", new { receptionMethod = "store", items = new[] { new { productId = model.Product, variantId = model.Variant, quantity = 1, identifier = "TIU" + tag, condition = new { condition = "working", battery = "90", screen = "good" } } } }), "requestId");

        var device = await Sellable("C", true, "200000");
        var careOrder = await Delivered(device.VariantId, true);
        var entitlementId = (await Account()).GetProperty("entitlements").EnumerateArray().Select(e => (Id: FlowText(e, "id"), Order: FlowText(e, "order_id"))).Single(e => e.Order == careOrder).Id;
        CareStartedYesterday(entitlementId);
        var oldUnit = (await customer.Get("api/orders/" + careOrder)).GetProperty("units").EnumerateArray().Select(u => FlowText(u, "inventory_unit_id")).First(u => u.Length > 0);
        var claimId = FlowText(await Do("request_warranty", new { entitlementId, damageKind = "hardware", description = "Máy tự tắt khi còn 40% pin (UI " + tag + ")." }), "claimId");
        checks.Add(new { name = "flow-aftersales-fixtures", pass = true, data = new { email, goods = goods.Sku, returnOrder, returnId, tradeId, device = device.Sku, careOrder, entitlementId, claimId } });

        var orderMain = (Form)Create("MainForm", orderApi, orderActor, false); orderMain.Show(); Fit(orderMain, true);
        var warehouseMain = (Form)Create("MainForm", warehouseApi, warehouseActor, false); warehouseMain.Show(); Fit(warehouseMain, true);
        string creditNoteId = "", replacement = "";
        try
        {
            // ADM-12-U-001: the owner creates a code on the Promotions page for one product; the server keeps version 1
            // with what was typed, and a customer's bag of that product is priced with the discount.
            await Run("ADM-12-U-001", async () =>
            {
                var code = "E2EU" + tag;
                var page = await Navigate(ownerMain, "promotions");
                ((Button)Property(page, "CreateButton")!).PerformClick();
                await Wait(() => Property(page, "Editing") is not null, "The promotion editor did not open.");
                await Settle();
                TextBox Box(string key) => (TextBox)page.GetType().GetMethod("Field", Instance)!.Invoke(page, [key])!;
                ComboBox Combo(string key) => (ComboBox)page.GetType().GetMethod("Field", Instance)!.Invoke(page, [key])!;
                Box("code").Text = code;
                Box("name").Text = "Ưu đãi UI " + tag;
                Choose(Combo("type"), "fixed");
                Box("value").Text = "50000";
                Box("maxUses").Text = "1";
                Box("perCustomer").Text = "1";
                Choose(Combo("scope"), "pick"); await Settle();
                var include = (Control)Property(page, "IncludePicker")!;
                Choose((ComboBox)Property(include, "KindBox")!, "product"); await Settle();
                Choose((ComboBox)Property(include, "ItemBox")!, goods.ProductId); await Settle();
                ((Button)Property(include, "AddButton")!).PerformClick(); await Settle();
                Box("reason").Text = "Ưu đãi thử lập từ trang Ưu đãi (UI " + tag + ").";
                var save = (Button)Property(page, "SaveButton")!;
                await Wait(() => save.Enabled, "Save stayed locked: " + Property(page, "GateText"));
                Snap(ownerMain, "promotion-new");
                save.PerformClick();
                await Wait(() => Property(page, "Editing") is null, "The editor did not close: " + Message(page), 45);
                var row = await One(owner, "promotions", code, r => FlowText(r, "code_normalized") == code);
                var version = row.GetProperty("versions").EnumerateArray().First();
                var quote = await customer.Post("api/quote", new { items = new[] { new { variantId = goods.VariantId, quantity = 1, care = false } }, points = 0, creditVnd = "0", promotionCode = code.ToLowerInvariant() });
                Snap(ownerMain, "promotion-created");
                var targets = version.GetProperty("targets").EnumerateArray().ToList();
                if (FlowText(row, "name") != "Ưu đãi UI " + tag || targets.Count != 1 || FlowText(targets[0], "id") != goods.ProductId || FlowText(targets[0], "excluded").ToLowerInvariant() != "false"
                    || FlowText(row, "max_uses") != "1" || FlowText(row, "max_uses_per_customer") != "1" || FlowText(version, "value") != "50000" || FlowText(version, "discount_type") != "fixed" || FlowText(version, "all_products").ToLowerInvariant() != "false" || FlowText(quote, "discountVnd") != "50000")
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { row = row.ToString(), discount = FlowText(quote, "discountVnd"), status = Message(page) }));
                return new { code, version = FlowText(version, "version_no"), discount = FlowText(quote, "discountVnd"), status = Message(page) };
            });

            async Task<string> ReturnState() => FlowText(await ById("returns", returnId), "state");

            // ADM-13-U-001: order staff open the new return and approve the intake with a note.
            await Run("ADM-13-U-001", async () =>
            {
                var page = await Navigate(orderMain, "returns");
                await Show(page, returnId);
                if ((string)Property(page, "Mode")! != "intake") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                Pick(Field<object>(page, "intakeChoice"), "approve");
                Snap(orderMain, "return-intake");
                await Press(page, Field<Button>(page, "act"), "Đồng ý nhận lại, mời khách gửi hàng về.", async () => await ReturnState() == "approved", "Intake");
                if (!Message(page).Contains("đã duyệt gửi trả", StringComparison.Ordinal)) throw new InvalidOperationException("Status: " + Message(page));
                return new { state = "approved", status = Message(page) };
            });

            // ADM-13-U-002: warehouse staff record the goods in, then inspect "new, eligible"; the unit goes to quarantine.
            await Run("ADM-13-U-002", async () =>
            {
                var page = await Navigate(warehouseMain, "returns");
                await Show(page, returnId);
                await Press(page, Field<Button>(page, "receive"), "Hàng đã về kho, còn nguyên hộp.", async () => await ReturnState() == "received", "Receive");
                var held = FlowText(await ById("inventory", goods.LotId), "quarantine");
                await Show(page, returnId);
                Pick(Field<object>(page, "conditionChoice"), "new");
                Pick(Field<object>(page, "eligibleChoice"), "yes");
                Snap(warehouseMain, "return-inspect");
                await Press(page, Field<Button>(page, "act"), "Còn nguyên seal, đủ điều kiện trả.", async () => await ReturnState() == "inspected", "Inspect");
                if (held != "1" || !Message(page).Contains("đã ghi kết quả kiểm", StringComparison.Ordinal)) throw new InvalidOperationException(JsonSerializer.Serialize(new { held, status = Message(page) }));
                return new { quarantine = held, state = "inspected", status = Message(page) };
            });

            // ADM-13-U-003: the owner credits the return and puts the goods back on sale; credit note of 1.020.000 ₫ (the
            // whole order, delivery included), the lot is back to 3, nothing in quarantine.
            await Run("ADM-13-U-003", async () =>
            {
                var page = await Navigate(ownerMain, "returns");
                await Show(page, returnId);
                if ((string)Property(page, "Mode")! != "credit") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                Pick(Field<object>(page, "restockChoice"), "restock");
                Snap(ownerMain, "return-credit");
                await Press(page, Field<Button>(page, "act"), "Hàng còn mới, nhập lại kho bán tiếp.", async () => await ReturnState() == "credited", "Credit");
                var row = await ById("returns", returnId);
                creditNoteId = row.GetProperty("history").EnumerateArray().Where(h => FlowText(h, "step") == "decision").Select(h => FlowText(h, "creditNoteId")).LastOrDefault() ?? "";
                var lot = await ById("inventory", goods.LotId);
                var kase = creditNoteId.Length > 0 ? await One(owner, "refund_cases", creditNoteId, r => FlowText(r, "id") == creditNoteId) : default;
                if (creditNoteId.Length == 0 || FlowText(kase, "credit_vnd") != "1020000" || FlowText(lot, "qty_on_hand") != "3" || FlowText(lot, "quarantine") != "0" || !Message(page).Contains("đã lập chứng từ giảm", StringComparison.Ordinal))
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { creditNoteId, credit = FlowText(kase, "credit_vnd"), lot = lot.ToString(), status = Message(page) }));
                return new { credit = "1020000", onHand = 3, status = Message(page) };
            });

            // ADM-14-U-001: the owner refunds the credit note on the Refunds page; nothing left, the return is closed.
            await Run("ADM-14-U-001", async () =>
            {
                if (creditNoteId.Length == 0) throw new InvalidOperationException("No credit note from ADM-13-U-003.");
                var page = await Navigate(ownerMain, "refunds");
                await Show(page, creditNoteId);
                Pick(Field<object>(page, "outcomes"), "success");
                var act = Field<Button>(page, "act");
                await Wait(() => act.Visible && act.Enabled, "Refund is not available: " + Message(page));
                Snap(ownerMain, "refund-before");
                act.PerformClick();
                await WaitAsync(async () => FlowText(await One(owner, "refund_cases", creditNoteId, r => FlowText(r, "id") == creditNoteId), "remaining_vnd") == "0", "The refund did not reach the server: " + Message(page), 45);
                await Wait(() => Idle(page), "The page did not settle.");
                var kase = await One(owner, "refund_cases", creditNoteId, r => FlowText(r, "id") == creditNoteId);
                Snap(ownerMain, "refund-done");
                if (FlowText(kase, "refunded_vnd") != "1020000" || await ReturnState() != "closed" || !Message(page).Contains("đã hoàn", StringComparison.Ordinal))
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { kase = kase.ToString(), status = Message(page) }));
                return new { refunded = "1020000", returnState = "closed", status = Message(page) };
            });

            async Task<JsonElement> Trade() => await ById("trade_ins", tradeId);

            // ADM-15-U-001: warehouse staff receive the device at the counter and fill in the inspection form.
            await Run("ADM-15-U-001", async () =>
            {
                var page = await Navigate(warehouseMain, "trade_ins");
                await Show(page, tradeId);
                await Press(page, Field<Button>(page, "act"), "Khách mang máy tới quầy.", async () => FlowText(await Trade(), "state") == "received", "Receive");
                await Show(page, tradeId);
                if ((string)Property(page, "Mode")! != "inspect") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                var form = await Opened(Field<Button>(page, "act"), "tradeInspectForm");
                Pick(Field<object>(form, "working"), "working");
                Pick(Field<object>(form, "screen"), "scratched");
                Pick(Field<object>(form, "locked"), "clear");
                if (Field<Control>(form, "matches").Visible) Pick(Field<object>(form, "matches"), "yes");
                Pick(Field<object>(form, "grade"), "B");
                Field<TextBox>(form, "battery").Text = "88";
                var submit = Field<Button>(form, "submit");
                await Wait(() => submit.Enabled, "Inspection submit stayed locked.");
                Snap(form, "trade-inspect");
                submit.PerformClick();
                await Wait(() => form.IsDisposed || !form.Visible, "The inspection form did not close.", 45);
                await WaitAsync(async () => FlowText(await Trade(), "state") == "inspected", "The request did not become inspected.");
                await Wait(() => Idle(page), "The page did not settle.");
                var item = (await Trade()).GetProperty("items").EnumerateArray().Single();
                if (FlowText(item.GetProperty("inspection").GetProperty("condition"), "grade") != "B") throw new InvalidOperationException(item.ToString());
                return new { state = "inspected", grade = "B", status = Message(page) };
            });

            // ADM-15-U-002: order staff quote 4.000.000 ₫ (under the 4.500.000 ₫ cap) in the quote form: approved at once.
            await Run("ADM-15-U-002", async () =>
            {
                var page = await Navigate(orderMain, "trade_ins");
                await Show(page, tradeId);
                if ((string)Property(page, "Mode")! != "quote") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                var form = await Opened(Field<Button>(page, "act"), "tradeQuoteForm");
                Desc(form).OfType<TextBox>().Single(b => b.Name == "quoteAmount").Text = "4000000";
                var submit = Field<Button>(form, "submit");
                await Wait(() => submit.Enabled, "Quote submit stayed locked.");
                Snap(form, "trade-quote");
                submit.PerformClick();
                await Wait(() => form.IsDisposed || !form.Visible, "The quote form did not close.", 45);
                await Wait(() => Idle(page), "The page did not settle.");
                var row = await Trade();
                var quote = row.GetProperty("quotes").EnumerateArray().First();
                var offer = row.GetProperty("items").EnumerateArray().Single().GetProperty("offer");
                if (FlowText(quote, "approvedBy").Length == 0 || FlowText(offer, "offeredVnd") != "4000000" || !Message(page).Contains("đã lập báo giá v1", StringComparison.Ordinal))
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { quote = quote.ToString(), offer = offer.ToString(), status = Message(page) }));
                return new { offered = "4000000", approvedBy = FlowText(quote, "approvedBy"), status = Message(page) };
            });

            // ADM-15-U-003: the customer accepts on the web; order staff finalise on the page; the credit is 4.000.000 ₫.
            await Run("ADM-15-U-003", async () =>
            {
                var request = (await Account()).GetProperty("tradeIns").EnumerateArray().Single(r => FlowText(r, "id") == tradeId);
                var quote = request.GetProperty("quotes")[0];
                await Do("decide_trade_in", new { quoteId = FlowText(quote, "id"), quoteItemId = FlowText(quote.GetProperty("items")[0], "id"), decision = "accepted" });
                var page = await Navigate(orderMain, "trade_ins");
                await Show(page, tradeId);
                if ((string)Property(page, "Mode")! != "finalize") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                Snap(orderMain, "trade-finalize");
                await Press(page, Field<Button>(page, "act"), "Đã đối chiếu, cộng số dư cho khách.", async () => FlowText(await Account(), "creditVnd") == "4000000", "Finalize");
                var state = FlowText(await Trade(), "state");
                if (state != "completed") throw new InvalidOperationException(JsonSerializer.Serialize(new { state, status = Message(page) }));
                return new { credit = "4000000", state, status = Message(page) };
            });

            async Task<JsonElement> Claim(ApiClient a) => await One(a, "warranty", claimId, r => FlowText(r, "id") == claimId);
            async Task<string> ClaimState() => FlowText(await Claim(owner), "state");

            // ADM-16-U-001: order staff receive the device for the Care claim; it moves to the service area.
            await Run("ADM-16-U-001", async () =>
            {
                var page = await Navigate(orderMain, "warranty");
                await Show(page, claimId);
                if ((string)Property(page, "Mode")! != "receive") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                Snap(orderMain, "care-receive");
                await Press(page, Field<Button>(page, "act"), "Đã nhận máy tại quầy.", async () => await ClaimState() == "received", "Receive");
                return new { state = "received", status = Message(page) };
            });

            // ADM-16-U-002: warehouse staff inspect (hardware fault) and find it cannot be repaired.
            await Run("ADM-16-U-002", async () =>
            {
                var page = await Navigate(warehouseMain, "warranty");
                await Show(page, claimId);
                Pick(Field<object>(page, "damageChoice"), "hardware");
                await Press(page, Field<Button>(page, "act"), "Lỗi bo nguồn, thuộc phạm vi Care.", async () => await ClaimState() == "inspected", "Inspect");
                await Show(page, claimId);
                Pick(Field<object>(page, "repairChoice"), "unrepairable");
                Snap(warehouseMain, "care-unrepairable");
                await Press(page, Field<Button>(page, "act"), "Không có linh kiện thay, đề nghị đổi máy.", async () => await ClaimState() == "replace", "Unrepairable");
                var forK = await Claim(warehouseApi);
                if (forK.GetProperty("approved").GetBoolean() || forK.GetProperty("candidates").GetArrayLength() != 2) throw new InvalidOperationException(forK.ToString());
                replacement = FlowText(forK.GetProperty("candidates")[0], "id");
                return new { state = "replace", candidates = 2, status = Message(page) };
            });

            // ADM-16-U-003: the owner chooses "đổi máy cùng phiên bản"; the claim is approved, still waiting for the warehouse.
            await Run("ADM-16-U-003", async () =>
            {
                var page = await Navigate(ownerMain, "warranty");
                await Show(page, claimId);
                if ((string)Property(page, "Mode")! != "decide") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                Pick(Field<object>(page, "decideChoice"), "approve_replace");
                Snap(ownerMain, "care-decide");
                await Press(page, Field<Button>(page, "act"), "Đồng ý đổi máy mới cùng phiên bản.", async () => (await Claim(warehouseApi)).GetProperty("approved").GetBoolean(), "Approve swap");
                return new { approved = true, state = await ClaimState(), status = Message(page) };
            });

            // ADM-16-U-004: warehouse staff pick the replacement unit and hand it over; old unit quarantined as faulty.
            await Run("ADM-16-U-004", async () =>
            {
                if (replacement.Length == 0) throw new InvalidOperationException("No candidate from ADM-16-U-002.");
                var page = await Navigate(warehouseMain, "warranty");
                await Show(page, claimId);
                if ((string)Property(page, "Mode")! != "swap") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                var units = Field<object>(page, "pUnits");
                units.GetType().GetMethod("SelectKey", Instance, [typeof(string)])!.Invoke(units, [replacement]);
                await Settle();
                Snap(warehouseMain, "care-swap");
                await Press(page, Field<Button>(page, "act"), "Đã giao máy thay cho khách.", async () => await ClaimState() == "replaced", "Swap");
                var lotUnits = (await warehouseApi.GetAsync<JsonElement>("api/admin/lookups")).GetProperty("inventoryUnits").EnumerateArray().Where(u => FlowText(u, "lotId") == device.LotId).ToDictionary(u => FlowText(u, "id"), u => (Custody: FlowText(u, "custody_status"), Condition: FlowText(u, "condition_status")));
                if (lotUnits[oldUnit] != ("quarantine", "faulty") || lotUnits[replacement].Custody != "shipped") throw new InvalidOperationException(JsonSerializer.Serialize(lotUnits.ToDictionary(x => x.Key, x => x.Value.Custody + "/" + x.Value.Condition)));
                return new { old = "quarantine/faulty", replacement = "shipped", status = Message(page) };
            });

            // ADM-16-U-005: order staff close the claim.
            await Run("ADM-16-U-005", async () =>
            {
                var page = await Navigate(orderMain, "warranty");
                await Show(page, claimId);
                if ((string)Property(page, "Mode")! != "close") throw new InvalidOperationException("Mode is " + Property(page, "Mode"));
                await Press(page, Field<Button>(page, "act"), "Khách đã nhận máy thay, đóng hồ sơ.", async () => await ClaimState() == "closed", "Close");
                Snap(orderMain, "care-closed");
                return new { state = "closed", status = Message(page) };
            });
        }
        finally
        {
            await CloseDialogs();
            foreach (var form in new[] { orderMain, warehouseMain }) { try { form.Close(); } catch { } }
            foreach (var client in new[] { orderApi, warehouseApi, contentApi }) { try { await client.LogoutAsync(); } catch { } }
            foreach (var id in ids.Where(id => !flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id))) Flow(id, false, "Not reached.");
            var kept = new List<JsonElement>();
            if (File.Exists(flowsFile)) try { kept = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(flowsFile)) ?? []; } catch { kept = []; }
            var merged = kept.Where(e => !ids.Contains(FlowText(e, "id"))).Cast<object>().Concat(flows).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(flowsFile)!);
            File.WriteAllText(flowsFile, JsonSerializer.Serialize(merged, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
