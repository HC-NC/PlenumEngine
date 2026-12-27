#version 330

in vec3 vWorldPos;
in vec3 vWorldNormal;
in vec2 vUv;

out vec4 finalColor;

uniform vec3 uCameraPos;
uniform vec3 uKeyDir;
uniform vec3 uKeyColor;
uniform vec3 uFillDir;
uniform vec3 uFillColor;
uniform vec3 uAmbientSky;
uniform vec3 uAmbientGround;
uniform vec3 uBaseColor;
uniform vec3 uEmissive;
uniform float uAlpha;
uniform float uSpecularStrength;
uniform float uShininess;

void main()
{
    vec3 normal = normalize(vWorldNormal);
    vec3 view = normalize(uCameraPos - vWorldPos);

    float keyLight = max(dot(normal, uKeyDir), 0.0);
    float fillLight = max(dot(normal, uFillDir), 0.0);
    vec3 hemisphere = mix(uAmbientGround, uAmbientSky, normal.y * 0.5 + 0.5);

    vec3 color = uBaseColor * (hemisphere + uKeyColor * keyLight + uFillColor * fillLight * 0.55);

    vec3 halfVector = normalize(uKeyDir + view);
    float specular = pow(max(dot(normal, halfVector), 0.0), uShininess) * uSpecularStrength;
    color += uKeyColor * specular;
    color += uEmissive;

    finalColor = vec4(color, uAlpha);
}
