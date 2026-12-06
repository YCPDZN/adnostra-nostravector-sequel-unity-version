// The camera's finishing pass (Post.cs): bloom from the bright parts of the HDR image (prefilter with a soft knee,
// a chain of downsamples, tent-filtered upsamples added back), then a light sharpen (contrast-adaptive, so edges
// crispen without halos), a faint chromatic fringe toward the frame edges, ACES filmic tonemapping, a touch of warmth,
// saturation and contrast for the golden hour, a soft vignette, and fine grain that also breaks up sky banding. NaN/Inf pixels are ignored, so one bad pixel can't flood the
// frame (the browser version's bloom fix).
Shader "Hidden/AdNostra/Post"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _Bloom; float4 _MainTex_TexelSize;
    float _Threshold, _Knee, _Intensity, _Exposure, _Saturation, _Vignette, _Sharpen, _Fringe, _Contrast, _Grain;
    float4 _Tint;
    sampler2D _Shafts; float4 _SunVP; float4 _ShaftColor;   // sun's viewport position (xy), strength (z); colour
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    // NaN/Inf test on the raw bits: the compiler is allowed to assume floats are finite and drop isnan()/isinf(),
    // which silently removed this guard on DX11. Exponent bits all set (>= 0x7F800000) means NaN or Inf.
    bool BadPixel (float3 c) { uint3 b = asuint(c) & 0x7FFFFFFF; return any(b >= 0x7F800000); }
    half3 Safe (half3 c) { float3 f = c; return BadPixel(f) ? half3(0,0,0) : min(c, 64); }
    half3 Box4 (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        return (Safe(tex2D(_MainTex, uv + o.xy).rgb) + Safe(tex2D(_MainTex, uv + o.zy).rgb) + Safe(tex2D(_MainTex, uv + o.xw).rgb) + Safe(tex2D(_MainTex, uv + o.zw).rgb)) * 0.25;
    }
    // the first downsample weights each tap by 1 / (1 + brightness) (Karis average), so a single tiny, very bright
    // pixel (a specular glint) can't bloom into a blob that flashes on and off as it moves between pixels
    half3 Box4Karis (float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float2(-d, d).xxyy;
        half3 a = Safe(tex2D(_MainTex, uv + o.xy).rgb), b = Safe(tex2D(_MainTex, uv + o.zy).rgb);
        half3 c = Safe(tex2D(_MainTex, uv + o.xw).rgb), e = Safe(tex2D(_MainTex, uv + o.zw).rgb);
        half wa = 1 / (1 + max(a.r, max(a.g, a.b))), wb = 1 / (1 + max(b.r, max(b.g, b.b)));
        half wc = 1 / (1 + max(c.r, max(c.g, c.b))), we = 1 / (1 + max(e.r, max(e.g, e.b)));
        return (a * wa + b * wb + c * wc + e * we) / (wa + wb + wc + we);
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
                half3 c = Box4Karis(i.uv, 1);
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
        Pass // 3: composite, sharpen, fringe, tonemap, grade, vignette, grain
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float2 dc = uv - 0.5;
                // chromatic fringe: red and blue drift apart a little toward the corners
                float2 ca = dc * dot(dc, dc) * _Fringe * 0.03;
                half3 c;
                c.r = Safe(tex2D(_MainTex, uv - ca).rgb).r;
                c.g = Safe(tex2D(_MainTex, uv).rgb).g;
                c.b = Safe(tex2D(_MainTex, uv + ca).rgb).b;
                // sharpen: compare with the four neighbours, weighted down where local contrast is already high
                float2 t = _MainTex_TexelSize.xy;
                half3 n = Safe(tex2D(_MainTex, uv + float2(t.x, 0)).rgb), s = Safe(tex2D(_MainTex, uv - float2(t.x, 0)).rgb);
                half3 e = Safe(tex2D(_MainTex, uv + float2(0, t.y)).rgb), w = Safe(tex2D(_MainTex, uv - float2(0, t.y)).rgb);
                half3 mn = min(c, min(min(n, s), min(e, w))), mx = max(c, max(max(n, s), max(e, w)));
                half amp = saturate(min(mn.g, 2 - mx.g) / max(mx.g, 1e-3));
                half3 blur = (n + s + e + w) * 0.25;
                c = max(c + (c - blur) * _Sharpen * sqrt(amp), 0);

                c += tex2D(_Bloom, uv).rgb * _Intensity;
                c += tex2D(_Shafts, uv).rgb * _ShaftColor.rgb * _SunVP.z;
                c *= _Exposure * _Tint.rgb;
                c = ACES(c);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                // an S-curve around mid-grey (in display terms) for a little more punch
                half3 g = sqrt(c);
                g = saturate(lerp(g, g * g * (3 - 2 * g), _Contrast));
                c = g * g;
                c *= 1 - _Vignette * dot(dc, dc) * 1.6;
                // grain / dither: about one display step, so gradients don't band
                float r = frac(sin(dot(uv * _ScreenParams.xy + frac(_Time.y * 7.13) * 91.7, float2(12.9898, 78.233))) * 43758.5453);
                c = max(c + (r - 0.5) * _Grain * 0.012 * (0.4 + sqrt(c)), 0);
                return half4(c, 1);
            }
            ENDCG
        }
        Pass // 4: lite (Low tier): tonemap, grade and vignette from one texture read
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                half3 c = Safe(tex2D(_MainTex, i.uv).rgb);
                c *= _Exposure * _Tint.rgb;
                c = ACES(c);
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(l.xxx, c, _Saturation);
                float2 dc = i.uv - 0.5; c *= 1 - _Vignette * dot(dc, dc) * 1.6;
                return half4(c, 1);
            }
            ENDCG
        }
        Pass // 5: light shafts, step 1 (quarter size): the bright sky near the sun, a mask that dark things block
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                half3 c = Box4(i.uv, 2);   // the four taps span the 4x4 pixels this one covers
                half l = dot(c, half3(0.2126, 0.7152, 0.0722));
                float2 d = (i.uv - _SunVP.xy) * float2(_ScreenParams.x / _ScreenParams.y, 1);
                half near = exp(-dot(d, d) * 5);
                return half4(c * saturate(l - 0.75) * near, 1);
            }
            ENDCG
        }
        Pass // 6: light shafts, step 2: smeared outward from the sun, fading with distance
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target
            {
                const int N = 28;
                float2 stp = (i.uv - _SunVP.xy) / N * 0.9;
                float2 uv = i.uv; half3 acc = 0; half w = 1;
                // a little per-pixel jitter hides the steps (the grain covers what's left)
                uv -= stp * frac(sin(dot(i.uv * _ScreenParams.xy, float2(12.9898, 78.233))) * 43758.5453);
                for (int k = 0; k < N; k++) { acc += tex2D(_MainTex, uv).rgb * w; w *= 0.955; uv -= stp; }
                return half4(acc / N * 2.2, 1);
            }
            ENDCG
        }
    }
}
