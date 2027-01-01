using BetterSupermarketTogether;

internal static class FaceAtlasChecks
{
    internal static void Run(Action<bool, string> check)
    {
        const int size = CompanionFaceAtlas.Size;
        var tiles = CompanionFaceAtlas.Tiles;
        bool Covers(int x, int yFromTop) => tiles.Any(t =>
            x >= t.X && x < t.X + t.Width && size - 1 - yFromTop >= t.Y && size - 1 - yFromTop < t.Y + t.Height);
        check(Covers(3654, 785) && Covers(3024, 664) && Covers(2063, 1448) && Covers(3839, 1759),
            "face padding covers the mirrored nose, chin, jaw and eye corner in PNG coordinates");
        check(Covers(3520, 92) && Covers(3227, 1445) && Covers(3916, 54) &&
              !Covers(3575, 1381) && !Covers(2365, 45) && !Covers(4060, 57),
            "eye whites receive padding without extending into the blue or dark iris details");
        check(!Covers(2651, 133) && !Covers(2850, 126) && !Covers(3015, 65) &&
              !Covers(3168, 3104) && !Covers(1148, 860),
            "face padding excludes iris islands, dark lashes and other atlas quadrants");
        check(tiles.All(t => t.Width > 0 && t.Height > 0 && t.X >= size / 2 && t.Y >= size / 2 &&
                              t.X + t.Width <= size && t.Y + t.Height <= size) &&
              !tiles.Where((a, i) => tiles.Skip(i + 1).Any(b => a.X < b.X + b.Width && b.X < a.X + a.Width &&
                  a.Y < b.Y + b.Height && b.Y < a.Y + a.Height)).Any(),
            "face tiles are disjoint and bounded");
        var top = new CompanionFaceAtlas.Tile(15, 0, 21, 3);
        check(top.Offset(0, 3) == ((size - 3) * size + 15) * 3 &&
              top.Offset(2, 4) == ((size - 1) * size + 15) * 4,
            "Unity row offsets address the lower left of a top-down tile without a one-row shift");

        foreach (var (channels, red, layout) in new[] { (3, 0, "RGB"), (4, 0, "RGBA"), (4, 1, "ARGB"), (4, 2, "BGRA") })
        {
            int bytes = CompanionFaceAtlas.ScratchBytes(channels);
            check(bytes == tiles.Max(t => t.Width * t.Height * channels) && bytes < 2300000,
                layout + " scratch holds only the largest face tile");
            byte[] Pixel(byte r, byte g)
            {
                var sample = new byte[channels];
                sample[red] = r;
                sample[(red + 1) % channels] = g;
                sample[(red + 2) % channels] = 111;
                if (channels == 4) sample[(red + 3) % channels] = 255;
                return sample;
            }
            var skin = Pixel(252, 224);
            var mouth = Pixel(188, 93);
            var edge = Pixel(175, 147);
            var shadow = Pixel(197, 159);
            const int w = 49, h = 5;
            var tile = new byte[w * h * channels + 4];
            var fence = new byte[] { 0, 3, 10, 44 };
            fence.CopyTo(tile, w * h * channels);
            bool Match(int x, int y, byte[] pixel) => tile.AsSpan((w * y + x) * channels, channels).SequenceEqual(pixel);
            void Put(int x, int y, byte[] pixel) => pixel.CopyTo(tile, (w * y + x) * channels);
            // A partially baked outline at each end of a run and a painted shadow inside.
            for (int x = 1; x <= 5; ++x) Put(x, 2, x == 1 || x == 5 ? edge : x == 3 ? shadow : skin);
            for (int x = 10; x <= 12; ++x) Put(x, 2, mouth);
            CompanionFaceAtlas.Extend(tile, w, h, channels, red);
            check(Match(0, 2, skin) && Match(1, 2, skin) && Match(5, 2, skin) && Match(3, 2, shadow),
                layout + " replaces only the baked fringe, retaining the interior nose shadow");
            check(Match(7, 0, skin) && Match(8, 4, mouth) && Match(12, 2, mouth),
                layout + " adjacent islands meet in the gap without bleeding lip colour across the face");
            check(Match(28, 2, mouth) && Match(29, 2, new byte[channels]) && Match(48, 1, new byte[channels]) &&
                  tile.AsSpan(w * h * channels).SequenceEqual(fence),
                layout + " limits extrusion to 16 texels, never wrapping into the next row or buffer");
            var two = skin.Concat(mouth).ToArray();
            CompanionFaceAtlas.Extend(two, 2, 1, channels, red);
            check(two.SequenceEqual(skin.Concat(mouth)), layout + " two-texel detail is not swapped or collapsed");
            var empty = new byte[15 * channels];
            CompanionFaceAtlas.Extend(empty, 1, 15, channels, red);
            check(empty.All(x => x == 0), layout + " empty column stays empty");
        }

        static bool Reject(int w, int h, int channels, int red)
        {
            try { CompanionFaceAtlas.Extend(new byte[8], w, h, channels, red); return false; }
            catch (ArgumentException) { return true; }
        }
        check(Reject(0, 1, 3, 0) && Reject(1, -1, 4, 0) && Reject(2, 2, 3, 0) &&
              Reject(int.MaxValue, int.MaxValue, 4, 0) && Reject(1, 2, 2, 0) && Reject(1, 1, 4, 4),
            "face padding rejects malformed, overflowing and truncated buffers before access");
    }
}
