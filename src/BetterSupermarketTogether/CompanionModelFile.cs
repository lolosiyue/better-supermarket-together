using System;
using System.IO;
using System.Security.Cryptography;

namespace BetterSupermarketTogether;

// The optional VRM is provided by the player. Never fetch files in-game.
internal static class CompanionModelFile
{
    internal const int StarBytes = 40639820;
    private const string StarHash = "1ec07b45487a13b0626c807e9b2d49d5ba70685b4985f3a9ef9b04399a512e39";

    internal static bool Available(string path) => File.Exists(path);

    internal static byte[] ReadVerified(string path)
    {
        using (var stream = File.OpenRead(path))
        using (var sha = SHA256.Create())
        {
            if (stream.Length != StarBytes)
                throw new IOException("Expected the Tide Star VRM from release 1.23.0.");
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

    internal int[] Triangles(int vertexCount, bool backfaces = false)
    {
        if (_components != 1 || _normalized || _type == 5126 || Count % 3 != 0 || vertexCount <= 0)
            throw new IOException("Invalid triangle accessor");
        if (backfaces && Count > int.MaxValue / 2) throw new IOException("Too many triangle indices");
        var result = new int[backfaces ? Count * 2 : Count];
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
