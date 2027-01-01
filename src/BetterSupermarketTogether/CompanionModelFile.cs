using System;
using System.IO;
using System.Security.Cryptography;

namespace BetterSupermarketTogether;

// The optional VRM is provided by the player. Never fetch files in-game.
internal static class CompanionModelFile
{
    internal const int StarBytes = 38503676;
    private const string StarHash = "3706e15dd21d4ddb0f2f226675741466421f2e896d5c9f83443df4030fc5dc35";

    internal static bool Available(string path) => File.Exists(path);

    internal static byte[] ReadVerified(string path)
    {
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
        {
            if (stream.Length != StarBytes)
                throw new IOException("Expected the Tide Star VRM bundled with mod 1.23.3 or 1.23.4.");
            var bytes = new byte[(int)stream.Length];
            for (int offset = 0; offset < bytes.Length;)
            {
                int count = stream.Read(bytes, offset, bytes.Length - offset);
                if (count == 0) throw new EndOfStreamException();
                offset += count;
            }
            var actual = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            if (actual != StarHash) throw new IOException("Unsupported model. Check the version in the install guide.");
            return bytes;
        }
    }
}

// Match the topology of the Tide Star asset pinned by StarHash above.
// Close each cuff with the existing Ink vertices, without changing the wrist,
// the hand or the lace. Each pair of loops has one bone, one atlas sample
// and no morph deltas. Recheck the loops if the model topology changes.
internal static class CompanionCuffs
{
    private const int Sides = 12;
    private const int FacesPerCuff = 2 * Sides + (Sides - 2);
    internal static readonly int[] Lining = MakeLining();

    private static int[] MakeLining()
    {
        var indices = new int[2 * FacesPerCuff * 3];
        int at = 0;
        void Face(int a, int b, int c)
        {
            // Reflect the winding once, just as for the source triangles.
            indices[at++] = c;
            indices[at++] = b;
            indices[at++] = a;
        }
        void Join(int[] sleeve, int[] wrist)
        {
            for (int i = 0; i < Sides; ++i)
            {
                int next = (i + 1) % Sides;
                Face(sleeve[i], sleeve[next], wrist[next]);
                Face(sleeve[i], wrist[next], wrist[i]);
            }
            for (int i = 1; i + 1 < Sides; ++i) Face(wrist[0], wrist[i], wrist[i + 1]);
        }
        Join(new[] { 10812, 10307, 9379, 9368, 9373, 9463, 9400, 9204, 10661, 10772, 10452, 10529 },
             new[] { 8270, 8316, 6083, 6085, 6092, 6121, 6095, 8307, 6102, 6173, 8327, 8283 });
        Join(new[] { 8859, 9700, 10222, 9939, 9857, 10186, 10073, 8694, 8880, 8941, 8853, 8847 },
             new[] { 3977, 7291, 7245, 7260, 7303, 4065, 3994, 7283, 3987, 4013, 3984, 3978 });
        return indices;
    }
}

// Resolve glTF offsets and component widths once per dense accessor, not once per
// vertex component. Triangle indices must never pass through a float or byte fallback.
internal readonly struct CompanionMeshAccessor
{
    private readonly byte[] _data;
    private readonly int _start, _stride, _width, _components, _type;
    private readonly bool _normalized;
    internal readonly int Count;

    internal CompanionMeshAccessor(byte[] data, int binary, int viewOffset, int viewLength, int offset,
        int stride, int count, int type, int components, bool normalized)
    {
        int width = type == 5121 ? 1 : type == 5123 ? 2 : type == 5125 || type == 5126 ? 4 : 0;
        if (width == 0 || (components != 1 && components != 2 && components != 3 && components != 4 && components != 16)
            || (type == 5125 && components != 1) || (normalized && width == 4))
            throw new IOException("Unsupported model accessor format");
        int itemSize = components * width;
        if (stride == 0) stride = itemSize;
        long start = (long)binary + viewOffset;
        if (binary < 0 || viewOffset < 0 || viewLength < 0 || start + viewLength > data.Length
            || offset < 0 || count <= 0 || stride < itemSize || stride % width != 0
            || (long)offset + (long)(count - 1) * stride + itemSize > viewLength)
            throw new IOException("Invalid model accessor bounds");
        _data = data;
        _start = (int)start + offset;
        _stride = stride;
        _width = width;
        _components = components;
        _type = type;
        _normalized = normalized;
        Count = count;
    }

    internal float Read(int row, int component)
    {
        if ((uint)row >= (uint)Count || (uint)component >= (uint)_components || _type == 5125)
            throw new IOException("Invalid vertex component");
        int at = _start + row * _stride + component * _width;
        if (_type == 5126) return BitConverter.ToSingle(_data, at);
        float value = _width == 2 ? BitConverter.ToUInt16(_data, at) : _data[at];
        return _normalized ? value / (_width == 2 ? 65535f : 255f) : value;
    }

    // Tide Star uses an inward-facing ink shell. Never duplicate its triangles.
    internal static bool UsesOutlineCulling(bool doubleSided) => !doubleSided;
    internal static bool NeedsBackfaces(bool doubleSided, bool canDisableCulling) =>
        doubleSided && !canDisableCulling;

    internal int[] Triangles(int vertexCount, bool backfaces = false, int[] lining = null)
    {
        if (_components != 1 || _normalized || _type == 5126 || Count % 3 != 0 || vertexCount <= 0)
            throw new IOException("Invalid triangle accessor");
        if (backfaces && Count > int.MaxValue / 2) throw new IOException("Too many triangle indices");
        int size = backfaces ? Count * 2 : Count;
        int extra = lining?.Length ?? 0;
        if (extra % 3 != 0 || size > int.MaxValue - extra)
            throw new IOException("Invalid lining index count");
        var result = new int[size + extra];
        for (int i = 0; i < extra; ++i)
        {
            if ((uint)lining[i] >= (uint)vertexCount) throw new IOException("Invalid lining vertex");
            result[size + i] = lining[i];
        }
        for (int i = 0, at = _start; i < Count; i += 3)
        {
            // Reflect Z for Unity, reversing the winding of each triangle once.
            for (int c = 2; c >= 0; --c, at += _stride)
            {
                uint index = _width == 4 ? BitConverter.ToUInt32(_data, at)
                    : _width == 2 ? BitConverter.ToUInt16(_data, at) : _data[at];
                if (index >= (uint)vertexCount) throw new IOException("Model index out of bounds");
                result[i + c] = (int)index;
                // The reverse side shares the vertices, bone weights and morph targets.
                if (backfaces) result[Count + i + (2 - c)] = (int)index;
            }
        }
        return result;
    }
}
