using System.Security.Cryptography;
using System.Text;

namespace CardImageModMaker;

internal static class PckWriter
{
    private const uint Magic = 0x43504447;
    private const uint FormatVersion = 3;
    private const uint EngineMajor = 4;
    private const uint EngineMinor = 5;
    private const uint EnginePatch = 1;
    private const uint PackFlagsRelativeFileBase = 2;
    private const ulong FileBase = 0x70;
    private const int ReservedIntCount = 18;

    internal static void Write(string outputPath, IReadOnlyList<PckFileEntry> entries)
    {
        if (entries.Count == 0)
        {
            throw new InvalidOperationException("没有可写入 PCK 的文件。");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);

        using var stream = new FileStream(outputPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);

        WriteHeader(writer, dirOffset: 0);
        stream.Position = (long)FileBase;

        var metadata = new List<PckFileMetadata>();
        foreach (var entry in entries.OrderBy(entry => entry.ResourcePath, StringComparer.Ordinal))
        {
            var offset = checked((ulong)stream.Position - FileBase);
            using var input = new FileStream(entry.SourcePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var md5 = MD5.Create();
            using var hashingStream = new CryptoStream(Stream.Null, md5, CryptoStreamMode.Write);
            input.CopyTo(new TeeStream(stream, hashingStream));
            hashingStream.FlushFinalBlock();

            metadata.Add(new PckFileMetadata(
                entry.ResourcePath.Replace('\\', '/').TrimStart('/'),
                offset,
                checked((ulong)input.Length),
                md5.Hash ?? new byte[16]));
        }

        var dirOffset = checked((ulong)stream.Position);
        WriteDirectory(writer, metadata);

        stream.Position = 0;
        WriteHeader(writer, dirOffset);
    }

    private static void WriteHeader(BinaryWriter writer, ulong dirOffset)
    {
        writer.Write(Magic);
        writer.Write(FormatVersion);
        writer.Write(EngineMajor);
        writer.Write(EngineMinor);
        writer.Write(EnginePatch);
        writer.Write(PackFlagsRelativeFileBase);
        writer.Write(FileBase);
        writer.Write(dirOffset);

        for (var i = 0; i < ReservedIntCount; i++)
        {
            writer.Write(0u);
        }
    }

    private static void WriteDirectory(BinaryWriter writer, IReadOnlyList<PckFileMetadata> entries)
    {
        writer.Write(checked((uint)entries.Count));
        foreach (var entry in entries)
        {
            var pathBytes = Encoding.UTF8.GetBytes(entry.ResourcePath);
            writer.Write(checked((uint)pathBytes.Length + 1));
            writer.Write(pathBytes);
            writer.Write((byte)0);
            writer.Write(entry.Offset);
            writer.Write(entry.Size);
            writer.Write(entry.Md5);
            writer.Write(0u);
        }
    }

    private sealed class TeeStream(Stream left, Stream right) : Stream
    {
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
            left.Flush();
            right.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            left.Write(buffer, offset, count);
            right.Write(buffer, offset, count);
        }
    }
}

internal sealed record PckFileEntry(string SourcePath, string ResourcePath);

internal sealed record PckFileMetadata(string ResourcePath, ulong Offset, ulong Size, byte[] Md5);
