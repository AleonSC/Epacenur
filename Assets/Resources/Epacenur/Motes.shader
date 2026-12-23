// Pollen and seeds drifting in the air round you by day, catching the sun.
// One mesh of quads, scattered through a box that goes with the camera (they wrap round its edges), moved here.
Shader "Epacenur/Motes"
{
    SubShader
    {
        Tags { "Queue"="Transparent+20" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "EpacenurWorld.cginc"

            float4 _EpLamps;

            struct appdata
            {
                float4 vertex : POSITION;  // where in the box (0..1)
                float2 texcoord : TEXCOORD0;
                float2 texcoord1 : TEXCOORD1;    // two numbers of its own
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 color : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                const float3 box = float3(32, 12, 32);
                float night = saturate(_EpLamps.r * 2 + _EpLamps.g);
                float3 at = v.vertex.xyz * box;
                at.xz += (_EpWind.xy * 1.4 + 0.12) * _EpTime;
                at += sin(_EpTime * (0.3 + v.texcoord1.xyx * 0.5) + v.texcoord1.yxy * 40) * 0.5;
                float3 eye = _WorldSpaceCameraPos + float3(_EpOrigin.x, 0, _EpOrigin.y);
                float3 rel = (frac((at - eye) / box) - 0.5) * box;
                float dist = length(rel);
                float3 wp = _WorldSpaceCameraPos + rel;
                float3 to = -rel / max(dist, 0.01);
                float3 right = normalize(float3(-to.z, 0, to.x) + float3(0.0001, 0, 0)), up = cross(right, to);
                float2 c = v.texcoord * 2 - 1;
                wp += (right * c.x + up * c.y) * (0.014 + 0.018 * v.texcoord1.y);
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1));
                o.uv = c;
                float shown = smoothstep(0.6, 2.5, dist) * smoothstep(15.5, 9, dist) * (1 - _EpWet) * step(0.5, _EpAir.z);
                float sunny = (1 - night) * (0.25 + 0.75 * pow(saturate(dot(-to, _EpSunDir.xyz)), 4)) * step(0.02, _EpSunDir.y);
                o.color = float4(1, 0.94, 0.75, shown * sunny * 0.55);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float round = saturate(1 - dot(i.uv, i.uv));
                return float4(i.color.rgb, i.color.a * round * round);
            }
            ENDCG
        }
    }
}
