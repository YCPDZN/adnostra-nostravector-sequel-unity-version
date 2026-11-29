// The camera's finishing pass (Post.cs): bloom from the bright parts of the HDR image (prefilter with a soft knee,
// a chain of downsamples, tent-filtered upsamples added back), then ACES filmic tonemapping, a touch of warmth and
// saturation for the golden hour, and a soft vignette. NaN/Inf pixels are ignored, so one bad pixel can't flood the
// frame (the browser version's bloom fix).
Shader "Hidden/AdNostra/Post"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom; float4 _MainTex_TexelSize;
    float _Threshold, _Knee, _Intensity, _Exposure, _Saturation, _Vignette;
    float4 _Tint;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    half3 Safe (half3 c) { return any(isnan(c)) || any(isinf(c)) ? half3(0,0,0) : min(c, 64); }
    half3 Box4 (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        return (Safe(tex2D(_MainTex, uv + o.xy).rgb) + Safe(tex2D(_MainTex, uv + o.zy).rgb) + Safe(tex2D(_MainTex, uv + o.xw).rgb) + Safe(tex2D(_MainTex, uv + o.zw).rgb)) * 0.25;
    }
    half3 Tent (float2 uv)
    {
        float4 d = _MainTex_TexelSize.xyxy * float4(1, 1, -1, 0);
        half3 s = tex2D(_MainTex, uv - d.xy).rgb;
        s += tex2D(_MainTex, uv - d.wy).rgb * 2; s += tex2D(_MainTex, uv - d.zy).rgb;
        s += tex2D(_MainTex, uv + d.zw).rgb * 2; s += tex2D(_MainTex, uv).rgb * 4; s += tex2D(_MainTex, uv + d.xw).rgb * 2;
        s += tex2D(_MainTex, uv + d.zy).rgb; s += tex2D(_MainTex, uv + d.wy).rgb * 2; s += tex2D(_MainTex, uv + d.xy).rgb;
        return s / 16;
    }
    half3 ACES (half3 x) { return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14)); }
    ENDCG
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass // 0: prefilter + first downsample
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                half3 c = Box4(i.uv, 1);
                half br = max(c.r, max(c.g, c.b));
                half soft = clamp(br - _Threshold + _Knee, 0, 2 * _Knee); soft = soft * soft / (4 * _Knee + 1e-4);
                half k = max(soft, br - _Threshold) / max(br, 1e-4);
                return half4(c * k, 1);
            }
            ENDCG
        }
        Pass // 1: downsample
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box4(i.uv, 1), 1); }
            ENDCG
        }
        Pass // 2: upsample, added onto the level above
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Tent(i.uv), 1); }
            ENDCG
        }
        Pass // 3: composite, tonemap, grade, vignette
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                half3 c = Safe(tex2D(_MainTex, i.uv).rgb);
                c += tex2D(_Bloom, i.uv).rgb * _Intensity;
                c *= _Exposure * _Tint.rgb;
                c = ACES(c);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                float2 d = i.uv - 0.5; c *= 1 - _Vignette * dot(d, d) * 1.6;
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
