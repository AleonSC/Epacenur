// The sky: blue overhead and pale at the horizon, warm round a low sun, with the sun or the moon and stars in it and
// clouds drifting across. DayNight sets its colours (EpacenurWorld.cginc has most of them, which the land shares).
Shader "Epacenur/Sky"
{
    Properties
    {
        _Unused ("Set by the game", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            #include "UnityPBSLighting.cginc"
            #include "EpacenurWorld.cginc"

            float4 _EpSunDisc;    // the sun's colour (0: not up)
            float4 _EpMoonDir;    // towards the moon, w: how bright
            float4 _EpStars;      // x: how bright the stars are, y: how far they've turned
            float4 _EpCloudLit;   // a cloud's sunny side, a: how solid clouds are
            float4 _EpCloudDark;  // and its shady one

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = mul((float3x3)unity_ObjectToWorld, v.vertex.xyz);
                return o;
            }

            float Stars(float3 d)
            {
                float s, c;
                sincos(_EpStars.y, s, c);
                d = float3(d.x * c - d.y * s, d.x * s + d.y * c, d.z);
                float3 q = d * 70, cell = floor(q);
                float3 h = frac(sin(float3(dot(cell, float3(127.1, 311.7, 74.7)), dot(cell, float3(269.5, 183.3, 246.1)), dot(cell, float3(113.5, 271.9, 124.6)))) * 43758.5453);
                float r = length(frac(q) - 0.25 - h * 0.5);
                return step(0.93, h.x) * smoothstep(0.13, 0.02, r) * (0.3 + 1.4 * h.y * h.y);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 c = EpSky(d);
                if (d.y > -0.02)
                {
                    float night = _EpStars.x;
                    if (night > 0.001)
                        c += Stars(d) * night * smoothstep(0, 0.25, d.y);
                    // The moon: a pale disc with its seas, and a little haze round it.
                    float m = dot(d, _EpMoonDir.xyz);
                    if (_EpMoonDir.w > 0.001 && m > 0.9)
                    {
                        float disc = smoothstep(0.99915, 0.9993, m);
                        float seas = 0.72 + 0.5 * tex2Dlod(_EpNoise, float4(d.xz * 5 + d.y, 0, 0)).r;
                        c = lerp(c, float3(1.5, 1.55, 1.7) * seas * _EpMoonDir.w, disc);
                        c += float3(0.3, 0.38, 0.6) * pow(max(m, 0), 500) * 0.5 * _EpMoonDir.w;
                    }
                    // The sun.
                    float s = dot(d, _EpSunDir.xyz);
                    c += _EpSunDisc.rgb * smoothstep(0.99945, 0.9997, s);

                    // Clouds, on a sheet high overhead: each is lit where it's thinner towards the sun.
                    float2 p = d.xz / (max(d.y, 0) + 0.14) * 0.34 + _EpCloud.zw * 3;
                    float2 sun = _EpSunDir.xz * 0.035;
                    float n = tex2D(_EpNoise, p * 0.5).r * 0.55 + tex2D(_EpNoise, p * 1.4 + 0.3).r * 0.27 + tex2D(_EpNoise, p * 2.3).g * 0.18;
                    float n2 = tex2D(_EpNoise, (p + sun) * 0.5).r * 0.55 + tex2D(_EpNoise, (p + sun) * 1.4 + 0.3).r * 0.27 + tex2D(_EpNoise, (p + sun) * 2.3).g * 0.18;
                    float cover = smoothstep(_EpCloud.x, _EpCloud.x + 0.15, n);
                    float lit = saturate(0.62 + (n - n2) * 5 - cover * 0.25);
                    float3 cloud = lerp(_EpCloudDark.rgb, _EpCloudLit.rgb, lit);
                    cloud += _EpSkyGlow.rgb * pow(saturate(s), 12) * (1.2 - cover) * 1.5;  // bright edges near the sun
                    float far = smoothstep(0.01, 0.22, d.y);
                    cloud = lerp(EpAirColour(d), cloud, 0.35 + 0.65 * far);
                    c = lerp(c, cloud, cover * _EpCloudLit.a * smoothstep(0, 0.1, d.y));
                }
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
