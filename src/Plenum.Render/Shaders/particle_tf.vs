#version 330 core

layout(location = 0) in vec4 aPos;   // xyz position, w size
layout(location = 1) in vec4 aVel;   // xyz velocity, w phase
layout(location = 2) in vec4 aTint;  // rgb tint, a unused

out vec4 oPos;
out vec4 oVel;
out vec4 oTint;

uniform float uTimeStep;
uniform float uGain;
uniform float uKeep;
uniform float uGravityStep;
uniform float uMaxSpeed;
uniform float uParticleRadius;
uniform float uResetY;
uniform int uEnableModelCollision;
uniform float uModelRestitution;
uniform float uModelFriction;

uniform vec3 uPosePosition;
uniform vec4 uPoseRotation;
uniform vec4 uPoseInvRotation;
uniform vec3 uVesselVelocity;
uniform vec3 uAngularVelocity;
uniform vec3 uFluidLinearVelocity;
uniform vec3 uFluidAngularVelocity;

uniform float uWallRadius;
uniform int uHasFloor;
uniform float uFloorPlaneY;
uniform float uWallRestitution;
uniform float uWallFriction;
uniform float uFloorRestitution;
uniform float uFloorFriction;

uniform sampler3D uSdfTex;
uniform int uHasSdf;
uniform vec3 uSdfOrigin;
uniform vec3 uSdfInvCellSize;
uniform vec3 uSdfHalfTexel;
uniform float uSdfCell;

uniform sampler3D uNoiseTex;
uniform float uNoiseGridMin;
uniform float uNoiseInvCell;
uniform float uNoiseResolution;

const float ContactEpsilon = 1e-6;
const float StickNormalSpeed = 0.05;
const float UpwardNormalY = 0.2;
const int Iterations = 2;
const int SweepTaps = 4;

vec3 Rotate(vec4 q, vec3 v)
{
    return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v);
}

vec3 SampleNoise(vec3 p)
{
    vec3 g = (p - vec3(uNoiseGridMin)) * uNoiseInvCell;
    vec3 clamped = clamp(g, vec3(0.0), vec3(uNoiseResolution - 1.0));
    vec3 uvw = (clamped + 0.5) / uNoiseResolution;
    return texture(uNoiseTex, uvw).rgb;
}

float SampleSdf(vec3 p)
{
    vec3 uvw = (p - uSdfOrigin) * uSdfInvCellSize + uSdfHalfTexel;
    return texture(uSdfTex, clamp(uvw, vec3(0.0), vec3(1.0))).r;
}

vec3 SdfNormal(vec3 p)
{
    float h = uSdfCell;
    vec3 g = vec3(
        SampleSdf(p + vec3(h, 0.0, 0.0)) - SampleSdf(p - vec3(h, 0.0, 0.0)),
        SampleSdf(p + vec3(0.0, h, 0.0)) - SampleSdf(p - vec3(0.0, h, 0.0)),
        SampleSdf(p + vec3(0.0, 0.0, h)) - SampleSdf(p - vec3(0.0, 0.0, h)));
    float len = length(g);
    return len > 1e-6 ? g / len : vec3(0.0, 1.0, 0.0);
}

void ApplyModelImpulse(inout vec3 relVel, vec3 normal)
{
    float normalSpeed = dot(relVel, normal);
    if (normalSpeed >= 0.0)
    {
        return;
    }

    bool resting = normal.y >= UpwardNormalY && normalSpeed > -StickNormalSpeed;
    float normalImpulse = resting ? normalSpeed : (1.0 + uModelRestitution) * normalSpeed;
    relVel -= normal * normalImpulse;

    float normalComponent = dot(relVel, normal);
    vec3 tangent = relVel - normal * normalComponent;
    relVel = normal * normalComponent + tangent * (1.0 - uModelFriction);
}

bool ResolveMesh(vec3 localPrevious, inout vec3 localPos, inout vec3 relVel)
{
    bool anyContact = false;
    vec3 segmentStart = localPrevious;
    for (int iteration = 0; iteration < Iterations; iteration++)
    {
        float bestDistance = SampleSdf(localPos);
        vec3 samplePoint = localPos;
        if (distance(segmentStart, localPos) > uSdfCell)
        {
            // The CPU path sweeps a BVH segment when a substep crosses more than one cell. The
            // GPU approximates that sweep with fixed taps along the segment.
            for (int tap = 1; tap <= SweepTaps; tap++)
            {
                float t = float(tap) / float(SweepTaps + 1);
                vec3 p = mix(segmentStart, localPos, t);
                float d = SampleSdf(p);
                if (d < bestDistance)
                {
                    bestDistance = d;
                    samplePoint = p;
                }
            }
        }

        if (bestDistance >= uParticleRadius - ContactEpsilon)
        {
            break;
        }

        vec3 normal = SdfNormal(samplePoint);
        localPos = samplePoint + normal * (uParticleRadius - bestDistance);
        ApplyModelImpulse(relVel, normal);
        segmentStart = localPos;
        anyContact = true;
    }

    return anyContact;
}

void ResolveSphere(inout vec3 pos, inout vec3 relVel)
{
    float distanceSquared = dot(pos, pos);
    float radiusSquared = uWallRadius * uWallRadius;
    if (distanceSquared <= radiusSquared || distanceSquared < 1e-12)
    {
        return;
    }

    float dist = sqrt(distanceSquared);
    vec3 normal = pos / dist;
    pos = normal * uWallRadius;

    float normalSpeed = dot(relVel, normal);
    if (normalSpeed > 0.0)
    {
        relVel -= normal * ((1.0 + uWallRestitution) * normalSpeed);
    }

    float remainingNormal = dot(relVel, normal);
    vec3 tangent = relVel - normal * remainingNormal;
    relVel = normal * remainingNormal + tangent * (1.0 - uWallFriction);
}

void ResolveFloor(inout vec3 pos, inout vec3 relVel)
{
    if (pos.y >= uFloorPlaneY)
    {
        return;
    }

    pos.y = uFloorPlaneY;
    if (relVel.y < 0.0)
    {
        relVel.y = -uFloorRestitution * relVel.y;
    }

    float friction = 1.0 - uFloorFriction;
    relVel.x *= friction;
    relVel.z *= friction;
}

bool IsBad(vec3 v)
{
    return any(isnan(v)) || any(isinf(v));
}

void main()
{
    vec3 position = aPos.xyz;
    vec3 velocity = aVel.xyz;
    float size = aPos.w;
    float phase = aVel.w;

    if (IsBad(position) || IsBad(velocity))
    {
        position = vec3(0.0, uResetY, 0.0);
        velocity = vec3(0.0);
    }

    vec3 previousPosition = position;

    vec3 curl = SampleNoise(position);
    vec3 swirl = cross(uFluidAngularVelocity, position - uPosePosition);
    vec3 fluidVelocity = uFluidLinearVelocity + swirl + curl;
    velocity = velocity * uKeep + fluidVelocity * uGain;
    velocity.y += uGravityStep;
    position += velocity * uTimeStep;

    vec4 invRotation = uPoseInvRotation;
    vec3 localPosition = Rotate(invRotation, position - uPosePosition);
    vec3 localAbsoluteVelocity = Rotate(invRotation, velocity);
    vec3 localVesselVelocity = Rotate(invRotation, uVesselVelocity);
    vec3 localAngularVelocity = Rotate(invRotation, uAngularVelocity);

    vec3 wallVelocity = localVesselVelocity + cross(localAngularVelocity, localPosition);
    vec3 relativeVelocity = localAbsoluteVelocity - wallVelocity;

    if (uHasSdf == 1 && uEnableModelCollision == 1 && uParticleRadius > 0.0)
    {
        vec3 localPrevious = Rotate(invRotation, previousPosition - uPosePosition);
        if (ResolveMesh(localPrevious, localPosition, relativeVelocity))
        {
            vec3 newWallVelocity = localVesselVelocity + cross(localAngularVelocity, localPosition);
            vec3 localAbsoluteVelocityAfterContact = relativeVelocity + wallVelocity;
            relativeVelocity = localAbsoluteVelocityAfterContact - newWallVelocity;
        }
    }

    for (int iteration = 0; iteration < Iterations; iteration++)
    {
        ResolveSphere(localPosition, relativeVelocity);
        if (uHasFloor == 1)
        {
            ResolveFloor(localPosition, relativeVelocity);
        }
    }

    vec3 finalWallVelocity = localVesselVelocity + cross(localAngularVelocity, localPosition);
    vec3 finalLocalVelocity = relativeVelocity + finalWallVelocity;
    position = Rotate(uPoseRotation, localPosition) + uPosePosition;
    velocity = Rotate(uPoseRotation, finalLocalVelocity);

    if (IsBad(position) || IsBad(velocity))
    {
        position = vec3(0.0, uResetY, 0.0);
        velocity = vec3(0.0);
    }

    float speedSquared = dot(velocity, velocity);
    float maxSpeedSquared = uMaxSpeed * uMaxSpeed;
    if (speedSquared > maxSpeedSquared)
    {
        velocity *= uMaxSpeed / sqrt(speedSquared);
    }

    oPos = vec4(position, size);
    oVel = vec4(velocity, phase);
    oTint = aTint;

    gl_Position = vec4(0.0, 0.0, 0.0, 1.0);
}
