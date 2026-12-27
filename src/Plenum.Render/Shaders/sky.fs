#version 330

in vec2 fragUv;
out vec4 finalColor;

uniform float uAspect;

void main()
{
    vec3 bottom = vec3(0.030, 0.040, 0.070);
    vec3 top = vec3(0.095, 0.105, 0.165);
    vec3 color = mix(bottom, top, smoothstep(0.0, 1.0, fragUv.y));

    // Warm horizon glow behind the vessel.
    vec2 p = (fragUv - vec2(0.5, 0.47)) * vec2(uAspect, 1.0);
    float glow = exp(-dot(p, p) * 2.8);
    color += vec3(0.22, 0.14, 0.085) * glow;

    // Subtle vignette toward the corners.
    color *= 1.0 - 0.28 * smoothstep(0.30, 1.05, length(p));

    finalColor = vec4(color, 1.0);
}
