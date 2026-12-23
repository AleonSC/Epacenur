// The overworld's ground: grass, earth, rock and snow blended smoothly between the corners of its tiles. Each corner
// carries the grass's colour (vertex colour rgb), how much snow (vertex colour alpha), and how much earth and rock
// (second uv). Each texture's height pushes it through at the edges, so grit shows between the grass and snow lies in
// the cracks. The textures (Textures: red and green are bumps, blue how light, alpha how high) are laid flat over the
// map, rock on its steep sides too, each at two sizes so they don't look repeated.
Shader "Epacenur/Ground"
{
    Properties
    {
        _GrassTex ("Grass", 2D) = "grey" {}
        _EarthTex ("Earth", 2D) = "grey" {}
        _RockTex ("Rock", 2D) = "grey" {}
        _SnowTex ("Snow", 2D) = "grey" {}
        _EarthTint ("Earth tint", Color) = (0.5,0.4,0.28,1)
        _RockTint ("Rock tint", Color) = (0.55,0.54,0.5,1)
        _SnowTint ("Snow tint", Color) = (1,1,1,1)
        _Detail ("Detail", Float) = 0.7
        _Edge ("Edge", Float) = 0.22
        _Sink ("Dip under loaded chunks", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air addshadow fullforwardshadows nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _GrassTex, _EarthTex, _RockTex, _SnowTex;
        fixed4 _EarthTint, _RockTint, _SnowTint;
        float _Detail, _Edge, _Sink;

        struct Input
        {
            float2 uv_GrassTex;    // the far land's: how near a river's middle is, and a pond (Overworld.FarWater)
            float2 uv2_EarthTex;   // how much earth (x) and rock (y): _EarthTex keeps the default tiling, so these come through as they are
            float4 color : COLOR;  // the grass's colour, and how much snow (alpha)
            float3 worldPos;
            float3 worldNormal;
        };

        // The far land dips out of sight under the chunks that are loaded, starting at their edge (halfway between a
        // loaded chunk's mark and the next one's).
        void vert(inout appdata_full v)
        {
            if (_Sink > 0)
            {
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                v.vertex.y -= saturate(tex2Dlod(_EpNear, float4((wp.xz + _EpOrigin.xy + 0.5) / 2048, 0, 0)).r * 2 - 1) * _Sink;
            }
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            float3 n = normalize(IN.worldNormal);
            float3 p = IN.worldPos + float3(_EpOrigin.x, 0, _EpOrigin.y);
            half4 broad = tex2D(_EpNoise, p.xz / 41), fine = tex2D(_EpNoise, p.xz / 11);

            half4 g = tex2D(_GrassTex, p.xz / 2.6), g2 = tex2D(_GrassTex, p.zx / 6.7);
            g = lerp(g, half4(g2.g, g2.r, g2.b, g2.a), smoothstep(0.3, 0.7, fine.r) * 0.75);
            half4 e = tex2D(_EarthTex, p.xz / 3.3);
            half4 s = tex2D(_SnowTex, p.xz / 4.3);
            // Rock: flat on to whichever way it faces.
            float3 w = pow(abs(n), 4);
            w /= w.x + w.y + w.z;
            half4 rx = tex2D(_RockTex, p.zy / 5.2), ry = tex2D(_RockTex, p.xz / 5.2), rz = tex2D(_RockTex, p.xy / 5.2);
            half2 rock = rx.ba * w.x + ry.ba * w.y + rz.ba * w.z;
            // Cliffs show the layers they were laid down in.
            rock.x *= lerp(1, 0.72 + 0.56 * tex2D(_EpNoise, float2(p.y / 26 + broad.g * 0.06, (p.x + p.z) / 310)).g, 1 - w.y * 0.7);
            float3 rockBump = float3(0, rx.g - 0.5, rx.r - 0.5) * w.x + float3(ry.r - 0.5, 0, ry.g - 0.5) * w.y + float3(rz.r - 0.5, rz.g - 0.5, 0) * w.z;

            float we = IN.uv2_EarthTex.x, wr = IN.uv2_EarthTex.y, ws = IN.color.a, wg = saturate(1 - we - wr - ws);
            float4 h = float4(wg, we, wr, ws) + float4(g.a, e.a, rock.y, s.a) * _Detail * saturate(float4(wg, we, wr, ws) * 5);
            float top = max(max(h.x, h.y), max(h.z, h.w)) - _Edge;
            float4 b = max(h - top, 0);
            b /= b.x + b.y + b.z + b.w;

            // The grass is greener in some places and drier in others.
            half3 grass = IN.color.rgb * 0.76 * lerp(half3(1.16, 1.02, 0.8), half3(0.92, 0.95, 0.84), smoothstep(0.25, 0.75, broad.r * 0.7 + fine.g * 0.3));
            half vary = 0.84 + 0.32 * broad.g;
            o.Albedo = b.x * grass * g.b * 2 + (b.y * e.b * _EarthTint.rgb + b.z * rock.x * _RockTint.rgb * half3(1, 0.985, 0.95)) * 2 * vary + b.w * s.b * 1.9 * _SnowTint.rgb;
            float3 bump = float3(g.r - 0.5, 0, g.g - 0.5) * b.x * 0.95 + float3(e.r - 0.5, 0, e.g - 0.5) * b.y * 1.6 + rockBump * b.z * 2.2 + float3(s.r - 0.5, 0, s.g - 0.5) * b.w;
            o.WorldN = normalize(n - bump);
            o.Gloss = 0.04 + 0.12 * b.w;
            o.Specular = 0.08;
            EpWetten(o, 1);
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = lerp(1, 0.7 + 0.5 * g.a, b.x);
            o.Alpha = 1;
            if (_Sink > 0)
            {
                // Rivers and ponds in the far land lie on its ground, mirroring the sky.
                float2 at = IN.uv_GrassTex, soft = max(fwidth(at), 0.0001);
                float water = saturate(max((1 - abs(at.x)) / soft.x, at.y / soft.y));
                float3 eye = normalize(IN.worldPos - _WorldSpaceCameraPos);
                float mirror = 0.05 + 0.95 * pow(1 - saturate(-eye.y), 5);
                o.Albedo = lerp(o.Albedo, half3(0.05, 0.11, 0.14), water);
                o.Emission = EpSky(float3(eye.x, abs(eye.y) + 0.04, eye.z)) * mirror * water;
                o.WorldN = normalize(lerp(o.WorldN, float3(0, 1, 0), water));
            }
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
