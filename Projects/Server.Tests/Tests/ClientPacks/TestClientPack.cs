using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Server.ClientPacks;

namespace Server.Tests.ClientPacks;

/// <summary>Writes a minimal client pack (format 1, raw files) into a temporary folder.</summary>
public sealed class TestClientPack : IDisposable
{
    public const uint Inherit = 0xFFFFFFFF;

    private readonly List<string> _facets = [];

    public TestClientPack() => Root = Directory.CreateTempSubdirectory("muo-pack-").FullName;

    public string Root { get; }

    /// <summary>A block record: land (id, z) per cell in row-major order (y * 8 + x), then statics.</summary>
    public sealed class Block
    {
        public readonly (ushort Id, sbyte Z)[] Land = new (ushort, sbyte)[64];
        public readonly List<(ushort Graphic, byte X, byte Y, sbyte Z, ushort Hue)> Statics = [];
    }

    public void AddFacet(int index, int blocksX, int blocksY, int baseFacet = -1, params (int Rx, int Ry)[] inherited)
    {
        var json = $"{{\"index\":{index},\"width\":{blocksX * 8},\"height\":{blocksY * 8},\"blocksX\":{blocksX},\"blocksY\":{blocksY},\"regionBlocks\":64";
        if (baseFacet >= 0)
        {
            json += $",\"base\":{baseFacet},\"inheritedRegions\":[{string.Join(",", Array.ConvertAll(inherited, r => $"[{r.Rx},{r.Ry}]"))}]";
        }

        _facets.Add(json + "}");
    }

    /// <summary>Writes the manifest, listing <paramref name="files"/> with their hashes, and makes this the server's client pack.</summary>
    public void Use(params (string Path, string Sha256)[] files)
    {
        var listed = string.Join(",", Array.ConvertAll(files, f => $"{{\"path\":\"{f.Path}\",\"sha256\":\"{f.Sha256}\"}}"));
        File.WriteAllText(
            Path.Combine(Root, "manifest.json"),
            $"{{\"version\":1,\"files\":[{listed}],\"facets\":[{string.Join(",", _facets)}]}}"
        );
        ClientPack.Use(Root);
    }

    /// <summary>
    /// Writes region (rx, ry) of a facet. <paramref name="blocks"/> gives each local block (lx, ly): a Block,
    /// null for an empty block, or <see cref="Inherit"/> boxed as uint for the base facet's block.
    /// </summary>
    public void WriteRegion(int facet, int rx, int ry, int blocksW, int blocksH, Func<int, int, object> blocks)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        WriteHeader(w, PackFormat.MagicRegion);
        w.Write((ushort)facet);
        w.Write((ushort)rx);
        w.Write((ushort)ry);
        w.Write((ushort)blocksW);
        w.Write((ushort)blocksH);
        w.Write((ushort)0);

        var tableAt = ms.Position;
        var offsets = new uint[blocksW * blocksH];
        w.Write(new byte[offsets.Length * 4]);

        for (var ly = 0; ly < blocksH; ly++)
        {
            for (var lx = 0; lx < blocksW; lx++)
            {
                switch (blocks(lx, ly))
                {
                    case uint marker:
                        {
                            offsets[ly * blocksW + lx] = marker;
                            break;
                        }
                    case Block block:
                        {
                            offsets[ly * blocksW + lx] = (uint)ms.Position;
                            foreach (var (id, z) in block.Land)
                            {
                                w.Write(id);
                                w.Write(z);
                                w.Write((byte)0);
                            }

                            w.Write((ushort)block.Statics.Count);
                            w.Write((ushort)0);
                            foreach (var (graphic, x, y, z, hue) in block.Statics)
                            {
                                w.Write(graphic);
                                w.Write(x);
                                w.Write(y);
                                w.Write(z);
                                w.Write((byte)0);
                                w.Write(hue);
                            }

                            break;
                        }
                }
            }
        }

        ms.Position = tableAt;
        foreach (var offset in offsets)
        {
            w.Write(offset);
        }

        Write(Path.Combine("map", facet.ToString(), $"r_{rx}_{ry}.bin"), ms.ToArray());
    }

    /// <summary>
    /// tiledata.bin with every entry empty except what <paramref name="fill"/> writes into the land (20-byte) and
    /// static (32-byte) entries, and the static names given.
    /// </summary>
    public void WriteTileData(Action<byte[][], byte[][]> fill = null, Dictionary<int, string> itemNames = null)
    {
        const int landCount = 0x4000, staticCount = 0x10000, landEntry = 20, staticEntry = 32;
        var names = new MemoryStream();
        var body = new byte[12 + landCount * landEntry + staticCount * staticEntry];
        var land = new byte[landCount][];
        var statics = new byte[staticCount][];
        for (var i = 0; i < landCount; i++)
        {
            land[i] = new byte[landEntry];
        }

        for (var i = 0; i < staticCount; i++)
        {
            statics[i] = new byte[staticEntry];
        }

        if (itemNames != null)
        {
            foreach (var (id, name) in itemNames)
            {
                var bytes = Encoding.UTF8.GetBytes(name);
                BitConverter.TryWriteBytes(statics[id].AsSpan(12), (uint)names.Position);
                BitConverter.TryWriteBytes(statics[id].AsSpan(16), (ushort)bytes.Length);
                names.Write(bytes);
            }
        }

        fill?.Invoke(land, statics);

        var at = 12;
        BitConverter.TryWriteBytes(body.AsSpan(0), landCount);
        BitConverter.TryWriteBytes(body.AsSpan(4), staticCount);
        BitConverter.TryWriteBytes(body.AsSpan(8), (int)names.Length);
        foreach (var e in land)
        {
            e.CopyTo(body, at);
            at += landEntry;
        }

        foreach (var e in statics)
        {
            e.CopyTo(body, at);
            at += staticEntry;
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        WriteHeader(w, PackFormat.MagicTileData);
        w.Write(body);
        w.Write(names.ToArray());
        Write("tiledata.bin", ms.ToArray());
    }

    /// <summary>multis.bin: per multi id, its components (graphic, x, y, z, flags).</summary>
    public void WriteMultis(params (ushort Graphic, short X, short Y, short Z, ushort Flags)[][] multis)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        WriteHeader(w, PackFormat.MagicMultis);
        var total = 0;
        foreach (var m in multis)
        {
            total += m.Length;
        }

        w.Write(multis.Length);
        w.Write(total);
        var first = 0u;
        foreach (var m in multis)
        {
            w.Write(first);
            w.Write((uint)m.Length);
            first += (uint)m.Length;
        }

        foreach (var m in multis)
        {
            foreach (var (graphic, x, y, z, flags) in m)
            {
                w.Write(graphic);
                w.Write(x);
                w.Write(y);
                w.Write(z);
                w.Write(flags);
            }
        }

        Write("multis.bin", ms.ToArray());
    }

    /// <summary>text/cliloc.bin as a raw record store; kind 0 = a language, 1 = the overrides.</summary>
    public void WriteClilocs(params (string Lang, int Kind, (int Number, string Text)[] Entries)[] records)
    {
        List<byte[]> payloads = [];
        foreach (var (_, _, entries) in records)
        {
            var sorted = (ValueTuple<int, string>[])entries.Clone();
            Array.Sort(sorted, (a, b) => a.Item1.CompareTo(b.Item1));
            var blob = new MemoryStream();
            var ends = new uint[sorted.Length];
            for (var i = 0; i < sorted.Length; i++)
            {
                blob.Write(Encoding.UTF8.GetBytes(sorted[i].Item2));
                ends[i] = (uint)blob.Length;
            }

            using var p = new MemoryStream();
            using var pw = new BinaryWriter(p);
            pw.Write((uint)sorted.Length);
            pw.Write((uint)blob.Length);
            foreach (var (number, _) in sorted)
            {
                pw.Write(number);
            }

            foreach (var end in ends)
            {
                pw.Write(end);
            }

            pw.Write(blob.ToArray());
            payloads.Add(p.ToArray());
        }

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        WriteHeader(w, PackFormat.MagicCliloc);
        w.Write((uint)records.Length); // slots
        w.Write((uint)records.Length); // records
        w.Write(0u);
        w.Write(0u);
        for (var i = 0; i < records.Length; i++)
        {
            w.Write((uint)(i + 1));
            w.Write((ushort)0);
            w.Write((ushort)0);
        }

        var offset = (ulong)(ms.Position + records.Length * 24L);
        for (var i = 0; i < records.Length; i++)
        {
            var lang = new byte[4];
            Encoding.ASCII.GetBytes(records[i].Lang ?? "", lang);
            w.Write(offset);
            w.Write((uint)payloads[i].Length);
            w.Write((uint)payloads[i].Length);
            w.Write((ushort)0); // raw
            w.Write(BitConverter.ToUInt16(lang, 0));
            w.Write(BitConverter.ToUInt16(lang, 2));
            w.Write((ushort)records[i].Kind);
            offset += (ulong)payloads[i].Length;
        }

        foreach (var payload in payloads)
        {
            w.Write(payload);
        }

        Write(Path.Combine("text", "cliloc.bin"), ms.ToArray());
    }

    private void Write(string relative, byte[] bytes)
    {
        var path = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private static void WriteHeader(BinaryWriter w, uint magic)
    {
        w.Write(magic);
        w.Write((ushort)1);
        w.Write((ushort)0);
        w.Write(0UL);
    }

    public void Dispose()
    {
        ClientPack.Reset();
        PackClilocs.Reset();
        try
        {
            Directory.Delete(Root, true);
        }
        catch (IOException)
        {
            // a mapped or open file on Windows; the temp folder is cleaned up eventually
        }
    }
}
