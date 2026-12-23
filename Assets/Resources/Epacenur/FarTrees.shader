// The forests and towns past the loaded chunks (FarLand). Each tree is one flat picture (from Textures' FarTrees),
// stood up here facing the camera and lit as if it were round: its corners all sit at its foot, with how far to move
// each across and up in the second uv. Houses are ordinary boxes; their third uv leads back to their middle. Whatever
// stands in a loaded chunk is folded away to nothing.
Shader "Epacenur/FarTrees"
{
    Properties
    {
        _MainTex ("Trees", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest+10" "RenderType"="TransparentCutout" "IgnoreProjector"="True" "DisableBatching"="True" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air addshadow nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex;
        float _Cutoff;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float2 foot = floor((wp.xz + v.texcoord2.xy + _EpOrigin.xy + 0.5) / 16);
            float hidden = step(0.5, tex2Dlod(_EpNear, float4((foot + 0.5) / 128, 0, 0)).r);
            if (dot(v.normal, v.normal) < 0.1)
            {
                float3 to = _WorldSpaceCameraPos - wp;
                to = normalize(float3(to.x, 0.001, to.z));
                float3 right = float3(-to.z, 0, to.x);
                wp += right * v.texcoord1.x + float3(0, v.texcoord1.y, 0);
                v.normal = normalize(right * sign(v.texcoord1.x) * 0.8 + to * 0.55 + float3(0, v.texcoord1.y > 0 ? 1.1 : -0.1, 0));
            }
            v.vertex = mul(unity_WorldToObject, float4(wp, 1));
            v.vertex.xyz *= 1 - hidden;  // all in one spot: nothing to draw
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            fixed4 t = tex2D(_MainTex, IN.uv_MainTex);
            clip(t.a - _Cutoff);
            half3 c = IN.color.rgb * t.r * 1.25;
            half2 land = tex2D(_EpNoise, IN.worldPos.xz / 64).rg;  // as Leaves does
            c *= half3(0.82 + 0.36 * land.r, 0.88 + 0.24 * land.g, 0.85 + 0.2 * land.r);
            o.Albedo = c;
            o.WorldN = normalize(IN.worldNormal);
            o.Through = c * 0.25;
            o.Gloss = 0.02;
            o.Specular = 0.04;
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = 1;
            o.Alpha = 1;
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    FallBack Off
}
