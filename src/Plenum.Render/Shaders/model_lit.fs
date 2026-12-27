#version 330

in vec3 vWorldPos;
in vec3 vWorldNormal;
in vec2 vUv;

out vec4 finalColor;

uniform sampler2D uAlbedo;
uniform float uHasTexture;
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
uniform int uAlphaMode;
uniform float uAlphaCutoff;
uniform float uSpecularStrength;
uniform float uShininess;

void main()
{
    vec4 texel = vec4(1.0, 1.0, 1.0, 1.0);
    if (uHasTexture > 0.5)
    {
        texel = texture(uAlbedo, vUv);
    }

    vec3 albedo = uBaseColor * texel.rgb;
    float alpha = clamp(uAlpha * texel.a, 0.0, 1.0);
    if (uAlphaMode == 1 && alpha < uAlphaCutoff)
    {
        discard;
    }
    if (uAlphaMode == 0)
    {
        alpha = 1.0;
    }
    else if (uAlphaMode == 2 && alpha < 0.01)
    {
        discard;
    }

    vec3 normal = normalize(vWorldNormal);
    if (!gl_FrontFacing)
    {
        normal = -normal;
    }
    vec3 view = normalize(uCameraPos - vWorldPos);

    float keyLight = max(dot(normal, uKeyDir), 0.0);
    float fillLight = max(dot(normal, uFillDir), 0.0);
    vec3 hemisphere = mix(uAmbientGround, uAmbientSky, normal.y * 0.5 + 0.5);

    vec3 color = albedo * (hemisphere + uKeyColor * keyLight + uFillColor * fillLight * 0.55);

    vec3 halfVector = normalize(uKeyDir + view);
    float specular = pow(max(dot(normal, halfVector), 0.0), uShininess) * uSpecularStrength;
    float brightness = max(albedo.r, max(albedo.g, albedo.b));
    color += uKeyColor * specular * (0.20 + 0.80 * brightness);

    // Cool rim light helps interior models read against the dark backdrop.
    float rim = pow(1.0 - clamp(dot(normal, view), 0.0, 1.0), 2.5);
    color += vec3(0.55, 0.72, 1.0) * rim * albedo * 0.18;

    color += uEmissive;

    finalColor = vec4(color, alpha);
}
