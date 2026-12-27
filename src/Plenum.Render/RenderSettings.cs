namespace Plenum.Render;

public sealed class RenderSettings
{
    public bool BloomEnabled { get; set; } = true;

    public float BloomThreshold { get; set; } = 0.80f;

    public float BloomKnee { get; set; } = 0.95f;

    public float BloomHalfWeight { get; set; } = 0.55f;

    public float BloomQuarterWeight { get; set; } = 0.30f;

    public float BlurSpread { get; set; } = 1.0f;

    public bool ShowGlass { get; set; } = true;

    public bool ShowParticles { get; set; } = true;

    /// <summary>Multiplier converting a particle's physical size into the visible halo billboard half-extent.</summary>
    public float ParticleSizeScale { get; set; } = 1.25f;

    /// <summary>Linear radiance multiplier for particle sprites; values above the bloom threshold glow.</summary>
    public float ParticleIntensity { get; set; } = 0.85f;
}
