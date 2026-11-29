// Physically based surface shader used for every model and prop. It needs no shader keywords, so nothing is stripped
// from builds: missing maps fall back to white (albedo, metal/gloss, emission) or a flat normal (_BumpScale 0).
// _MetallicGlossMap follows Unity's packing: metal in R, smoothness in A. The GLB loader converts glTF maps to it.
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
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.5
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _EmissionMap;
        fixed4 _Color;
        half _Metallic, _Glossiness, _BumpScale, _VColor;
        half4 _EmissionColor;
        struct Input { float2 uv_MainTex; float4 color : COLOR; };
        // tangent-space normal from an uncompressed RGB map (the GLB loader's), scaled; scale 0 gives a flat normal
        half3 UnpackAdNostra (half4 p, half s)
        {
            half3 n;
            n.xy = (p.xy * 2 - 1) * s;
            n.z = sqrt(1 - saturate(dot(n.xy, n.xy)));
            return n;
        }
        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float2 uv = IN.uv_MainTex;
            fixed4 c = tex2D(_MainTex, uv) * _Color * lerp(fixed4(1,1,1,1), IN.color, _VColor);
            o.Albedo = c.rgb;
            o.Normal = UnpackAdNostra(tex2D(_BumpMap, uv), _BumpScale);
            fixed4 mg = tex2D(_MetallicGlossMap, uv);
            o.Metallic = mg.r * _Metallic;
            o.Smoothness = mg.a * _Glossiness;
            o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
