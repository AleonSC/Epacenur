// Leaves, needles and blossom on cut-out cards, seen from both sides. Each corner's colour is its leaves', darker deep
// inside; their normals point out from the middle of the mass they're part of, so it's lit as one soft round thing.
// Sun behind them shines through. The wind moves the whole mass (_Sway) and flutters its outer corners.
Shader "Epacenur/Leaves"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Leaves", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0,1)) = 0.5
        _Through ("Light through them", Float) = 0.8
        _Sway ("Sway", Float) = 0.07
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" "DisableBatching"="True" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air addshadow fullforwardshadows nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        float _Cutoff, _Through, _Sway;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v)
        {
            float4 wp = mul(unity_ObjectToWorld, v.vertex);
            wp.xz += EpWindAt(wp.xyz) * _Sway;
            float2 out_ = abs(v.texcoord.xy - 0.5);
            float3 flutter = sin(_EpTime * float3(2.3, 3.1, 2.7) + wp.zxy * 5.2);
            wp.xyz += flutter * (0.008 + 0.03 * _EpWind.z) * (out_.x + out_.y);
            v.vertex = mul(unity_WorldToObject, wp);
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            clip(t.a - _Cutoff);
            half3 c = _Color.rgb * IN.color.rgb * t.r * 1.5;
            // Trees differ a little, one patch of land to the next.
            half2 land = tex2D(_EpNoise, IN.worldPos.xz / 64).rg;
            c *= half3(0.82 + 0.36 * land.r, 0.88 + 0.24 * land.g, 0.85 + 0.2 * land.r);
            o.Albedo = c;
            o.WorldN = normalize(IN.worldNormal);
            o.Through = c * half3(1.15, 1.1, 0.5) * _Through;
            o.Gloss = 0.05;
            o.Specular = 0.06;
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = IN.color.a;
            o.Alpha = 1;
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/VertexLit"
}
