// Savannah grass: vertex-coloured blades that sway in the wind. Vertex alpha is how far up the blade a vertex is
// (0 at the root, 1 at the tip), so only the tips move. Gusts roll across the field in broad waves; the blades are
// patchy in colour and glow at the tips when the low sun is behind them (_AdSunDir/_AdSunColor, set by World).
//
// The blades' colours are the dry season's straw and gold. As the rains come (_AdGreen, AdNostraSeason.cginc) they
// green in patches, grow up to a third taller, and a few tips flower. At the edge of the grass distance
// (_AdGrassDist, set by Quality) the blades sink into the ground over the last 25 m rather than popping away.
Shader "AdNostra/Grass"
{
    Properties
    {
        _Wind ("Wind", Float) = 0.22
        _Translucency ("Back-lit glow", Range(0,2)) = 0.9
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0
        #include "AdNostraSeason.cginc"
        half _Wind, _Translucency;
        float _AdGrassDist;   // global, set by Quality: how far the grass reaches (0 when unset: no fade)
        float4 _AdSunDir; half4 _AdSunColor;
        struct Input { float4 color : COLOR; float3 worldPos; float3 viewDir; };

        float Hash2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float Noise2 (float2 x)
        {
            float2 i = floor(x), f = frac(x);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash2(i), Hash2(i + float2(1,0)), f.x), lerp(Hash2(i + float2(0,1)), Hash2(i + float2(1,1)), f.x), f.y);
        }

        void vert (inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float k = v.color.a;
            // the season: greener, taller, and the odd flower at the tips in the rains
            half g = SeasonAt(wp.xz);
            v.color.rgb = SeasonColour(v.color.rgb, g);
            float h = SeasonHash(floor(wp.xz * 3.1) + 0.37);
            if (k > 0.5 && h < 0.07 * g * g)
            {
                float which = frac(h * 97.3);
                half3 flower = which < 0.4 ? half3(0.95, 0.82, 0.25) : which < 0.75 ? half3(0.92, 0.9, 0.86) : half3(0.62, 0.42, 0.8);
                v.color.rgb = flower;
            }
            // taller in the rains; sinking into the ground at the edge of the grass distance
            float reach = _AdGrassDist > 1 ? _AdGrassDist : 1e5;
            float fade = saturate((reach - distance(wp.xz, _WorldSpaceCameraPos.xz)) / 25);
            v.vertex.y *= (1 + 0.32 * g) * fade;
            float gust = 0.65 + 0.55 * sin(_Time.y * 0.55 + wp.x * 0.025 + wp.z * 0.035);
            float s = sin(_Time.y * 1.7 + wp.x * 0.15 + wp.z * 0.11) + 0.5 * sin(_Time.y * 3.1 + wp.x * 0.4 + wp.z * 0.23);
            s *= gust;
            v.vertex.x += s * _Wind * k * fade;
            v.vertex.z += s * _Wind * 0.6 * k * fade;
        }

        void surf (Input IN, inout SurfaceOutput o)
        {
            float k = IN.color.a;
            float patch = Noise2(IN.worldPos.xz * 0.12) * 0.6 + Noise2(IN.worldPos.xz * 0.5) * 0.4;
            half3 col = IN.color.rgb * (0.82 + 0.36 * patch);
            o.Albedo = col;
            // light through the blades, looking toward the sun
            float3 v = normalize(IN.viewDir);
            half back = pow(saturate(dot(-v, normalize(_AdSunDir.xyz + float3(0, 1e-5, 0)))), 5);
            o.Emission = col * _AdSunColor.rgb * back * k * k * _Translucency;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
