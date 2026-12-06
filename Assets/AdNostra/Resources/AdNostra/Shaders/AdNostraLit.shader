// Physically based surface shader used for every model and prop. It needs no shader keywords, so nothing is stripped
// from builds: missing maps fall back to white (albedo, metal/gloss, emission) or a flat normal (_BumpScale 0).
// _MetallicGlossMap follows Unity's packing: metal in R, smoothness in A. The GLB loader converts glTF maps to it.
//
// _Detail adds world-space surface character to untextured scenery (the batched city, the ground, props): a grain at
// two scales, broad tonal variation, and weathering where walls meet the ground. It is procedural (3D value noise on
// the world position), so it needs no UVs or textures and lines up across merged meshes. GLB models leave it at 0.
//
// _TintMask recolours a character (the Ascendant maker): R marks armour, G skin, B hair. Each is replaced by its tint
// colour scaled by the texel's brightness against the region's mean (_TintRef), so the shading and detail survive.
// A tint's alpha is how much of it applies; 0 (the default) leaves the model's own colours.
//
// The seasons (AdNostraSeason.cginc): vertex alpha below 0.3 marks a vertex-coloured surface that follows the
// savannah's calendar (the open ground and its trees; Season.Mark). Its colour is the dry season's, and the shader
// greens it in patches as the rains come. Every other surface keeps vertex alpha 1 and is left as it is.
//
// _GroundTex is a photo of savannah ground (dry grass over red earth), projected from above in world space every
// _GroundTexScale metres (0: off; only the ground sets it). It shades the open savannah's vertex colour by its own
// light and dark (divided by its mean, its smallest mip, so the vertex colours keep their tone), sampled at two
// rotated scales mixed by noise so the repeat doesn't show. _GrassTex is a photo of green grass: where the season has
// greened the savannah, the ground fades from the dry photo to this one (every _GrassTexScale metres), patch by patch.
// _LawnScale lays the green photo over the city's watered lawns and parks, in every season.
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
        _Rim ("Rim light", Range(0,2)) = 0
        _RimColor ("Rim colour", Color) = (0.85,0.9,1,1)
        _TintMask ("Tint mask (R armour, G skin, B hair)", 2D) = "black" {}
        _TintArmour ("Armour tint", Color) = (1,1,1,0)
        _TintSkin ("Skin tint", Color) = (1,1,1,0)
        _TintHair ("Hair tint", Color) = (1,1,1,0)
        _TintRef ("Tint reference brightness", Vector) = (0.1,0.1,0.1,0)
        _GroundTex ("Ground texture (world, from above)", 2D) = "gray" {}
        _GroundTexScale ("Ground texture tile (m, 0 off)", Float) = 0
        _GrassTex ("Green grass texture (world, from above)", 2D) = "gray" {}
        _GrassTexScale ("Green grass tile on the savannah (m, 0: the shader greens the dry photo instead)", Float) = 0
        _LawnScale ("Green grass tile on a lawn (m, 0 off)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.5
        #include "AdNostraSeason.cginc"
        sampler2D _MainTex, _BumpMap, _MetallicGlossMap, _EmissionMap, _TintMask, _GroundTex, _GrassTex;
        half _GroundTexScale, _GrassTexScale, _LawnScale;

        half4 _TintArmour, _TintSkin, _TintHair, _TintRef;
        fixed4 _Color;
        half _Metallic, _Glossiness, _BumpScale, _VColor, _Detail;
        half _AdDetail;   // global, set by Quality: 0 on Low and Medium skips the procedural detail
        half _Rim; fixed4 _RimColor;
        float4 _AdSunColor;   // global, set by DayCycle: the sun (or moon) light's colour times its strength
        float4 _AdSunDir;     // global, set by DayCycle: toward the light
        half _AdCloudShadow;  // global, set by Quality: 0 on Low (off), 1 from Medium

        float Hash2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
        float Noise2 (float2 x)
        {
            float2 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
            return lerp(lerp(Hash2(i), Hash2(i + float2(1,0)), f.x), lerp(Hash2(i + float2(0,1)), Hash2(i + float2(1,1)), f.x), f.y);
        }
        // a world-projected texture at two rotated scales, mixed by broad noise so its repeat doesn't show
        half3 WorldTex (sampler2D t, float2 xz, float tile)
        {
            float2 p = xz / tile;
            float2 q = float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8) * 0.41 + 0.37;
            half m = smoothstep(0.3, 0.7, Noise2(xz * 0.06) * 0.7 + Noise2(xz * 0.21) * 0.3);
            return lerp(tex2D(t, p).rgb, tex2D(t, q).rgb, m);
        }
        half4 _EmissionColor;
        struct Input { float2 uv_MainTex; float4 color : COLOR; float3 worldPos; float3 wNormal; float3 viewDir; };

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
            if (_TintArmour.a + _TintSkin.a + _TintHair.a > 0.001)
            {
                half3 m = tex2D(_TintMask, uv).rgb;
                half l = dot(c.rgb, half3(0.2126, 0.7152, 0.0722));
                c.rgb = lerp(c.rgb, _TintArmour.rgb * (l / max(_TintRef.x, 0.02)), m.r * _TintArmour.a);
                c.rgb = lerp(c.rgb, _TintSkin.rgb * (l / max(_TintRef.y, 0.02)), m.g * _TintSkin.a);
                c.rgb = lerp(c.rgb, _TintHair.rgb * (l / max(_TintRef.z, 0.02)), m.b * _TintHair.a);
            }
            // the season, on surfaces marked with low vertex alpha (0.1 follows it fully, 0.3 and above not at all)
            half wild = 1 - smoothstep(0.15, 0.3, IN.color.a), seasonal = wild * _VColor;
            if (_GroundTexScale > 0.001)
            {   // the savannah photos, on the open ground: dry grass over red earth, and green grass where the rains are
                half3 mean = max(tex2Dlod(_GroundTex, float4(0.5, 0.5, 0, 12)).rgb, 0.02);
                c.rgb *= lerp(1, WorldTex(_GroundTex, IN.worldPos.xz, _GroundTexScale) / mean, wild);
                if (_GrassTexScale > 0.001 && seasonal > 0.001)
                {
                    half g = SeasonAt(IN.worldPos.xz) * seasonal;
                    if (g > 0.001) c.rgb = lerp(c.rgb, WorldTex(_GrassTex, IN.worldPos.xz + 17.3, _GrassTexScale), g);
                    seasonal = 0;   // the season is done: green photo, not a greened dry one
                }
            }
            if (_LawnScale > 0.001) c.rgb = WorldTex(_GrassTex, IN.worldPos.xz, _LawnScale) * lerp(1, c.rgb / half3(0.15, 0.19, 0.05), 0.25);   // a watered lawn
            if (seasonal > 0.001) c.rgb = SeasonColour(c.rgb, SeasonAt(IN.worldPos.xz) * seasonal);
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
            half4 nm = tex2D(_BumpMap, uv);
            // Specular anti-aliasing, so glossy, detailed surfaces don't sparkle and flicker as the camera moves:
            // (1) normal-map detail finer than a pixel shows up as shortened normals in the mip chain (the box-filtered
            //     mips average them), and (2) the surface normal itself bending sharply across a pixel. Both widen
            //     the highlight (more roughness) by about as much detail as the pixel can't show.
            half len = saturate(length(nm.xyz * 2 - 1));
            half variance = max(0, (1 - len) - 0.015) / max(len, 0.05) * saturate(_BumpScale);
            float3 dn = fwidth(normalize(IN.wNormal));
            variance += 0.25 * dot(dn, dn);
            half rough = 1 - smooth, a2 = rough * rough * rough * rough;
            a2 = saturate(a2 + min(2 * variance, 0.18));
            smooth = 1 - sqrt(sqrt(a2));
            // shadows of the clouds drifting over the land, the way the sky's clouds drift, while the sun is up
            if (_AdCloudShadow > 0.001 && _AdSunDir.y > 0)
            {
                float2 p = IN.worldPos.xz / 140 + _Time.y * float2(0.006, 0.0021) * 7;
                float n = Noise2(p) * 0.65 + Noise2(p * 2.3 + 17) * 0.35;
                half shade = smoothstep(0.52, 0.72, n) * 0.38 * saturate(_AdSunDir.y * 5) * _AdCloudShadow;
                c.rgb *= 1 - shade; smooth *= 1 - shade * 0.6;
            }
            o.Albedo = c.rgb;
            o.Normal = UnpackAdNostra(nm, _BumpScale);
            o.Metallic = mg.r * _Metallic;
            o.Smoothness = smooth;
            o.Occlusion = ao;
            o.Emission = tex2D(_EmissionMap, uv).rgb * _EmissionColor.rgb;
            if (_Rim > 0.001)
            {   // a soft rim of light around the silhouette (named characters), lit by the sky and the sun of the hour
                half facing = saturate(dot(normalize(IN.viewDir), o.Normal));
                half rim = pow(1 - facing, 3.5);
                half3 light = unity_AmbientSky.rgb * 0.9 + _AdSunColor.rgb * 0.25;
                o.Emission += _RimColor.rgb * light * rim * _Rim * c.rgb * 2.2 + _RimColor.rgb * light * rim * _Rim * 0.12;
            }
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
