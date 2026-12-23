// Dirt roads, camps and shores, laid over the ground (DirtPaths): the painted texture says their colour, and in its
// alpha how much of them there is, one chunk to a texture. Grit and stones go over that, and where it's thin the
// highest bits show first, so it frays into the grass. It's a decal: drawn after the ground, in its light and shadows.
Shader "Epacenur/Dirt"
{
    Properties
    {
        _MainTex ("Painted", 2D) = "white" {}
        _EarthTex ("Earth", 2D) = "grey" {}
        _GravelTex ("Gravel", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "Queue"="Geometry+1" "RenderType"="Opaque" "ForceNoShadowCasting"="True" }
        LOD 200
        Offset -1, -1

        CGPROGRAM
        #pragma surface surf Ep finalcolor:air decal:blend fullforwardshadows nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex, _EarthTex, _GravelTex;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            fixed4 c = tex2D(_MainTex, IN.uv_MainTex);
            float2 p = IN.worldPos.xz + _EpOrigin.xy;
            half4 noise = tex2D(_EpNoise, p / 23);
            half4 e = tex2D(_EarthTex, p / 2.7), g = tex2D(_GravelTex, p / 1.9);
            // Stones lie in drifts, here and there. Pale sand has none.
            half stones = smoothstep(0.42, 0.62, noise.g) * (1 - smoothstep(0.4, 0.55, c.g)) * smoothstep(0.4, 0.6, g.a);
            half4 t = lerp(e, g, stones);
            o.Albedo = c.rgb * lerp(1, half3(1.25, 1.3, 1.4), stones * 0.6) * t.b * 2 * (0.86 + 0.28 * noise.r);
            o.WorldN = normalize(normalize(IN.worldNormal) - float3(t.r - 0.5, 0, t.g - 0.5) * 1.1);
            o.Gloss = 0.03;
            o.Specular = 0.08;
            EpWetten(o, 1);
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = 1;
            o.Alpha = smoothstep(0.34, 0.6, c.a + (t.a - 0.5) * 0.55 * (1 - c.a * c.a));
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
}
