// Nearly everything that's built or carved: a colour with a tiling texture over it (Textures: red and green are its
// bumps, blue how light it is), sized in tiles, so a plank and a wall have the same grain. A model's corners carry
// their own colours and texture coordinates (_Baked 1); a plain box or cylinder works its own out from its size, with
// the texture running along its longest side if it has a grain (_Grain 1).
Shader "Epacenur/Solid"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Texture", 2D) = "grey" {}
        _EmissionColor ("Glow", Color) = (0,0,0,1)
        _Size ("Tiles across the texture", Float) = 1
        _Bump ("Bumps", Float) = 0.5
        _Shade ("Texture strength", Float) = 1
        _Shine ("Shine", Float) = 0
        _Tight ("Tightness of the shine", Float) = 0.1
        _Mirror ("Sky it mirrors", Float) = 0
        _Lamplit ("Lit from inside at night (windows)", Float) = 0
        _Soaks ("Gets wet in the rain", Float) = 0
        _Sway ("Sway", Float) = 0
        _Grain ("Runs along the longest side", Float) = 0
        _Baked ("Has its own texture coordinates", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "DisableBatching"="True" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air addshadow fullforwardshadows nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma multi_compile_instancing
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        half4 _EmissionColor;
        float _Size, _Bump, _Shade, _Shine, _Tight, _Mirror, _Lamplit, _Soaks, _Sway, _Grain, _Baked;
        float4 _EpLamps;  // how brightly windows are lit, and their colour

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            float4 color : COLOR;
            float3 spot;   // where on the thing, in tiles (its grain along x)
            float3 side;   // which side of it
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            if (_Baked > 0.5)
            {
                o.spot = float3(v.texcoord.xy, 0);
                o.side = float3(0, 0, 1);
            }
            else
            {
                float3x3 m = (float3x3)unity_ObjectToWorld;
                float3 size = float3(length(mul(m, float3(1, 0, 0))), length(mul(m, float3(0, 1, 0))), length(mul(m, float3(0, 0, 1))));
                float3 p = v.vertex.xyz * size, n = v.normal;
                if (_Grain > 0.5 && max(size.y, size.z) > size.x)
                {
                    p = size.y > size.z ? p.yxz : p.zyx;
                    n = size.y > size.z ? n.yxz : n.zyx;
                }
                // Each thing starts somewhere else along the texture, so neighbours don't match.
                float3 middle = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float2 at = middle.xz + _EpOrigin.xy;
                p += frac(at.x * 0.37 + at.y * 0.61) * float3(1, 0, 0) * _Size;
                if (_Grain > 0.5)
                    p.yz += frac(at.x * 0.73 + at.y * 0.29 + middle.y * 0.41) * _Size;
                o.spot = p;
                o.side = n;
            }
            if (_Sway > 0)
            {
                float4 wp = mul(unity_ObjectToWorld, v.vertex);
                wp.xz += EpWindAt(wp.xyz) * _Sway;
                v.vertex = mul(unity_WorldToObject, wp);
            }
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            float3 n = normalize(IN.worldNormal), a = abs(IN.side);
            float2 uv = (a.z >= a.x && a.z >= a.y ? IN.spot.xy : a.y >= a.x ? IN.spot.xz : IN.spot.zy) / _Size;
            half4 t = tex2D(_MainTex, uv);
            half3 albedo = _Color.rgb * IN.color.rgb * lerp(1, t.b * 2, _Shade);
            // Broad, faint patches across everything, so big walls aren't all one shade.
            albedo *= 0.88 + 0.24 * tex2D(_EpNoise, (IN.worldPos.xz + IN.worldPos.y * float2(0.7, 0.4)) / 16).r;
            o.Albedo = albedo;
            o.WorldN = EpBump(n, IN.worldPos, uv, (t.rg - 0.5) * 2 * _Bump);
            o.Gloss = _Shine * (0.5 + t.b);
            o.Specular = _Tight;
            o.Emission = _EmissionColor.rgb;
            EpWetten(o, _Soaks);
            if (_Mirror > 0)
            {
                float3 eye = normalize(IN.worldPos - _WorldSpaceCameraPos), r = reflect(eye, o.WorldN);
                half edge = pow(1 - saturate(dot(-eye, o.WorldN)), 3);
                half3 seen = EpSky(r) * lerp(0.3, 1, saturate(r.y * 2 + 0.4));
                o.Emission += seen * lerp(albedo * 1.6, 1, _Lamplit * 0.5 + edge * 0.4) * _Mirror * (0.45 + 0.55 * edge);
                // Some windows are lit after dark, each brighter or dimmer.
                float2 at = floor((IN.worldPos.xz + _EpOrigin.xy) * 0.5 + 0.5);
                float who = frac(sin(dot(at, float2(12.9898, 78.233))) * 43758.5453);
                o.Emission += _EpLamps.rgb * _Lamplit * step(0.3, who) * (0.45 + 0.75 * who) * (0.75 + 0.5 * t.b);
            }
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
    FallBack "Diffuse"
}
