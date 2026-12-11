using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BotZone.Admin.WinForms;

/// <summary>One block of the home page as the server stores it (draft, published version or public read).</summary>
internal sealed class LandingSection
{
    [JsonExtensionData] public Dictionary<string, JsonElement>? AdditionalConfiguration { get; set; }
    public string Id { get; set; } = ""; public string Type { get; set; } = "hero"; public Bilingual Title { get; set; } = new("", ""); public Bilingual Subtitle { get; set; } = new("", "");
    public string ProductSlug { get; set; } = ""; public string Poster { get; set; } = ""; public string Model { get; set; } = ""; public List<string> Colors { get; set; } = ["#5b2333", "#b7d8e5"];
    public string Preset { get; set; } = "float"; public decimal Camera { get; set; } = 5; public decimal Tilt { get; set; } = 12; public decimal Light { get; set; } = 2; public decimal Speed { get; set; } = 1; public decimal Fold { get; set; } = 70;
    internal static List<LandingSection> Read(JsonElement sections) => sections.ValueKind == JsonValueKind.Array ? JsonSerializer.Deserialize<List<LandingSection>>(sections, ApiClient.Json) ?? [] : [];
    internal LandingSection Copy() => JsonSerializer.Deserialize<LandingSection>(JsonSerializer.Serialize(this, ApiClient.Json), ApiClient.Json)!;
    /// <summary>What the storefront draws for this kind of block (LandingRenderer): hero and duo show the picture and the 3D scene,
    /// collection and benefits never do, and benefits shows neither the title nor the description.</summary>
    internal bool ShowsScene => Type is "hero" or "duo";
    internal bool ShowsText => Type != "benefits";
    internal string Text(string field, string locale) => field == "title" ? (locale == "en" ? Title.En : Title.Vi) : (locale == "en" ? Subtitle.En : Subtitle.Vi);
    internal bool Complete => new[] { Title.Vi, Title.En, Subtitle.Vi, Subtitle.En }.All(x => !string.IsNullOrWhiteSpace(x));
}
internal sealed record Bilingual(string Vi, string En);

/// <summary>A field of a block whose value differs between the page customers see and the draft.</summary>
internal sealed record FieldChange(string Field, string Label, string Live, string Draft);

/// <summary>Where a draft block stands against the published page: new, moved, changed in some fields, or the same.</summary>
internal sealed record BlockState(LandingSection Block, int Index, LandingSection? Live, int LiveIndex, IReadOnlyList<FieldChange> Changes)
{
    internal bool IsNew => Live is null;
    internal bool Moved => Live is not null && LiveIndex != Index;
    internal bool Differs => IsNew || Moved || Changes.Count > 0;
    internal FieldChange? Change(string field) => Changes.FirstOrDefault(c => c.Field == field);
}

/// <summary>The draft held on screen (unsaved edits included) against the public read of /api/landing.</summary>
internal sealed record LandingComparison(IReadOnlyList<BlockState> Blocks, IReadOnlyList<(LandingSection Block, int Index)> Removed, bool LiveKnown)
{
    internal int ChangedCount => Blocks.Count(b => b.Differs);
    internal bool Same => LiveKnown && Removed.Count == 0 && Blocks.All(b => !b.Differs);
    internal BlockState? Of(string id) => Blocks.FirstOrDefault(b => b.Block.Id == id);
    /// <summary>"1 khối đổi, bỏ 1 khối": what a publish would change, in a few words.</summary>
    internal string Summary()
    {
        var parts = new List<string>();
        var added = Blocks.Count(b => b.IsNew); var changed = Blocks.Count(b => !b.IsNew && b.Changes.Count > 0); var moved = Blocks.Count(b => !b.IsNew && b.Changes.Count == 0 && b.Moved);
        if (changed > 0) parts.Add($"{changed} khối đổi nội dung");
        if (added > 0) parts.Add($"thêm {added} khối");
        if (Removed.Count > 0) parts.Add($"bỏ {Removed.Count} khối");
        if (moved > 0) parts.Add($"{moved} khối đổi chỗ");
        return string.Join(", ", parts);
    }
}

internal static class LandingText
{
    internal static readonly (string Field, string Label)[] Fields =
    [
        ("type", "Loại khối"), ("titleVi", "Tiêu đề tiếng Việt"), ("titleEn", "Tiêu đề tiếng Anh"), ("subtitleVi", "Mô tả tiếng Việt"), ("subtitleEn", "Mô tả tiếng Anh"),
        ("productSlug", "Sản phẩm liên kết"), ("poster", "Ảnh đại diện"), ("model", "Mô hình 3D"), ("preset", "Mẫu chuyển động"), ("colors", "Màu đại diện"),
        ("camera", "Khoảng cách camera"), ("tilt", "Mức nghiêng"), ("light", "Ánh sáng"), ("speed", "Tốc độ"), ("fold", "Góc mở Duo")
    ];
    internal static string Kind(string type) => type switch { "hero" => "Giới thiệu sản phẩm", "duo" => "Điện thoại gập", "collection" => "Bộ sưu tập", "benefits" => "Lợi ích", _ => type };
    internal static string ShortKind(string type) => type switch { "hero" => "Hero", "duo" => "Duo", "collection" => "Bộ sưu tập", "benefits" => "Lợi ích", _ => type };
    internal static string Preset(string value) => value switch { "float" => "Nghiêng nhẹ", "rotate" => "Xoay", "fold" => "Mở/gập", _ => value };
    internal static string Number(decimal value) => value.ToString("0.#", CultureInfo.GetCultureInfo("vi-VN"));
    internal static string Title(LandingSection s) => string.IsNullOrWhiteSpace(s.Title.Vi) ? "(chưa có tiêu đề)" : s.Title.Vi.Trim();
    internal static string Raw(LandingSection s, string field) => field switch
    {
        "type" => s.Type, "titleVi" => s.Title.Vi, "titleEn" => s.Title.En, "subtitleVi" => s.Subtitle.Vi, "subtitleEn" => s.Subtitle.En, "productSlug" => s.ProductSlug,
        "poster" => s.Poster, "model" => s.Model, "preset" => s.Preset, "colors" => string.Join(", ", s.Colors.Select(c => c.Trim().ToUpperInvariant())),
        "camera" => Number(s.Camera), "tilt" => Number(s.Tilt), "light" => Number(s.Light), "speed" => Number(s.Speed), "fold" => Number(s.Fold), _ => ""
    };
    /// <summary>Compares field by field by id. <paramref name="name"/> turns a stored value (a slug, a path) into what the reader knows.</summary>
    internal static LandingComparison Compare(IReadOnlyList<LandingSection> draft, IReadOnlyList<LandingSection>? live, Func<string, string, string> name)
    {
        if (live is null) return new(draft.Select((b, i) => new BlockState(b, i, null, -1, [])).ToList(), [], false);
        var blocks = new List<BlockState>();
        for (var i = 0; i < draft.Count; i++)
        {
            var b = draft[i]; var at = -1; for (var j = 0; j < live.Count; j++) if (live[j].Id == b.Id) { at = j; break; }
            if (at < 0) { blocks.Add(new(b, i, null, -1, [])); continue; }
            var old = live[at]; var changes = new List<FieldChange>();
            foreach (var (field, label) in Fields)
            {
                var a = Raw(old, field); var c = Raw(b, field);
                if (!string.Equals(a.Trim(), c.Trim(), field is "colors" ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)) changes.Add(new(field, label, name(field, a), name(field, c)));
            }
            blocks.Add(new(b, i, old, at, changes));
        }
        var removed = live.Select((b, i) => (b, i)).Where(x => draft.All(d => d.Id != x.b.Id)).ToList();
        return new(blocks, removed, true);
    }
}

/// <summary>
/// The pictures the preview draws. Library images come from /api/media like module 20 shows them; the storefront's own
/// pictures (public/media, public/models/v003) are not served by the API, so small copies ship inside the admin.
/// </summary>
internal sealed class PosterArt : IDisposable
{
    private readonly ApiClient api;
    private readonly Dictionary<string, Image?> cache = [];
    private readonly HashSet<string> loading = [], failed = [];
    internal event Action? Arrived;
    internal PosterArt(ApiClient api) => this.api = api;
    internal static string? Bundled(string path)
    {
        var file = path.StartsWith("/media/", StringComparison.Ordinal) ? path[7..] : path.StartsWith("/models/v003/", StringComparison.Ordinal) ? path[13..] : null;
        if (file is null || file.Contains('/')) return null;
        var name = Path.GetFileNameWithoutExtension(file);
        return name.Length > 0 && name.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ? "BotZone.Posters." + name + ".png" : null;
    }
    internal bool Failed(string path) => failed.Contains(path);
    internal bool Loading(string path) => loading.Contains(path);
    /// <summary>The picture if it is ready; otherwise starts reading it once and raises <see cref="Arrived"/> when done.</summary>
    internal Image? Get(string path)
    {
        if (path.Length == 0) return null;
        if (cache.TryGetValue(path, out var image)) return image;
        if (Bundled(path) is { } resource)
        {
            using var stream = typeof(PosterArt).Assembly.GetManifestResourceStream(resource);
            Image? art = null; if (stream is not null) { using var source = Image.FromStream(stream); art = new Bitmap(source); } else failed.Add(path);
            cache[path] = art; return art;
        }
        if (!path.StartsWith("/api/media/", StringComparison.Ordinal) || !Guid.TryParse(path[11..], out _)) { failed.Add(path); cache[path] = null; return null; }
        if (loading.Add(path)) _ = ReadAsync(path);
        return null;
    }
    private async Task ReadAsync(string path)
    {
        Image? art = null;
        try { var bytes = await api.GetBytesAsync(path.TrimStart('/')); art = await Task.Run(() => (Image)MediaImaging.Decode(bytes, 900)); }
        catch (Exception) { failed.Add(path); }
        loading.Remove(path); if (disposed) { art?.Dispose(); return; }
        cache[path] = art; Arrived?.Invoke();
    }
    private bool disposed;
    public void Dispose() { disposed = true; foreach (var image in cache.Values) image?.Dispose(); cache.Clear(); }
}
