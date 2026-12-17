using System;

namespace BetterSupermarketTogether;

// Local metres for the standard 266_ProductionMachine. The right-hand ingredient
// bay shares one mesh with the cabinet, delivery bay and upper frame.
internal static class CompanionTrayPolicy
{
    internal const float Height = .90f;
    internal const float Pivot = 1.2402115f;
    internal const float Drop = Pivot - Height;

    internal static bool Eligible(bool enabled, bool bound, bool working, bool assigned, bool unloading,
                                  float squaredDistance, bool alreadyLowered)
    {
        float radius = alreadyLowered ? 1.75f : 1.45f;
        return enabled && bound && (working && assigned || unloading) && squaredDistance <= radius * radius;
    }

    internal static float SurfaceY(float x, float y)
    {
        // The divider fasteners end at x=.166, the tray starts at .175.
        if (x < .17f || y <= .35f || y >= 1.89f) return y;
        float band = Math.Min(1f, Math.Min((y - .35f) / .37f, (1.89f - y) / .64f));
        return y - Drop * band;
    }

    // The runtime stream may contain packed normals, tangents and UVs. Only
    // write the Y component of float3 positions and preserve all other bits.
    internal static bool Lower(float[] stream, int stride, int offset)
    {
        if (stream == null || offset < 0 || stride < offset + 3 || stream.Length % stride != 0) return false;
        int top = 0;
        for (int i=offset; i<stream.Length; i+=stride)
        {
            float x=stream[i], y=stream[i+1];
            if (!(x>=-1.7f && x<=1.7f && y>=-.01f && y<2.3f)) return false;
            if (x>=.17f && Math.Abs(y-1.24f)<.001f) top++;
        }
        if (top < 4) return false;
        for (int i=offset; i<stream.Length; i+=stride)
            stream[i+1]=SurfaceY(stream[i],stream[i+1]);
        return true;
    }
}
