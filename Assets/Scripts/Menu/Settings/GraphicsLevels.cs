using System;
using UnityEngine;

[Serializable]
public struct GraphicsLevels
{
    // Zero is a valid choice on every slider. Older saves have no initialized flag.
    [SerializeField] private bool initialized;
    [SerializeField] private bool usesCurrentAATicks;
    public int scale, aa, shadows;

    private GraphicsLevels(int scale, int aa, int shadows)
    {
        initialized = true;
        usesCurrentAATicks = true;
        this.scale = scale;
        this.aa = aa;
        this.shadows = shadows;
    }

    internal static GraphicsLevels Preset(VideoSettings.Quality quality) => quality switch
    {
        VideoSettings.Quality.Low    => new GraphicsLevels(3, 0, 0),
        VideoSettings.Quality.Medium => new GraphicsLevels(6, 1, 2),
        VideoSettings.Quality.Ultra  => new GraphicsLevels(10, 4, 9),
        VideoSettings.Quality.Max    => new GraphicsLevels(10, LastAATick, Resolutions.Length - 1),
        _                            => new GraphicsLevels(10, 3, 8)
    };

    internal GraphicsLevels Validated(VideoSettings.Quality quality)
    {
        if (!initialized) return Preset(quality);
        int Tick(int n) => Mathf.Clamp(n, 0, 10);
        // Old slot 9 was Very High, and slot 10 was Very High with sharpening.
        int aaTick = !usesCurrentAATicks && aa >= ResponsiveTAA ? LastAATick : aa;
        return new GraphicsLevels(Tick(scale), Mathf.Clamp(aaTick, 0, LastAATick), Tick(shadows));
    }

    internal int ScalePercent => 50 + scale * 5;

    // The deferred renderer does not support MSAA. Temporal filtering is opt-in.
    private static readonly string[] EdgeFilters =
        { "Off", "FXAA", "SMAA L", "SMAA M", "SMAA H", "TAA VL", "TAA L", "TAA M", "TAA H", "TAA H Motion", "TAA VH" };
    private const int ResponsiveTAA = 9;
    internal static int LastAATick => EdgeFilters.Length - 1;
    internal string AALabel => EdgeFilters[aa];
    internal bool PrioritizeTAAMotion => aa == ResponsiveTAA;
    internal int TAAQuality => Mathf.Min(4, aa >= ResponsiveTAA ? aa - 6 : aa - 5);

    private static readonly int[] Resolutions = { 512, 768, 1024, 1024, 1024, 1536, 1536, 2048, 2048, 2048, 4096 };
    private static readonly int[] Filters = { 0, 0, 0, 1, 2, 1, 2, 1, 2, 3, 3 };
    private static readonly string[] ShadowFilters = { "Hard", "Soft L", "Soft M", "Soft H" };
    internal int ShadowSize => Resolutions[shadows];
    internal int Softness => Filters[shadows];
    internal string ShadowLabel => ShadowSize + " " + ShadowFilters[Softness];

}

