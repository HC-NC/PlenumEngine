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
}
