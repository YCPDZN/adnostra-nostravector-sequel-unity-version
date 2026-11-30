// Savannah grass: vertex-coloured blades that sway in the wind. Vertex alpha is how far up the blade a vertex is
// (0 at the root, 1 at the tip), so only the tips move. Gusts roll across the field in broad waves; the blades are
// patchy in colour and glow at the tips when the low sun is behind them (_AdSunDir/_AdSunColor, set by World).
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
        half _Wind, _Translucency;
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
            float gust = 0.65 + 0.55 * sin(_Time.y * 0.55 + wp.x * 0.025 + wp.z * 0.035);
            float s = sin(_Time.y * 1.7 + wp.x * 0.15 + wp.z * 0.11) + 0.5 * sin(_Time.y * 3.1 + wp.x * 0.4 + wp.z * 0.23);
            s *= gust;
            v.vertex.x += s * _Wind * k;
            v.vertex.z += s * _Wind * 0.6 * k;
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
