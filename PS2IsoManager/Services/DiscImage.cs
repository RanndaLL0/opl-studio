using K4os.Compression.LZ4;
using PS2IsoManager.Models;
using static PS2IsoManager.Services.Language;

namespace PS2IsoManager.Services;

// ZISO v1 has a 24-byte header and one offset per sector plus a final sentinel.
// The top bit marks uncompressed sectors. Remaining bits are in alignment units.
public sealed class ZsoReader
{
    public const int Sector = 2048;
    private readonly Stream _file;
    private readonly uint[] _index;
    private readonly int _shift;
    private readonly byte[] _compressed = new byte[Sector * 2];
    public long Length { get; }
    private long Offset(int i) => (long)(_index[i] & 0x7FFFFFFF) << _shift;

    public ZsoReader(Stream stream)
    {
        _file = stream;
        using var reader = new BinaryReader(stream, System.Text.Encoding.ASCII, true);
        if (reader.ReadUInt32() != 0x4f53495a || reader.ReadUInt32() != 24) throw new InvalidDataException("ZISO");
        Length = reader.ReadInt64();
        if (Length is <= 0 or > 16L * 1024 * 1024 * 1024 || Length % Sector != 0 ||
            reader.ReadInt32() != Sector || reader.ReadByte() > 1 || (_shift = reader.ReadByte()) > 11)
            throw new InvalidDataException("ZISO v1 / 2048");
        reader.ReadUInt16();
        _index = new uint[Length / Sector + 1];
        for (int i = 0; i < _index.Length; i++) _index[i] = reader.ReadUInt32();
        if (Offset(0) < stream.Position || Offset(_index.Length - 1) > stream.Length + (1 << _shift) - 1)
            throw new InvalidDataException("ZISO index");
    }

    public void ReadSector(int i, Span<byte> bytes)
    {
        long start = Offset(i);
        long size = Math.Min(_file.Length, Offset(i + 1)) - start;
        if (size <= 0 || size > _compressed.Length) throw new InvalidDataException($"ZISO #{i}");
        if (_file.Position != start) _file.Position = start;
        if ((_index[i] & 0x80000000) != 0)
        {
            if (size < Sector) throw new EndOfStreamException();
            _file.ReadExactly(bytes[..Sector]);
            return;
        }
        _file.ReadExactly(_compressed.AsSpan(0, (int)size));
        // Some writers pad the end of compressed sectors to the next aligned offset.
        for (int n = (int)size; n > 0 && n > size - (1 << _shift); n--)
            if (LZ4Codec.Decode(_compressed.AsSpan(0, n), bytes[..Sector]) == Sector) return;
        throw new InvalidDataException($"ZISO #{i}");
    }

    public byte[] Read(long pos, int length)
    {
        if (pos < 0 || pos % Sector != 0 || length < 0 || pos + length > Length) throw new EndOfStreamException();
        var bytes = new byte[(length + Sector - 1) / Sector * Sector];
        for (var offset = 0; offset < length; offset += Sector)
            ReadSector((int)((pos + offset) / Sector), bytes.AsSpan(offset));
        return bytes.Length == length ? bytes : bytes[..length];
    }
}

public static class DiscImage
{
    public static void Export(string[] sources, string destination, bool compress, bool decompress,
        IProgress<double>? progress, CancellationToken ct)
    {
        GameFiles.RequireFree(destination);
        if (compress && decompress || (compress || decompress) && sources.Length != 1)
            throw new ArgumentException("ZSO");
        using var batch = new FileBatch();
        var temp = batch.TempFor(destination);
        using (var output = new FileStream(temp, FileMode.Open, FileAccess.Write, FileShare.None, 1024 * 1024))
        {
            if (compress || decompress)
            {
                using var input = new FileStream(sources.Single(), FileMode.Open, FileAccess.Read, FileShare.Read, 1024 * 1024);
                if (compress) Encode(input, output, progress, ct);
                else Decode(input, output, progress, ct);
            }
            else
            {
                var buffer = new byte[1024 * 1024];
                var sizes = sources.Select(p => new FileInfo(p).Length).ToArray();
                long total = sizes.Sum();
                for (int i = 0; i < sources.Length; i++)
                {
                    if (sizes[i] <= 0 || sizes[i] > IsoSplitterService.ChunkSize ||
                        i != sources.Length - 1 && sizes[i] != IsoSplitterService.ChunkSize)
                        throw new InvalidDataException(L("Parte incompleta.", "Incomplete part."));
                    using var part = File.OpenRead(sources[i]);
                    long left = sizes[i];
                    while (left > 0)
                    {
                        ct.ThrowIfCancellationRequested();
                        int n = (int)Math.Min(buffer.Length, left);
                        part.ReadExactly(buffer, 0, n);
                        output.Write(buffer, 0, n);
                        left -= n;
                        progress?.Report((double)output.Position / total);
                    }
                }
            }
            output.Flush(true);
        }
        ct.ThrowIfCancellationRequested();
        batch.Move(temp, destination);
        batch.Commit();
    }

    private static void Decode(Stream input, Stream output, IProgress<double>? progress, CancellationToken ct)
    {
        var zso = new ZsoReader(input);
        var block = new byte[ZsoReader.Sector];
        for (int i = 0; i < zso.Length / block.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            zso.ReadSector(i, block);
            output.Write(block);
            if (i % 1024 == 0) progress?.Report((double)output.Position / zso.Length);
        }
    }

    private static void Encode(Stream input, Stream output, IProgress<double>? progress, CancellationToken ct)
    {
        const int sector = ZsoReader.Sector;
        long length = input.Length;
        if (length <= 0 || length > 16L << 30 || length % sector != 0) throw new InvalidDataException("ISO / 2048");
        int count = (int)(length / sector);
        int shift = 0;
        while ((length + 24 + (count + 1) * 4) >> shift >= int.MaxValue) shift++;
        int align = 1 << shift;
        using var writer = new BinaryWriter(output, System.Text.Encoding.ASCII, true);
        writer.Write("ZISO"u8);
        writer.Write(24);
        writer.Write(length);
        writer.Write(sector);
        writer.Write((byte)1);
        writer.Write((byte)shift);
        writer.Write((ushort)0);
        uint[] index = new uint[count + 1];
        var block = new byte[sector];
        var compressed = new byte[LZ4Codec.MaximumOutputSize(sector)];
        output.Position += index.Length * 4;
        for (int i = 0; i <= count; i++)
        {
            ct.ThrowIfCancellationRequested();
            while (output.Position % align != 0) writer.Write((byte)0);
            index[i] = (uint)(output.Position >> shift);
            if (i == count) break;
            input.ReadExactly(block);
            int n = LZ4Codec.Encode(block.AsSpan(), compressed.AsSpan());
            if (n <= 0 || n >= sector)
            {
                index[i] |= 0x80000000;
                output.Write(block);
            }
            else output.Write(compressed, 0, n);
            if (i % 1024 == 0) progress?.Report((double)i / count);
        }
        output.Position = 24;
        foreach (var value in index) writer.Write(value);
    }
}
