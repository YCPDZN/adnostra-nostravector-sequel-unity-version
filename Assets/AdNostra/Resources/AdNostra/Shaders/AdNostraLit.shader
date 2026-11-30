// Physically based surface shader used for every model and prop. It needs no shader keywords, so nothing is stripped
// from builds: missing maps fall back to white (albedo, metal/gloss, emission) or a flat normal (_BumpScale 0).
// _MetallicGlossMap follows Unity's packing: metal in R, smoothness in A. The GLB loader converts glTF maps to it.
//
// _Detail adds world-space surface character to untextured scenery (the batched city, the ground, props): a grain at
// two scales, broad tonal variation, and weathering where walls meet the ground. It is procedural (3D value noise on
// the world position), so it needs no UVs or textures and lines up across merged meshes. GLB models leave it at 0.
Shader "AdNostra/Lit"
{
    Properties
    {
        _Color ("Colour", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal map (uncompressed RGB)", 2D) = "bump" {}
        _BumpScale ("Normal strength", Float) = 0
        _MetallicGlossMap ("Metal (R) smoothness (A)", 2D) = "white" {}
        _Metallic ("Metallic", Range(0,1)) = 0
        _Glossiness ("Smoothness", Range(0,1)) = 0.35
        _EmissionMap ("Emission map", 2D) = "white" {}
        [HDR] _EmissionColor ("Emission colour", Color) = (0,0,0,1)
        _VColor ("Use vertex colour", Float) = 0
        _Detail ("World detail (grain and weathering)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _EmissionMap;
        fixed4 _Color;
        half _Metallic, _Glossiness, _BumpScale, _VColor, _Detail;
        half _AdDetail;   // global, set by Quality: 0 on Potato and Low skips the procedural detail
        half4 _EmissionColor;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 wNormal; };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.wNormal = UnityObjectToWorldNormal(v.normal);
        }

        // tangent-space normal from an uncompressed RGB map (the GLB loader's), scaled; scale 0 gives a flat normal
        half3 UnpackAdNostra (half4 p, half s)
        {
            half3 n;
            n.xy = (p.xy * 2 - 1) * s;
            n.z = sqrt(1 - saturate(dot(n.xy, n.xy)));
            return n;
        }

        float Hash3 (float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }

        float Noise3 (float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * (3 - 2 * f);
            return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x),
                             lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x),
                             lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_MainTex;
            fixed4 c = tex2D(_MainTex, uv) * _Color * lerp(fixed4(1,1,1,1), IN.color, _VColor);
            fixed4 mg = tex2D(_MetallicGlossMap, uv);
            half smooth = mg.a * _Glossiness;
            half ao = 1;
            half detail = _Detail * _AdDetail;
            if (detail > 0.001)
            {
                float3 wp = IN.worldPos;
                float fine = Noise3(wp * 3.7) * 0.4 + Noise3(wp * 0.9) * 0.6;     // grain
                float broad = Noise3(wp * 0.07);                                   // tonal patches across a wall or a field
                half grain = lerp(1, 0.8 + 0.4 * fine, detail) * lerp(1, 0.88 + 0.24 * broad, detail);
                // weathering: darker, rougher at the foot of vertical surfaces
                half vertical = 1 - abs(normalize(IN.wNormal).y);
                half foot = saturate(wp.y * 0.55 + 0.25);
                ao = lerp(1, lerp(0.72, 1, foot), vertical * detail);
                c.rgb *= grain * ao;
                smooth *= lerp(1, 0.65 + 0.7 * fine, detail) * lerp(1, foot, vertical * detail * 0.5);
            }
            o.Albedo = c.rgb;
            o.Normal = UnpackAdNostra(tex2D(_BumpMap, uv), _BumpScale);
            o.Metallic = mg.r * _Metallic;
            o.Smoothness = smooth;
            o.Occlusion = ao;
            o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
