#version 330

in vec3 vWorldPos;
in vec3 vWorldNormal;

out vec4 finalColor;

uniform vec3 uCameraPos;
uniform vec3 uKeyDir;
uniform vec3 uKeyColor;
uniform vec3 uTint;
uniform float uAlphaBase;
uniform float uIsBackFace;

vec3 environmentColor(vec3 direction, vec3 keyDir)
{
    float horizon = clamp(direction.y * 0.5 + 0.5, 0.0, 1.0);
    vec3 sky = mix(vec3(0.045, 0.055, 0.085), vec3(0.32, 0.37, 0.48), horizon);
    sky += vec3(0.24, 0.15, 0.09) * exp(-abs(direction.y) * 5.0);

    float sun = pow(max(dot(direction, keyDir), 0.0), 28.0);
    sky += uKeyColor * sun * 0.55;

    float cool = pow(max(dot(direction, normalize(vec3(0.6, -0.2, -0.7))), 0.0), 12.0);
    sky += vec3(0.22, 0.30, 0.48) * cool * 0.40;
    return sky;
}

void main()
{
    vec3 normal = normalize(vWorldNormal);
    bool isBack = uIsBackFace > 0.5;
    if (isBack)
    {
        normal = -normal;
    }

    vec3 view = normalize(uCameraPos - vWorldPos);
    float facing = clamp(dot(normal, view), 0.0, 1.0);

    // Schlick-style Fresnel: nearly clear head-on, bright at grazing angles.
    float fresnel = 0.04 + 0.96 * pow(1.0 - facing, 5.0);
    if (isBack)
    {
        fresnel *= 0.45;
    }

    vec3 reflected = reflect(-view, normal);
    vec3 environment = environmentColor(reflected, uKeyDir);

    vec3 halfVector = normalize(uKeyDir + view);
    float specular = pow(max(dot(normal, halfVector), 0.0), 220.0);
    float softSpecular = pow(max(dot(normal, halfVector), 0.0), 36.0) * 0.12;
    if (isBack)
    {
        specular = 0.0;
        softSpecular = 0.0;
    }

    vec3 color = environment * fresnel * (0.85 * uTint) + fresnel * uTint * 0.10;
    color += uKeyColor * (specular + softSpecular);

    float alpha = uAlphaBase + (1.0 - uAlphaBase) * fresnel;
    if (isBack)
    {
        alpha *= 0.55;
    }

    finalColor = vec4(color, clamp(alpha, 0.0, 1.0));
}
