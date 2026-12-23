// What the world's shaders share: the sky's colours, the air that hides far things in it, the clouds' shadows, the
// wind, and how things are lit. DayNight sets the _Ep values each frame, already in the project's own colour space.
#ifndef EPACENUR_WORLD_INCLUDED
#define EPACENUR_WORLD_INCLUDED
#include "UnityPBSLighting.cginc"

float4 _EpSkyTop;    // the sky overhead
float4 _EpSkyLow;    // the sky at the horizon, which far things fade into
float4 _EpSkyGlow;   // the glow round the sun
float4 _EpSunDir;    // towards the sun
float4 _EpAir;       // x: how far the air is clear, y: how thick it is beyond, z: where the world ends (0: nowhere)
float4 _EpCloud;     // x: where clouds start (their noise's height), y: how dark their shadows are, zw: how far they've drifted
float4 _EpOrigin;    // xy: add to a world position to get the map's (the world is kept near zero: World.Origin)
float4 _EpWind;      // xy: the way it blows times its strength, z: its strength
float4 _EpPlayer;    // where you stand (grass parts round you)
float _EpTime;
float _EpWet;        // how wet the rain has made things (0..1)
sampler2D _EpNear;   // which chunks are loaded: a pixel each (FarLand)
sampler2D _EpNoise;  // tiling noise: r broad, g fine, b cells, a grain

// The sky's colour in a direction, without clouds, sun or stars.
half3 EpSky(float3 d)
{
    float up = saturate(d.y);
    half3 c = lerp(_EpSkyLow.rgb, _EpSkyTop.rgb, 1 - pow(1 - up, 3.5));
    float s = saturate(dot(d, _EpSunDir.xyz));
    float s4 = s * s * s * s;
    return c + _EpSkyGlow.rgb * (s4 * 0.3 + s4 * s4 * s4 * s4 * 0.7) * (1 - up * 0.5);
}

// How much of a thing the air hides (0..1), and the air's own colour that way.
float EpAirAmount(float dist)
{
    float a = 1 - exp(-max(0, dist - _EpAir.x) * _EpAir.y);
    return _EpAir.z > 0 ? max(a, smoothstep(0.7, 1, dist / _EpAir.z)) : a;
}

half3 EpAirColour(float3 d)
{
    return EpSky(normalize(float3(d.x, max(d.y, 0) * 0.6, d.z)));
}

// Puts the air between the eye and a lit point.
half3 EpAir(half3 c, float3 wpos)
{
    float3 to = wpos - _WorldSpaceCameraPos;
    float dist = length(to);
    float a = EpAirAmount(dist);
#ifdef UNITY_PASS_FORWARDADD
    return c * (1 - a);
#else
    return lerp(c, EpAirColour(to / max(dist, 0.001)), a);
#endif
}

// How much sun gets through the clouds to a point (1: all).
half EpCloudShade(float3 wpos)
{
    float2 p = (wpos.xz + _EpOrigin.xy) / 256 + _EpCloud.zw;
    float n = tex2D(_EpNoise, p).r * 0.7 + tex2D(_EpNoise, p * 3 + 0.37).r * 0.3;
    return 1 - smoothstep(_EpCloud.x, _EpCloud.x + 0.16, n) * _EpCloud.y;
}

// How the wind pushes something at a place, now: gusts roll across the land. (Their waves repeat every 64 tiles, so
// moving the origin doesn't show.)
float2 EpWindAt(float3 wpos)
{
    const float k = 6.2831853 / 64;
    float wave = sin(_EpTime * 1.9 + wpos.x * k * 4 + wpos.z * k * 3) * 0.6 + sin(_EpTime * 3.3 + wpos.x * k * 8 - wpos.z * k * 5) * 0.4;
    return _EpWind.xy * (0.55 + 0.45 * wave);
}

// ---- Light ----

struct SurfaceOutputEp
{
    fixed3 Albedo;
    fixed3 Normal;
    half3 Emission;
    half Specular;   // how tight its shine is (0..1)
    fixed Gloss;     // how strong it is
    fixed Alpha;
    half3 WorldN;    // which way it faces, with its texture's bumps
    half3 Through;   // light that shines through it (leaves, grass, cloth)
    half Sun;        // how much of the sun reaches it past the clouds
    half Hollow;     // how much of the sky's light reaches into it (1: all)
};

half4 LightingEp(SurfaceOutputEp s, half3 viewDir, UnityGI gi)
{
    half3 n = s.WorldN, l = gi.light.dir;
    half facing = dot(n, l), lit = max(0, facing);
    half shine = pow(max(0, dot(n, normalize(l + viewDir))), 4 + s.Specular * 200) * s.Gloss * lit;
    half against = saturate(dot(viewDir, -l));
    half through = saturate(0.35 - facing * 0.65) * (0.6 + 1.6 * against * against * against);
    half4 c;
    c.rgb = gi.light.color * (s.Albedo * lit + shine + s.Through * through);
#ifdef UNITY_LIGHT_FUNCTION_APPLY_INDIRECT
    c.rgb += s.Albedo * gi.indirect.diffuse * s.Hollow;
#endif
    c.a = s.Alpha;
    return c;
}

void LightingEp_GI(SurfaceOutputEp s, UnityGIInput data, inout UnityGI gi)
{
    gi = UnityGlobalIllumination(data, 1.0, s.WorldN);
    gi.light.color *= s.Sun;
}

// Rain darkens what faces the sky and makes it shine. `soaks`: how much (0: it's kept indoors, or wouldn't show it).
void EpWetten(inout SurfaceOutputEp o, half soaks)
{
    half wet = _EpWet * soaks * smoothstep(0.1, 0.7, o.WorldN.y);
    o.Albedo *= 1 - 0.35 * wet;
    o.Gloss += 0.35 * wet;
    o.Specular = lerp(o.Specular, 0.4, wet);
}

// ---- Bumps ----

// Turns a surface's normal by a texture's bump (its slope along u and v), worked out from how the position and the
// texture's coordinates change across the screen, so meshes need no tangents.
float3 EpBump(float3 n, float3 wpos, float2 uv, float2 slope)
{
    float3 px = ddx(wpos), py = ddy(wpos);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 a = cross(py, n), b = cross(n, px);
    float3 t = a * ux.x + b * uy.x, s = a * ux.y + b * uy.y;
    float m = max(dot(t, t), dot(s, s));
    if (m < 1e-14)
        return n;
    m = rsqrt(m) * (dot(px, a) < 0 ? -1 : 1);
    return normalize(n - (t * slope.x + s * slope.y) * m);
}
#endif
