// The finished picture's touches (PostFx draws these passes): 0 the shade where things meet, 1 softens it, 2 picks out
// what's bright, 3 and 4 spread it, 5 puts it all together and eases the colours into a screen's range.
Shader "Epacenur/Post"
{
    Properties
    {
        _MainTex ("Picture", 2D) = "white" {}
    }
    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex, _Glow, _Shade;
    sampler2D_float _CameraDepthTexture;
    float4 _MainTex_TexelSize;
    float4 _Ray;     // xy: how far across the view reaches a tile away; z: pixels a tile covers there
    float4 _Pixels;  // xy: how many there are across and down; zw: how big each is

    float Depth(float2 uv)
    {
        return LinearEyeDepth(tex2Dlod(_CameraDepthTexture, float4(uv, 0, 0)).r);
    }

    float3 At(float2 uv)
    {
        float z = Depth(uv);
        return float3((uv * 2 - 1) * _Ray.xy * z, z);
    }
    ENDCG

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float3 p = At(i.uv);
                float fade = 1 - smoothstep(45, 90, p.z);
                if (fade <= 0)
                    return 1;
                // Which way the surface faces, from its neighbours (whichever side is nearer to it).
                float2 px = _Pixels.zw;
                float3 r = At(i.uv + float2(px.x, 0)) - p, l = p - At(i.uv - float2(px.x, 0));
                float3 u = At(i.uv + float2(0, px.y)) - p, d = p - At(i.uv - float2(0, px.y));
                float3 n = normalize(cross(abs(u.z) < abs(d.z) ? u : d, abs(r.z) < abs(l.z) ? r : l));
                if (dot(n, p) > 0)
                    n = -n;
                // How much stands over it, looking round in a spiral. Each pixel of a 4 x 4 square starts it turned
                // differently, and softening over that square evens them out.
                float2 spot = floor(i.uv * _Pixels.xy * 0.5);
                float2 q = fmod(spot, 4);
                float turn = (fmod(q.x * 2 + q.y * 5 + floor(q.x / 2) * 5, 16) + 0.5) / 16 * 6.2831853;
                float reach = 0.9, pixels = min(reach * _Ray.z / p.z, 90);
                float sum = 0;
                for (int k = 0; k < 10; k++)
                {
                    float out_ = (k + 0.5) / 10;
                    float a = turn + k * 2.39996;
                    float3 v = At(i.uv + float2(cos(a), sin(a)) * out_ * pixels * px) - p;
                    float far = dot(v, v);
                    float near = saturate(1 - far / (reach * reach));
                    sum += near * max(0, dot(v, n) / sqrt(far + 0.0004) - 0.12 - p.z * 0.002);
                }
                float shade = saturate(1 - sum / 10 * 2.6);
                return lerp(1, shade, fade);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float z = Depth(i.uv), sum = 0, all = 0;
                for (int x = -2; x <= 1; x++)
                    for (int y = -2; y <= 1; y++)
                    {
                        float2 uv = i.uv + (float2(x, y) + 0.5) * _MainTex_TexelSize.xy;
                        float w = 1 / (0.02 + abs(Depth(uv) - z) / z * 4);
                        sum += tex2Dlod(_MainTex, float4(uv, 0, 0)).r * w;
                        all += w;
                    }
                return sum / all;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = 0;
                float all = 0;
                for (int k = 0; k < 4; k++)
                {
                    float3 s = min(tex2D(_MainTex, i.uv + (float2(k % 2, k / 2) * 2 - 1) * t).rgb, 24);
                    float w = 1 / (1 + max(s.r, max(s.g, s.b)));  // so one very bright pixel doesn't flicker
                    c += s * w;
                    all += w;
                }
                c /= all;
                float top = max(c.r, max(c.g, c.b));
                return float4(c * saturate((top - 0.85) / max(top, 0.001)), 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = tex2D(_MainTex, i.uv).rgb * 4;
                c += tex2D(_MainTex, i.uv + t).rgb + tex2D(_MainTex, i.uv - t).rgb;
                c += tex2D(_MainTex, i.uv + float2(t.x, -t.y)).rgb + tex2D(_MainTex, i.uv + float2(-t.x, t.y)).rgb;
                return float4(c / 8, 1);
            }
            ENDCG
        }

        Pass
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy;
                float3 c = 0;
                for (int x = -1; x <= 1; x++)
                    for (int y = -1; y <= 1; y++)
                        c += tex2D(_MainTex, i.uv + float2(x, y) * t).rgb * (2 - abs(x)) * (2 - abs(y));
                return float4(c / 16, 1);
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #pragma target 3.0

            float4 frag(v2f_img i) : SV_Target
            {
                float3 c = tex2D(_MainTex, i.uv).rgb;
                float shade = tex2D(_Shade, i.uv).r;
                c *= lerp(float3(0.1, 0.12, 0.2), 1, shade);
                c += tex2D(_Glow, i.uv).rgb * 0.16;
                // Film's curve: dark tones keep their depth and bright ones ease off instead of burning out. It makes
                // colours stronger, so they start a little weaker.
                c = lerp(dot(c, float3(0.2126, 0.7152, 0.0722)), c, 0.8) * 0.8;
                c = saturate((c * (2.51 * c + 0.03)) / (c * (2.43 * c + 0.59) + 0.14));
                // Warm lights and cool darks.
                float grey = dot(c, float3(0.2126, 0.7152, 0.0722));
                c *= lerp(float3(0.95, 0.99, 1.07), float3(1.03, 1.0, 0.95), smoothstep(0, 0.6, grey));
                float2 q = i.uv - 0.5;
                c *= 1 - dot(q, q) * 0.38;
                // A grain too fine to see, so smooth skies don't show steps.
                float grain = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                c += grain * 2.4 / 255 * pow(max(c, 0.0001), 0.55);
                return float4(c, 1);
            }
            ENDCG
        }
    }
}
