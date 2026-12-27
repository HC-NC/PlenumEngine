#version 330 core

layout(location = 0) in vec4 aPosSize;
layout(location = 1) in vec4 aVelPhase;
layout(location = 2) in vec4 aTint;

uniform mat4 uView;
uniform mat4 uProjection;
uniform vec3 uCameraRight;
uniform vec3 uCameraUp;
uniform float uTime;
uniform float uSizeScale;

out vec2 vLocal;
out vec3 vTint;
out float vEnergy;
out float vTwinkle;

const vec2 Corners[6] = vec2[6](
    vec2(-1.0, -1.0),
    vec2(1.0, -1.0),
    vec2(1.0, 1.0),
    vec2(-1.0, -1.0),
    vec2(1.0, 1.0),
    vec2(-1.0, 1.0));

void main()
{
    vec2 corner = Corners[gl_VertexID];
    vec3 center = aPosSize.xyz;
    float size = aPosSize.w;
    float phase = aVelPhase.w;

    float twinkle = 0.70 + 0.30 * sin(uTime * 1.7 + phase * 6.2831853);
    float worldSize = size * uSizeScale * (0.85 + 0.30 * twinkle);

    vec3 world = center + (uCameraRight * corner.x + uCameraUp * corner.y) * worldSize;
    gl_Position = uProjection * uView * vec4(world, 1.0);

    float speed = length(aVelPhase.xyz);
    vEnergy = 1.0 + min(speed * 0.65, 0.55);
    vTwinkle = twinkle;
    vTint = aTint.rgb;
    vLocal = corner;
}
