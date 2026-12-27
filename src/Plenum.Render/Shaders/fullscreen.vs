#version 330

out vec2 fragUv;

void main()
{
    vec2 position = vec2(gl_VertexID == 1 ? 3.0 : -1.0, gl_VertexID == 2 ? 3.0 : -1.0);
    fragUv = position * 0.5 + 0.5;
    gl_Position = vec4(position, 1.0, 1.0);
}
