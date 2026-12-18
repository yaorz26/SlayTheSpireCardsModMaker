using SkiaSharp;

namespace CardImageModMaker;

/// <summary>
/// Writes Godot CompressedTexture2D (.ctex) resource files.
/// The format is a 56-byte GST2 header followed by WebP-encoded image data.
/// </summary>
internal static class CteWriter
{
    private static readonly byte[] Gst2Magic = "GST2"u8.ToArray();
    private const uint Gst2Version = 1;
    private const uint FormatFlags = 0x0D_00_00_00u;
    private const uint AllFlags = 0xFF_FF_FF_FFu;
    private const uint DataFormat = 2;
    private const uint PixelFormat = 4; // Image.Format.Rgba8 = 5, Rgb8 = 4
    private const int HeaderSize = 56;

    /// <summary>
    /// Encodes a source image (PNG/JPG/WebP) to a Godot .ctex resource byte array.
    /// </summary>
    internal static byte[] EncodeToCte(string sourceImagePath, out int width, out int height)
    {
        using var bitmap = SKBitmap.Decode(sourceImagePath);
        if (bitmap is null)
        {
            throw new InvalidOperationException($"无法解码图片：{sourceImagePath}");
        }

        width = bitmap.Width;
        height = bitmap.Height;

        using var webpData = bitmap.Encode(SKEncodedImageFormat.Webp, 90);
        var webpBytes = webpData.ToArray();

        return BuildResource(width, height, webpBytes);
    }

    private static byte[] BuildResource(int width, int height, byte[] data)
    {
        var result = new byte[HeaderSize + data.Length];

        // Magic "GST2"
        Gst2Magic.CopyTo(result, 0);
        // Version (1)
        BitConverter.TryWriteBytes(result.AsSpan(4), Gst2Version);
        // Width (uint32 LE)
        BitConverter.TryWriteBytes(result.AsSpan(8), (uint)width);
        // Height (uint32 LE)
        BitConverter.TryWriteBytes(result.AsSpan(12), (uint)height);
        // Format flags
        BitConverter.TryWriteBytes(result.AsSpan(16), FormatFlags);
        // All flags
        BitConverter.TryWriteBytes(result.AsSpan(20), AllFlags);
        // Bytes 24-35: reserved (default zero)
        // Image data format (2 = WebP)
        BitConverter.TryWriteBytes(result.AsSpan(36), DataFormat);
        // Width (uint16 LE)
        BitConverter.TryWriteBytes(result.AsSpan(40), (ushort)width);
        // Height (uint16 LE)
        BitConverter.TryWriteBytes(result.AsSpan(42), (ushort)height);
        // Bytes 44-47: reserved (default zero)
        // Pixel format
        BitConverter.TryWriteBytes(result.AsSpan(48), PixelFormat);
        // Image data size (uint32 LE)
        BitConverter.TryWriteBytes(result.AsSpan(52), (uint)data.Length);

        // WebP image data
        data.CopyTo(result, HeaderSize);

        return result;
    }
}
