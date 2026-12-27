#version 330

in vec2 fragUv;
out vec4 finalColor;

uniform sampler2D uTexture;
uniform vec2 uDirection;
uniform vec2 uTexelSize;
uniform float uSpread;

void main()
{
    vec2 stepVector = uDirection * uTexelSize * uSpread;

    vec3 result = texture(uTexture, fragUv).rgb * 0.227027;
    result += texture(uTexture, fragUv + stepVector * 1.384615).rgb * 0.316216;
    result += texture(uTexture, fragUv - stepVector * 1.384615).rgb * 0.316216;
    result += texture(uTexture, fragUv + stepVector * 3.230769).rgb * 0.070270;
    result += texture(uTexture, fragUv - stepVector * 3.230769).rgb * 0.070270;

    finalColor = vec4(result, 1.0);
}
