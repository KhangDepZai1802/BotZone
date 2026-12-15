using System.Collections;
using System.Drawing.Imaging;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BotZone.Admin.WinForms;
using BotZone.Contracts;

// Business-flow suite, batch 2 (admin sales), layer U. Unlike the other modes this one WRITES: it drives the real
// WinForms pages as order staff (nv01) and warehouse staff on the e2e clone only, and writes
// test-results/business-flows/ux-flows.json as [{id, passed, detail}] for tests/business-flows/tools/summarize.mjs.
// The customer side (register, verify, place a COD order) goes through the storefront proxy, as the web does.
internal sealed partial class Harness
{
    private readonly List<object> flows = [];
    private void Flow(string id, bool passed, object? detail = null) { var text = detail as string ?? JsonSerializer.Serialize(detail, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }); flows.Add(new { id, passed, detail = text }); Check("flow-" + id, passed, detail); }

    private sealed class WebActor : IDisposable
    {
        private readonly HttpClient http;
        internal WebActor(string baseUrl)
        {
            http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), UseCookies = true, AllowAutoRedirect = false }) { BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"), Timeout = TimeSpan.FromSeconds(60) };
            http.DefaultRequestHeaders.Add("Accept-Language", "vi");
        }
        internal async Task<JsonElement> Get(string url)
        {
            using var response = await http.GetAsync(url.TrimStart('/'));
            var text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"GET {url} → {(int)response.StatusCode} {text}");
            return JsonDocument.Parse(text).RootElement.Clone();
        }
        internal async Task<JsonElement> Post(string url, object body)
        {
            var token = (await Get("api/auth/csrf")).GetProperty("token").GetString()!;
            using var request = new HttpRequestMessage(HttpMethod.Post, url.TrimStart('/')) { Content = JsonContent.Create(body) };
            request.Headers.Add("X-CSRF-TOKEN", token);
            using var response = await http.SendAsync(request);
            var text = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode) throw new InvalidOperationException($"POST {url} → {(int)response.StatusCode} {text}");
            return text.Length == 0 ? default : JsonDocument.Parse(text).RootElement.Clone();
        }
        public void Dispose() => http.Dispose();
    }

    private static string FlowText(JsonElement row, string key) => row.ValueKind == JsonValueKind.Object && row.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "";

    private async Task FlowSalesChecks(ApiClient owner, Form ownerMain)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        var root = Environment.GetEnvironmentVariable("BOTZONE_REPO_ROOT") ?? Directory.GetCurrentDirectory();
        var envFile = Path.Combine(root, ".tmp", "e2e", "env.json");
        var env = JsonDocument.Parse(File.ReadAllText(envFile).TrimStart('﻿')).RootElement;
        var webUrl = env.GetProperty("webUrl").GetString()!;
        // The suite's guard, again here: never the regular services or another database.
        if (env.GetProperty("database").GetString() != "botzone_baseline_test_e2e" || new Uri(Url()).Port != new Uri(env.GetProperty("apiUrl").GetString()!).Port || new[] { 5080, 3000 }.Contains(new Uri(webUrl).Port))
            throw new InvalidOperationException("--flows-sales runs only against the e2e clone started by tests/business-flows/env/start-env.ps1.");
        var flowsFile = Path.GetFullPath(Environment.GetEnvironmentVariable("BOTZONE_FLOWS_JSON") ?? Path.Combine(root, "test-results", "business-flows", "ux-flows.json"));
        var ids = new[] { "ADM-01-U-001", "ADM-02-U-001", "ADM-02-U-002", "ADM-02-U-003", "ADM-02-U-004", "ADM-02-U-005", "ADM-02-U-006", "ADM-04-U-001", "ADM-03-U-001", "ADM-11-U-001", "ADM-17-U-001", "ADM-18-U-001" };

        async Task Wait(Func<bool> condition, string failure, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!condition()) { if (DateTime.UtcNow > until) throw new TimeoutException(failure); await Task.Delay(100); } }
        async Task WaitAsync(Func<Task<bool>> condition, string failure, int seconds = 30) { var until = DateTime.UtcNow.AddSeconds(seconds); while (!await condition()) { if (DateTime.UtcNow > until) throw new TimeoutException(failure); await Task.Delay(300); } }
        bool Idle(Control page) => (bool)Property(page, "HasLoaded")! && !(bool)Property(Field<object>(page, "Status"), "IsBusy")!;
        void Snap(Form form, string name)
        {
            try { using var bitmap = new Bitmap(form.Width, form.Height); form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, form.Size)); bitmap.Save(Path.Combine(Program.Output, "flow-" + name + ".png"), ImageFormat.Png); }
            catch (Exception ex) { checks.Add(new { name = "snap-" + name, pass = true, data = ex.Message }); }
        }
        async Task<JsonElement> Order(string id) => await owner.GetAsync<JsonElement>("api/orders/" + id);
        async Task<string> State(string id) => FlowText((await Order(id)).GetProperty("order"), "order_status");
        async Task<Control> Navigate(Form main, string key, InvoiceQuery? query = null)
        {
            await (Task)main.GetType().GetMethod("NavigateAsync", Instance)!.Invoke(main, [key, query])!;
            await Wait(() => Property(main, "CurrentPage") is Control p && Idle(p), key + " did not load.");
            await Settle();
            return (Control)Property(main, "CurrentPage")!;
        }
        // Opens the order inside the order page and waits for its detail to read the given state.
        async Task<Form> OpenDetail(Form main, string orderId, string state)
        {
            var page = await Navigate(main, "orders");
            if (Property(page, "ActiveDetail") is Form open) { open.Close(); await Wait(() => Property(page, "ActiveDetail") is null, "Previous order detail did not close."); }
            await Call(page, "OpenOrder", orderId);
            await Wait(() => Property(page, "ActiveDetail") is Form d && (string?)Property(d, "CurrentState") == state, "Order detail did not open at " + state);
            await Settle();
            return (Form)Property(page, "ActiveDetail")!;
        }
        Button Action(Form detail, string command, string? text = null) =>
            Desc(detail).OfType<Button>().FirstOrDefault(b => b.Name == command && b.Visible && (text is null || b.Text.Replace("&", "") == text))
            ?? throw new InvalidOperationException($"No action {command} {text} on the order. Buttons: " + string.Join(", ", Desc(detail).OfType<Button>().Where(b => b.Visible).Select(b => b.Name + ":" + b.Text)));
        // Presses an order action and the dialog's own send button, as a person does: the command form for a step that
        // needs input, the short question for one that cannot be taken back.
        static bool IsDialog(Form f) => f.GetType().Name is "NativeCommandForm" or "StepConfirmForm" && f.Visible;
        async Task<string> Press(Control detail, Button button, string snap)
        {
            button.PerformClick();
            await Wait(() => Application.OpenForms.Cast<Form>().Any(IsDialog), button.Text + " did not open its dialog.");
            var dialog = Application.OpenForms.Cast<Form>().Single(IsDialog);
            await Settle(); Snap(dialog, snap);
            Field<Button>(dialog, "submit").PerformClick();
            // Done when the dialog closes (sent) or, still open, has stopped sending and says why.
            await Wait(() => dialog.IsDisposed || !dialog.Visible || !Field<bool>(dialog, "submitting") && ((string)Property(dialog, "SubmissionStatus")!).Trim().Length > 0, button.Text + " did not finish.", 45);
            var status = dialog.IsDisposed ? "" : (string)Property(dialog, "SubmissionStatus")!;
            if (!dialog.IsDisposed && dialog.Visible) { var text = status; dialog.Close(); throw new InvalidOperationException(button.Text + " failed: " + text); }
            await Settle();
            return status;
        }
        async Task Run(string id, Func<Task<object?>> body)
        {
            try { var detail = await body(); if (!flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id)) Flow(id, true, detail); }
            catch (Exception ex) { Flow(id, false, ex.GetType().Name + ": " + ex.Message); }
        }

        // ── The customer and the orders, through the storefront ──
        var tag = DateTime.UtcNow.ToString("MMddHHmmss", CultureInfo.InvariantCulture);
        var email = $"e2e-ui-{tag}-{Environment.ProcessId}@botzone.local";
        var name = "Khách UI " + tag;
        using var customer = new WebActor(webUrl);
        using (var anon = new WebActor(webUrl)) await anon.Post("api/auth/register", new { name, email, phone = "0901234567", password = "FlowTest!2026" });
        await customer.Post("api/auth/login", new { email, password = "FlowTest!2026", clientType = "web" });
        var sent = await customer.Post("api/auth/resend-verification", new { next = "/vi/account" });
        var link = new Uri(new Uri("http://x"), sent.GetProperty("verificationHref").GetString()!);
        var query = System.Web.HttpUtility.ParseQueryString(link.Query);
        await customer.Post("api/auth/verify-email", new { userId = query["userId"], token = query["token"] });
        var customerId = (await customer.Get("api/session")).GetProperty("actor").GetProperty("id").GetString()!;
        var catalogue = await customer.Get("api/catalogue?locale=vi");
        var variant = catalogue.GetProperty("products").EnumerateArray().SelectMany(p => p.GetProperty("variants").EnumerateArray()).Single(v => FlowText(v, "sku") == "AIRTAG1-DEMO");
        var variantId = FlowText(variant, "id");
        async Task<string> Place(string method = "cod")
        {
            var items = new[] { new { variantId, quantity = 1, care = false } };
            var quote = await customer.Post("api/quote", new { items, points = 0, creditVnd = "0", promotionCode = "" });
            var placed = await customer.Post("api/commands", new { command = "place_order", key = Guid.NewGuid(), input = new { items, points = 0, creditVnd = "0", promotionCode = "", quoteHash = FlowText(quote, "quoteHash"), address = new { recipient = name, phone = "0901234567", province = "Hồ Chí Minh", ward = "Bến Thành", addressLine = "123 Đường Kiểm Thử", country = "VN" }, method, saveAddress = false } });
            return FlowText(placed, "orderId");
        }
        var orderId = await Place();
        var spareId = await Place();
        var ownerId = await Place();
        var transferId = await Place("banking");
        var ownerNo = FlowText((await Order(ownerId)).GetProperty("order"), "order_no");
        var transferNo = FlowText((await Order(transferId)).GetProperty("order"), "order_no");
        // Finds an order by its code on the order page of the given window and chooses it, so its preview shows.
        async Task<Control> Choose(Form main, string id, string no)
        {
            var page = await Navigate(main, "orders");
            // An order detail left open covers the list and its preview.
            if (Property(page, "ActiveDetail") is Form open) { open.Close(); await Wait(() => Property(page, "ActiveDetail") is null, "Previous order detail did not close."); }
            var box = (TextBox)Property(Field<Control>(page, "search"), "Box")!;
            box.Text = no;
            await Wait(() => ((ValueTuple<string, bool>)Property(page, "Search")!).Item1 == no && Idle(page), "Code search did not finish for " + no);
            var journal = Field<Control>(page, "journal");
            journal.GetType().GetMethod("SelectKey", Instance)!.Invoke(journal, [id, true]);
            await Wait(() => Field<Control>(page, "preview") is { } p && (string?)Property(p, "Code") == no, "The preview did not show " + no);
            await Settle();
            return page;
        }
        var orderNo = FlowText((await Order(orderId)).GetProperty("order"), "order_no");
        var spareNo = FlowText((await Order(spareId)).GetProperty("order"), "order_no");
        checks.Add(new { name = "flow-fixtures", pass = true, data = new { email, customerId, orderId, orderNo, spareId, spareNo } });

        using var orderApi = new ApiClient(Url()); var orderActor = await orderApi.LoginAsync("nv01@botzone.local", Password());
        using var warehouseApi = new ApiClient(Url()); var warehouseActor = await warehouseApi.LoginAsync("warehouse@botzone.local", Password());
        using var contentApi = new ApiClient(Url()); var contentActor = await contentApi.LoginAsync("content@botzone.local", Password());
        var staffMain = (Form)Create("MainForm", orderApi, orderActor, false); staffMain.Show(); Fit(staffMain, true);
        var warehouseMain = (Form)Create("MainForm", warehouseApi, warehouseActor, false); warehouseMain.Show(); Fit(warehouseMain, true);
        var contentMain = (Form)Create("MainForm", contentApi, contentActor, false); contentMain.Show(); Fit(contentMain, true);
        string invoiceId = "", invoiceNo = "";
        try
        {
            // ADM-01-U-001: each role lands on its own home, loaded, with only its own blocks.
            await Run("ADM-01-U-001", async () =>
            {
                var expected = new (Form Main, string Role, string Page)[] { (ownerMain, "owner", "OverviewView"), (staffMain, "order_staff", "OrderQueueView"), (warehouseMain, "warehouse_staff", "WarehouseHomeView"), (contentMain, "content_staff", "ContentHomeView") };
                var seen = new List<object>();
                foreach (var (main, role, type) in expected)
                {
                    var page = await Navigate(main, "overview");
                    var error = (bool)Property(page, "HasLoadError")!;
                    seen.Add(new { role, page = page.GetType().Name, error, status = (string)Property(page, "StatusMessage")! });
                    Snap(main, "overview-" + role);
                    if (page.GetType().Name != type || error) throw new InvalidOperationException(JsonSerializer.Serialize(seen));
                }
                // Order staff: the pending tile counts every pending order, this new one included.
                var queue = (Control)Property(staffMain, "CurrentPage")!;
                var counts = (await orderApi.GetAsync<JsonElement>("api/admin/overview")).GetProperty("orders").EnumerateArray().ToDictionary(x => FlowText(x, "order_status"), x => x.GetProperty("count").GetInt32());
                var tile = (string)Property(Field<IDictionary>(queue, "tiles")["pending"]!, "Value")!;
                var expectedTile = counts.GetValueOrDefault("pending").ToString("N0", CultureInfo.GetCultureInfo("vi-VN"));
                var warehouseHasMoney = Desc((Control)Property(warehouseMain, "CurrentPage")!).Any(c => c.Visible && c.Text.Contains('₫'));
                if (tile != expectedTile || counts.GetValueOrDefault("pending") < 2 || warehouseHasMoney) throw new InvalidOperationException(JsonSerializer.Serialize(new { tile, expectedTile, warehouseHasMoney, seen }));
                return new { seen, pendingTile = tile };
            });

            // ADM-02-U-001: order staff finds the order by its code and approves it from the preview.
            await Run("ADM-02-U-001", async () =>
            {
                var page = await Navigate(staffMain, "orders");
                var box = (TextBox)Property(Field<Control>(page, "search"), "Box")!;
                box.Text = orderNo;
                await Wait(() => ((ValueTuple<string, bool>)Property(page, "Search")!).Item1 == orderNo && Idle(page), "Code search did not finish.");
                var journal = Field<Control>(page, "journal");
                var codes = ((IEnumerable)Property(journal, "Orders")!).Cast<object>().Select(o => (string)Property(o, "Code")!).ToList();
                if (!codes.SequenceEqual([orderNo])) throw new InvalidOperationException("Search listed " + string.Join(",", codes));
                journal.GetType().GetMethod("SelectKey", Instance)!.Invoke(journal, [orderId, true]);
                var confirm = Field<Button>(page, "confirm");
                await Wait(() => confirm.Visible && confirm.Enabled, "Approve button is not available on the preview.");
                Snap(staffMain, "orders-preview-pending");
                confirm.PerformClick();
                await WaitAsync(async () => await State(orderId) == "confirmed", "The order did not become confirmed.");
                var data = (await Order(orderId)).GetProperty("order");
                await Wait(() => ((string)Property(page, "StatusMessage")!).Contains("Đã duyệt " + orderNo, StringComparison.Ordinal), "The page did not say the order was approved.");
                Snap(staffMain, "orders-approved");
                var responsible = FlowText(data, "responsible_staff_id");
                if (responsible.Length > 0 && responsible != orderActor.Id) throw new InvalidOperationException("Responsible staff is " + responsible);
                box.Text = "";
                return new { orderNo, status = (string)Property(page, "StatusMessage")!, responsible };
            });

            // ADM-02-U-002: the warehouse opens the order, sees no money, and hands it over.
            await Run("ADM-02-U-002", async () =>
            {
                var detail = await OpenDetail(warehouseMain, orderId, "confirmed");
                var header = (string)Property(detail, "StatusText")!;
                if (header.Contains('₫')) throw new InvalidOperationException("Warehouse header shows money: " + header);
                if (Desc(detail).OfType<Button>().Any(b => b.Visible && b.Name is "confirm_order" or "cancel_order" or "shipment_event")) throw new InvalidOperationException("Warehouse sees order-staff actions.");
                Snap(warehouseMain, "warehouse-detail-confirmed");
                await Press(detail, Action(detail, "handoff"), "handoff-dialog");
                await Wait(() => !detail.IsDisposed && (string?)Property(detail, "CurrentState") == "handed_off", "Detail did not show handed_off.");
                Snap(warehouseMain, "warehouse-detail-handed-off");
                var found = await owner.PostAsync<InvoiceListResult>("api/admin/invoices/search", new InvoiceQuery { Lifecycle = "issued", QuickSearch = name, Page = 1, PageSize = 20 });
                var invoice = found.Items.SingleOrDefault(i => i.OrderId == Guid.Parse(orderId)) ?? throw new InvalidOperationException("No issued invoice after the handoff.");
                invoiceId = invoice.Id.ToString(); invoiceNo = invoice.InvoiceNo ?? "";
                return new { header, invoiceNo, payment = invoice.PaymentStatus };
            });

            // ADM-02-U-003: order staff moves the shipment on: in transit, then delivered; the order stays handed off.
            await Run("ADM-02-U-003", async () =>
            {
                var detail = await OpenDetail(staffMain, orderId, "handed_off");
                // Starting and finishing a delivery are taken at once; only a failed one is asked first.
                Action(detail, "shipment_event", "Bắt đầu giao").PerformClick();
                await Wait(() => !detail.IsDisposed && Desc(detail).OfType<Button>().Any(b => b.Visible && b.Name == "shipment_event" && b.Text.Replace("&", "") == "Giao thành công"), "Delivered action did not appear after in transit.");
                Snap(staffMain, "detail-in-transit");
                Action(detail, "shipment_event", "Giao thành công").PerformClick();
                await Wait(() => !detail.IsDisposed && Desc(detail).OfType<Button>().Any(b => b.Visible && b.Name == "reconcileOrderPayment"), "Collect action did not appear after delivery.");
                Snap(staffMain, "detail-delivered");
                var data = await Order(orderId);
                var shipments = data.GetProperty("shipments").EnumerateArray().Select(s => FlowText(s, "status")).ToList();
                var state = FlowText(data.GetProperty("order"), "order_status");
                if (shipments.LastOrDefault() != "delivered" || state != "handed_off") throw new InvalidOperationException(JsonSerializer.Serialize(new { shipments, state }));
                return new { shipments, state };
            });

            // ADM-02-U-005: the owner runs a whole COD order alone (D144): approves and hands over from the preview, then
            // delivers and collects on the detail; no other role is needed.
            await Run("ADM-02-U-005", async () =>
            {
                var page = await Choose(ownerMain, ownerId, ownerNo);
                var confirm = Field<Button>(page, "confirm");
                await Wait(() => confirm.Visible && confirm.Enabled && confirm.Text.Replace("&", "") == "Duyệt đơn", "Owner has no Duyệt đơn on the preview.");
                confirm.PerformClick();
                await WaitAsync(async () => await State(ownerId) == "confirmed", "Owner approval did not confirm the order.");
                await Wait(() => Idle(page) && Field<Button>(page, "handoff") is { Visible: true, Enabled: true }, "Owner has no handoff on the preview after approving.");
                Snap(ownerMain, "owner-preview-handoff");
                await Press(page, Field<Button>(page, "handoff"), "owner-handoff-dialog");
                await WaitAsync(async () => await State(ownerId) == "handed_off", "Owner handoff did not hand the order over.");
                var detail = await OpenDetail(ownerMain, ownerId, "handed_off");
                Action(detail, "shipment_event", "Bắt đầu giao").PerformClick();
                await Wait(() => !detail.IsDisposed && Desc(detail).OfType<Button>().Any(b => b.Visible && b.Text.Replace("&", "") == "Giao thành công"), "Owner cannot mark delivered.");
                Action(detail, "shipment_event", "Giao thành công").PerformClick();
                await Wait(() => !detail.IsDisposed && Desc(detail).OfType<Button>().Any(b => b.Visible && b.Name == "collectCod"), "Owner has no collect action after delivery.");
                Snap(ownerMain, "owner-detail-delivered");
                await Press(detail, Action(detail, "collectCod"), "owner-collect-dialog");
                await WaitAsync(async () => await State(ownerId) == "completed", "The owner's order did not complete.", 45);
                await Wait(() => !detail.IsDisposed && (string?)Property(detail, "CurrentState") == "completed", "Detail did not show completed.");
                Snap(ownerMain, "owner-detail-completed");
                var events = (await Order(ownerId)).GetProperty("shipments").EnumerateArray().Select(x => FlowText(x, "status")).ToList();
                return new { ownerNo, events, state = "completed" };
            });

            // ADM-02-U-006: a bank transfer waits for its money; the preview offers one step that records the transfer and
            // approves (D145), asked first, and no plain approve that would be refused.
            await Run("ADM-02-U-006", async () =>
            {
                var page = await Choose(ownerMain, transferId, transferNo);
                var confirm = Field<Button>(page, "confirm");
                await Wait(() => confirm.Visible && confirm.Enabled && confirm.Text.Replace("&", "") == "Đã nhận tiền · Duyệt", "The transfer has no collect-and-approve button: " + confirm.Text);
                Snap(ownerMain, "owner-preview-transfer");
                await Press(page, confirm, "owner-transfer-dialog");
                await WaitAsync(async () => await State(transferId) == "confirmed", "Collect-and-approve did not confirm the transfer.");
                var receipts = (await Order(transferId)).GetProperty("receipts").EnumerateArray().Select(x => FlowText(x, "amount_vnd")).ToList();
                await Wait(() => ((string)Property(page, "StatusMessage")!).Contains("duyệt " + transferNo, StringComparison.Ordinal), "The page did not say the transfer was approved.");
                if (receipts.Count != 1) throw new InvalidOperationException(JsonSerializer.Serialize(receipts));
                return new { transferNo, receipts, status = (string)Property(page, "StatusMessage")! };
            });

            // ADM-04-U-001: from the delivered order straight to the payment, collect it, the order completes.
            await Run("ADM-04-U-001", async () =>
            {
                var page = (Control)Property(staffMain, "CurrentPage")!;
                var detail = (Form)Property(page, "ActiveDetail")!;
                Action(detail, "reconcileOrderPayment").PerformClick();
                await Wait(() => Property(staffMain, "CurrentPage") is Control p && p.GetType().Name == "PaymentsView" && Property(p, "Shown") is { } shown && (string)Property(shown, "OrderId")! == orderId, "Payments did not open on the order.", 45);
                var payments = (Control)Property(staffMain, "CurrentPage")!;
                var shownRow = Property(payments, "Shown")!;
                var amount = (long)Property(shownRow, "Amount")!;
                var record = Field<Button>(payments, "record");
                await Wait(() => record.Visible && record.Enabled, "Collect button is not available.");
                if ((string)Property(payments, "Outcome")! != "success") throw new InvalidOperationException("Default outcome is " + Property(payments, "Outcome"));
                Snap(staffMain, "payments-before-collect");
                record.PerformClick();
                await WaitAsync(async () => await State(orderId) == "completed", "The order did not complete after collecting.", 45);
                await Wait(() => ((string)Property(payments, "StatusMessage")!).Contains("Đã ghi nhận thu", StringComparison.Ordinal), "The page did not confirm the collection.");
                Snap(staffMain, "payments-collected");
                var receipts = (await Order(orderId)).GetProperty("receipts").EnumerateArray().ToList();
                if (receipts.Count != 1 || FlowText(receipts[0], "amount_vnd") != amount.ToString(CultureInfo.InvariantCulture) || amount != 630000) throw new InvalidOperationException(JsonSerializer.Serialize(new { amount, receipts }));
                return new { amount, status = (string)Property(payments, "StatusMessage")! };
            });

            // ADM-02-U-004: order staff cancels the spare pending order from its detail; the unit goes back.
            await Run("ADM-02-U-004", async () =>
            {
                async Task<int> Available() => (await customer.Get("api/catalogue?locale=vi")).GetProperty("products").EnumerateArray().SelectMany(p => p.GetProperty("variants").EnumerateArray()).Single(v => FlowText(v, "id") == variantId).GetProperty("available").GetInt32();
                var before = await Available();
                var detail = await OpenDetail(staffMain, spareId, "pending");
                await Press(detail, Action(detail, "cancel_order"), "cancel-dialog");
                await Wait(() => !detail.IsDisposed && (string?)Property(detail, "CurrentState") == "cancelled", "Detail did not show cancelled.");
                Snap(staffMain, "detail-cancelled");
                var after = await Available();
                if (await State(spareId) != "cancelled" || after != before + 1) throw new InvalidOperationException(JsonSerializer.Serialize(new { before, after }));
                if (Desc(detail).OfType<Button>().Any(b => b.Visible && b.Name is "confirm_order" or "cancel_order")) throw new InvalidOperationException("A cancelled order still offers confirm/cancel.");
                return new { spareNo, before, after };
            });

            // ADM-03-U-001: order staff finds the invoice by number: issued, paid, the right order and amount.
            await Run("ADM-03-U-001", async () =>
            {
                if (invoiceNo.Length == 0) throw new InvalidOperationException("No invoice from ADM-02-U-002.");
                var page = await Navigate(staffMain, "invoices", new InvoiceQuery { Lifecycle = "issued", QuickSearch = invoiceNo });
                await Wait(() => ((IEnumerable<InvoiceListItemDto>)Property(page, "Loaded")!).Any() && Idle(page), "Invoice search did not load.");
                var loaded = ((IEnumerable<InvoiceListItemDto>)Property(page, "Loaded")!).ToList();
                var hit = loaded.SingleOrDefault(i => i.Id.ToString() == invoiceId);
                if (loaded.Count != 1 || hit is null || hit.PaymentStatus != "paid" || decimal.Parse(hit.GrandTotalVnd, CultureInfo.InvariantCulture) != 630000m || hit.OrderId.ToString() != orderId) throw new InvalidOperationException(JsonSerializer.Serialize(loaded.Select(i => new { i.InvoiceNo, i.PaymentStatus, i.GrandTotalVnd })));
                if (!(bool)Property(page, "Stacked")!) await Wait(() => (Guid)Property(page, "ShownId")! == hit.Id, "The invoice did not open on the sheet.");
                Snap(staffMain, "invoice-found");
                return new { invoiceNo, hit.PaymentStatus, hit.GrandTotalVnd };
            });

            // ADM-11-U-001: order staff finds the customer by email; the profile shows the order.
            await Run("ADM-11-U-001", async () =>
            {
                var page = await Navigate(staffMain, "customers");
                var box = (TextBox)Property(Field<Control>(page, "search"), "Box")!;
                box.Text = email;
                await Wait(() => Idle(page) && ((IEnumerable)Property(page, "Rows")!).Cast<object>().Count() == 1 && (string)Property(((IEnumerable)Property(page, "Rows")!).Cast<object>().Single(), "Id")! == customerId, "Customer search did not narrow to the customer.");
                await Call(page, "FocusAsync", customerId);
                await Wait(() => (string)Property(page, "ShownId")! == customerId && !(bool)Property(page, "LoadingProfile")!, "Profile did not load.");
                await Settle();
                var row = ((IEnumerable)Property(page, "Rows")!).Cast<object>().Single();
                var events = ((IEnumerable)Property(page, "TimelineEvents")!).Cast<object>().Select(e => (string)Property(e, "Code")!).ToList();
                Snap(staffMain, "customer-profile");
                var orders = (int)Property(row, "Orders")!;
                if (orders < 1 || !events.Contains(orderNo)) throw new InvalidOperationException(JsonSerializer.Serialize(new { orders, events }));
                return new { email, orders, events };
            });

            // ADM-17-U-001: order staff's invoice statistics count this invoice and equal the same read.
            await Run("ADM-17-U-001", async () =>
            {
                // The first tab is the store over time; it reads the statistics for this year and the one before.
                var reports = await Navigate(staffMain, "reports");
                await Wait(() => Property(reports, "Current") is Control current && Field<InvoiceStatisticsResult?>(current, "result") is not null && !(bool)Property(Field<object>(current, "Status"), "IsBusy")!, "Statistics did not load.");
                var page = (Control)Property(reports, "Current")!;
                var result = Field<InvoiceStatisticsResult>(page, "result");
                var request = Field<object>(page, "loadedRequest");
                var again = await orderApi.PostAsync<InvoiceStatisticsResult>("api/admin/reports/invoices", request);
                var mine = result.InvoiceIds.Contains(Guid.Parse(invoiceId));
                Snap(staffMain, "reports-17");
                if (!mine || result.TotalVnd != again.TotalVnd || result.InvoiceIds.Count != again.InvoiceIds.Count) throw new InvalidOperationException(JsonSerializer.Serialize(new { mine, result.TotalVnd, again = again.TotalVnd, count = result.InvoiceIds.Count }));
                return new { result.TotalVnd, invoices = result.InvoiceIds.Count, mine };
            });

            // ADM-18-U-001: the warehouse's operational reports: stock only, the same rows as the read, no cost.
            await Run("ADM-18-U-001", async () =>
            {
                var page = await Navigate(warehouseMain, "operational_reports");
                var kinds = ((IEnumerable<string>)Property(page, "ReportKinds")!).ToList();
                await Wait(() => Property(page, "Loaded") is { } data && (string)Property(data, "Kind")! == "inventory" && Idle(page), "Stock report did not load.");
                var loaded = (IEnumerable<JsonElement>)Property(Property(page, "Loaded")!, "Rows")!;
                var rows = loaded.ToList();
                var read = (await warehouseApi.GetAsync<JsonElement>("api/admin/reports/operations?kind=inventory&q=")).GetProperty("rows").EnumerateArray().ToList();
                var costly = rows.Any(r => r.TryGetProperty("unit_cost_vnd", out _) || r.TryGetProperty("stock_value_vnd", out _));
                Snap(warehouseMain, "reports-18-warehouse");
                if (!kinds.SequenceEqual(["inventory"]) || rows.Count != read.Count || costly) throw new InvalidOperationException(JsonSerializer.Serialize(new { kinds, shown = rows.Count, read = read.Count, costly }));
                return new { kinds, rows = rows.Count };
            });
        }
        finally
        {
            foreach (var form in new[] { staffMain, warehouseMain, contentMain }) { try { form.Close(); } catch { } }
            foreach (var client in new[] { orderApi, warehouseApi, contentApi }) { try { await client.LogoutAsync(); } catch { } }
            foreach (var id in ids.Where(id => !flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id))) Flow(id, false, "Not reached.");
            // Keep entries other batches wrote; replace this batch's.
            var kept = new List<JsonElement>();
            if (File.Exists(flowsFile)) try { kept = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(flowsFile)) ?? []; } catch { kept = []; }
            var merged = kept.Where(e => !ids.Contains(FlowText(e, "id"))).Cast<object>().Concat(flows).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(flowsFile)!);
            File.WriteAllText(flowsFile, JsonSerializer.Serialize(merged, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
