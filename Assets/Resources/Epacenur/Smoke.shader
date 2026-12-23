// Smoke rising from a chimney or a fire: a stack of soft puffs, moved entirely here, so it costs the game nothing. Each
// quad has its corner in its first uv and when it starts and which way it wanders in its second; it rises, spreads,
// leans with the wind and thins away.
Shader "Epacenur/Smoke"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Rise ("How high it goes", Float) = 5
        _Wide ("How wide it starts", Float) = 0.4
        _Cycle ("Seconds a puff lasts", Float) = 9
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "EpacenurWorld.cginc"

            fixed4 _Color;
            float _Rise, _Wide, _Cycle;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
                float2 texcoord1 : TEXCOORD1;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 spot : TEXCOORD1;
                float4 at : TEXCOORD2;  // xyz: where, w: how thick
            };

            v2f vert(appdata v)
            {
                v2f o;
                float3 foot = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float age = frac(_EpTime / _Cycle + v.texcoord1.x + foot.x * 0.37 + foot.z * 0.61);
                float3 wp = foot + float3(0, _Rise * (1 - (1 - age) * (1 - age)), 0);
                wp.xz += (_EpWind.xy * 2.2 + float2(0.25, 0.1)) * age * age * _Rise * 0.6;
                wp.xz += sin(float2(v.texcoord1.y * 6.28, v.texcoord1.y * 11.3) + age * 4) * 0.35 * age * _Wide * 2;
                float size = _Wide * (0.5 + 2.6 * age);
                float3 to = normalize(_WorldSpaceCameraPos - wp);
                float3 right = normalize(float3(-to.z, 0, to.x) + float3(0.0001, 0, 0)), up = cross(right, to);
                float turn = v.texcoord1.y * 6.28 + age * (v.texcoord1.y - 0.5) * 3;
                float2 c = v.texcoord * 2 - 1;
                float2 r = float2(c.x * cos(turn) - c.y * sin(turn), c.x * sin(turn) + c.y * cos(turn)) * size;
                wp += right * r.x + up * r.y;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                o.uv = c;
                o.spot = v.texcoord * 0.35 + v.texcoord1.y * float2(3.7, 5.1);
                o.at = float4(wp, smoothstep(0, 0.08, age) * (1 - age) * (1 - age));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float round = saturate(1 - dot(i.uv, i.uv));
                float n = tex2D(_EpNoise, i.spot).r * 0.65 + tex2D(_EpNoise, i.spot * 2.3).g * 0.35;
                float a = round * smoothstep(0.12, 0.55, n * (0.4 + round)) * i.at.w * _Color.a;
                // As light as the sky it's in, lighter on top.
                half3 sky = _EpSkyLow.rgb * (0.85 + 0.3 * i.uv.y) + _EpSkyTop.rgb * 0.2;
                half3 c = _Color.rgb * lerp(sky, dot(sky, half3(0.3, 0.6, 0.1)), 0.75);
                return fixed4(EpAir(c, i.at.xyz), a);
            }
            ENDCG
        }
    }
}
