using System.Collections;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text.Json;
using BotZone.Admin.WinForms;

// Business-flow suite, batch 3 (admin goods and purchasing), layer U. Like --flows-sales this mode WRITES: it drives
// the real WinForms pages as the owner, warehouse staff and content staff on the e2e clone only, and merges its
// entries into test-results/business-flows/ux-flows.json. Every product it touches is its own hidden draft product,
// every category it creates is hidden, so the storefront and the other flows see nothing of it.
internal sealed partial class Harness
{
    private async Task FlowGoodsChecks(ApiClient owner, Form ownerMain)
    {
        string Url() => Environment.GetEnvironmentVariable("BOTZONE_API_URL") ?? "http://127.0.0.1:5080";
        string Password() => Environment.GetEnvironmentVariable("BOTZONE_SMOKE_PASSWORD") ?? "BotZoneDemo!2026";
        var root = Environment.GetEnvironmentVariable("BOTZONE_REPO_ROOT") ?? Directory.GetCurrentDirectory();
        var env = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, ".tmp", "e2e", "env.json")).TrimStart('﻿')).RootElement;
        var webUrl = env.GetProperty("webUrl").GetString()!;
        if (env.GetProperty("database").GetString() != "botzone_baseline_test_e2e" || new Uri(Url()).Port != new Uri(env.GetProperty("apiUrl").GetString()!).Port || new[] { 5080, 3000 }.Contains(new Uri(webUrl).Port))
            throw new InvalidOperationException("--flows-goods runs only against the e2e clone started by tests/business-flows/env/start-env.ps1.");
        var flowsFile = Path.GetFullPath(Environment.GetEnvironmentVariable("BOTZONE_FLOWS_JSON") ?? Path.Combine(root, "test-results", "business-flows", "ux-flows.json"));
        var ids = new[] { "ADM-05-U-001", "ADM-05-U-002", "ADM-06-U-001", "ADM-06-U-002", "ADM-06-U-003", "ADM-08-U-001", "ADM-08-U-002", "ADM-09-U-001", "ADM-09-U-002", "ADM-09-U-003", "ADM-09-U-004", "ADM-07-U-001", "ADM-10-U-001", "ADM-10-U-002", "ADM-10-U-003" };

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
        // The generic command dialog has no Name; the purchase and count forms do.
        bool Is(Form f, string name) => f.Name == name || f.GetType().Name == name;
        // A dialog left open by a failed step is modal over its window and would block every later step there.
        // Closing with typed input asks "Bỏ …?" in a message box; clearing the dirty flag is answering Yes.
        void Discard(Form f) { try { f.GetType().GetField("dirty", Instance)?.SetValue(f, false); f.Close(); } catch { } }
        async Task CloseDialogs() { foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f.Visible && new[] { "NativeCommandForm", "purchaseCreateForm", "purchaseReceiveForm", "stockCountForm" }.Any(n => Is(f, n))).ToList()) Discard(f); await Settle(); }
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
        async Task<JsonElement> One(string module, string q, Func<JsonElement, bool> pick) => (await Rows(owner, module, q)).Where(pick).ToList() is { Count: 1 } one ? one[0] : throw new InvalidOperationException($"Not exactly one {module} row for {q}.");
        async Task<JsonElement> Lot(string id) => await One("inventory", id, r => FlowText(r, "id") == id);
        async Task<JsonElement> Adjustment(string id) => await One("stock_adjustments", id, r => FlowText(r, "id") == id);
        async Task<JsonElement> Purchase(string code) => await One("purchases", code, r => FlowText(r, "code") == code);
        // Notices of a page or a form that are showing, e.g. the reason a button is locked.
        List<string> Notices(Control parent) => Desc(parent).Where(c => c.GetType().Name == "Notice" && c.Visible && c.Text.Length > 0).Select(c => c.Text).ToList();
        // Opens a dialog the page shows with ShowDialogAsync and waits until it is on screen.
        async Task<Form> Opened(Button button, string name)
        {
            await Wait(() => button.Visible && button.Enabled, button.Name + " is not available.");
            button.PerformClick();
            await Wait(() => Application.OpenForms.Cast<Form>().Any(f => Is(f, name) && f.Visible), button.Name + " did not open " + name + ".");
            await Settle();
            return Application.OpenForms.Cast<Form>().Single(f => Is(f, name) && f.Visible);
        }
        object? Choose(ComboBox box, string value) { foreach (var item in box.Items) if ((string?)Property(item, "Value") == value) { box.SelectedItem = item; return item; } throw new InvalidOperationException("No choice " + value + " in " + box.Name); }

        // ── Fixtures, through the API: two hidden draft accessories, an older lot of 5 for the first ──
        var tag = DateTime.UtcNow.ToString("MMddHHmmss", CultureInfo.InvariantCulture);
        using var warehouseApi = new ApiClient(Url()); var warehouseActor = await warehouseApi.LoginAsync("warehouse@botzone.local", Password());
        using var contentApi = new ApiClient(Url()); var contentActor = await contentApi.LoginAsync("content@botzone.local", Password());
        var accessories = FlowText((await Rows(owner, "categories", "ACCESSORIES")).Single(r => FlowText(r, "code") == "ACCESSORIES"), "id");
        var demoSupplier = FlowText((await Rows(owner, "suppliers", "DEMO-SUPPLIER")).Single(r => FlowText(r, "code") == "DEMO-SUPPLIER"), "id");
        async Task<(string ProductId, string VariantId, string Sku, string ModelCode)> NewProduct(string suffix)
        {
            var code = "E2EU" + tag + suffix;
            var product = await owner.CommandAsync("create_product", new { categoryId = accessories, modelCode = code, slug = "e2e-u-" + tag + "-" + suffix.ToLowerInvariant(), nameVi = "Phụ kiện UI " + tag + suffix, nameEn = "E2E UI accessory " + tag + suffix, sourceUrl = "https://example.com/e2e/u" + tag }, Key());
            var variant = await owner.CommandAsync("create_variant", new { productId = FlowText(product, "id"), sku = "E2E-U-" + tag + suffix, options = new { color = "Đen" }, priceVnd = "990000", trackingMode = "quantity", standardWarrantyMonths = 12, careFeeVnd = "" }, Key());
            return (FlowText(product, "id"), FlowText(variant, "id"), FlowText(variant, "sku"), code);
        }
        async Task<(string Id, string Code, string LineId)> Draft(string variantId, int quantity, string supplier)
        {
            var made = await warehouseApi.CommandAsync("create_purchase", new { supplierId = supplier, items = new[] { new { variantId, quantity, unitCostVnd = "500000" } } }, Key());
            var row = await Purchase(FlowText(made, "code"));
            return (FlowText(made, "purchaseId"), FlowText(made, "code"), FlowText(row.GetProperty("lines").EnumerateArray().Single(), "id"));
        }
        var one = await NewProduct("A");
        var two = await NewProduct("B");
        var older = await Draft(one.VariantId, 5, demoSupplier);
        await owner.CommandAsync("approve_purchase", new { purchaseId = older.Id }, Key());
        var olderLot = (await warehouseApi.CommandAsync("receive_goods", new { purchaseId = older.Id, items = new[] { new { purchaseOrderItemId = older.LineId, quantity = 5 } } }, Key())).GetProperty("lotIds")[0].GetString()!;
        checks.Add(new { name = "flow-goods-fixtures", pass = true, data = new { one = new { one.ProductId, one.VariantId, one.Sku }, two = new { two.ProductId, two.VariantId, two.Sku }, olderLot } });

        var warehouseMain = (Form)Create("MainForm", warehouseApi, warehouseActor, false); warehouseMain.Show(); Fit(warehouseMain, true);
        var contentMain = (Form)Create("MainForm", contentApi, contentActor, false); contentMain.Show(); Fit(contentMain, true);
        string categoryId = "", supplierCode = "", supplierName = "", supplierId = "", purchaseId = "", purchaseCode = "", newLot = "", countId = "", shortId = "";
        try
        {
            // ADM-05-U-001: the owner adds a category from the page, hidden from the web; the page and the server have it.
            await Run("ADM-05-U-001", async () =>
            {
                var page = await Navigate(ownerMain, "categories");
                ((Button)Property(page, "CreateButton")!).PerformClick();
                await Wait(() => Property(page, "Editing") is { } d && (bool)Property(d, "IsNew")!, "The new category editor did not open.");
                var editor = Property(page, "Editor")!;
                ((TextBox)Property(editor, "CodeBox")!).Text = "e2eu" + tag;
                ((TextBox)Property(editor, "NameViBox")!).Text = "Nhóm UI " + tag;
                ((TextBox)Property(editor, "NameEnBox")!).Text = "UI group " + tag;
                page.GetType().GetMethod("Pick", Instance)!.Invoke(page, [false]);
                var save = (Button)Property(editor, "SaveButton")!;
                await Wait(() => save.Enabled, "Save stayed locked: " + Property(editor, "GateText"));
                Snap(ownerMain, "categories-new");
                save.PerformClick();
                await Wait(() => Property(page, "Editing") is null && Message(page).StartsWith("Đã tạo nhóm", StringComparison.Ordinal), "The page did not say the category was created: " + Message(page));
                var row = (await Rows(owner, "categories", "E2EU" + tag)).Single(r => FlowText(r, "code") == "E2EU" + tag);
                categoryId = FlowText(row, "id");
                var listed = ((IEnumerable)Property(page, "Categories")!).Cast<object>().Any(c => (string)Property(c, "Id")! == categoryId);
                Snap(ownerMain, "categories-created");
                if (!listed || !FlowText(row, "active").Equals("false", StringComparison.OrdinalIgnoreCase) || FlowText(row, "slug") != "e2eu" + tag || FlowText(row, "name_vi") != "Nhóm UI " + tag)
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { listed, row = row.ToString() }));
                return new { code = FlowText(row, "code"), slug = FlowText(row, "slug"), active = FlowText(row, "active"), status = Message(page) };
            });

            // ADM-05-U-002: the owner renames it in the editor; same id, new name on the server.
            await Run("ADM-05-U-002", async () =>
            {
                if (categoryId.Length == 0) throw new InvalidOperationException("No category from ADM-05-U-001.");
                var page = await Navigate(ownerMain, "categories");
                await Call(page, "FocusAsync", categoryId);
                await Wait(() => Property(page, "Editing") is { } d && (string)Property(d, "Id")! == categoryId, "The category did not open in the editor.");
                var editor = Property(page, "Editor")!;
                ((TextBox)Property(editor, "NameViBox")!).Text = "Nhóm UI đổi tên " + tag;
                var save = (Button)Property(editor, "SaveButton")!;
                await Wait(() => save.Enabled, "Save stayed locked: " + Property(editor, "GateText"));
                save.PerformClick();
                await Wait(() => Property(page, "Editing") is null && Message(page).StartsWith("Đã lưu nhóm", StringComparison.Ordinal), "The page did not say the category was saved: " + Message(page));
                var rows = (await Rows(owner, "categories", "E2EU" + tag)).Where(r => FlowText(r, "code") == "E2EU" + tag).ToList();
                Snap(ownerMain, "categories-renamed");
                if (rows.Count != 1 || FlowText(rows[0], "id") != categoryId || FlowText(rows[0], "name_vi") != "Nhóm UI đổi tên " + tag) throw new InvalidOperationException(JsonSerializer.Serialize(rows.Select(r => r.ToString())));
                return new { id = categoryId, name = FlowText(rows[0], "name_vi"), status = Message(page) };
            });

            async Task<(Control Page, Button Price)> ProductPage(Form main, string productId)
            {
                var page = await Navigate(main, "catalogue");
                await Call(page, "FocusAsync", productId);
                await Wait(() => Property(page, "Shown") is { } p && (string)Property(p, "Id")! == productId, "The product did not open.");
                return (page, Field<Button>(page, "price"));
            }
            async Task<Form> PriceForm(Control page, Button price, string variantId)
            {
                var versions = Field<object>(page, "pVersions");
                versions.GetType().GetMethod("SelectKey", Instance, [typeof(string)])!.Invoke(versions, [variantId]);
                await Wait(() => (string?)Property(page, "SelectedVersionId") == variantId, "The version did not select.");
                return await Opened(price, "NativeCommandForm");
            }
            async Task<JsonElement> Version(string modelCode, string variantId) => (await Rows(owner, "products", modelCode)).SelectMany(p => p.GetProperty("variants").EnumerateArray()).Single(v => FlowText(v, "id") == variantId);
            void Fill(Form dialog, string key, string value) { var input = Field<Dictionary<string, Control>>(dialog, "inputs")[key]; if (input is NumericUpDown n) n.Value = decimal.Parse(value, CultureInfo.InvariantCulture); else input.Text = value; }

            // ADM-06-U-001: the owner changes the price in "Sửa giá / mở bán"; Care left empty stays "no Care".
            await Run("ADM-06-U-001", async () =>
            {
                var (page, price) = await ProductPage(ownerMain, one.ProductId);
                var dialog = await PriceForm(page, price, one.VariantId);
                Fill(dialog, "priceVnd", "1234000");
                Snap(dialog, "product-price-dialog");
                Field<Button>(dialog, "submit").PerformClick();
                await Wait(() => dialog.IsDisposed || !dialog.Visible || !Field<bool>(dialog, "submitting") && ((string)Property(dialog, "SubmissionStatus")!).Trim().Length > 0, "The price dialog did not finish.", 45);
                if (!dialog.IsDisposed && dialog.Visible) { var why = (string)Property(dialog, "SubmissionStatus")!; Discard(dialog); throw new InvalidOperationException("Price not saved: " + why); }
                var v = await Version(one.ModelCode, one.VariantId);
                await Wait(() => Message(page).Contains("đã cập nhật " + one.Sku, StringComparison.Ordinal), "The page did not say the version was updated: " + Message(page));
                Snap(ownerMain, "product-price-saved");
                if (FlowText(v, "priceVnd") != "1234000" || FlowText(v, "careFeeVnd").Length > 0) throw new InvalidOperationException(v.ToString());
                return new { price = FlowText(v, "priceVnd"), care = FlowText(v, "careFeeVnd"), status = Message(page) };
            });

            // ADM-06-U-003 (D138): Care with a 0-month standard warranty is stopped in the form, before anything is sent.
            await Run("ADM-06-U-003", async () =>
            {
                var (page, price) = await ProductPage(ownerMain, one.ProductId);
                var dialog = await PriceForm(page, price, one.VariantId);
                Fill(dialog, "careFeeVnd", "200000");
                Fill(dialog, "standardWarrantyMonths", "0");
                Field<Button>(dialog, "submit").PerformClick();
                await Wait(() => dialog.IsDisposed || !dialog.Visible || !Field<bool>(dialog, "submitting") && ((string)Property(dialog, "SubmissionStatus")!).Trim().Length > 0, "The dialog did not answer.", 45);
                if (dialog.IsDisposed || !dialog.Visible) throw new InvalidOperationException("The dialog saved Care with a 0-month warranty.");
                var status = (string)Property(dialog, "SubmissionStatus")!;
                var hint = Field<Dictionary<string, Label>>(dialog, "fieldErrors").TryGetValue("standardWarrantyMonths", out var label) ? label.Text.Trim() : "";
                Snap(dialog, "product-care-zero-months");
                Discard(dialog);
                await Wait(() => !Application.OpenForms.Cast<Form>().Any(f => Is(f, "NativeCommandForm") && f.Visible), "The dialog did not close.");
                var v = await Version(one.ModelCode, one.VariantId);
                if (!hint.StartsWith("Care cần thời hạn bảo hành tiêu chuẩn", StringComparison.Ordinal) || !status.StartsWith("Kiểm tra các trường", StringComparison.Ordinal) || FlowText(v, "careFeeVnd").Length > 0 || FlowText(v, "standardWarrantyMonths") != "12")
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { status, hint, care = FlowText(v, "careFeeVnd"), months = FlowText(v, "standardWarrantyMonths") }));
                return new { hint, status };
            });

            // ADM-06-U-002: content staff opens the English text, writes the description and saves a draft.
            await Run("ADM-06-U-002", async () =>
            {
                var viBefore = (await Rows(owner, "products", one.ModelCode)).Single(r => FlowText(r, "id") == one.ProductId).GetProperty("vi").ToString();
                var page = await Navigate(contentMain, "catalogue");
                await Call(page, "FocusAsync", one.ProductId);
                await Wait(() => Property(page, "Shown") is { } p && (string)Property(p, "Id")! == one.ProductId, "The product did not open for content staff.");
                Field<object>(page, "langTabs").GetType().GetMethod("Select", Instance, [typeof(string), typeof(bool)])!.Invoke(Field<object>(page, "langTabs"), ["en", true]);
                await Wait(() => (string)Property(page, "Locale")! == "en", "The English tab did not open.");
                await Settle();
                Field<TextBox>(page, "eDescription").Text = "English description written from the WinForms page " + tag + ".";
                Field<TextBox>(page, "eSeo").Text = "E2E UI accessory " + tag + "A | BotZone";
                var save = Field<Button>(page, "save");
                await Wait(() => save.Visible && save.Enabled, "Lưu nháp is not available.");
                Snap(contentMain, "product-content-en");
                save.PerformClick();
                await Wait(() => Message(page).Contains("Đã lưu nháp nội dung", StringComparison.Ordinal), "The page did not say the draft was saved: " + Message(page));
                var row = (await Rows(owner, "products", one.ModelCode)).Single(r => FlowText(r, "id") == one.ProductId);
                var en = row.GetProperty("en"); var vi = row.GetProperty("vi");
                Snap(contentMain, "product-content-saved");
                if (FlowText(en, "description") != "English description written from the WinForms page " + tag + "." || FlowText(en, "status") != "draft" || vi.ToString() != viBefore)
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { en = en.ToString(), vi = vi.ToString() }));
                return new { en = FlowText(en, "status"), status = Message(page) };
            });

            // ADM-08-U-001: warehouse staff adds a supplier typing the code in lower case; the server keeps it upper case.
            await Run("ADM-08-U-001", async () =>
            {
                var page = await Navigate(warehouseMain, "suppliers");
                ((Button)Property(page, "CreateButton")!).PerformClick();
                await Wait(() => Property(page, "Editing") is { } d && (bool)Property(d, "IsNew")!, "The new supplier editor did not open.");
                var editor = Property(page, "Editor")!;
                supplierName = "Nhà cung cấp UI " + tag;
                ((TextBox)Property(editor, "CodeBox")!).Text = "e2e-u-" + tag;
                ((TextBox)Property(editor, "NameBox")!).Text = supplierName;
                ((TextBox)Property(editor, "ContactBox")!).Text = "ui-" + tag + "@example.com\r\n0901234567";
                var save = (Button)Property(editor, "SaveButton")!;
                await Wait(() => save.Enabled, "Save stayed locked: " + Property(editor, "GateText"));
                Snap(warehouseMain, "supplier-new");
                save.PerformClick();
                await Wait(() => Property(page, "Editing") is null && Message(page).StartsWith("Đã thêm nhà cung cấp", StringComparison.Ordinal), "The page did not say the supplier was added: " + Message(page));
                supplierCode = "E2E-U-" + tag;
                var rows = (await Rows(owner, "suppliers", supplierCode)).Where(r => FlowText(r, "name") == supplierName).ToList();
                Snap(warehouseMain, "supplier-saved");
                if (rows.Count != 1 || FlowText(rows[0], "code") != supplierCode) throw new InvalidOperationException(JsonSerializer.Serialize(new { rows = rows.Select(r => r.ToString()), status = Message(page) }));
                supplierId = FlowText(rows[0], "id");
                return new { code = FlowText(rows[0], "code"), status = Message(page) };
            });

            // ADM-08-U-002: the same code again is stopped on the page, naming the supplier that holds it; nothing is sent.
            await Run("ADM-08-U-002", async () =>
            {
                if (supplierId.Length == 0) throw new InvalidOperationException("No supplier from ADM-08-U-001.");
                var page = await Navigate(warehouseMain, "suppliers");
                ((Button)Property(page, "CreateButton")!).PerformClick();
                await Wait(() => Property(page, "Editing") is { } d && (bool)Property(d, "IsNew")!, "The new supplier editor did not open.");
                var editor = Property(page, "Editor")!;
                ((TextBox)Property(editor, "CodeBox")!).Text = supplierCode.ToLowerInvariant();
                ((TextBox)Property(editor, "NameBox")!).Text = "Bản sao " + tag;
                await Settle();
                var save = (Button)Property(editor, "SaveButton")!;
                var hint = (string)Property(editor, "CodeHint")!;
                Snap(warehouseMain, "supplier-duplicate");
                save.PerformClick();
                await Settle();
                page.GetType().GetMethod("Cancel", Instance)!.Invoke(page, null);
                var rows = (await Rows(owner, "suppliers", supplierCode)).Where(r => FlowText(r, "code") == supplierCode).ToList();
                var copies = (await Rows(owner, "suppliers", "Bản sao " + tag)).Count;
                if (save.Enabled || !hint.Contains(supplierName, StringComparison.Ordinal) || rows.Count != 1 || copies != 0) throw new InvalidOperationException(JsonSerializer.Serialize(new { enabled = save.Enabled, hint, rows = rows.Count, copies }));
                return new { hint };
            });

            // ADM-09-U-001: warehouse staff drafts a purchase of 3 from the new supplier.
            await Run("ADM-09-U-001", async () =>
            {
                var page = await Navigate(warehouseMain, "purchases");
                var form = await Opened(Field<Button>(page, "create"), "purchaseCreateForm");
                Choose(Field<ComboBox>(form, "supplier"), supplierId.Length > 0 ? supplierId : demoSupplier);
                var found = ((IEnumerable)form.GetType().GetMethod("Find", Instance)!.Invoke(form, [one.Sku])!).Cast<object>().ToList();
                if (found.Count != 1) throw new InvalidOperationException("Search for the SKU listed " + found.Count);
                form.GetType().GetMethod("Add", Instance)!.Invoke(form, [found[0]]);
                form.GetType().GetMethod("Type", Instance)!.Invoke(form, [one.VariantId, "3", "450000"]);
                var submit = Field<Button>(form, "submit");
                await Wait(() => submit.Enabled, "Create stayed locked: " + Property(form, "Message"));
                Snap(form, "purchase-create");
                submit.PerformClick();
                await Wait(() => form.IsDisposed || !form.Visible, "The purchase form did not close: " + (form.IsDisposed ? "" : Property(form, "Message")), 45);
                purchaseId = (string)Property(form, "PurchaseId")!; purchaseCode = (string)Property(form, "Code")!;
                await Wait(() => Idle(page) && Property(page, "Shown") is { } s && (string)Property(s, "Id")! == purchaseId, "The new purchase was not shown.");
                var row = await Purchase(purchaseCode);
                var lines = row.GetProperty("lines").EnumerateArray().ToList();
                Snap(warehouseMain, "purchase-drafted");
                if (FlowText(row, "status") != "draft" || lines.Count != 1 || FlowText(lines[0], "variantId") != one.VariantId || FlowText(lines[0], "ordered") != "3" || supplierId.Length > 0 && FlowText(row, "supplier_id") is { Length: > 0 } s2 && s2 != supplierId)
                    throw new InvalidOperationException(row.ToString());
                return new { purchaseCode, status = FlowText(row, "status"), ordered = FlowText(lines[0], "ordered") };
            });

            // ADM-09-U-002: the owner opens it and approves.
            await Run("ADM-09-U-002", async () =>
            {
                if (purchaseId.Length == 0) throw new InvalidOperationException("No purchase from ADM-09-U-001.");
                var page = await Navigate(ownerMain, "purchases");
                await Show(page, purchaseId);
                var approve = Field<Button>(page, "approve");
                await Wait(() => approve.Visible && approve.Enabled, "Approve is not available.");
                Snap(ownerMain, "purchase-before-approve");
                approve.PerformClick();
                await WaitAsync(async () => FlowText(await Purchase(purchaseCode), "status") == "approved", "The purchase did not become approved.");
                var row = await Purchase(purchaseCode);
                Snap(ownerMain, "purchase-approved");
                if (FlowText(row, "approved_by_role") is { Length: > 0 } role && role != "owner") throw new InvalidOperationException(row.ToString());
                return new { status = FlowText(row, "status"), by = FlowText(row, "approved_by") };
            });

            // ADM-09-U-003: warehouse staff receives 2 of 3; the order is part received, a lot of 2 appears, 1 is left.
            await Run("ADM-09-U-003", async () =>
            {
                if (purchaseId.Length == 0) throw new InvalidOperationException("No purchase from ADM-09-U-001.");
                var page = await Navigate(warehouseMain, "purchases");
                await Show(page, purchaseId);
                var form = await Opened(Field<Button>(page, "receive"), "purchaseReceiveForm");
                var line = FlowText((await Purchase(purchaseCode)).GetProperty("lines").EnumerateArray().Single(), "id");
                form.GetType().GetMethod("Type", Instance)!.Invoke(form, [line, "2"]);
                var submit = Field<Button>(form, "submit");
                await Wait(() => submit.Enabled, "Receive stayed locked: " + Property(form, "Message"));
                Snap(form, "purchase-receive");
                submit.PerformClick();
                await Wait(() => form.IsDisposed || !form.Visible, "The receipt form did not close.", 45);
                var row = await Purchase(purchaseCode);
                var item = row.GetProperty("lines").EnumerateArray().Single();
                var lots = (await Rows(owner, "inventory", one.Sku)).Where(r => FlowText(r, "variant_id") == one.VariantId && FlowText(r, "id") != olderLot).ToList();
                await Wait(() => Message(page).StartsWith("Đã nhận 2 sản phẩm", StringComparison.Ordinal), "The page did not say 2 were received: " + Message(page));
                Snap(warehouseMain, "purchase-part-received");
                if (FlowText(row, "status") != "part_received" || FlowText(item, "remaining") != "1" || lots.Count != 1 || FlowText(lots[0], "qty_on_hand") != "2")
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { status = FlowText(row, "status"), remaining = FlowText(item, "remaining"), lots = lots.Select(l => l.ToString()) }));
                newLot = FlowText(lots[0], "id");
                return new { status = FlowText(row, "status"), remaining = 1, lot = newLot, message = Message(page) };
            });

            // ADM-09-U-004 (D141): a draft whose SKU was stopped after drafting cannot be approved, and the page says why.
            await Run("ADM-09-U-004", async () =>
            {
                var draft = await Draft(two.VariantId, 2, demoSupplier);
                await owner.CommandAsync("update_variant", new { variantId = two.VariantId, priceVnd = "990000", active = false, careFeeVnd = "", standardWarrantyMonths = 12 }, Key());
                var page = await Navigate(ownerMain, "purchases");
                await Show(page, draft.Id);
                var approve = Field<Button>(page, "approve");
                var card = page.GetType().GetMethod("Card", Instance)!.Invoke(page, [Property(page, "Shown")])!;
                var pill = (string)Property(card, "Pill")!;
                var notices = Notices(page);
                Snap(ownerMain, "purchase-stopped-sku");
                var status = FlowText(await Purchase(draft.Code), "status");
                if (approve.Enabled || pill != "Có SKU ngừng bán" || !notices.Any(n => n.Contains("SKU đã ngừng bán", StringComparison.Ordinal) && n.Contains(two.Sku, StringComparison.Ordinal)) || status != "draft")
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { enabled = approve.Enabled, pill, notices, status }));
                return new { pill, notice = notices.First(n => n.Contains("SKU đã ngừng bán", StringComparison.Ordinal)) };
            });

            // ADM-07-U-001: warehouse staff picks the OLDER lot of the SKU and asks for −1; the request is on that lot.
            await Run("ADM-07-U-001", async () =>
            {
                var page = await Navigate(warehouseMain, "inventory");
                page.GetType().GetMethod("Reveal", Instance)!.Invoke(page, [one.VariantId, "all", olderLot]);
                await Settle();
                if (Property(page, "Lot") is not { } chosen || (string)Property(chosen, "Id")! != olderLot) throw new InvalidOperationException("The older lot is not selected.");
                var form = await Opened(Field<Button>(page, "dPrimary"), "stockCountForm");
                Field<TextBox>(form, "number").Text = "4";
                Field<TextBox>(form, "reason").Text = "Đếm thấy thiếu 1 cái (UI " + tag + ")";
                var submit = Field<Button>(form, "submit");
                await Wait(() => submit.Enabled, "Send stayed locked.");
                Snap(form, "stock-count-request");
                submit.PerformClick();
                await Wait(() => form.IsDisposed || !form.Visible, "The count form did not close.", 45);
                var requests = (await Rows(owner, "stock_adjustments", olderLot)).Where(r => FlowText(r, "lot_id") == olderLot && FlowText(r, "status") == "requested").ToList();
                var elsewhere = newLot.Length > 0 ? (await Rows(owner, "stock_adjustments", newLot)).Count(r => FlowText(r, "lot_id") == newLot) : 0;
                var lot = await Lot(olderLot);
                Snap(warehouseMain, "stock-count-sent");
                if (requests.Count != 1 || FlowText(requests[0], "quantity_delta") != "-1" || elsewhere != 0 || FlowText(lot, "qty_on_hand") != "5")
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { requests = requests.Select(r => r.ToString()), elsewhere, onHand = FlowText(lot, "qty_on_hand") }));
                countId = FlowText(requests[0], "id");
                return new { lot = olderLot, delta = -1, onHand = 5, message = Message(page) };
            });

            async Task<(Control Page, Button Approve, Button Reject, TextBox Note)> CountPage(string id)
            {
                var page = await Navigate(ownerMain, "stock_adjustments");
                await Show(page, id);
                return (page, Field<Button>(page, "approve"), Field<Button>(page, "reject"), Field<TextBox>(page, "pNote"));
            }

            // ADM-10-U-001: the owner sees "lô từ 5 thành 4", approves with a note; the lot goes to 4.
            await Run("ADM-10-U-001", async () =>
            {
                if (countId.Length == 0) throw new InvalidOperationException("No request from ADM-07-U-001.");
                var (page, approve, _, note) = await CountPage(countId);
                var effect = approve.AccessibleDescription ?? "";
                note.Text = "Đã đối chiếu số đếm, đồng ý điều chỉnh.";
                await Wait(() => approve.Enabled, "Approve is locked: " + effect);
                Snap(ownerMain, "count-before-approve");
                approve.PerformClick();
                await WaitAsync(async () => FlowText(await Adjustment(countId), "status") == "approved", "The request did not become approved.");
                var lot = await Lot(olderLot);
                Snap(ownerMain, "count-approved");
                if (!effect.Contains("lô từ 5 thành 4", StringComparison.Ordinal) || FlowText(lot, "qty_on_hand") != "4") throw new InvalidOperationException(JsonSerializer.Serialize(new { effect, onHand = FlowText(lot, "qty_on_hand") }));
                return new { effect, onHand = 4 };
            });

            // ADM-10-U-002 (BUG-008, D139): a request for more than the lot holds, no order holding any: approve locked,
            // and the page says the lot is short, not that orders hold stock, with no negative figure.
            await Run("ADM-10-U-002", async () =>
            {
                if (newLot.Length == 0) throw new InvalidOperationException("No lot from ADM-09-U-003.");
                shortId = FlowText(await warehouseApi.CommandAsync("request_stock_adjustment", new { lotId = newLot, quantityDelta = -3, reason = "Đếm thử trừ quá số trong lô (UI " + tag + ")" }, Key()), "adjustmentId");
                var (page, approve, _, note) = await CountPage(shortId);
                note.Text = "Đã đối chiếu số đếm, đồng ý điều chỉnh.";
                await Settle();
                var card = page.GetType().GetMethod("Card", Instance)!.Invoke(page, [Property(page, "Shown")])!;
                var pill = (string)Property(card, "Pill")!;
                var reason = approve.AccessibleDescription ?? "";
                var notices = Notices(page);
                Snap(ownerMain, "count-short");
                var words = string.Join(" | ", notices.Append(reason).Append(pill));
                if (approve.Enabled || pill != "Lô không đủ hàng" || !reason.Contains("lô chỉ còn 2, không trừ được 3", StringComparison.Ordinal) || words.Contains("giữ cho đơn", StringComparison.Ordinal) || words.Contains("-1", StringComparison.Ordinal) || words.Contains("−1", StringComparison.Ordinal))
                    throw new InvalidOperationException(JsonSerializer.Serialize(new { enabled = approve.Enabled, pill, reason, notices }));
                return new { pill, reason };
            });

            // ADM-10-U-003: the owner rejects it with a note; the lot keeps 2.
            await Run("ADM-10-U-003", async () =>
            {
                if (shortId.Length == 0) throw new InvalidOperationException("No request from ADM-10-U-002.");
                var (page, _, reject, note) = await CountPage(shortId);
                note.Text = "Chưa khớp, cần kho đếm lại lô này.";
                await Wait(() => reject.Visible && reject.Enabled, "Reject is not available.");
                reject.PerformClick();
                await WaitAsync(async () => FlowText(await Adjustment(shortId), "status") == "rejected", "The request did not become rejected.");
                var row = await Adjustment(shortId);
                var lot = await Lot(newLot);
                Snap(ownerMain, "count-rejected");
                if (FlowText(lot, "qty_on_hand") != "2") throw new InvalidOperationException(JsonSerializer.Serialize(new { row = row.ToString(), onHand = FlowText(lot, "qty_on_hand") }));
                return new { status = FlowText(row, "status"), onHand = 2 };
            });
        }
        finally
        {
            await CloseDialogs();
            foreach (var form in new[] { warehouseMain, contentMain }) { try { form.Close(); } catch { } }
            foreach (var client in new[] { warehouseApi, contentApi }) { try { await client.LogoutAsync(); } catch { } }
            foreach (var id in ids.Where(id => !flows.Any(f => (string)f.GetType().GetProperty("id")!.GetValue(f)! == id))) Flow(id, false, "Not reached.");
            var kept = new List<JsonElement>();
            if (File.Exists(flowsFile)) try { kept = JsonSerializer.Deserialize<List<JsonElement>>(File.ReadAllText(flowsFile)) ?? []; } catch { kept = []; }
            var merged = kept.Where(e => !ids.Contains(FlowText(e, "id"))).Cast<object>().Concat(flows).ToList();
            Directory.CreateDirectory(Path.GetDirectoryName(flowsFile)!);
            File.WriteAllText(flowsFile, JsonSerializer.Serialize(merged, new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
