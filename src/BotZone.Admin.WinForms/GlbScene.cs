using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 20 (D88). A GLB (binary glTF 2.0) read into one triangle list in its default scene pose, so staff see the real
/// model before using it: its shape, colours and screen textures. Only what a preview needs is read: positions, normals,
/// the first UV set, node transforms, base colour and emissive (factor and texture), alpha. Animation, skins and morph
/// targets are not applied. The server has already checked the file (MediaService.ValidateGlb); a file this reader
/// cannot show raises <see cref="FormatException"/> with a sentence for the page.
/// </summary>
internal sealed class GlbScene
{
    internal sealed record Material(string Name, Vector3 Base, float Alpha, int BaseTexture, Vector3 Emissive, int EmissiveTexture, bool Blend, float Metallic, float Roughness);
    internal sealed record Texture(int Width, int Height, int[] Pixels);
    internal readonly record struct Part(int First, int Count, int Material);

    internal float[] Positions { get; private set; } = [];
    internal float[] Normals { get; private set; } = [];
    internal float[] Uvs { get; private set; } = [];
    internal int[] Indices { get; private set; } = [];
    internal List<Part> Parts { get; } = [];
    internal List<Material> Materials { get; } = [];
    internal List<Texture?> Textures { get; } = [];
    internal Vector3 Center { get; private set; }
    internal float Radius { get; private set; } = 1;
    internal Vector3 Min { get; private set; }
    internal Vector3 Max { get; private set; }
    internal int TriangleCount => Indices.Length / 3;
    internal int VertexCount => Positions.Length / 3;
    internal int NodeCount { get; private set; }
    internal int MeshCount { get; private set; }
    internal int TextureCount => Textures.Count;
    internal int AnimationCount { get; private set; }
    internal bool HasHinge { get; private set; }
    internal string[] Hotspots { get; private set; } = [];
    internal List<string> Notes { get; } = [];

    const int TriangleBudget = 1_500_000;

    internal static GlbScene Read(byte[] bytes)
    {
        try { return ReadCore(bytes); }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IndexOutOfRangeException or InvalidOperationException or KeyNotFoundException or JsonException or OverflowException or InvalidCastException)
        { throw new FormatException("Cấu trúc GLB không đọc được: " + ex.GetType().Name + "."); }
    }

    static GlbScene ReadCore(byte[] bytes)
    {
        if (bytes.Length < 28 || Encoding.ASCII.GetString(bytes, 0, 4) != "glTF") throw new FormatException("Tệp không phải GLB.");
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)) != 2) throw new FormatException("Chỉ xem được GLB phiên bản 2.");
        var jsonLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12));
        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16)) != 0x4E4F534A || 20 + jsonLength > bytes.Length) throw new FormatException("GLB thiếu phần JSON.");
        using var document = JsonDocument.Parse(bytes.AsMemory(20, jsonLength), new JsonDocumentOptions { MaxDepth = 64 });
        var root = document.RootElement;
        var binStart = 20 + jsonLength; var binLength = 0;
        if (binStart + 8 <= bytes.Length && BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(binStart + 4)) == 0x004E4942) { binLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(binStart)); binStart += 8; }
        var bin = new ArraySegment<byte>(bytes, binStart, Math.Min(binLength, bytes.Length - binStart));
        var scene = new GlbScene();
        JsonElement[] All(JsonElement e, string name) => e.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray().ToArray() : [];
        var views = All(root, "bufferViews"); var accessors = All(root, "accessors"); var meshes = All(root, "meshes"); var nodes = All(root, "nodes");
        scene.NodeCount = nodes.Length; scene.MeshCount = meshes.Length; scene.AnimationCount = All(root, "animations").Length;
        scene.HasHinge = nodes.Any(n => Str(n, "name") == "Hinge");
        scene.Hotspots = nodes.Select(n => Str(n, "name")).Where(n => n.StartsWith("Hotspot_", StringComparison.Ordinal)).ToArray();
        foreach (var e in All(root, "extensionsRequired")) if (e.GetString() is "KHR_draco_mesh_compression" or "EXT_meshopt_compression") throw new FormatException("Mô hình nén Draco/Meshopt: bản xem trước không giải nén được.");

        ArraySegment<byte> View(int index, out int stride)
        {
            var v = views[index]; stride = Int(v, "byteStride", 0);
            return bin.Slice(Int(v, "byteOffset", 0), Int(v, "byteLength", 0));
        }
        float[] Floats(int accessor, int components)
        {
            var a = accessors[accessor]; var count = Int(a, "count", 0); var type = Int(a, "componentType", 5126); var normalized = a.TryGetProperty("normalized", out var nz) && nz.ValueKind == JsonValueKind.True;
            var size = type switch { 5120 or 5121 => 1, 5122 or 5123 => 2, _ => 4 };
            var result = new float[count * components];
            if (!a.TryGetProperty("bufferView", out _)) return result;
            var data = View(Int(a, "bufferView", 0), out var stride); var offset = Int(a, "byteOffset", 0); if (stride == 0) stride = size * components;
            var span = data.AsSpan();
            for (var i = 0; i < count; i++)
            {
                var at = offset + i * stride;
                for (var c = 0; c < components; c++)
                {
                    var p = at + c * size;
                    result[i * components + c] = type switch
                    {
                        5126 => BinaryPrimitives.ReadSingleLittleEndian(span[p..]),
                        5121 => normalized ? span[p] / 255f : span[p],
                        5123 => normalized ? BinaryPrimitives.ReadUInt16LittleEndian(span[p..]) / 65535f : BinaryPrimitives.ReadUInt16LittleEndian(span[p..]),
                        5120 => normalized ? Math.Max((sbyte)span[p] / 127f, -1f) : (sbyte)span[p],
                        5122 => normalized ? Math.Max(BinaryPrimitives.ReadInt16LittleEndian(span[p..]) / 32767f, -1f) : BinaryPrimitives.ReadInt16LittleEndian(span[p..]),
                        _ => 0
                    };
                }
            }
            return result;
        }
        int[] Ints(int accessor)
        {
            var a = accessors[accessor]; var count = Int(a, "count", 0); var type = Int(a, "componentType", 5125);
            var data = View(Int(a, "bufferView", 0), out var stride); var offset = Int(a, "byteOffset", 0); var size = type == 5121 ? 1 : type == 5123 ? 2 : 4; if (stride == 0) stride = size;
            var span = data.AsSpan(); var result = new int[count];
            for (var i = 0; i < count; i++) { var p = offset + i * stride; result[i] = type == 5121 ? span[p] : type == 5123 ? BinaryPrimitives.ReadUInt16LittleEndian(span[p..]) : (int)BinaryPrimitives.ReadUInt32LittleEndian(span[p..]); }
            return result;
        }

        // Textures: the images embedded in the file, decoded by Windows and kept at most 1024 px on the longer side.
        var images = All(root, "images"); var textures = All(root, "textures");
        var decoded = new Dictionary<int, Texture?>();
        Texture? ImageAt(int index)
        {
            if (decoded.TryGetValue(index, out var t)) return t;
            t = null;
            if (index >= 0 && index < images.Length && images[index].TryGetProperty("bufferView", out _))
            {
                var data = View(Int(images[index], "bufferView", 0), out _);
                try { using var bitmap = MediaImaging.Decode(data.ToArray(), 1024); t = new Texture(bitmap.Width, bitmap.Height, MediaImaging.Pixels(bitmap)); }
                catch (MediaImaging.DecodeException ex) { scene.Notes.Add("Không đọc được một ảnh vân bề mặt: " + ex.Message); }
            }
            decoded[index] = t; return t;
        }
        foreach (var texture in textures) scene.Textures.Add(texture.TryGetProperty("source", out var source) && source.TryGetInt32(out var s) ? ImageAt(s) : null);
        foreach (var m in All(root, "materials"))
        {
            var pbr = m.TryGetProperty("pbrMetallicRoughness", out var p) ? p : default;
            var baseColor = Vec(pbr, "baseColorFactor", 4, [1, 1, 1, 1]);
            var emissive = Vec(m, "emissiveFactor", 3, [0, 0, 0]);
            var strength = m.TryGetProperty("extensions", out var ext) && ext.TryGetProperty("KHR_materials_emissive_strength", out var es) && es.TryGetProperty("emissiveStrength", out var esv) && esv.TryGetSingle(out var esf) ? esf : 1f;
            var transmission = ext.ValueKind == JsonValueKind.Object && ext.TryGetProperty("KHR_materials_transmission", out var tr) && tr.TryGetProperty("transmissionFactor", out var trv) && trv.TryGetSingle(out var trf) ? trf : 0f;
            var blend = Str(m, "alphaMode") == "BLEND" || transmission > 0.05f;
            var alpha = baseColor[3] * (transmission > 0.05f ? 1 - transmission * .7f : 1);
            scene.Materials.Add(new Material(Str(m, "name"), new Vector3(baseColor[0], baseColor[1], baseColor[2]), Math.Clamp(alpha, 0.05f, 1f),
                TextureIndex(pbr, "baseColorTexture"), new Vector3(emissive[0], emissive[1], emissive[2]) * Math.Min(strength, 1.5f), TextureIndex(m, "emissiveTexture"),
                blend && alpha < .999f, pbr.ValueKind == JsonValueKind.Object && pbr.TryGetProperty("metallicFactor", out var mf) && mf.TryGetSingle(out var mfv) ? mfv : 1f,
                pbr.ValueKind == JsonValueKind.Object && pbr.TryGetProperty("roughnessFactor", out var rf) && rf.TryGetSingle(out var rfv) ? rfv : 1f));
        }
        var fallback = scene.Materials.Count; scene.Materials.Add(new Material("", new Vector3(.8f, .8f, .8f), 1, -1, Vector3.Zero, -1, false, 0, .6f));

        var positions = new List<float>(); var normals = new List<float>(); var uvs = new List<float>(); var indices = new List<int>();
        var sceneIndex = Int(root, "scene", 0); var scenes = All(root, "scenes");
        var roots = scenes.Length > sceneIndex ? All(scenes[sceneIndex], "nodes").Select(x => x.GetInt32()).ToArray() : Enumerable.Range(0, nodes.Length).ToArray();
        var budgetHit = false;
        void Visit(int index, Matrix4x4 parent, int depth)
        {
            if (index < 0 || index >= nodes.Length || depth > 64) return;
            var node = nodes[index]; var world = Local(node) * parent;
            if (node.TryGetProperty("mesh", out var meshValue) && meshValue.TryGetInt32(out var meshIndex) && meshIndex >= 0 && meshIndex < meshes.Length)
                foreach (var primitive in All(meshes[meshIndex], "primitives"))
                {
                    if (Int(primitive, "mode", 4) != 4) continue;
                    if (!primitive.TryGetProperty("attributes", out var attributes) || !attributes.TryGetProperty("POSITION", out var pos)) continue;
                    var p = Floats(pos.GetInt32(), 3); var vertexCount = p.Length / 3;
                    var n = attributes.TryGetProperty("NORMAL", out var nor) ? Floats(nor.GetInt32(), 3) : null;
                    var t = attributes.TryGetProperty("TEXCOORD_0", out var tex) ? Floats(tex.GetInt32(), 2) : null;
                    var idx = primitive.TryGetProperty("indices", out var ind) ? Ints(ind.GetInt32()) : Enumerable.Range(0, vertexCount).ToArray();
                    if (indices.Count / 3 + idx.Length / 3 > TriangleBudget) { budgetHit = true; continue; }
                    var basis = positions.Count / 3; var first = indices.Count;
                    for (var i = 0; i < vertexCount; i++)
                    {
                        var v = Vector3.Transform(new Vector3(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]), world);
                        positions.Add(v.X); positions.Add(v.Y); positions.Add(v.Z);
                        var nn = n is not null && n.Length >= i * 3 + 3 ? Vector3.TransformNormal(new Vector3(n[i * 3], n[i * 3 + 1], n[i * 3 + 2]), world) : Vector3.Zero;
                        var len = nn.Length(); if (len > 1e-6f) nn /= len;
                        normals.Add(nn.X); normals.Add(nn.Y); normals.Add(nn.Z);
                        uvs.Add(t is not null && t.Length >= i * 2 + 2 ? t[i * 2] : 0); uvs.Add(t is not null && t.Length >= i * 2 + 2 ? t[i * 2 + 1] : 0);
                    }
                    for (var i = 0; i + 2 < idx.Length; i += 3)
                    {
                        if ((uint)idx[i] >= vertexCount || (uint)idx[i + 1] >= vertexCount || (uint)idx[i + 2] >= vertexCount) continue;
                        indices.Add(basis + idx[i]); indices.Add(basis + idx[i + 1]); indices.Add(basis + idx[i + 2]);
                    }
                    var material = primitive.TryGetProperty("material", out var mat) && mat.TryGetInt32(out var mi) && mi >= 0 && mi < fallback ? mi : fallback;
                    if (indices.Count > first) scene.Parts.Add(new Part(first / 3, (indices.Count - first) / 3, material));
                }
            foreach (var child in All(node, "children")) if (child.TryGetInt32(out var c)) Visit(c, world, depth + 1);
        }
        foreach (var r in roots) Visit(r, Matrix4x4.Identity, 0);
        if (indices.Count == 0) throw new FormatException("Mô hình không có tam giác nào để hiển thị.");
        if (budgetHit) scene.Notes.Add("Mô hình quá nhiều tam giác: bản xem trước bỏ bớt một số phần.");
        scene.Positions = positions.ToArray(); scene.Normals = normals.ToArray(); scene.Uvs = uvs.ToArray(); scene.Indices = indices.ToArray();
        // Vertices without normals get the normal of the faces they belong to.
        var missing = false; for (var i = 0; i < scene.Normals.Length && !missing; i += 3) missing = scene.Normals[i] == 0 && scene.Normals[i + 1] == 0 && scene.Normals[i + 2] == 0;
        if (missing) scene.FillNormals();
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        var used = new bool[scene.VertexCount]; foreach (var i in scene.Indices) used[i] = true;
        for (var i = 0; i < scene.VertexCount; i++) if (used[i]) { var v = new Vector3(scene.Positions[i * 3], scene.Positions[i * 3 + 1], scene.Positions[i * 3 + 2]); min = Vector3.Min(min, v); max = Vector3.Max(max, v); }
        scene.Min = min; scene.Max = max; scene.Center = (min + max) / 2;
        var radius = 0f; for (var i = 0; i < scene.VertexCount; i++) if (used[i]) radius = Math.Max(radius, Vector3.Distance(scene.Center, new Vector3(scene.Positions[i * 3], scene.Positions[i * 3 + 1], scene.Positions[i * 3 + 2])));
        scene.Radius = radius > 1e-6f ? radius : 1;
        return scene;
    }

    void FillNormals()
    {
        var sum = new Vector3[VertexCount];
        for (var t = 0; t < Indices.Length; t += 3)
        {
            int a = Indices[t], b = Indices[t + 1], c = Indices[t + 2];
            var pa = At(Positions, a); var face = Vector3.Cross(At(Positions, b) - pa, At(Positions, c) - pa);
            sum[a] += face; sum[b] += face; sum[c] += face;
        }
        for (var i = 0; i < VertexCount; i++)
        {
            if (Normals[i * 3] != 0 || Normals[i * 3 + 1] != 0 || Normals[i * 3 + 2] != 0) continue;
            var n = sum[i]; var len = n.Length(); if (len > 1e-9f) n /= len;
            Normals[i * 3] = n.X; Normals[i * 3 + 1] = n.Y; Normals[i * 3 + 2] = n.Z;
        }
    }
    static Vector3 At(float[] a, int i) => new(a[i * 3], a[i * 3 + 1], a[i * 3 + 2]);
    static Matrix4x4 Local(JsonElement node)
    {
        if (node.TryGetProperty("matrix", out var m) && m.ValueKind == JsonValueKind.Array && m.GetArrayLength() == 16)
        {
            var v = m.EnumerateArray().Select(x => x.GetSingle()).ToArray();
            return new Matrix4x4(v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8], v[9], v[10], v[11], v[12], v[13], v[14], v[15]);
        }
        var t = Vec(node, "translation", 3, [0, 0, 0]); var r = Vec(node, "rotation", 4, [0, 0, 0, 1]); var s = Vec(node, "scale", 3, [1, 1, 1]);
        return Matrix4x4.CreateScale(s[0], s[1], s[2]) * Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new Quaternion(r[0], r[1], r[2], r[3]))) * Matrix4x4.CreateTranslation(t[0], t[1], t[2]);
    }
    static float[] Vec(JsonElement e, string name, int n, float[] fallback)
    {
        if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out var a) || a.ValueKind != JsonValueKind.Array || a.GetArrayLength() < n) return fallback;
        return a.EnumerateArray().Take(n).Select(x => x.TryGetSingle(out var f) ? f : 0).ToArray();
    }
    static int TextureIndex(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var t) && t.TryGetProperty("index", out var i) && i.TryGetInt32(out var v) ? v : -1;
    static int Int(JsonElement e, string name, int fallback) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.TryGetInt32(out var i) ? i : fallback;
    static string Str(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

/// <summary>
/// Draws a <see cref="GlbScene"/> on the CPU: perspective camera around the model's centre, a key and a fill light, depth
/// buffer, perspective-correct texture lookup, colours mixed in linear light and shown in sRGB, see-through materials
/// blended after the solid ones, a soft contact shadow, and supersampling for smooth edges. About 0.1 s for a phone
/// model of 120 000 triangles at the stage size; while dragging the page renders without supersampling.
/// </summary>
internal static class GlbRenderer
{
    internal readonly record struct View(float Yaw, float Pitch, float Zoom)
    {
        internal static readonly View Front = new(0, 0, 1), ThreeQuarter = new(-0.52f, 0.2f, 1), Back = new(MathF.PI, 0.12f, 1), Side = new(-MathF.PI / 2, 0.08f, 1);
    }
    static readonly float[] ToLinear = Enumerable.Range(0, 256).Select(i => { var c = i / 255f; return c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f); }).ToArray();
    static readonly byte[] ToSrgb = Enumerable.Range(0, 4097).Select(i => { var c = i / 4096f; var s = c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f; return (byte)Math.Clamp((int)MathF.Round(s * 255), 0, 255); }).ToArray();

    internal static Bitmap Render(GlbScene scene, int width, int height, View view, int supersample, Color top, Color bottom)
    {
        width = Math.Max(8, width); height = Math.Max(8, height); supersample = Math.Clamp(supersample, 1, 3);
        int W = width * supersample, H = height * supersample;
        var color = new int[W * H]; var depth = new float[W * H];
        for (var y = 0; y < H; y++)
        {
            var t = y / (float)(H - 1);
            var c = (int)(0xFF000000 | (uint)Lerp(top.R, bottom.R, t) << 16 | (uint)Lerp(top.G, bottom.G, t) << 8 | (uint)Lerp(top.B, bottom.B, t));
            Array.Fill(color, c, y * W, W);
        }
        // Camera: the model turns about its centre; the camera stands on +Z looking back at it.
        const float fov = 26 * MathF.PI / 180;
        var rotation = Matrix4x4.CreateRotationY(view.Yaw) * Matrix4x4.CreateRotationX(view.Pitch);
        var distance = scene.Radius / MathF.Sin(fov / 2) * 1.04f / Math.Clamp(view.Zoom, 0.3f, 6f);
        var focal = Math.Min(W, H) / 2f / MathF.Tan(fov / 2);
        var n = scene.VertexCount;
        var sx = new float[n]; var sy = new float[n]; var iz = new float[n]; var diffuse = new float[n]; var shine = new float[n]; var rim = new float[n];
        var key = Vector3.Normalize(new Vector3(-0.45f, 0.65f, 0.62f)); var fill = Vector3.Normalize(new Vector3(0.6f, -0.15f, 0.55f)); var half = Vector3.Normalize(key + Vector3.UnitZ);
        float minX = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (var i = 0; i < n; i++)
        {
            var p = Vector3.Transform(new Vector3(scene.Positions[i * 3], scene.Positions[i * 3 + 1], scene.Positions[i * 3 + 2]) - scene.Center, rotation);
            var z = distance - p.Z; if (z < 1e-4f) z = 1e-4f;
            sx[i] = W / 2f + p.X * focal / z; sy[i] = H / 2f - p.Y * focal / z; iz[i] = 1 / z;
            var nn = Vector3.TransformNormal(new Vector3(scene.Normals[i * 3], scene.Normals[i * 3 + 1], scene.Normals[i * 3 + 2]), rotation);
            var towards = Vector3.Normalize(-p + new Vector3(0, 0, distance));
            if (Vector3.Dot(nn, towards) < 0) nn = -nn; // double-sided: light the side that faces the camera
            diffuse[i] = Math.Max(0, Vector3.Dot(nn, key)) * .78f + Math.Max(0, Vector3.Dot(nn, fill)) * .3f;
            shine[i] = MathF.Pow(Math.Max(0, Vector3.Dot(nn, half)), 48);
            rim[i] = MathF.Pow(1 - Math.Clamp(Vector3.Dot(nn, towards), 0, 1), 3);
            if (sx[i] < minX) minX = sx[i]; if (sx[i] > maxX) maxX = sx[i]; if (sy[i] > maxY) maxY = sy[i];
        }
        Shadow(color, W, H, (minX + maxX) / 2, Math.Min(H - 4, maxY + H * .015f), (maxX - minX) * .42f, H * .035f);
        Array.Fill(depth, 0f);
        var order = scene.Parts.OrderBy(p => scene.Materials[p.Material].Blend ? 1 : 0).ToList();
        foreach (var part in order)
        {
            var m = scene.Materials[part.Material];
            var baseTex = m.BaseTexture >= 0 && m.BaseTexture < scene.Textures.Count ? scene.Textures[m.BaseTexture] : null;
            var emTex = m.EmissiveTexture >= 0 && m.EmissiveTexture < scene.Textures.Count ? scene.Textures[m.EmissiveTexture] : null;
            var emissive = m.Emissive.LengthSquared() > 1e-6f;
            // Metals reflect their own colour; plastics and glass a white highlight.
            var specular = (1 - m.Roughness * .85f) * (0.25f + 0.75f * (1 - m.Metallic));
            var metalTint = m.Metallic;
            for (var t = part.First * 3; t < (part.First + part.Count) * 3; t += 3)
            {
                int a = scene.Indices[t], b = scene.Indices[t + 1], c = scene.Indices[t + 2];
                Triangle(scene, color, depth, W, H, a, b, c, sx, sy, iz, diffuse, shine, rim, m, baseTex, emTex, emissive, specular, metalTint);
            }
        }
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var output = supersample == 1 ? color : Downsample(color, W, H, supersample);
        var data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try { for (var y = 0; y < height; y++) Marshal.Copy(output, y * width, data.Scan0 + y * data.Stride, width); }
        finally { bitmap.UnlockBits(data); }
        return bitmap;
    }
    static int Lerp(int a, int b, float t) => (int)(a + (b - a) * t);

    static void Triangle(GlbScene s, int[] color, float[] depth, int W, int H, int a, int b, int c, float[] sx, float[] sy, float[] iz, float[] diffuse, float[] shine, float[] rim,
        GlbScene.Material m, GlbScene.Texture? baseTex, GlbScene.Texture? emTex, bool emissive, float specular, float metal)
    {
        float x0 = sx[a], y0 = sy[a], x1 = sx[b], y1 = sy[b], x2 = sx[c], y2 = sy[c];
        var area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0);
        if (MathF.Abs(area) < 1e-6f) return;
        var minX = Math.Max(0, (int)MathF.Floor(Math.Min(x0, Math.Min(x1, x2)))); var maxX = Math.Min(W - 1, (int)MathF.Ceiling(Math.Max(x0, Math.Max(x1, x2))));
        var minY = Math.Max(0, (int)MathF.Floor(Math.Min(y0, Math.Min(y1, y2)))); var maxY = Math.Min(H - 1, (int)MathF.Ceiling(Math.Max(y0, Math.Max(y1, y2))));
        if (minX > maxX || minY > maxY) return;
        var inv = 1 / area;
        float z0 = iz[a], z1 = iz[b], z2 = iz[c];
        float u0 = s.Uvs[a * 2] * z0, v0 = s.Uvs[a * 2 + 1] * z0, u1 = s.Uvs[b * 2] * z1, v1 = s.Uvs[b * 2 + 1] * z1, u2 = s.Uvs[c * 2] * z2, v2 = s.Uvs[c * 2 + 1] * z2;
        var textured = baseTex is not null || emTex is not null;
        var blend = m.Blend;
        for (var y = minY; y <= maxY; y++)
        {
            var py = y + .5f;
            for (var x = minX; x <= maxX; x++)
            {
                var px = x + .5f;
                var w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) * inv;
                var w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) * inv;
                var w2 = 1 - w0 - w1;
                if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                var z = w0 * z0 + w1 * z1 + w2 * z2;
                var k = y * W + x;
                if (z <= depth[k]) continue;
                float br = m.Base.X, bg = m.Base.Y, bb = m.Base.Z, er = m.Emissive.X, eg = m.Emissive.Y, eb = m.Emissive.Z;
                if (textured)
                {
                    var u = (w0 * u0 + w1 * u1 + w2 * u2) / z; var v = (w0 * v0 + w1 * v1 + w2 * v2) / z;
                    if (baseTex is not null) { var p = Sample(baseTex, u, v); br *= ToLinear[(p >> 16) & 255]; bg *= ToLinear[(p >> 8) & 255]; bb *= ToLinear[p & 255]; }
                    if (emTex is not null) { var p = Sample(emTex, u, v); er *= ToLinear[(p >> 16) & 255]; eg *= ToLinear[(p >> 8) & 255]; eb *= ToLinear[p & 255]; }
                }
                var d = w0 * diffuse[a] + w1 * diffuse[b] + w2 * diffuse[c];
                var sp = (w0 * shine[a] + w1 * shine[b] + w2 * shine[c]) * specular;
                var rm = (w0 * rim[a] + w1 * rim[b] + w2 * rim[c]) * .12f;
                var light = .16f + d;
                float r = br * light + sp * (1 - metal + metal * br * 3) + rm, g = bg * light + sp * (1 - metal + metal * bg * 3) + rm, bl = bb * light + sp * (1 - metal + metal * bb * 3) + rm;
                if (emissive) { r += er; g += eg; bl += eb; }
                int R = ToSrgb[Math.Clamp((int)(r * 4096), 0, 4096)], G = ToSrgb[Math.Clamp((int)(g * 4096), 0, 4096)], B = ToSrgb[Math.Clamp((int)(bl * 4096), 0, 4096)];
                if (blend)
                {
                    var alpha = m.Alpha; var under = color[k];
                    R = (int)(R * alpha + ((under >> 16) & 255) * (1 - alpha)); G = (int)(G * alpha + ((under >> 8) & 255) * (1 - alpha)); B = (int)(B * alpha + (under & 255) * (1 - alpha));
                }
                else depth[k] = z;
                color[k] = unchecked((int)0xFF000000) | R << 16 | G << 8 | B;
            }
        }
    }
    static int Sample(GlbScene.Texture t, float u, float v)
    {
        u -= MathF.Floor(u); v -= MathF.Floor(v);
        var x = Math.Min(t.Width - 1, (int)(u * t.Width)); var y = Math.Min(t.Height - 1, (int)(v * t.Height));
        return t.Pixels[y * t.Width + x];
    }
    static void Shadow(int[] color, int W, int H, float cx, float cy, float rx, float ry)
    {
        if (rx < 2 || ry < 1) return;
        int x0 = Math.Max(0, (int)(cx - rx * 1.6f)), x1 = Math.Min(W - 1, (int)(cx + rx * 1.6f)), y0 = Math.Max(0, (int)(cy - ry * 2.2f)), y1 = Math.Min(H - 1, (int)(cy + ry * 2.2f));
        for (var y = y0; y <= y1; y++)
            for (var x = x0; x <= x1; x++)
            {
                var dx = (x - cx) / rx; var dy = (y - cy) / ry; var e = dx * dx + dy * dy;
                if (e >= 2.4f) continue;
                var dark = .22f * MathF.Exp(-e * 1.4f); var k = y * W + x; var p = color[k];
                color[k] = unchecked((int)0xFF000000) | (int)(((p >> 16) & 255) * (1 - dark)) << 16 | (int)(((p >> 8) & 255) * (1 - dark)) << 8 | (int)((p & 255) * (1 - dark));
            }
    }
    static int[] Downsample(int[] source, int W, int H, int s)
    {
        int w = W / s, h = H / s; var result = new int[w * h]; var count = s * s;
        for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0;
                for (var j = 0; j < s; j++) { var row = (y * s + j) * W + x * s; for (var i = 0; i < s; i++) { var p = source[row + i]; r += (p >> 16) & 255; g += (p >> 8) & 255; b += p & 255; } }
                result[y * w + x] = unchecked((int)0xFF000000) | r / count << 16 | g / count << 8 | b / count;
            }
        return result;
    }
}
