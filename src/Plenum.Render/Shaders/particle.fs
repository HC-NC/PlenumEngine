#version 330

in vec2 vLocal;
in vec3 vTint;
in float vEnergy;
in float vTwinkle;

out vec4 finalColor;

uniform float uIntensity;

void main()
{
    float radiusSquared = dot(vLocal, vLocal);
    if (radiusSquared > 1.0)
    {
        discard;
    }

    // Bright core plus wide soft halo for an additive, lens-soft particle look.
    float core = exp(-radiusSquared * 7.0);
    float haloEdge = 1.0 - radiusSquared;
    float halo = haloEdge * haloEdge * haloEdge * 0.32;
    float alpha = (core + halo) * vTwinkle * vEnergy;

    vec3 color = vTint * alpha * uIntensity;
    finalColor = vec4(color, 1.0);
}
