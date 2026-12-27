#version 330

in vec2 fragUv;
out vec4 finalColor;

uniform sampler2D uScene;
uniform sampler2D uBloomHalf;
uniform sampler2D uBloomQuarter;
uniform float uHalfWeight;
uniform float uQuarterWeight;
uniform float uUseBloom;
uniform float uAspect;

void main()
{
    vec3 scene = texture(uScene, fragUv).rgb;
    vec3 bloom = texture(uBloomHalf, fragUv).rgb * uHalfWeight
               + texture(uBloomQuarter, fragUv).rgb * uQuarterWeight;
    vec3 color = scene + bloom * uUseBloom;

    // Gentle filmic compression keeps bright particles and highlights from clipping harshly.
    color = color / (1.0 + 0.32 * color) * 1.10;

    // Subtle warm vignette.
    vec2 p = (fragUv - 0.5) * vec2(uAspect, 1.0);
    float vignette = 1.0 - smoothstep(0.30, 0.95, length(p));
    color *= mix(0.84, 1.0, vignette);

    finalColor = vec4(clamp(color, 0.0, 1.0), 1.0);
}
