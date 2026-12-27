#version 330

layout(location = 0) in float aX;
layout(location = 1) in float aY;
layout(location = 2) in float aZ;
layout(location = 3) in float aVx;
layout(location = 4) in float aVy;
layout(location = 5) in float aVz;
layout(location = 6) in float aSize;
layout(location = 7) in float aPhase;
layout(location = 8) in float aTintR;
layout(location = 9) in float aTintG;
layout(location = 10) in float aTintB;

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
    vec3 center = vec3(aX, aY, aZ);

    float twinkle = 0.70 + 0.30 * sin(uTime * 1.7 + aPhase * 6.2831853);
    float worldSize = aSize * uSizeScale * (0.85 + 0.30 * twinkle);

    // Billboard expands in world space so particle size stays consistent with the vessel.
    vec3 world = center + (uCameraRight * corner.x + uCameraUp * corner.y) * worldSize;
    gl_Position = uProjection * uView * vec4(world, 1.0);

    float speed = sqrt(aVx * aVx + aVy * aVy + aVz * aVz);
    vEnergy = 1.0 + min(speed * 0.65, 0.55);
    vTwinkle = twinkle;
    vTint = vec3(aTintR, aTintG, aTintB);
    vLocal = corner;
}
