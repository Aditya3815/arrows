// MaskFromTexture.cs  -> goes in Assets/Editor/ (uses UnityEngine, so keep it OUT of Arrows.Core).
// Turns a silhouette PNG into the float[] coverage that MaskPrep.FromCoverage() expects.
// Import settings of the PNG: Read/Write = ON, Compression = None, sRGB doesn't matter.
#if UNITY_EDITOR
using UnityEngine;
using Arrows.Core.Shapes;

public static class MaskFromTexture
{
    /// Area-averaged downsample to gw x gh. useAlpha: shape = opaque pixels (transparent PNG).
    /// Otherwise shape = dark pixels on a light background. Row 0 of the result is the TOP row.
    public static float[] Coverage(Texture2D tex, int gw, int gh, bool useAlpha)
    {
        Color32[] px = tex.GetPixels32();     // Unity: row 0 is the BOTTOM of the image
        int tw = tex.width, th = tex.height;
        var cov = new float[gw * gh];
        for (int gy = 0; gy < gh; gy++)       // gy counted from the bottom, flipped when stored
        {
            int y0 = gy * th / gh;
            int y1 = Mathf.Max(y0 + 1, (gy + 1) * th / gh);
            for (int gx = 0; gx < gw; gx++)
            {
                int x0 = gx * tw / gw;
                int x1 = Mathf.Max(x0 + 1, (gx + 1) * tw / gw);
                float sum = 0f; int cnt = 0;
                for (int y = y0; y < y1; y++)
                    for (int x = x0; x < x1; x++)
                    {
                        Color32 c = px[y * tw + x];
                        float v = useAlpha ? c.a / 255f
                                           : 1f - (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f;
                        sum += v; cnt++;
                    }
                cov[(gh - 1 - gy) * gw + gx] = sum / cnt;
            }
        }
        return cov;
    }

    /// Full pipeline: texture -> clean mask + report. Try 20x20 first; go bigger only if the report says so.
    public static bool[] Build(Texture2D tex, int gw, int gh, bool useAlpha, out MaskReport report)
    {
        bool[] m = MaskPrep.FromCoverage(Coverage(tex, gw, gh, useAlpha), gw, gh, 0.45f);
        m = MaskPrep.Close(m, gw, gh);
        m = MaskPrep.RemoveSmallComponents(m, gw, gh, 6);
        report = MaskPrep.Analyse(m, gw, gh);
        return m;
    }
}
#endif
