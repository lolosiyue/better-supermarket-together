using System;

namespace BetterSupermarketTogether;

// Tide Star only. CompanionModelFile pins the atlas and its UV layout by SHA-256.
// The baked face islands have a black gutter that bleeds into the skin when the
// game downsamples the atlas. Extrude their own edge colours before building mips.
internal static class CompanionFaceAtlas
{
    internal const int Size = 4096;
    private const int Padding = 16;
    private const int MinimumRed = 174; // Below the painted lip and neck shadows in these tiles.

    internal readonly struct Tile
    {
        internal readonly int X, Y, Width, Height;

        // Bounds in the source PNG are top-down, right and bottom exclusive.
        // Unity stores the bottom scanline first.
        internal Tile(int x, int top, int right, int bottom)
        {
            X = x;
            Y = Size - bottom;
            Width = right - x;
            Height = bottom - top;
        }

        internal int Offset(int row, int channels) => ((Y + row) * Size + X) * channels;
    }

    // Exclude the dark iris charts, lash swatches, hair and costume.
    internal static readonly Tile[] Tiles =
    {
        new Tile(3608, 620, 4096, 1464),  // Nose, cheeks and the upper lip
        new Tile(2604, 197, 3092, 1356),  // Forehead, lower lip and chin
        new Tile(2048, 1356, 2604, 2048), // Sides of the jaw
        new Tile(3608, 1464, 4096, 2048), // Mouth, inner eye corners and neck
        new Tile(2464, 415, 2604, 717),   // Lip corners and inner mouth
        new Tile(2256, 72, 2604, 215),
        new Tile(3340, 40, 3608, 373),    // Lids and whites of the eyes
        new Tile(3148, 1356, 3560, 1518),
        new Tile(3890, 18, 3972, 128),
        new Tile(2379, 7, 2413, 72)
    };

    internal static int ScratchBytes(int channels)
    {
        int largest = 0;
        foreach (var tile in Tiles) largest = Math.Max(largest, tile.Width * tile.Height);
        return largest * channels;
    }

    internal static void Extend(byte[] pixels, int width, int height, int channels, int red)
    {
        if (pixels == null || width <= 0 || height <= 0 || width > Size || height > Size ||
            (channels != 3 && channels != 4) || red < 0 || red >= channels ||
            pixels.Length < width * height * channels)
            throw new ArgumentException("Invalid face atlas tile.");

        int row = width * channels;
        for (int y = 0; y < height; ++y) ExtendLine(pixels, y * row, width, channels, channels, red);
        for (int x = 0; x < width; ++x) ExtendLine(pixels, x * channels, height, row, channels, red);
    }

    // Split narrow gaps at their midpoint so each island keeps its own colour.
    // Sample one texel inside a run where possible to skip the baked dark fringe.
    private static void ExtendLine(byte[] pixels, int start, int count, int step, int channels, int red)
    {
        int previousEnd = 0, previousSample = -1, i = 0;
        while (true)
        {
            while (i < count && pixels[start + i * step + red] < MinimumRed) ++i;
            int first = i;
            int split = previousSample < 0 ? 0 : first == count ? count : (previousEnd + first + 1) / 2;
            if (previousSample >= 0)
                Fill(pixels, start, step, channels, previousSample, previousSample + 1, Math.Min(split, previousEnd + Padding));
            if (first == count) return;

            while (i < count && pixels[start + i * step + red] >= MinimumRed) ++i;
            int inset = i - first >= 3 ? 1 : 0;
            Fill(pixels, start, step, channels, first + inset, Math.Max(split, first - Padding), first + inset);
            previousEnd = i;
            previousSample = i - 1 - inset;
        }
    }

    private static void Fill(byte[] pixels, int start, int step, int channels, int sample, int first, int end)
    {
        int src = start + sample * step;
        for (int i = first; i < end; ++i)
        {
            int dst = start + i * step;
            for (int c = 0; c < channels; ++c) pixels[dst + c] = pixels[src + c];
        }
    }
}
