// Ponds and rivers: small waves (_MainTex: Textures' Ripples, red and green their slopes, blue where foam gathers) that
// drift along each river the way it runs, and lie almost still on ponds. The flow (tiles a second, from the overworld)
// is in each vertex's second uv; waves are laid out by the vertex's own tile position (the map's local space, which
// doesn't move when the origin does). Two copies of them, half a cycle apart, take turns so the drift never stretches
// them. The water mirrors the sky, more the lower you look across it, and the sun glitters on it.
//
// It's see-through, by how deep it is (each vertex colour's red: 0 to 1 of the overworld's water depth, worked out from
// the land when the mesh is made): clear in the shallows, so the sandy bed shows, darker further out, with a broken
// line of foam just in from the shore. Its outline (the first uv's x: 0 on the edge, 1 a little way in) fades it out
// softly at its edges; the first uv's y (0 on the edge, 1 about a tile in) keeps it shallow near the shore and places
// the foam.
Shader "Epacenur/Water"
{
    Properties
    {
        _Color ("Color", Color) = (0.2,0.42,0.7,1)
        _MainTex ("Ripples", 2D) = "grey" {}
        _Scale ("Tiles per ripple texture", Float) = 5
        _Cycle ("Seconds per cycle", Float) = 1.5
        _Clear ("Depth that's fully coloured (of the full depth)", Float) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 200
        ZWrite Off

        CGPROGRAM
        #pragma surface surf Ep vertex:vert finalcolor:air alpha:fade nofog nolightmap nodynlightmap nodirlightmap nometa exclude_path:deferred exclude_path:prepass
        #pragma target 3.0
        #include "EpacenurWorld.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        float _Scale, _Cycle, _Clear;

        struct Input
        {
            float4 flowSpot;  // xy: the flow, zw: where on the map
            float2 edge;
            float3 worldPos;
            float4 color : COLOR;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.flowSpot = float4(v.texcoord1.xy, v.vertex.xz);
            o.edge = v.texcoord.xy;
        }

        void surf(Input IN, inout SurfaceOutputEp o)
        {
            float2 flow = IN.flowSpot.xy, spot = IN.flowSpot.zw;
            float t = _Time.y / _Cycle;
            float p0 = frac(t), p1 = frac(t + 0.5);
            float turn = abs(1 - 2 * p0);
            float2 uv = spot / _Scale, run = flow * _Cycle / _Scale;
            half3 a = tex2D(_MainTex, uv - run * p0).rgb, b = tex2D(_MainTex, uv - run * p1 + float2(0.37, 0.21)).rgb;
            float2 drift = _Time.y * float2(0.012, 0.008);
            half3 still = (tex2D(_MainTex, uv * 0.6 + drift).rgb + tex2D(_MainTex, uv.yx * 0.83 - drift * 1.3).grb) * 0.5;
            float speed = saturate(length(flow) * 1.5);
            half3 r = lerp(still, lerp(a, b, turn), speed * 0.8);
            float3 eye = IN.worldPos - _WorldSpaceCameraPos;
            float dist = length(eye);
            eye /= dist;
            // Far off the waves are too small to see, and it lies flat.
            half2 slope = (r.xy - 0.5) * (0.35 + 0.35 * speed + 0.5 * _EpWind.z) / (1 + dist * 0.02);
            float3 n = normalize(float3(-slope.x, 1, -slope.y));

            // How deep: shallow by the shore, whatever the bed does.
            float body = saturate(IN.color.r / _Clear) * (0.3 + 0.7 * IN.edge.y);
            half3 deep = _Color.rgb * half3(0.35, 0.42, 0.34), shallow = half3(0.12, 0.3, 0.27);
            half3 water = lerp(shallow, deep, smoothstep(0, 0.8, body));

            float mirror = 0.03 + 0.97 * pow(1 - saturate(dot(-eye, n)), 5);
            float3 up = reflect(eye, n);
            up.y = abs(up.y);
            half3 sky = EpSky(up);

            // Foam: a broken line just in from the shore, and flecks where a river runs fast.
            float foam = smoothstep(0.03, 0.12, IN.edge.y) * (1 - smoothstep(0.14, 0.34, IN.edge.y));
            foam = saturate(foam * smoothstep(0.42, 0.62, r.z + foam * 0.12) + speed * smoothstep(0.66, 0.8, r.z) * 0.4);

            o.Albedo = lerp(water * (1 - mirror), 0.75, foam);
            o.Emission = sky * mirror * (1 - foam);
            o.WorldN = n;
            o.Gloss = 1.6 * (1 - foam);
            o.Specular = 0.9;
            o.Sun = EpCloudShade(IN.worldPos);
            o.Hollow = 1;
            o.Alpha = saturate(max(lerp(0.3, 0.93, smoothstep(0, 0.75, body)), max(mirror, foam * 0.75)) * saturate(IN.edge.x));
        }

        void air(Input IN, SurfaceOutputEp o, inout fixed4 color)
        {
            color.rgb = EpAir(color.rgb, IN.worldPos);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
