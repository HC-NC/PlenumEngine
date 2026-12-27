#version 330

layout(location = 0) in vec3 aPosition;
layout(location = 1) in vec3 aNormal;
layout(location = 2) in vec2 aTexCoord;

uniform mat4 uModel;
uniform mat4 uNormalMatrix;
uniform mat4 uView;
uniform mat4 uProjection;

out vec3 vWorldPos;
out vec3 vWorldNormal;
out vec2 vUv;

void main()
{
    vec4 world = uModel * vec4(aPosition, 1.0);
    vWorldPos = world.xyz;
    // Normal matrix is the inverse-transpose of the upper-left 3x3, so normals stay perpendicular
    // under non-uniform node scales.
    vWorldNormal = mat3(uNormalMatrix) * aNormal;
    vUv = aTexCoord;
    gl_Position = uProjection * uView * world;
}
