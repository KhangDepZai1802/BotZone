using System.Buffers.Binary;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace BotZone.Admin.WinForms;

/// <summary>
/// Module 20 (D88). Reads library files on this computer. Images go through Windows Imaging Component, the decoder
/// Windows itself uses, so WebP shows as well as JPEG and PNG (GDI+ cannot read WebP). Nothing is added to the app:
/// WIC ships with Windows; a WebP file on a machine without the WebP codec says so instead of failing silently.
/// </summary>
internal static class MediaImaging
{
    internal const int ImageLimit = 5 * 1024 * 1024, ModelLimit = 20 * 1024 * 1024;
    internal const long PixelLimit = 20_000_000;

    /// <summary>What the content is, from its first bytes, the way the server tells (MediaService): not from the file name.</summary>
    internal static string Sniff(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 })) return "image/png";
        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff) return "image/jpeg";
        if (bytes.Length >= 12 && Ascii(bytes, 0, 4) == "RIFF" && Ascii(bytes, 8, 4) == "WEBP") return "image/webp";
        if (bytes.Length >= 4 && Ascii(bytes, 0, 4) == "glTF") return "model/gltf-binary";
        var head = Encoding.UTF8.GetString(bytes[..Math.Min(bytes.Length, 512)]).TrimStart('﻿', ' ', '\r', '\n', '\t').ToLowerInvariant();
        if (head.StartsWith("<svg", StringComparison.Ordinal) || head.StartsWith("<?xml", StringComparison.Ordinal) && head.Contains("<svg", StringComparison.Ordinal)) return "image/svg+xml";
        if (head.StartsWith("<!doctype html", StringComparison.Ordinal) || head.StartsWith("<html", StringComparison.Ordinal)) return "text/html";
        if (bytes.Length >= 6 && Ascii(bytes, 0, 3) == "GIF") return "image/gif";
        if (bytes.Length >= 2 && bytes[0] == (byte)'B' && bytes[1] == (byte)'M') return "image/bmp";
        if (bytes.Length >= 4 && (Ascii(bytes, 0, 4) == "II*\0" || Ascii(bytes, 0, 4) == "MM\0*")) return "image/tiff";
        if (bytes.Length >= 12 && Ascii(bytes, 4, 4) == "ftyp") return Ascii(bytes, 8, 4) is "heic" or "heix" or "mif1" or "avif" ? "image/heic" : "video/mp4";
        if (bytes.Length >= 4 && Ascii(bytes, 0, 4) == "%PDF") return "application/pdf";
        return "";
    }
    static string Ascii(ReadOnlySpan<byte> bytes, int start, int length) => Encoding.ASCII.GetString(bytes.Slice(start, length));

    internal static string KindName(string mime) => mime switch
    {
        "image/png" => "PNG", "image/jpeg" => "JPEG", "image/webp" => "WebP", "model/gltf-binary" => "GLB · mô hình 3D",
        "image/svg+xml" => "SVG", "text/html" => "HTML", "image/gif" => "GIF", "image/bmp" => "BMP", "image/tiff" => "TIFF", "image/heic" => "HEIC/AVIF", "video/mp4" => "video", "application/pdf" => "PDF",
        _ => "không rõ loại"
    };

    /// <summary>Size in pixels read from the header alone, or null when the header does not say.</summary>
    internal static Size? Dimensions(ReadOnlySpan<byte> b, string mime)
    {
        try
        {
            switch (mime)
            {
                case "image/png" when b.Length >= 24: return new Size((int)BinaryPrimitives.ReadUInt32BigEndian(b.Slice(16, 4)), (int)BinaryPrimitives.ReadUInt32BigEndian(b.Slice(20, 4)));
                case "image/jpeg":
                    for (var o = 2; o + 9 < b.Length;)
                    {
                        if (b[o] != 0xff) return null;
                        var marker = b[o + 1]; if (marker == 0xff) { o++; continue; }
                        if (marker is 0xd8 or 0x01 || marker is >= 0xd0 and <= 0xd7) { o += 2; continue; }
                        var size = BinaryPrimitives.ReadUInt16BigEndian(b.Slice(o + 2, 2));
                        if (marker is 0xc0 or 0xc1 or 0xc2) return new Size(BinaryPrimitives.ReadUInt16BigEndian(b.Slice(o + 7, 2)), BinaryPrimitives.ReadUInt16BigEndian(b.Slice(o + 5, 2)));
                        o += 2 + size;
                    }
                    return null;
                case "image/webp":
                    for (var o = 12; o + 8 <= b.Length;)
                    {
                        var type = Ascii(b, o, 4); var size = (int)BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(o + 4, 4)); var s = o + 8;
                        if (type == "VP8 " && s + 10 <= b.Length) return new Size(BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(s + 6, 2)) & 0x3fff, BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(s + 8, 2)) & 0x3fff);
                        if (type == "VP8L" && s + 5 <= b.Length) return new Size(1 + b[s + 1] + ((b[s + 2] & 0x3f) << 8), 1 + (b[s + 2] >> 6) + (b[s + 3] << 2) + ((b[s + 4] & 0x0f) << 10));
                        if (type == "VP8X" && s + 10 <= b.Length) return new Size(1 + b[s + 4] + (b[s + 5] << 8) + (b[s + 6] << 16), 1 + b[s + 7] + (b[s + 8] << 8) + (b[s + 9] << 16));
                        if (size < 0) return null; o = s + size + (size & 1);
                    }
                    return null;
            }
        }
        catch (ArgumentOutOfRangeException) { }
        return null;
    }

    internal sealed class DecodeException(string message, bool missingCodec = false) : Exception(message) { internal bool MissingCodec { get; } = missingCodec; }

    /// <summary>
    /// Decodes an image with WIC, scaled down so its longer side is at most <paramref name="maxSide"/> (0 keeps the full
    /// size). The result is a 32-bit ARGB bitmap the caller owns and disposes.
    /// </summary>
    internal static Bitmap Decode(byte[] bytes, int maxSide = 0)
    {
        var factory = (IWICImagingFactory)new WICImagingFactory();
        IStream? stream = null; IWICBitmapDecoder? decoder = null; IWICBitmapFrameDecode? frame = null; IWICBitmapScaler? scaler = null; IWICFormatConverter? converter = null;
        try
        {
            stream = SHCreateMemStream(bytes, (uint)bytes.Length) ?? throw new DecodeException("Không đọc được tệp.");
            try { decoder = factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0); }
            catch (COMException ex) when ((uint)ex.HResult == 0x88982F50) { throw new DecodeException("Máy này chưa có bộ đọc " + KindName(Sniff(bytes)) + " của Windows.", true); }
            catch (COMException) { throw new DecodeException("Tệp ảnh hỏng hoặc không đúng định dạng."); }
            frame = decoder.GetFrame(0);
            frame.GetSize(out var width, out var height);
            if (width == 0 || height == 0) throw new DecodeException("Ảnh không có kích thước.");
            IWICBitmapSource source = frame;
            var (w, h) = ((int)width, (int)height);
            if (maxSide > 0 && Math.Max(w, h) > maxSide)
            {
                var scale = maxSide / (double)Math.Max(w, h);
                w = Math.Max(1, (int)Math.Round(w * scale)); h = Math.Max(1, (int)Math.Round(h * scale));
                scaler = factory.CreateBitmapScaler(); scaler.Initialize(source, (uint)w, (uint)h, 3 /* Fant */); source = scaler;
            }
            converter = factory.CreateFormatConverter();
            var format = Bgra32; converter.Initialize(source, ref format, 0, IntPtr.Zero, 0, 0);
            var bitmap = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try { converter.CopyPixels(IntPtr.Zero, (uint)data.Stride, (uint)(data.Stride * h), data.Scan0); }
            catch (COMException) { bitmap.UnlockBits(data); bitmap.Dispose(); throw new DecodeException("Tệp ảnh hỏng hoặc bị cắt."); }
            bitmap.UnlockBits(data);
            return bitmap;
        }
        catch (COMException) { throw new DecodeException("Tệp ảnh hỏng hoặc không đúng định dạng."); }
        catch (InvalidCastException) { throw new DecodeException("Windows không mở được bộ đọc ảnh."); }
        finally
        {
            foreach (var o in new object?[] { converter, scaler, frame, decoder, stream, factory }) if (o is not null && Marshal.IsComObject(o)) Marshal.ReleaseComObject(o);
        }
    }

    /// <summary>Pixels of a decoded bitmap as ARGB integers, row by row: textures of a 3D model are sampled from these.</summary>
    internal static int[] Pixels(Bitmap bitmap)
    {
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try { var pixels = new int[bitmap.Width * bitmap.Height]; for (var y = 0; y < bitmap.Height; y++) Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * bitmap.Width, bitmap.Width); return pixels; }
        finally { bitmap.UnlockBits(data); }
    }

    internal static string Bytes(long size) => size >= 1024 * 1024 ? (size / 1048576d).ToString(size >= 10 * 1048576 ? "0" : "0.0", System.Globalization.CultureInfo.GetCultureInfo("vi-VN")) + " MB"
        : size >= 1024 ? Math.Max(1, (int)Math.Round(size / 1024d)) + " KB" : size + " byte";

    static Guid Bgra32 = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern IStream SHCreateMemStream(byte[] pInit, uint cbInit);

    [ComImport, Guid("cacaf262-9370-4615-a13b-9f5539da4c0a")] class WICImagingFactory { }

    [ComImport, Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICImagingFactory
    {
        void CreateDecoderFromFilename();
        IWICBitmapDecoder CreateDecoderFromStream(IStream pIStream, IntPtr pguidVendor, int metadataOptions);
        void CreateDecoderFromFileHandle();
        void CreateComponentInfo();
        void CreateDecoder();
        void CreateEncoder();
        void CreatePalette();
        IWICFormatConverter CreateFormatConverter();
        IWICBitmapScaler CreateBitmapScaler();
    }
    [ComImport, Guid("9EDDE9E7-8DEE-47ea-99DF-E6FAF2ED44BF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICBitmapDecoder
    {
        void QueryCapability(); void Initialize(); void GetContainerFormat(); void GetDecoderInfo(); void CopyPalette(); void GetMetadataQueryReader();
        void GetPreview(); void GetColorContexts(); void GetThumbnail(); void GetFrameCount();
        IWICBitmapFrameDecode GetFrame(uint index);
    }
    [ComImport, Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICBitmapSource
    {
        void GetSize(out uint width, out uint height); void GetPixelFormat(out Guid format); void GetResolution(out double x, out double y); void CopyPalette(IntPtr palette);
        void CopyPixels(IntPtr rect, uint stride, uint size, IntPtr buffer);
    }
    [ComImport, Guid("3B16811B-6A43-4ec9-A813-3D930C13B940"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICBitmapFrameDecode : IWICBitmapSource
    {
        new void GetSize(out uint width, out uint height); new void GetPixelFormat(out Guid format); new void GetResolution(out double x, out double y); new void CopyPalette(IntPtr palette);
        new void CopyPixels(IntPtr rect, uint stride, uint size, IntPtr buffer);
    }
    [ComImport, Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICBitmapScaler : IWICBitmapSource
    {
        new void GetSize(out uint width, out uint height); new void GetPixelFormat(out Guid format); new void GetResolution(out double x, out double y); new void CopyPalette(IntPtr palette);
        new void CopyPixels(IntPtr rect, uint stride, uint size, IntPtr buffer);
        void Initialize(IWICBitmapSource source, uint width, uint height, int mode);
    }
    [ComImport, Guid("00000301-a8f2-4877-ba0a-fd2b6645fb94"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IWICFormatConverter : IWICBitmapSource
    {
        new void GetSize(out uint width, out uint height); new void GetPixelFormat(out Guid format); new void GetResolution(out double x, out double y); new void CopyPalette(IntPtr palette);
        new void CopyPixels(IntPtr rect, uint stride, uint size, IntPtr buffer);
        void Initialize(IWICBitmapSource source, ref Guid destination, int dither, IntPtr palette, double alphaThreshold, int paletteTranslate);
    }
}
