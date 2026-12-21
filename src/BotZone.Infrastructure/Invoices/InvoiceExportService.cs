using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BotZone.Contracts;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MigraDoc.DocumentObjectModel;
using MigraDoc.DocumentObjectModel.Tables;
using MigraDoc.Rendering;
using PdfSharp.Fonts;

namespace BotZone.Infrastructure.Invoices;

internal sealed record InvoiceExportDataset(string Kind,InvoiceQuery Query,DateTimeOffset ReadAt,long RowCount,string TotalVnd,
    List<InvoiceListItemDto> Invoices,List<InvoiceDetailItemDto> Items,InvoiceDetailDto? Detail,InvoiceStatisticsResult? Statistics,string Locale);
internal sealed record ExportFileEntry(string Filename,long Bytes,string Checksum,string ContentType);
internal sealed record ExportFileManifest(Dictionary<string,ExportFileEntry> Files,List<Guid> InvoiceIds,string DatasetChecksum,string Kind,string Locale);

// SQL interpolation here joins only static SQL, validated predicate/sort
// fragments and generated parameter names. Request JSON, manifests, actor IDs,
// amounts and file IDs are Npgsql parameters, never literal SQL values.
#pragma warning disable EF1002
public sealed class InvoiceExportService(InvoiceQueryService queries,IConfiguration configuration)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web){AllowOutOfOrderMetadataProperties=true};
    private static readonly CultureInfo Vi=CultureInfo.GetCultureInfo("vi-VN");
    private static readonly CultureInfo En=CultureInfo.GetCultureInfo("en-GB");
    private readonly string _root=Path.GetFullPath(configuration["BOTZONE_ROOT"] ?? Environment.GetEnvironmentVariable("BOTZONE_ROOT") ?? Directory.GetCurrentDirectory());
    private string ExportDirectory => Path.Combine(Path.GetFullPath(configuration["UPLOAD_DIR"] ?? "uploads",_root),"export-private");
    private string FontPath => Path.GetFullPath(configuration["PDF_FONT_PATH"] ?? "public/fonts/NotoSans-Regular.ttf",_root);
    private static string Hash(byte[] value)=>Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
    private static string SumMoney(IEnumerable<string> values)=>InvoiceQueryService.SumMoney(values);
    private static string ContentType(string format)=>format=="xlsx" ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "application/pdf";

    public async Task<InvoiceExportResult> CreateAsync(ExportRequest request,Actor actor,CancellationToken cancellationToken=default)
    {
        Validate(request,actor);
        var data=await queries.Snapshot(()=>Materialize(request,actor,cancellationToken),cancellationToken);
        if(!long.TryParse(data.TotalVnd,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _))
            throw new BusinessException("EXPORT_LIMIT","Tổng lượt xuất vượt miền BIGINT. Hãy thu hẹp điều kiện; dữ liệu chưa bị làm tròn.");
        var exportId=Guid.NewGuid();var expiresAt=DateTimeOffset.UtcNow.AddHours(24);
        var insert=new SqlParameters();var id=insert.Add(exportId);var user=insert.Add(actor.Id);var json=insert.Add(JsonSerializer.Serialize(request,Json));
        var readAt=insert.Add(data.ReadAt);var count=insert.Add(checked((int)data.RowCount));var amount=insert.Add(data.TotalVnd);var expiry=insert.Add(expiresAt);var role=insert.Add(actor.Role);
        await queries.Db.Database.ExecuteSqlRawAsync($"INSERT INTO invoice_exports(id,requested_by_user_id,query_json,read_at,row_count,total_vnd,status,expires_at,role_snapshot) VALUES({id},{user},{json}::jsonb,{readAt},{count},{amount}::bigint,'building',{expiry},{role})",insert.Bind(),cancellationToken);
        var manifest=new ExportFileManifest([],data.Invoices.Select(invoice=>invoice.Id).ToList(),Hash(JsonSerializer.SerializeToUtf8Bytes(data,Json)),data.Kind,data.Locale);
        try
        {
            Directory.CreateDirectory(ExportDirectory);
            foreach(var format in request.Formats.Distinct(StringComparer.Ordinal))
            {
                cancellationToken.ThrowIfCancellationRequested();
                // Both formats consume only this materialized object; no database read during rendering.
                var buffer=format=="xlsx" ? RenderXlsx(data) : RenderPdf(data);
                var filename=$"{exportId:D}.{format}";
                await using(var stream=new FileStream(Path.Combine(ExportDirectory,filename),FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                    await stream.WriteAsync(buffer,cancellationToken);
                manifest.Files[format]=new(filename,buffer.LongLength,Hash(buffer),ContentType(format));
            }
            await SetState(exportId,"ready",manifest,cancellationToken);
            return new(exportId,data.RowCount,data.TotalVnd,data.ReadAt,manifest.Files.Keys.ToDictionary(format=>format,format=>$"/api/invoices/exports/{exportId:D}/{format}"));
        }
        catch
        {
            await SetState(exportId,"failed",manifest,CancellationToken.None);
            throw;
        }
    }

    private static void Validate(ExportRequest request,Actor actor)
    {
        Access.Require(actor,"owner","order_staff","customer");
        if(request.Kind is not ("detail" or "list" or "report") || request.Formats is null || request.Formats.Count is <1 or >2 || request.Formats.Any(format=>format is not ("xlsx" or "pdf")))throw new BusinessException("VALIDATION_ERROR","Chọn loại xuất và định dạng XLSX/PDF hợp lệ.");
        if(request.Locale is not ("vi" or "en"))throw new BusinessException("VALIDATION_ERROR","Ngôn ngữ không hợp lệ.");
        if(actor.Role=="customer" && request.Kind!="detail")throw new BusinessException("FORBIDDEN","Khách chỉ được xuất chi tiết hóa đơn của mình.",403);
        if(request.Kind=="detail" && (request.InvoiceId is null || request.InvoiceId==Guid.Empty))throw new BusinessException("VALIDATION_ERROR","Cần mã hóa đơn để xuất chi tiết.");
        if(request.Kind!="detail" && request.InvoiceId is not null)throw new BusinessException("VALIDATION_ERROR","Mã hóa đơn chỉ dùng cho xuất chi tiết.");
        InvoicePredicateBuilder.Validate(request.Query);
    }

    private async Task<InvoiceExportDataset> Materialize(ExportRequest request,Actor actor,CancellationToken cancellationToken)
    {
        var query=request.Query ?? new();
        if(request.Kind=="detail")
        {
            var detail=await queries.ReadDetail(request.InvoiceId!.Value,actor,cancellationToken);
            return new("detail",query,detail.ReadAt,1,detail.Invoice.GrandTotalVnd,[detail.Invoice],detail.Items,detail,null,request.Locale);
        }
        if(request.Kind=="report")
        {
            var report=await queries.ReadStatistics(new(){Query=query,GroupBy=request.GroupBy,Granularity=request.Granularity,Metric=request.Metric,DimensionId=request.DimensionId,ProductLevel=request.ProductLevel},actor,cancellationToken);
            if(report.InvoiceIds.Count>10000 || report.Rows.Count>100000)throw new BusinessException("EXPORT_LIMIT","Báo cáo vượt giới hạn xuất. Hãy thu hẹp điều kiện.");
            var predicate=InvoicePredicateBuilder.Build(query,actor,report:true,includeWindow:false,lifecycle:"issued");
            var ids=predicate.Parameters.Add(report.InvoiceIds.ToArray());
            List<InvoiceListItemDto> invoices=await queries.Db.Database.SqlQueryRaw<InvoiceListItemDto>($"WITH {InvoiceQueryService.Facts} SELECT {InvoiceQueryService.Projection} FROM invoice_facts i WHERE {predicate.Where} AND i.id=ANY({ids}) ORDER BY {predicate.OrderBy}",predicate.Parameters.Bind()).ToListAsync(cancellationToken);
            return new("report",query,report.ReadAt,invoices.Count,report.TotalVnd,invoices,await queries.ReadItems(report.InvoiceIds,cancellationToken),null,report,request.Locale);
        }
        var list=await queries.ReadList(query,actor,true,null,false,cancellationToken);
        return new("list",query,list.ReadAt,list.MatchedCount,list.MatchedTotalVnd,list.Items,await queries.ReadItems(list.Items.Select(invoice=>invoice.Id).ToList(),cancellationToken),null,null,request.Locale);
    }

    private async Task SetState(Guid id,string state,ExportFileManifest manifest,CancellationToken cancellationToken)
    {
        var parameters=new SqlParameters();var idParameter=parameters.Add(id);var status=parameters.Add(state);var json=parameters.Add(JsonSerializer.Serialize(manifest,Json));
        await queries.Db.Database.ExecuteSqlRawAsync($"UPDATE invoice_exports SET status={status},file_manifest={json}::jsonb WHERE id={idParameter}",parameters.Bind(),cancellationToken);
    }

    public async Task<ExportDownload> DownloadAsync(Guid id,string format,Actor actor,CancellationToken cancellationToken=default)
    {
        if(format is not ("xlsx" or "pdf"))throw new BusinessException("NOT_FOUND","Không có định dạng tệp này.",404);
        Access.Require(actor,"owner","order_staff","customer");
        var parameters=new SqlParameters();var idParameter=parameters.Add(id);
        var export=(await queries.Db.Database.SqlQueryRaw<ExportRow>($"SELECT requested_by_user_id AS \"RequestedBy\",role_snapshot AS \"Role\",status AS \"Status\",expires_at AS \"ExpiresAt\",query_json::text AS \"QueryJson\",file_manifest::text AS \"ManifestJson\" FROM invoice_exports WHERE id={idParameter}",parameters.Bind()).ToListAsync(cancellationToken)).SingleOrDefault();
        if(export is null || export.RequestedBy!=actor.Id)throw new BusinessException("NOT_FOUND","Không tìm thấy tệp xuất trong phạm vi của bạn.",404);
        if(export.Role!=actor.Role)throw new BusinessException("FORBIDDEN","Quyền truy cập tệp xuất đã thay đổi.",403);
        if(export.Status!="ready" || export.ExpiresAt<=DateTimeOffset.UtcNow)throw new BusinessException("EXPORT_EXPIRED","Tệp chưa sẵn sàng hoặc đã hết hạn. Hãy tạo lượt xuất mới.",410);
        var request=JsonSerializer.Deserialize<ExportRequest>(export.QueryJson,Json) ?? throw new BusinessException("EXPORT_CORRUPT","Metadata tệp không hợp lệ.",409);
        var manifest=JsonSerializer.Deserialize<ExportFileManifest>(export.ManifestJson,Json) ?? throw new BusinessException("EXPORT_CORRUPT","Manifest tệp không hợp lệ.",409);
        if(actor.Role!="customer")
        {
            var staffParameters=new SqlParameters();var user=staffParameters.Add(actor.Id);var role=staffParameters.Add(actor.Role);
            var permitted=(await queries.Db.Database.SqlQueryRaw<PermissionRow>($"SELECT EXISTS(SELECT 1 FROM staff_profiles WHERE user_id={user} AND role={role} AND active) AS \"Allowed\"",staffParameters.Bind()).ToListAsync(cancellationToken))[0].Allowed;
            if(!permitted)throw new BusinessException("FORBIDDEN","Tài khoản nhân viên không còn quyền đọc tệp.",403);
        }
        if(actor.Role=="customer")
        {
            if(request.Kind!="detail" || request.InvoiceId is null)throw new BusinessException("FORBIDDEN","Chỉ được tải hóa đơn của mình.",403);
            var ownedParameters=new SqlParameters();var invoice=ownedParameters.Add(request.InvoiceId.Value);var user=ownedParameters.Add(actor.Id);
            var owned=(await queries.Db.Database.SqlQueryRaw<PermissionRow>($"SELECT EXISTS(SELECT 1 FROM invoices WHERE id={invoice} AND customer_id={user} AND lifecycle='issued') AS \"Allowed\"",ownedParameters.Bind()).ToListAsync(cancellationToken))[0].Allowed;
            if(!owned)throw new BusinessException("FORBIDDEN","Không còn quyền đọc hóa đơn.",403);
        }
        if(actor.Role=="order_staff" && request.Kind=="report")
        {
            var scope=new SqlParameters();var ids=scope.Add(manifest.InvoiceIds.ToArray());var actorId=scope.Add(actor.Id);
            var allowed=(await queries.Db.Database.SqlQueryRaw<PermissionRow>($"SELECT NOT EXISTS(SELECT 1 FROM invoices WHERE id=ANY({ids}) AND responsible_staff_id IS DISTINCT FROM {actorId}) AS \"Allowed\"",scope.Bind()).ToListAsync(cancellationToken))[0].Allowed;
            if(!allowed)throw new BusinessException("FORBIDDEN","Tệp nằm ngoài phạm vi báo cáo hiện tại.",403);
        }
        if(!manifest.Files.TryGetValue(format,out var file) || file.Filename!=$"{id:D}.{format}")throw new BusinessException("NOT_FOUND","Tệp xuất không tồn tại.",404);
        var buffer=await File.ReadAllBytesAsync(Path.Combine(ExportDirectory,file.Filename),cancellationToken);
        if(buffer.LongLength!=file.Bytes || Hash(buffer)!=file.Checksum)throw new BusinessException("EXPORT_CORRUPT","Tệp không khớp checksum. Hãy tạo lượt xuất mới.",409);
        return new(buffer,$"BotZone-{id:D}.{format}",ContentType(format));
    }

    // ---- Labels: the files speak the shop's language, never database codes. ----
    private sealed record Vnd(string Value);
    private static string Money(string value,bool en)=>BigInteger.Parse(string.IsNullOrEmpty(value)?"0":value,CultureInfo.InvariantCulture).ToString("N0",en?En:Vi)+" ₫";
    private static string Date(DateTimeOffset? value,bool en)=>value is null ? "—" : value.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy HH:mm",en?En:Vi);
    private static string Day(DateTimeOffset? value,bool en)=>value is null ? "—" : value.Value.ToOffset(TimeSpan.FromHours(7)).ToString("dd/MM/yyyy",en?En:Vi);
    // An automatic promotion has a code only the shop uses, so the customer's invoice shows its name (D156).
    private static string PromotionName(JsonElement p)=>Cell(p,"kind") is "order" or "product"&&Cell(p,"name") is {Length:>0} name?name:Cell(p,"code_normalized");
    private static string Cell(JsonElement element,string property)=>element.ValueKind==JsonValueKind.Object && element.TryGetProperty(property,out var value) && value.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined) ? value.ValueKind==JsonValueKind.String ? value.GetString()! : value.GetRawText() : "";
    private static DateTimeOffset? JsonTime(JsonElement value,string property)=>DateTimeOffset.TryParse(Cell(value,property),CultureInfo.InvariantCulture,DateTimeStyles.None,out var date)?date:null;
    private static string Sum(string first,string second)=>InvoiceQueryService.SumMoney([first,second]);
    private static bool Positive(string value)=>BigInteger.TryParse(value,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out var n)&&n>0;
    private static string Payment(string status,bool en)=>status switch
    {
        "paid"=>en?"Paid":"Đã thanh toán","partially_paid"=>en?"Partly paid":"Thanh toán một phần","unpaid"=>en?"Unpaid":"Chưa thanh toán",
        "refunded"=>en?"Refunded":"Đã hoàn tiền","partially_refunded"=>en?"Partly refunded":"Hoàn tiền một phần",_=>status
    };
    private static string LineType(string type,bool en)=>type switch{"product"=>en?"Product":"Sản phẩm","warranty"=>"BotZone Care","shipping"=>en?"Delivery":"Phí giao hàng",_=>type};
    private static string Tender(string kind,bool en)=>kind switch{"cash_demo"=>en?"Customer payment":"Khách thanh toán","store_credit"=>en?"Store credit":"Số dư mua hàng",_=>kind};
    private static string State(string status,bool en)=>status switch
    {
        "issued"=>en?"Issued":"Đã phát hành","draft"=>en?"Draft":"Bản nháp","completed"=>en?"Completed":"Đã hoàn tất","pending"=>en?"Pending":"Đang xử lý",
        "approved"=>en?"Approved":"Đã duyệt","cancelled"=>en?"Cancelled":"Đã hủy","failed"=>en?"Failed":"Không thành công",_=>status
    };
    private static string OptionName(string key,bool en)=>key.ToLowerInvariant() switch
    {
        "color" or "colour"=>en?"Colour":"Màu","storage"=>en?"Storage":"Dung lượng","memory" or "ram"=>"RAM","chip"=>"Chip","size"=>en?"Size":"Kích thước",
        "pack"=>en?"Pack":"Gói","band"=>en?"Band":"Dây đeo","connectivity"=>en?"Connectivity":"Kết nối","case"=>en?"Case":"Vỏ",_=>key
    };
    /// <summary>A variant as a customer reads it ("Màu: Xanh · Dung lượng: 256GB"); internal flags are left out.</summary>
    private static string VariantText(JsonElement variant,bool en)=>variant.ValueKind!=JsonValueKind.Object ? "" :
        string.Join(" · ",variant.EnumerateObject().Where(p=>p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number&&!p.Name.StartsWith("fixture",StringComparison.OrdinalIgnoreCase)&&!p.Name.Contains("snapshot",StringComparison.OrdinalIgnoreCase))
            .Select(p=>$"{OptionName(p.Name,en)}: {p.Value}"));
    private static string ShownSku(InvoiceDetailItemDto item)=>item.LineType=="shipping"?"":item.Sku;
    private static string Address(JsonElement address,bool en)=>string.Join(", ",new[]{Cell(address,"addressLine"),Cell(address,"ward"),Cell(address,"province"),Cell(address,"country") is "VN"?(en?"Vietnam":"Việt Nam"):Cell(address,"country")}.Where(v=>v.Length>0));
    /// <summary>The report window as shop dates: the end bound is exclusive, so the last day shown is the day before it.</summary>
    private static string Window(InvoiceStatisticsResult s,bool en)
    {
        static DateTimeOffset? Parse(string v)=>DateTimeOffset.TryParse(v,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var d)?d:null;
        var from=Parse(s.FromInclusive);var to=Parse(s.ToExclusive)?.AddTicks(-1);
        return $"{Day(from,en)} {(en?"to":"đến")} {Day(to,en)}";
    }
    /// <summary>A period key ("2026-01-01") as people say it: 01/2026, Q1/2026 or 2026.</summary>
    private static string Period(string period,string granularity)
    {
        if(!DateTime.TryParse(period,CultureInfo.InvariantCulture,DateTimeStyles.None,out var d))return period;
        return granularity switch{"year"=>d.Year.ToString(CultureInfo.InvariantCulture),"quarter"=>$"Q{(d.Month-1)/3+1}/{d.Year}",_=>d.ToString("MM/yyyy",CultureInfo.InvariantCulture)};
    }
    private static string Report(InvoiceStatisticsResult s,bool en)=>
        (s.GroupBy switch{"staff"=>en?"By staff":"Theo nhân viên","product"=>en?"By product":"Theo sản phẩm",_=>en?"By period":"Theo thời gian"})+" · "+
        (s.Granularity switch{"quarter"=>en?"quarterly":"theo quý","year"=>en?"yearly":"theo năm",_=>en?"monthly":"theo tháng"})+" · "+
        (s.Metric switch{"adjustments"=>en?"adjustments":"điều chỉnh giảm","net"=>en?"net revenue":"doanh thu ròng","receipts"=>en?"money received":"tiền đã thu","refunds"=>en?"refunds":"tiền đã hoàn",_=>en?"issued revenue":"doanh thu phát hành"});
    private static string DocumentTitle(InvoiceExportDataset data,bool en)=>data.Kind switch
    {
        "detail"=>en?"RETAIL INVOICE":"HÓA ĐƠN BÁN LẺ","report"=>en?"INVOICE STATISTICS":"THỐNG KÊ HÓA ĐƠN",_=>en?"INVOICE LIST":"DANH SÁCH HÓA ĐƠN"
    };
    private const string Disclaimer="Chứng từ bán hàng BotZone, không thay thế hóa đơn điện tử theo quy định.";
    private const string DisclaimerEn="BotZone sales document, not a statutory electronic VAT invoice.";

    // ---- Excel ----
    private const string MoneyFormat="#,##0 \"₫\"";
    private static readonly XLColor Ink=XLColor.FromHtml("#18181b"),Accent=XLColor.FromHtml("#7a1f3d"),Muted=XLColor.FromHtml("#6b6b70"),Line=XLColor.FromHtml("#d9d9de"),Band=XLColor.FromHtml("#f6f6f7");
    private static IXLWorksheet NewSheet(XLWorkbook workbook,string name,double[] widths,bool landscape=true)
    {
        var sheet=workbook.AddWorksheet(name);
        sheet.Style.Font.FontName="Arial";sheet.Style.Font.FontSize=10;sheet.Style.Alignment.Vertical=XLAlignmentVerticalValues.Center;sheet.ShowGridLines=false;
        for(var c=0;c<widths.Length;c++)sheet.Column(c+1).Width=widths[c];
        sheet.PageSetup.PageOrientation=landscape?XLPageOrientation.Landscape:XLPageOrientation.Portrait;sheet.PageSetup.PaperSize=XLPaperSize.A4Paper;sheet.PageSetup.FitToPages(1,0);
        sheet.PageSetup.Margins.Left=0.4;sheet.PageSetup.Margins.Right=0.4;sheet.PageSetup.CenterHorizontally=true;
        return sheet;
    }
    /// <summary>Shop name, document title and the facts that describe it; returns the next free row.</summary>
    private static int Masthead(IXLWorksheet sheet,int columns,string title,string? number,IEnumerable<(string Label,string Value)> facts,bool en)
    {
        sheet.Cell(1,1).SetValue("BotZone");sheet.Cell(1,1).Style.Font.SetBold().Font.SetFontSize(18).Font.SetFontColor(Accent);sheet.Row(1).Height=28;
        sheet.Cell(2,1).SetValue(title+(number is null?"":" · "+number));sheet.Cell(2,1).Style.Font.SetBold().Font.SetFontSize(13).Font.SetFontColor(Ink);sheet.Row(2).Height=22;
        sheet.Cell(3,1).SetValue(en?DisclaimerEn:Disclaimer);sheet.Cell(3,1).Style.Font.SetItalic().Font.SetFontColor(Muted).Font.SetFontSize(9);
        var row=5;
        foreach(var (label,value) in facts)
        {
            sheet.Cell(row,1).SetValue(label);sheet.Cell(row,1).Style.Font.SetFontColor(Muted);
            var range=sheet.Range(row,2,row,Math.Max(2,columns));range.Merge();range.Style.Alignment.WrapText=true;range.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Left;
            sheet.Cell(row,2).SetValue(value);sheet.Cell(row,2).Style.Font.SetBold();
            if(value.Length>90)sheet.Row(row).Height=Math.Min(120,15*Math.Ceiling(value.Length/90.0));
            row++;
        }
        return row+1;
    }
    private static int Header(IXLWorksheet sheet,int row,string[] headers)
    {
        for(var c=0;c<headers.Length;c++)sheet.Cell(row,c+1).SetValue(headers[c]);
        var range=sheet.Range(row,1,row,headers.Length);
        range.Style.Fill.BackgroundColor=Ink;range.Style.Font.FontColor=XLColor.White;range.Style.Font.Bold=true;range.Style.Alignment.WrapText=true;
        range.Style.Alignment.Vertical=XLAlignmentVerticalValues.Center;sheet.Row(row).Height=30;
        return row+1;
    }
    private static void Values(IXLWorksheet sheet,int row,object?[] values,bool total=false)
    {
        for(var c=0;c<values.Length;c++)
        {
            var cell=sheet.Cell(row,c+1);var value=values[c];
            if(value is null)continue;
            if(value is Vnd amount)
            {
                var integer=BigInteger.Parse(string.IsNullOrEmpty(amount.Value)?"0":amount.Value,CultureInfo.InvariantCulture);
                if(BigInteger.Abs(integer)<=999999999999999L){cell.Value=(double)integer;cell.Style.NumberFormat.Format=MoneyFormat;}
                else{cell.SetValue(amount.Value);cell.Style.NumberFormat.Format="@";}
                cell.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Right;
            }
            else if(value is int number){cell.Value=number;cell.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Center;}
            else if(value is long longNumber){cell.Value=longNumber;cell.Style.Alignment.Horizontal=XLAlignmentHorizontalValues.Center;}
            else{cell.SetValue(value.ToString()??"");cell.Style.Alignment.WrapText=true;}
        }
        var range=sheet.Range(row,1,row,values.Length);
        range.Style.Border.BottomBorder=XLBorderStyleValues.Thin;range.Style.Border.BottomBorderColor=Line;
        if(total){range.Style.Font.Bold=true;range.Style.Fill.BackgroundColor=Band;range.Style.Border.TopBorder=XLBorderStyleValues.Thin;range.Style.Border.TopBorderColor=Ink;}
        var lines=values.Select(v=>v?.ToString()?.Split('\n').Length??1).DefaultIfEmpty(1).Max();
        sheet.Row(row).Height=Math.Max(20,15*lines+5);
    }

    internal static byte[] RenderXlsx(InvoiceExportDataset data)
    {
        using var workbook=new XLWorkbook();var en=data.Locale=="en";
        workbook.Properties.Author="BotZone";workbook.Properties.Title=DocumentTitle(data,en);workbook.Properties.Created=data.ReadAt.UtcDateTime;
        var numbers=data.Invoices.ToDictionary(invoice=>invoice.Id,invoice=>invoice.InvoiceNo??(en?"Draft":"Nháp"));
        if(data.Detail is {} detail)
        {
            var invoice=detail.Invoice;var address=invoice.AddressSnapshot;var email=Cell(invoice.CustomerSnapshot,"email");
            var sheet=NewSheet(workbook,en?"Invoice":"Hóa đơn",[38,7,30,16,16,18],landscape:false);
            var facts=new List<(string,string)>
            {
                (en?"Order number":"Mã đơn hàng",invoice.OrderNo),(en?"Issued":"Ngày phát hành",Date(invoice.IssuedAt,en)),
                (en?"Customer":"Khách hàng",invoice.CustomerName),(en?"Recipient":"Người nhận",$"{Cell(address,"recipient")} · {Cell(address,"phone")}"),
                (en?"Delivery address":"Địa chỉ giao hàng",Address(address,en)),
            };
            if(email.Length>0)facts.Insert(3,("Email",email));
            facts.Add((en?"Staff":"Nhân viên phụ trách",invoice.StaffName));facts.Add((en?"Payment":"Thanh toán",Payment(invoice.PaymentStatus,en)));
            if(detail.Promotions.Count>0)facts.Add((en?"Promotions":"Khuyến mãi",string.Join("; ",detail.Promotions.Select(p=>$"{PromotionName(p)} (−{Money(Cell(p,"amount_vnd"),en)})"))));
            var row=Masthead(sheet,6,DocumentTitle(data,en),invoice.InvoiceNo??(en?"DRAFT":"BẢN NHÁP"),facts,en);
            row=Header(sheet,row,en?["Product / service","Qty","Variant / serial","Unit price","Discount","Amount"]:["Sản phẩm / dịch vụ","SL","Phiên bản / serial","Đơn giá","Giảm giá","Thành tiền"]);
            foreach(var item in detail.Items)
            {
                var name=item.Name+(ShownSku(item).Length>0?"\n"+item.Sku:"");
                var variant=string.Join("\n",new[]{VariantText(item.Variant,en)}.Concat(item.Serials).Where(v=>v.Length>0));
                Values(sheet,row++,[name,item.Quantity,variant,new Vnd(item.UnitPriceVnd),new Vnd(Sum(item.VoucherDiscountVnd,item.PointsDiscountVnd)),new Vnd(item.NetAmountVnd)]);
            }
            row++;
            void TotalLine(string label,string amount,bool strong=false)
            {
                Values(sheet,row,[null,null,null,null,label,new Vnd(amount)],strong);
                var blank=sheet.Range(row,1,row,3);blank.Style.Border.BottomBorder=XLBorderStyleValues.None;blank.Style.Border.TopBorder=XLBorderStyleValues.None;blank.Style.Fill.BackgroundColor=XLColor.NoColor;
                sheet.Cell(row,5).Style.Font.SetFontColor(strong?Ink:Muted);sheet.Cell(row,5).Style.Alignment.WrapText=false;row++;
            }
            TotalLine(en?"Subtotal":"Tiền hàng",invoice.SubtotalVnd);
            if(Positive(invoice.DiscountTotalVnd))TotalLine(en?"Discount":"Giảm giá","-"+invoice.DiscountTotalVnd);
            TotalLine(en?"Invoice total":"Tổng thanh toán",invoice.GrandTotalVnd,true);
            if(Positive(invoice.CreditNoteTotalVnd)){TotalLine(en?"Adjustments":"Điều chỉnh giảm","-"+invoice.CreditNoteTotalVnd);TotalLine(en?"Net":"Còn lại",invoice.NetVnd,true);}
            TotalLine(en?"Received":"Đã thu",invoice.ReceivedVnd);
            if(Positive(invoice.RefundedVnd))TotalLine(en?"Refunded":"Đã hoàn",invoice.RefundedVnd);
            sheet.Cell(row+1,1).SetValue($"{(en?"Exported":"Ngày xuất")}: {Date(data.ReadAt,en)}");sheet.Cell(row+1,1).Style.Font.SetFontColor(Muted).Font.SetFontSize(9);
            if(detail.Receipts.Count+detail.Refunds.Count+detail.CreditNotes.Count>0)
            {
                var money=NewSheet(workbook,en?"Payments":"Thanh toán",[26,20,18,44,18]);
                var r=Header(money,1,en?["Type","Date","Status","Note","Amount"]:["Loại","Thời điểm","Trạng thái","Ghi chú","Số tiền"]);
                foreach(var item in detail.Receipts)Values(money,r++,[Tender(Cell(item,"tender_kind"),en),Date(JsonTime(item,"received_at"),en),en?"Received":"Đã nhận","",new Vnd(Cell(item,"amount_vnd"))]);
                foreach(var item in detail.Refunds)Values(money,r++,[en?"Refund":"Hoàn tiền",Date(JsonTime(item,"completed_at"),en),State(Cell(item,"status"),en),"",new Vnd(Cell(item,"amount_vnd"))]);
                foreach(var note in detail.CreditNotes)Values(money,r++,[(en?"Credit note ":"Chứng từ giảm ")+Cell(note,"credit_note_no"),Date(JsonTime(note,"issued_at"),en),State(Cell(note,"status"),en),Cell(note,"reason"),new Vnd(Cell(note,"total_vnd"))]);
                money.SheetView.FreezeRows(1);
            }
        }
        else
        {
            var facts=new List<(string,string)>{(en?"Exported":"Ngày xuất",Date(data.ReadAt,en)),(en?"Invoices":"Số hóa đơn",data.RowCount.ToString("N0",en?En:Vi)),(en?"Total value":"Tổng giá trị",Money(data.TotalVnd,en))};
            if(data.Statistics is {} stats){facts.Add((en?"Report":"Báo cáo",Report(stats,en)));facts.Add((en?"Period":"Khoảng thời gian",Window(stats,en)));}
            facts.Add((en?"Filters":"Điều kiện lọc",FilterDescription(data,en)));
            if(data.Statistics is {} report)
            {
                var sheetReport=NewSheet(workbook,en?"Statistics":"Thống kê",[16,40,14,14,20,20,20]);
                var r=Masthead(sheetReport,7,DocumentTitle(data,en),null,facts,en);var head=r;
                r=Header(sheetReport,r,en?["Period","Group","Invoices","Quantity","Value","Received","Store credit"]:["Kỳ","Đối tượng","Số hóa đơn","Số lượng","Giá trị","Tiền đã thu","Số dư mua hàng"]);
                foreach(var item in report.Rows)Values(sheetReport,r++,[Period(item.Period,report.Granularity),item.DimensionName,item.InvoiceCount,item.Quantity,new Vnd(item.TotalVnd),new Vnd(item.CashDemoVnd),new Vnd(item.StoreCreditVnd)]);
                Values(sheetReport,r,[en?"TOTAL":"TỔNG CỘNG","",report.Rows.Sum(x=>x.InvoiceCount),report.Rows.Sum(x=>x.Quantity),new Vnd(report.TotalVnd),new Vnd(SumMoney(report.Rows.Select(x=>x.CashDemoVnd))),new Vnd(SumMoney(report.Rows.Select(x=>x.StoreCreditVnd)))],true);
                sheetReport.SheetView.FreezeRows(head);
            }
            var sheet=NewSheet(workbook,en?"Invoices":"Hóa đơn",[6,20,18,26,22,8,16,16,17,16,17,20]);
            var row=Masthead(sheet,12,DocumentTitle(data,en),null,facts,en);var top=row;
            row=Header(sheet,row,en?["#","Invoice","Issued","Customer","Staff","Items","Subtotal","Discount","Invoice total","Adjustments","Net","Payment"]:["STT","Mã hóa đơn","Ngày phát hành","Khách hàng","Nhân viên","Số SP","Tiền hàng","Giảm giá","Tổng hóa đơn","Điều chỉnh","Còn lại","Thanh toán"]);
            var n=0;foreach(var item in data.Invoices)Values(sheet,row++,[++n,numbers[item.Id],Date(item.IssuedAt,en),item.CustomerName,item.StaffName,item.ItemCount,new Vnd(item.SubtotalVnd),new Vnd(item.DiscountTotalVnd),new Vnd(item.GrandTotalVnd),new Vnd(item.CreditNoteTotalVnd),new Vnd(item.NetVnd),Payment(item.PaymentStatus,en)]);
            if(data.Invoices.Count>0)sheet.Range(top,1,row-1,12).SetAutoFilter();
            Values(sheet,row,[en?"TOTAL":"TỔNG CỘNG","","","","",data.Invoices.Sum(i=>i.ItemCount),new Vnd(SumMoney(data.Invoices.Select(i=>i.SubtotalVnd))),new Vnd(SumMoney(data.Invoices.Select(i=>i.DiscountTotalVnd))),new Vnd(SumMoney(data.Invoices.Select(i=>i.GrandTotalVnd))),new Vnd(SumMoney(data.Invoices.Select(i=>i.CreditNoteTotalVnd))),new Vnd(SumMoney(data.Invoices.Select(i=>i.NetVnd))),""],true);
            sheet.SheetView.FreezeRows(top);
        }
        // Every line of every invoice in one plain table, ready to filter or pivot.
        var items=NewSheet(workbook,en?"Items":"Chi tiết hàng",[20,6,16,22,36,30,6,16,15,15,16,24]);
        var at=Header(items,1,en
            ?["Invoice","No.","Type","SKU","Product / service","Variant","Qty","Unit price","Promotions","Points","Amount","Serial / IMEI"]
            :["Mã hóa đơn","STT","Loại","SKU","Sản phẩm / dịch vụ","Phiên bản","SL","Đơn giá","Khuyến mãi","Giảm điểm","Thành tiền","Serial / IMEI"]);
        var order=data.Invoices.Select((invoice,index)=>(invoice.Id,index)).ToDictionary(x=>x.Id,x=>x.index);
        foreach(var item in data.Items.OrderBy(i=>order.GetValueOrDefault(i.InvoiceId,int.MaxValue)).ThenBy(i=>i.LineNo))Values(items,at++,[numbers.GetValueOrDefault(item.InvoiceId,""),item.LineNo,LineType(item.LineType,en),ShownSku(item),item.Name,VariantText(item.Variant,en),item.Quantity,new Vnd(item.UnitPriceVnd),new Vnd(item.VoucherDiscountVnd),new Vnd(item.PointsDiscountVnd),new Vnd(item.NetAmountVnd),string.Join("\n",item.Serials)]);
        if(data.Items.Count>0)items.Range(1,1,at-1,12).SetAutoFilter();
        items.SheetView.FreezeRows(1);
        using var output=new MemoryStream();workbook.SaveAs(output);return output.ToArray();
    }

    // ---- PDF ----
    private static readonly Color PdfInk=Color.Parse("#18181b"),PdfAccent=Color.Parse("#7a1f3d"),PdfMuted=Color.Parse("#6b6b70"),PdfLine=Color.Parse("#d9d9de"),PdfBand=Color.Parse("#f6f6f7");
    private static Paragraph Text(Section section,string text,double size=9,bool bold=false,Color? color=null,double after=3)
    {
        var paragraph=section.AddParagraph(text);paragraph.Format.Font.Size=size;paragraph.Format.Font.Bold=bold;paragraph.Format.SpaceAfter=Unit.FromPoint(after);
        if(color is {} c)paragraph.Format.Font.Color=c;return paragraph;
    }
    private static void Lines(MigraDoc.DocumentObjectModel.Tables.Cell cell,string label,IEnumerable<string> lines)
    {
        var head=cell.AddParagraph(label);head.Format.Font.Size=7.5;head.Format.Font.Bold=true;head.Format.Font.Color=PdfMuted;head.Format.SpaceAfter=Unit.FromPoint(3);
        var first=true;foreach(var line in lines.Where(l=>!string.IsNullOrWhiteSpace(l))){var p=cell.AddParagraph(line);p.Format.SpaceAfter=Unit.FromPoint(1.5);if(first){p.Format.Font.Bold=true;p.Format.Font.Size=10;first=false;}}
    }
    /// <summary>A data table: dark header, hairline rows, numbers right-aligned, an optional bold total.</summary>
    private static void Grid(Section section,string? title,string[] headers,double[] fractions,bool[] right,IEnumerable<string[]> rows,double width,string[]? total=null)
    {
        if(title is not null){var t=Text(section,title,11,true,PdfInk,4);t.Format.SpaceBefore=Unit.FromPoint(10);t.Format.KeepWithNext=true;}
        var table=section.AddTable();table.Borders.Visible=false;table.Format.Font.Size=8.5;
        for(var i=0;i<fractions.Length;i++){var column=table.AddColumn(Unit.FromCentimeter(width*fractions[i]));column.Format.Alignment=right[i]?ParagraphAlignment.Right:ParagraphAlignment.Left;column.LeftPadding=Unit.FromPoint(5);column.RightPadding=Unit.FromPoint(5);}
        var head=table.AddRow();head.HeadingFormat=true;head.Shading.Color=PdfInk;head.Format.Font.Bold=true;head.Format.Font.Color=Colors.White;head.TopPadding=Unit.FromPoint(5);head.BottomPadding=Unit.FromPoint(5);head.VerticalAlignment=VerticalAlignment.Center;
        for(var i=0;i<headers.Length;i++)head.Cells[i].AddParagraph(headers[i]);
        var n=0;
        foreach(var values in rows)
        {
            // MigraDoc keeps a row on one page, so very long text continues on the next row.
            var chunks=values.Select(v=>ChunkText(v,240)).ToArray();var parts=Math.Max(1,chunks.Max(c=>c.Count));
            for(var part=0;part<parts;part++)
            {
                var row=table.AddRow();row.TopPadding=Unit.FromPoint(4);row.BottomPadding=Unit.FromPoint(4);row.Borders.Bottom.Width=0.5;row.Borders.Bottom.Color=PdfLine;
                if(n%2==1)row.Shading.Color=PdfBand;
                for(var i=0;i<headers.Length;i++)
                {
                    var text=i<chunks.Length&&part<chunks[i].Count?chunks[i][part]:"";var lines=text.Split('\n');
                    var paragraph=row.Cells[i].AddParagraph(lines[0]);
                    for(var l=1;l<lines.Length;l++){paragraph.AddLineBreak();var small=paragraph.AddFormattedText(lines[l]);small.Font.Size=7.5;small.Font.Color=PdfMuted;}
                }
            }
            n++;
        }
        if(total is not null)
        {
            if(table.Rows.Count>1)table.Rows[table.Rows.Count-1].KeepWith=1;
            var row=table.AddRow();row.Format.Font.Bold=true;row.TopPadding=Unit.FromPoint(6);row.BottomPadding=Unit.FromPoint(6);row.Borders.Top.Width=1;row.Borders.Top.Color=PdfInk;row.Shading.Color=PdfBand;
            var span=0;while(span+1<headers.Length&&span+1<total.Length&&total[span+1].Length==0&&!right[span+1])span++;
            row.Cells[0].MergeRight=span;row.Cells[0].Format.Alignment=ParagraphAlignment.Left;
            for(var i=0;i<headers.Length;i++)if(i==0||i>span)row.Cells[i].AddParagraph(i<total.Length?total[i]:"");
        }
    }
    private static void Totals(Section section,double width,IEnumerable<(string Label,string Value,bool Strong)> lines)
    {
        var table=section.AddTable();table.Borders.Visible=false;table.Format.Font.Size=9;table.Rows.LeftIndent=Unit.FromCentimeter(width*0.5);
        table.AddColumn(Unit.FromCentimeter(width*0.28));var amount=table.AddColumn(Unit.FromCentimeter(width*0.22));amount.Format.Alignment=ParagraphAlignment.Right;
        foreach(var (label,value,strong) in lines)
        {
            var row=table.AddRow();row.TopPadding=Unit.FromPoint(strong?6:3);row.BottomPadding=Unit.FromPoint(strong?6:3);
            row.Cells[0].AddParagraph(label);row.Cells[1].AddParagraph(value);
            if(strong){row.Format.Font.Bold=true;row.Format.Font.Size=11;row.Borders.Top.Width=1;row.Borders.Top.Color=PdfInk;}else row.Cells[0].Format.Font.Color=PdfMuted;
        }
    }

    private const string VietnameseGlyphs="aàáảãạăằắẳẵặâầấẩẫậeèéẻẽẹêềếểễệiìíỉĩịoòóỏõọôồốổỗộơờớởỡợuùúủũụưừứửữựyỳýỷỹỵđ AÀÁẢÃẠĂẰẮẲẴẶÂẦẤẨẪẬEÈÉẺẼẸÊỀẾỂỄỆIÌÍỈĨỊOÒÓỎÕỌÔỒỐỔỖỘƠỜỚỞỠỢUÙÚỦŨỤƯỪỨỬỮỰYỲÝỶỸỴĐ \u0300\u0301\u0302\u0303\u0306\u0309\u031B\u0323";
    internal byte[] RenderPdf(InvoiceExportDataset data)
    {
        BotZoneFontResolver.Ensure(FontPath);var en=data.Locale=="en";var doc=new Document();
        doc.Info.Title="BotZone · "+DocumentTitle(data,en);doc.Info.Author="BotZone";
        var normal=doc.Styles[StyleNames.Normal]!;normal.Font.Name="BotZone Noto";normal.Font.Size=9;normal.Font.Color=PdfInk;
        var section=doc.AddSection();section.PageSetup.PageFormat=PageFormat.A4;section.PageSetup.Orientation=data.Kind=="detail"?Orientation.Portrait:Orientation.Landscape;
        section.PageSetup.TopMargin=Unit.FromCentimeter(1.5);section.PageSetup.BottomMargin=Unit.FromCentimeter(1.6);section.PageSetup.LeftMargin=Unit.FromCentimeter(1.5);section.PageSetup.RightMargin=Unit.FromCentimeter(1.5);
        var width=data.Kind=="detail"?18.0:26.7;
        var footer=section.Footers.Primary.AddParagraph();footer.Format.Font.Size=7.5;footer.Format.Font.Color=PdfMuted;footer.Format.Borders.Top.Width=0.5;footer.Format.Borders.Top.Color=PdfLine;footer.Format.Borders.DistanceFromTop=Unit.FromPoint(4);
        footer.AddText((en?DisclaimerEn:Disclaimer)+"   ·   "+(en?"Page ":"Trang "));footer.AddPageField();footer.AddText("/");footer.AddNumPagesField();

        // Masthead: the shop on the left, the document on the right.
        var top=section.AddTable();top.Borders.Visible=false;top.AddColumn(Unit.FromCentimeter(width*0.5));var rightColumn=top.AddColumn(Unit.FromCentimeter(width*0.5));rightColumn.Format.Alignment=ParagraphAlignment.Right;
        var mast=top.AddRow();mast.Borders.Bottom.Width=1.5;mast.Borders.Bottom.Color=PdfAccent;mast.BottomPadding=Unit.FromPoint(8);
        var brand=mast.Cells[0].AddParagraph("BotZone");brand.Format.Font.Size=22;brand.Format.Font.Bold=true;brand.Format.Font.Color=PdfAccent;
        var tag=mast.Cells[0].AddParagraph(en?"Sales document":"Chứng từ bán hàng");tag.Format.Font.Color=PdfMuted;
        var title=mast.Cells[1].AddParagraph(DocumentTitle(data,en));title.Format.Font.Size=14;title.Format.Font.Bold=true;
        if(data.Detail is {} head)
        {
            var no=mast.Cells[1].AddParagraph((en?"No. ":"Số: ")+(head.Invoice.InvoiceNo??(en?"DRAFT":"BẢN NHÁP")));no.Format.Font.Size=10;no.Format.Font.Bold=true;no.Format.Font.Color=PdfAccent;
            mast.Cells[1].AddParagraph((en?"Issued: ":"Ngày phát hành: ")+Date(head.Invoice.IssuedAt,en));
        }
        else mast.Cells[1].AddParagraph((en?"Exported: ":"Ngày xuất: ")+Date(data.ReadAt,en));
        section.AddParagraph().Format.SpaceAfter=Unit.FromPoint(8);

        if(data.Detail is {} detail)
        {
            var invoice=detail.Invoice;var address=invoice.AddressSnapshot;var email=Cell(invoice.CustomerSnapshot,"email");
            var info=section.AddTable();info.Borders.Visible=false;
            var left=info.AddColumn(Unit.FromCentimeter(width*0.5));var right=info.AddColumn(Unit.FromCentimeter(width*0.5));left.LeftPadding=Unit.FromPoint(9);right.LeftPadding=Unit.FromPoint(9);
            var parties=info.AddRow();parties.Shading.Color=PdfBand;parties.TopPadding=Unit.FromPoint(8);parties.BottomPadding=Unit.FromPoint(8);
            Lines(parties.Cells[0],en?"CUSTOMER":"KHÁCH HÀNG",[invoice.CustomerName,email,$"{(en?"Recipient":"Người nhận")}: {Cell(address,"recipient")} · {Cell(address,"phone")}",Address(address,en)]);
            Lines(parties.Cells[1],en?"ORDER":"ĐƠN HÀNG",[invoice.OrderNo,$"{(en?"Staff":"Nhân viên")}: {invoice.StaffName}",$"{(en?"Payment":"Thanh toán")}: {Payment(invoice.PaymentStatus,en)}",
                detail.Promotions.Count==0?"":$"{(en?"Promotions":"Khuyến mãi")}: {string.Join(", ",detail.Promotions.Select(PromotionName))}"]);
            section.AddParagraph().Format.SpaceAfter=Unit.FromPoint(4);
            var n=0;
            Grid(section,null,en?["#","Product / service","Qty","Unit price","Discount","Amount"]:["STT","Sản phẩm / dịch vụ","SL","Đơn giá","Giảm giá","Thành tiền"],[.06,.42,.07,.15,.14,.16],[false,false,true,true,true,true],
                detail.Items.Select(item=>new[]{(++n).ToString(CultureInfo.InvariantCulture),
                    item.Name+string.Concat(new[]{ShownSku(item),VariantText(item.Variant,en)}.Where(v=>v.Length>0).Select(v=>"\n"+v))+(item.Serials.Count>0?"\n"+(en?"Serial: ":"Serial/IMEI: ")+string.Join(", ",item.Serials):""),
                    item.Quantity.ToString(CultureInfo.InvariantCulture),Money(item.UnitPriceVnd,en),Positive(Sum(item.VoucherDiscountVnd,item.PointsDiscountVnd))?"-"+Money(Sum(item.VoucherDiscountVnd,item.PointsDiscountVnd),en):"—",Money(item.NetAmountVnd,en)}).ToList(),width);
            section.AddParagraph().Format.SpaceAfter=Unit.FromPoint(4);
            var totals=new List<(string,string,bool)>{(en?"Subtotal":"Tiền hàng",Money(invoice.SubtotalVnd,en),false)};
            if(Positive(invoice.DiscountTotalVnd))totals.Add((en?"Discount":"Giảm giá","-"+Money(invoice.DiscountTotalVnd,en),false));
            totals.Add((en?"Total":"Tổng thanh toán",Money(invoice.GrandTotalVnd,en),true));
            if(Positive(invoice.CreditNoteTotalVnd)){totals.Add((en?"Adjustments":"Điều chỉnh giảm","-"+Money(invoice.CreditNoteTotalVnd,en),false));totals.Add((en?"Net":"Còn lại",Money(invoice.NetVnd,en),true));}
            totals.Add((en?"Received":"Đã thu",Money(invoice.ReceivedVnd,en),false));
            if(Positive(invoice.RefundedVnd))totals.Add((en?"Refunded":"Đã hoàn",Money(invoice.RefundedVnd,en),false));
            Totals(section,width,totals);
            var history=detail.Receipts.Select(r=>new[]{Tender(Cell(r,"tender_kind"),en),Date(JsonTime(r,"received_at"),en),en?"Received":"Đã nhận",Money(Cell(r,"amount_vnd"),en)})
                .Concat(detail.Refunds.Select(r=>new[]{en?"Refund":"Hoàn tiền",Date(JsonTime(r,"completed_at"),en),State(Cell(r,"status"),en),Money(Cell(r,"amount_vnd"),en)})).ToList();
            if(history.Count>0)Grid(section,en?"Payment history":"Lịch sử thanh toán",en?["Type","Date","Status","Amount"]:["Loại","Thời điểm","Trạng thái","Số tiền"],[.3,.25,.2,.25],[false,false,false,true],history,width);
            if(detail.CreditNotes.Count>0)Grid(section,en?"Adjustments":"Điều chỉnh giảm",en?["Credit note","Date","Reason","Amount"]:["Chứng từ","Ngày","Lý do","Số tiền"],[.2,.18,.42,.2],[false,false,false,true],
                detail.CreditNotes.Select(note=>new[]{Cell(note,"credit_note_no"),Day(JsonTime(note,"issued_at"),en),Cell(note,"reason"),Money(Cell(note,"total_vnd"),en)}).ToList(),width);
            var thanks=Text(section,en?"Thank you for shopping at BotZone.":"Cảm ơn quý khách đã mua sắm tại BotZone.",9,false,PdfMuted);thanks.Format.SpaceBefore=Unit.FromPoint(18);thanks.Format.Alignment=ParagraphAlignment.Center;
        }
        else
        {
            var facts=new List<(string,string)>{(en?"Invoices":"Số hóa đơn",data.RowCount.ToString("N0",en?En:Vi)),(en?"Total value":"Tổng giá trị",Money(data.TotalVnd,en))};
            if(data.Statistics is {} s){facts.Add((en?"Report":"Báo cáo",Report(s,en)));facts.Add((en?"Period":"Khoảng thời gian",Window(s,en)));}
            var summary=section.AddTable();summary.Borders.Visible=false;
            foreach(var _ in facts){var column=summary.AddColumn(Unit.FromCentimeter(width/facts.Count));column.LeftPadding=Unit.FromPoint(9);}
            var cards=summary.AddRow();cards.Shading.Color=PdfBand;cards.TopPadding=Unit.FromPoint(7);cards.BottomPadding=Unit.FromPoint(7);
            for(var i=0;i<facts.Count;i++)
            {
                var label=cards.Cells[i].AddParagraph(facts[i].Item1.ToUpper(en?En:Vi));label.Format.Font.Size=7.5;label.Format.Font.Color=PdfMuted;label.Format.Font.Bold=true;
                var value=cards.Cells[i].AddParagraph(facts[i].Item2);value.Format.Font.Size=11;value.Format.Font.Bold=true;
            }
            var filter=Text(section,(en?"Filters: ":"Điều kiện lọc: ")+FilterDescription(data,en),8,false,PdfMuted,6);filter.Format.SpaceBefore=Unit.FromPoint(6);
            if(data.Statistics is {} stats)
                Grid(section,null,en?["Period","Group","Invoices","Quantity","Value","Received","Store credit"]:["Kỳ","Đối tượng","Số hóa đơn","Số lượng","Giá trị","Tiền đã thu","Số dư mua hàng"],[.11,.25,.1,.1,.15,.15,.14],[false,false,true,true,true,true,true],
                    stats.Rows.Select(row=>new[]{Period(row.Period,stats.Granularity),row.DimensionName,row.InvoiceCount.ToString("N0",en?En:Vi),row.Quantity.ToString("N0",en?En:Vi),Money(row.TotalVnd,en),Money(row.CashDemoVnd,en),Money(row.StoreCreditVnd,en)}).ToList(),width,
                    [en?"TOTAL":"TỔNG CỘNG","",stats.Rows.Sum(r=>r.InvoiceCount).ToString("N0",en?En:Vi),stats.Rows.Sum(r=>r.Quantity).ToString("N0",en?En:Vi),Money(stats.TotalVnd,en),Money(SumMoney(stats.Rows.Select(r=>r.CashDemoVnd)),en),Money(SumMoney(stats.Rows.Select(r=>r.StoreCreditVnd)),en)]);
            else
            {
                var n=0;
                Grid(section,null,en?["#","Invoice","Issued","Customer","Staff","Payment","Invoice total","Adjustments","Net"]:["STT","Mã hóa đơn","Ngày phát hành","Khách hàng","Nhân viên","Thanh toán","Tổng hóa đơn","Điều chỉnh","Còn lại"],[.05,.13,.12,.17,.14,.12,.1,.08,.09],[false,false,false,false,false,false,true,true,true],
                    data.Invoices.Select(i=>new[]{(++n).ToString(CultureInfo.InvariantCulture),i.InvoiceNo??(en?"Draft":"Nháp"),Date(i.IssuedAt,en),i.CustomerName,i.StaffName,Payment(i.PaymentStatus,en),Money(i.GrandTotalVnd,en),Positive(i.CreditNoteTotalVnd)?"-"+Money(i.CreditNoteTotalVnd,en):"—",Money(i.NetVnd,en)}).ToList(),width,
                    [en?"TOTAL":"TỔNG CỘNG","","","","","",Money(SumMoney(data.Invoices.Select(i=>i.GrandTotalVnd)),en),Positive(SumMoney(data.Invoices.Select(i=>i.CreditNoteTotalVnd)))?"-"+Money(SumMoney(data.Invoices.Select(i=>i.CreditNoteTotalVnd)),en):"—",Money(SumMoney(data.Invoices.Select(i=>i.NetVnd)),en)]);
            }
        }
        // PDFsharp subsets Noto Sans without the accent glyphs its composite letters point to, so "Đã" prints as "Đa"
        // unless those glyphs are used elsewhere. One invisible line with every Vietnamese letter and mark keeps them in.
        var glyphs=section.AddParagraph(VietnameseGlyphs);glyphs.Format.Font.Size=1;glyphs.Format.Font.Color=Colors.White;glyphs.Format.SpaceBefore=0;
        var renderer=new PdfDocumentRenderer{Document=doc};renderer.RenderDocument();using var output=new MemoryStream();renderer.PdfDocument.Save(output,false);return output.ToArray();
    }

    private static string FilterDescription(InvoiceExportDataset data,bool en)
    {
        string Field(string field)=>field switch
        {
            "invoiceNo"=>en?"Invoice number":"Mã hóa đơn","issuedAt"=>en?"Issue date":"Ngày phát hành",
            "grandTotalVnd"=>en?"Invoice total":"Tổng hóa đơn","discountTotalVnd"=>en?"Discount":"Tổng giảm",
            "responsibleStaffId"=>en?"Responsible staff":"Nhân viên phụ trách","customerId"=>en?"Customer ID":"Mã khách hàng",
            "lifecycle"=>en?"Document status":"Trạng thái chứng từ","paymentStatus"=>en?"Payment status":"Trạng thái thanh toán",_=>field
        };
        string Value(InvoiceRuleFilter rule)
        {
            var value=rule.Value.ValueKind==JsonValueKind.String?rule.Value.GetString()!:rule.Value.ToString();
            if(rule.Field is "grandTotalVnd" or "discountTotalVnd")return Money(value,en);
            if(rule.Field=="responsibleStaffId")return data.Invoices.FirstOrDefault(i=>i.ResponsibleStaffId==value)?.StaffName??value;
            if(!en)return value switch{"issued"=>"Đã phát hành","draft"=>"Bản nháp","paid"=>"Đã thu đủ","unpaid"=>"Chưa thu","partially_paid"=>"Thu một phần","refunded"=>"Đã hoàn","partially_refunded"=>"Hoàn một phần",_=>value};
            return value;
        }
        string Node(FilterNode node)=>node switch
        {
            InvoiceRuleFilter rule=>$"{Field(rule.Field)} {rule.Op} {Value(rule)}",
            InvoiceGroupFilter group=>"("+string.Join(group.Logic=="AND"?(en?" AND ":" VÀ "):(en?" OR ":" HOẶC "),group.Children.Select(Node))+")",
            InvoiceNotFilter not=>(en?"NOT ":"KHÔNG ")+"("+Node(not.Child)+")",
            InvoiceNullFilter empty=>$"{Field(empty.Field)} {(empty.IsNull?(en?"is empty":"để trống"):(en?"is not empty":"không trống"))}",
            InvoiceProductFilter product=>(product.Mode=="contains"?(en?"Contains product: ":"Có sản phẩm: "):(en?"Excludes product: ":"Không có sản phẩm: "))+(data.Items.FirstOrDefault(i=>i.ProductId==product.ProductId)?.Name??product.ProductId.ToString()),
            _=>throw new InvalidOperationException("Unsupported validated filter.")
        };
        var parts=new List<string>();var query=data.Query;
        if(query.FromInclusive is not null)parts.Add((en?"From (inclusive): ":"Từ (bao gồm): ")+query.FromInclusive);
        if(query.ToExclusive is not null)parts.Add((en?"To (exclusive): ":"Đến (không bao gồm): ")+query.ToExclusive);
        if(!string.IsNullOrWhiteSpace(query.QuickSearch))parts.Add((en?"Search: ":"Tìm kiếm: ")+query.QuickSearch);
        if(query.Filter is not null)parts.Add(Node(query.Filter));
        if(query.Lifecycle is not null)parts.Add((en?"Document status: ":"Trạng thái chứng từ: ")+(query.Lifecycle=="draft"?(en?"Draft":"Bản nháp"):(en?"Issued":"Đã phát hành")));
        if(parts.Count==0)parts.Add(en?"All documents in your permitted scope":"Tất cả chứng từ trong phạm vi được phép");
        parts.Add((en?"Sort: ":"Sắp xếp: ")+string.Join(", ",query.Sort.Select(s=>Field(s.Field)+" "+(s.Direction=="asc"?(en?"ascending":"tăng dần"):(en?"descending":"giảm dần")))));
        return string.Join("; ",parts);
    }

    private static List<string> ChunkText(string text,int limit)
    {
        var chunks=new List<string>();
        while(text.Length>limit)
        {
            var boundary=text.LastIndexOfAny([' ','\n'],limit-1,limit);
            if(boundary<limit/2)boundary=limit;
            chunks.Add(text[..boundary]);text=text[boundary..];
        }
        chunks.Add(text);return chunks;
    }

    private sealed class ExportRow{public string RequestedBy{get;set;}="";public string Role{get;set;}="";public string Status{get;set;}="";public DateTimeOffset ExpiresAt{get;set;}public string QueryJson{get;set;}="{}";public string ManifestJson{get;set;}="{}";}
    private sealed class PermissionRow{public bool Allowed{get;set;}}
}
#pragma warning restore EF1002

internal sealed class BotZoneFontResolver(byte[] font):IFontResolver
{
    private static readonly object Gate=new();
    public static void Ensure(string fontPath)
    {
        lock(Gate)
        {
            if(GlobalFontSettings.FontResolver is BotZoneFontResolver)return;
            if(GlobalFontSettings.FontResolver is not null)throw new InvalidOperationException("BotZone PDF requires the configured local Noto Sans font resolver.");
            // Automatic encoding writes Windows-1252 letters (á, à, ô, í…) as WinAnsi, which this font then draws without their marks.
            GlobalFontSettings.DefaultFontEncoding=PdfSharp.Pdf.PdfFontEncoding.Unicode;
            GlobalFontSettings.FontResolver=new BotZoneFontResolver(File.ReadAllBytes(fontPath));
        }
    }
    // One embedded face; bold and italic are drawn from it so headings and totals still stand out.
    public FontResolverInfo? ResolveTypeface(string familyName,bool bold,bool italic)=>new("BotZoneNotoRegular",bold,italic);
    public byte[]? GetFont(string faceName)=>faceName=="BotZoneNotoRegular"?font:null;
}
