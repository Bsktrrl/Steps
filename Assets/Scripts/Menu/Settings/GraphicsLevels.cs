using System;
using UnityEngine;

[Serializable]
public struct GraphicsLevels
{
    // Zero is a valid choice on every slider. Older saves have no initialized flag.
    [SerializeField] private bool initialized;
    public int scale, aa, shadows, post, particles, textures;

    private GraphicsLevels(int scale, int aa, int shadows, int post, int particles, int textures)
    {
        initialized = true;
        this.scale = scale;
        this.aa = aa;
        this.shadows = shadows;
        this.post = post;
        this.particles = particles;
        this.textures = textures;
    }

    internal static GraphicsLevels Preset(VideoSettings.Quality quality) => quality switch
    {
        VideoSettings.Quality.Low    => new GraphicsLevels(3, 0, 0, 0, 1, 0),
        VideoSettings.Quality.Medium => new GraphicsLevels(6, 1, 2, 0, 4, 5),
        VideoSettings.Quality.Ultra  => new GraphicsLevels(10, 4, 9, 10, 10, 10),
        _                            => new GraphicsLevels(10, 3, 8, 10, 7, 8)
    };

    internal GraphicsLevels Validated(VideoSettings.Quality quality)
    {
        if (!initialized) return Preset(quality);
        int Tick(int n) => Mathf.Clamp(n, 0, 10);
        return new GraphicsLevels(Tick(scale), Tick(aa), Tick(shadows), Tick(post), Tick(particles), Tick(textures));
    }

    internal int ScalePercent => 50 + scale * 5;
    private static readonly int[] Density = { 10, 25, 35, 40, 50, 60, 70, 75, 80, 90, 100 };
    internal int ParticlePercent => Density[particles];

    // The deferred renderer does not support MSAA. Temporal filtering is opt-in.
    private static readonly string[] EdgeFilters =
        { "Off", "FXAA", "SMAA L", "SMAA M", "SMAA H", "TAA VL", "TAA L", "TAA M", "TAA H", "TAA VH", "TAA VH+" };
    internal string AALabel => EdgeFilters[aa];

    private static readonly int[] Resolutions = { 512, 768, 1024, 1024, 1024, 1536, 1536, 2048, 2048, 2048, 4096 };
    private static readonly int[] Filters = { 0, 0, 0, 1, 2, 1, 2, 1, 2, 3, 3 };
    private static readonly string[] ShadowFilters = { "Hard", "Soft L", "Soft M", "Soft H" };
    internal int ShadowSize => Resolutions[shadows];
    internal int Softness => Filters[shadows];
    internal string ShadowLabel => ShadowSize + " " + ShadowFilters[Softness];

    private static readonly int[] Filtering = { 1, 2, 4, 8, 1, 2, 4, 6, 8, 12, 16 };
    internal int MipLimit => textures < 4 ? 1 : 0;
    internal int Anisotropy => Filtering[textures];
    internal string TextureLabel => (MipLimit == 1 ? "Half " : "Full ") + Anisotropy + "x";
}

