#version 330

in vec2 fragUv;
out vec4 finalColor;

uniform sampler2D uScene;
uniform float uThreshold;
uniform float uKnee;

void main()
{
    vec3 color = texture(uScene, fragUv).rgb;
    float brightness = max(color.r, max(color.g, color.b));

    // Soft-knee threshold: brightness between threshold and knee ramps in quadratically.
    float knee = max(0.0001, uKnee - uThreshold);
    float soft = clamp(brightness - uThreshold + knee, 0.0, 2.0 * knee);
    soft = soft * soft / (4.0 * knee);
    float contribution = max(soft, brightness - uThreshold) / max(brightness, 0.0001);

    finalColor = vec4(color * contribution, 1.0);
}
