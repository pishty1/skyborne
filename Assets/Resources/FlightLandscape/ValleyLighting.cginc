#ifndef SKYBORNE_VALLEY_LIGHTING_INCLUDED
#define SKYBORNE_VALLEY_LIGHTING_INCLUDED

float4 _SkySun;             // Direction from the valley toward the solar disc.
half4 _SkyCycle;            // Day fraction, dawn, dusk, night.
half4 _ValleyAmbient;
half4 _ValleySunlight;
half4 _ValleyHaze;

half3 ValleyOutputColor(half3 displayColor)
{
    #ifndef UNITY_COLORSPACE_GAMMA
        return GammaToLinearSpace(saturate(displayColor));
    #else
        return saturate(displayColor);
    #endif
}

// Ridges catch first and last light while the cloud troughs are still in shadow.
// The broad terminator follows the solar azimuth in world space as the sun rises.
half SunExposure(float3 position)
{
    float horizon = dot(position.xz - float2(0., 27.), _SkySun.xz) * .00048
                  + (position.y - 8.) * .0012;
    return smoothstep(-.055, .145, _SkySun.y + horizon);
}

half3 ValleyIrradiance(half3 normal, half exposure)
{
    half skylight = saturate(.5 + .5 * normal.y);
    half facing = dot(normal, _SkySun.xyz);
    half sunlight = saturate(.13 + .87 * facing);
    half moonlight = saturate(.16 - .84 * facing);
    half twilight = max(_SkyCycle.y, _SkyCycle.z);
    half direct = sunlight * exposure * (.35 + .46 * twilight)
                + moonlight * _SkyCycle.w * (1. - exposure) * .47;
    return _ValleyAmbient.rgb * (.64 + .24 * skylight) + _ValleySunlight.rgb * direct;
}

// Landforms and ribbons are two-sided. Light the visible side even if the
// hand-built mesh's original winding faced into the caldera.
half3 FacingSurface(float3 objectNormal, float3 worldPosition)
{
    float3 normal = mul(objectNormal, (float3x3)unity_WorldToObject);
    normal *= rsqrt(max(dot(normal, normal), .00001));
    return dot(normal, _WorldSpaceCameraPos - worldPosition) >= 0. ? normal : -normal;
}

#endif
