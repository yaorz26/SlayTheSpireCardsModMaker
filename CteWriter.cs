using System.Security.Cryptography;
using System.Text;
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
    private const uint MipmapCount = 2;
    private const uint WebPFormatMarker = 4; // Godot 4.5 CompressedTexture2D: 4 = WebP
    private const int HeaderSize = 56;

    /// <summary>
    /// Computes the Godot 4.5 import hash for a card art resource.
    /// Hash = MD5("res://generated/assets/card_art/{modelType}_card_art.png")
    /// </summary>
    internal static string ComputeImportHash(string modelType)
    {
        var sourcePath = $"res://generated/assets/card_art/{modelType}_card_art.png";
        var hashBytes = MD5.HashData(Encoding.UTF8.GetBytes(sourcePath));
        return Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    /// <summary>
    /// Returns the PCK resource path for a card's imported texture (Godot 4.5 .ctex format).
    /// Pattern: .godot/imported/{modelType}_card_art.png-{hash}.ctex
    /// </summary>
    internal static string GetImportResourcePath(string modelType)
    {
        var hash = ComputeImportHash(modelType);
        return $".godot/imported/{modelType}_card_art.png-{hash}.ctex";
    }

    /// <summary>
    /// Returns the .import remap file path for a card art resource.
    /// Pattern: generated/assets/card_art/{modelType}_card_art.png.import
    /// </summary>
    internal static string GetImportFilePath(string modelType)
    {
        return $"generated/assets/card_art/{modelType}_card_art.png.import";
    }

    /// <summary>
    /// Generates the .import file content that remaps the source PNG to the imported .ctex cache.
    /// </summary>
    internal static string GenerateImportFileContent(string modelType)
    {
        var hash = ComputeImportHash(modelType);
        var importPath = $".godot/imported/{modelType}_card_art.png-{hash}.ctex";

        return $"[remap]\n\nimporter=\"texture\"\ntype=\"CompressedTexture2D\"\n" +
               $"uid=\"uid://{GenerateUid(modelType)}\"\n" +
               $"path=\"res://{importPath}\"\n" +
               "metadata={\n\"vram_texture\": false\n}\n";
    }

    /// <summary>
    /// Generates a deterministic uid:// string for the .import file.
    /// </summary>
    private static string GenerateUid(string modelType)
    {
        var hashBytes = MD5.HashData(Encoding.UTF8.GetBytes($"uid:{modelType}"));
        // Godot uid format: "uid://" + base32-encoded hex (lowercase, 12-13 chars)
        var hex = Convert.ToHexString(hashBytes).ToLowerInvariant();
        // Take first 13 chars and format as uid://xxxxxxxxxxxxx
        return hex[..13];
    }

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
        // Mipmap count (2)
        BitConverter.TryWriteBytes(result.AsSpan(36), MipmapCount);
        // Width (uint16 LE)
        BitConverter.TryWriteBytes(result.AsSpan(40), (ushort)width);
        // Height (uint16 LE)
        BitConverter.TryWriteBytes(result.AsSpan(42), (ushort)height);
        // Bytes 44-47: reserved (default zero)
        // Data format (5 = WebP)
        BitConverter.TryWriteBytes(result.AsSpan(48), WebPFormatMarker);
        // Image data size (uint32 LE)
        BitConverter.TryWriteBytes(result.AsSpan(52), (uint)data.Length);

        // WebP image data
        data.CopyTo(result, HeaderSize);

        return result;
    }
}
