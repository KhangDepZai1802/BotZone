using System.Text.Json;
using BotZone.Contracts;
namespace BotZone.Infrastructure.Services;

/// <summary>
/// Module 20 · Thư viện media (D87). The public files content staff upload for the storefront, newest first across the
/// whole library (sorted before paging, the id as tie-break), each with what a person needs to pick the right one: the
/// file's own name (stored since D87; older files have none), who uploaded it, its size in pixels or the facts of a 3D
/// model, and where the home page uses it: the draft being edited, the version customers see now, or only older
/// versions. Filters: images or models, in use or not, and words (name, source, licence, person) or a file's SHA-256,
/// so a client can tell a file is already in the library before sending it again. Owner and content staff, read only.
/// </summary>
public static class MediaLibrary
{
    public sealed record Filter(string Kind = "", string Use = "");
    public sealed record Use(string Place, string Page, int? Version, int Section, string SectionId, string Title, string Field);

    public static async Task<object> Read(SqlStore sql, Actor a, string q, int page, int pageSize, Filter f)
    {
        Access.Require(a, "owner", "content_staff");
        q = q.Trim(); if (q.Length > 200) q = q[..200];
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 100);
        var (uses, history, landing) = await Places(sql);
        // "In use" means customers see it now or the draft about to be published has it; older versions alone do not count.
        var inUse = uses.Where(x => x.Value.Count > 0).Select(x => x.Key).ToArray();

        var values = new List<object?>();
        string P(object? v) { values.Add(v); return "$" + values.Count; }
        var search = new List<string> { "m.visibility='public'" };
        if (q.Length > 0)
        {
            var p = P(q);
            search.Add($"((COALESCE(m.metadata->>'fileName','')||' '||COALESCE(m.source_url,'')||' '||COALESCE(m.license_note,'')||' '||COALESCE(u.name,'')||' '||COALESCE(s.staff_code,'')||' '||m.mime||' '||m.id::text) ILIKE '%'||{p}||'%' OR m.checksum=lower({p}))");
        }
        var used = $"m.id = ANY({P(inUse)})";
        string Kind(string kind) => kind == "model" ? "m.mime='model/gltf-binary'" : "m.mime LIKE 'image/%'";
        string UseOf(string use) => use == "used" ? used : $"NOT ({used})";
        var scope = search.ToList();
        if (f.Kind is "image" or "model") scope.Add(Kind(f.Kind));
        if (f.Use is "used" or "unused") scope.Add(UseOf(f.Use));
        static string Where(IEnumerable<string> parts) => " WHERE " + string.Join(" AND ", parts);
        const string Source = """FROM media_assets m LEFT JOIN "user" u ON u.id=m.owner_user_id LEFT JOIN staff_profiles s ON s.user_id=m.owner_user_id""";
        var args = values.ToArray();

        var rows = await sql.Rows($"""
            SELECT m.id,m.mime,m.size_bytes,m.validation_status,m.source_url,m.license_note,m.created_at,m.checksum,m.metadata,
              COALESCE(u.name,'') uploader_name,s.role uploader_role,s.staff_code uploader_code
            {Source}{Where(scope)} ORDER BY m.created_at DESC,m.id DESC LIMIT {pageSize} OFFSET {(page - 1) * pageSize}
            """, args);
        var total = await sql.One($"SELECT count(*)::int n {Source}{Where(scope)}", args);
        // Each figure beside a filter counts under the other filter and the words, the way the audit page counts (D79).
        var byKind = f.Use is "used" or "unused" ? search.Append(UseOf(f.Use)) : search;
        var byUse = f.Kind is "image" or "model" ? search.Append(Kind(f.Kind)) : search;
        var counts = await sql.One($"""
            SELECT (SELECT count(*)::int {Source}{Where(byKind)}) all_kinds,
              (SELECT count(*)::int {Source}{Where(byKind.Append(Kind("image")))}) images,
              (SELECT count(*)::int {Source}{Where(byKind.Append(Kind("model")))}) models,
              (SELECT count(*)::int {Source}{Where(byUse)}) all_uses,
              (SELECT count(*)::int {Source}{Where(byUse.Append(UseOf("used")))}) used,
              (SELECT count(*)::int {Source}{Where(byUse.Append(UseOf("unused")))}) unused
            """, args);

        var list = rows.Select(r =>
        {
            var id = r.G("id"); var meta = r.J("metadata"); var mime = r.S("mime");
            var model = mime == "model/gltf-binary";
            return new Dictionary<string, object?>
            {
                ["id"] = id, ["kind"] = model ? "model" : "image", ["mime"] = mime, ["size_bytes"] = r.S("size_bytes"), ["validation_status"] = r.S("validation_status"),
                ["file_name"] = Text(meta, "fileName"), ["source_url"] = r.GetValueOrDefault("source_url"), ["license_note"] = r.GetValueOrDefault("license_note"),
                ["created_at"] = r.GetValueOrDefault("created_at"), ["checksum"] = r.S("checksum"),
                ["uploader_name"] = r.S("uploader_name"), ["uploader_role"] = r.GetValueOrDefault("uploader_role"), ["uploader_code"] = r.GetValueOrDefault("uploader_code"),
                ["width"] = Number(meta, "width"), ["height"] = Number(meta, "height"),
                ["model"] = model ? new
                {
                    supportsFold = Flag(meta, "supportsFold"), supportsColor = Flag(meta, "supportsColor"),
                    materials = Strings(meta, "materials"), hotspots = Strings(meta, "hotspots"),
                    mobileBudgetExceeded = Flag(meta, "mobileBudgetExceeded"), laptopBudgetExceeded = Flag(meta, "laptopBudgetExceeded")
                } : null,
                ["in_use"] = uses.TryGetValue(id, out var u) && u.Count > 0,
                ["uses"] = uses.TryGetValue(id, out var x) ? x.Select(y => new { place = y.Place, page = y.Page, version = y.Version, section = y.Section, sectionId = y.SectionId, title = y.Title, field = y.Field }).ToList() : [],
                ["history"] = history.TryGetValue(id, out var h) ? h.OrderByDescending(v => v).ToList() : []
            };
        }).ToList();
        return new
        {
            rows = list,
            columns = list.FirstOrDefault()?.Keys.ToArray() ?? [],
            totalCount = total.I("n"), page, pageSize,
            counts = new { all = counts.I("all_kinds"), image = counts.I("images"), model = counts.I("models"), allUses = counts.I("all_uses"), used = counts.I("used"), unused = counts.I("unused") },
            landing
        };
    }

    /// <summary>
    /// Where the home page uses each library file: the draft, and the version each page shows now (its latest
    /// publication). Versions that are no longer shown are listed by number only (<c>history</c>): a restore can bring
    /// them back, so the file is not lost to them, but customers do not see it.
    /// </summary>
    static async Task<(Dictionary<Guid, List<Use>> Uses, Dictionary<Guid, HashSet<int>> History, object Landing)> Places(SqlStore sql)
    {
        var uses = new Dictionary<Guid, List<Use>>();
        void Scan(string place, string page, int? version, JsonElement sections)
        {
            if (sections.ValueKind != JsonValueKind.Array) return;
            var index = 0;
            foreach (var section in sections.EnumerateArray())
            {
                index++;
                if (section.ValueKind != JsonValueKind.Object) continue;
                foreach (var field in new[] { "poster", "model" })
                {
                    if (!section.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String) continue;
                    var text = value.GetString()!;
                    if (!text.StartsWith("/api/media/", StringComparison.Ordinal) || !Guid.TryParse(text[11..], out var id)) continue;
                    var title = section.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.Object && t.TryGetProperty("vi", out var vi) && vi.ValueKind == JsonValueKind.String ? vi.GetString()! : "";
                    var sectionId = section.TryGetProperty("id", out var sid) && sid.ValueKind == JsonValueKind.String ? sid.GetString()! : "";
                    if (!uses.TryGetValue(id, out var list)) uses[id] = list = [];
                    list.Add(new Use(place, page, version, index, sectionId, title, field));
                }
            }
        }
        var drafts = await sql.Rows("SELECT p.slug,d.revision,d.sections,d.updated_at FROM landing_drafts d JOIN landing_pages p ON p.id=d.page_id ORDER BY p.slug");
        foreach (var d in drafts) Scan("draft", d.S("slug"), null, d.J("sections"));
        var live = await sql.Rows("""
            SELECT DISTINCT ON (p.page_id) pg.slug,v.id version_id,v.version_no,v.sections,p.published_at
            FROM landing_publications p JOIN landing_versions v ON v.id=p.version_id JOIN landing_pages pg ON pg.id=p.page_id
            ORDER BY p.page_id,p.published_at DESC,p.id DESC
            """);
        foreach (var v in live) Scan("live", v.S("slug"), v.I("version_no"), v.J("sections"));
        var shown = live.Select(v => v.G("version_id")).ToArray();
        var history = new Dictionary<Guid, HashSet<int>>();
        foreach (var r in await sql.Rows("SELECT r.media_id,v.version_no FROM landing_media_refs r JOIN landing_versions v ON v.id=r.landing_version_id WHERE NOT (v.id = ANY($1))", (object)shown))
        {
            var id = r.G("media_id");
            if (!history.TryGetValue(id, out var set)) history[id] = set = [];
            set.Add(r.I("version_no"));
        }
        var home = drafts.FirstOrDefault(d => d.S("slug") == "home");
        var homeLive = live.FirstOrDefault(v => v.S("slug") == "home");
        var landing = new { draftRevision = home?.I("revision"), draftUpdatedAt = home?.GetValueOrDefault("updated_at"), liveVersion = homeLive?.I("version_no"), publishedAt = homeLive?.GetValueOrDefault("published_at") };
        return (uses, history, landing);
    }

    static string? Text(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
    static int? Number(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;
    static bool Flag(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.True;
    static string[] Strings(JsonElement json, string key) => json.ValueKind == JsonValueKind.Object && json.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Array ? v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToArray() : [];
}
