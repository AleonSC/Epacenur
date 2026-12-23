// Grass and flowers. Grass is tufts painted on cards (_MainTex: Textures' Blades), with their foot at the bottom of the
// texture; a flower's petals and stalk have no texture (their uv's x is under 0). Each corner carries its colour, how
// free it is to move (uv's y: 0 at the foot, 1 at the tip) and how far it stands off the ground (second uv's x). The
// wind bends the tips, they lean away from your feet, and far off they sink into the ground instead of vanishing.
Shader "Epacenur/Grass"
{
    Properties
    {
        _MainTex ("Blades", 2D) = "white" {}
        _Sway ("Sway", Float) = 0.2
        _Near ("Starts to sink", Float) = 38
        _Far ("Gone", Float) = 64
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        LOD 200
        Cull Off

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air fullforwardshadows nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex;
        float _Sway, _Near, _Far;

        struct Input
        {
            float2 blade;
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.blade = v.texcoord.xy;
            float4 wp = mul(unity_ObjectToWorld, v.vertex);
            float free = v.texcoord.y * v.texcoord.y, tall = v.texcoord1.x;
            float gone = smoothstep(_Near, _Far, distance(wp.xyz, _WorldSpaceCameraPos));
            float2 lean = EpWindAt(wp.xyz) * _Sway;
            lean += sin(_EpTime * 2.6 + wp.xz * 3.1) * 0.012;
            float2 off = wp.xz - _EpPlayer.xz;
            float near = length(off), here = saturate(1 - abs(wp.y - _EpPlayer.y) / 1.5);
            lean += off / max(near, 0.05) * saturate(1 - near / 0.75) * 0.3 * here;
            lean *= free * min(1, tall * 2.5);
            wp.xz += lean;
            wp.y -= dot(lean, lean) / max(tall, 0.1) * 0.6 + tall * gone;
            v.vertex = mul(unity_WorldToObject, wp);
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            half3 c = IN.color.rgb;
            half up = saturate(IN.blade.y);
            half petal = step(IN.blade.x, -0.5);
            fixed4 t = tex2D(_MainTex, IN.blade);
            clip(max(t.a, petal) - 0.4);
            // As light as the ground at the foot, so it grows out of it; lighter and yellower at the tip.
            c *= lerp(lerp(half3(0.62, 0.66, 0.6), half3(1.42, 1.3, 0.95), up) * (0.55 + 0.6 * t.r), 1, petal);
            half4 broad = tex2D(_EpNoise, (IN.worldPos.xz + _EpOrigin.xy) / 41);
            c *= lerp(0.9 * lerp(half3(1.16, 1.02, 0.8), half3(0.86, 0.96, 0.92), smoothstep(0.25, 0.75, broad.r)), 1, petal);
            o.Albedo = c;
            o.WorldN = normalize(IN.worldNormal);
            o.Through = c * half3(1.1, 1.05, 0.55) * up * 0.7;
            o.Gloss = 0.04 * up;
            o.Specular = 0.05;
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = lerp(0.6, 1, up);
            o.Alpha = 1;
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
}
