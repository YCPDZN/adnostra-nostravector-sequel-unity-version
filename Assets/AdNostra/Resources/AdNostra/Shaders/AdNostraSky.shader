// Golden-hour sky: a gradient from a warm horizon to a dusty blue zenith, a hazy band along the horizon, slow drifting
// cumulus lit from the low sun (bright, warm edges toward it, cool undersides away from it), and the sun with its glow.
Shader "AdNostra/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.30,0.42,0.60,1)
        _Horizon ("Horizon", Color) = (1.0,0.70,0.40,1)
        _Ground ("Below the horizon", Color) = (0.42,0.32,0.22,1)
        _SunDir ("Direction to the sun", Vector) = (0.3,0.2,1,0)
        _SunColor ("Sun", Color) = (1,0.78,0.48,1)
        _CloudLit ("Clouds, sunlit", Color) = (1.0,0.86,0.70,1)
        _CloudShade ("Clouds, shaded", Color) = (0.44,0.42,0.52,1)
        _CloudCover ("Cloud cover", Range(0,1)) = 0.45
        _CloudSpeed ("Cloud drift", Float) = 0.006
        _Night ("Night (stars)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            fixed4 _Top, _Horizon, _Ground, _SunColor, _CloudLit, _CloudShade;
            float4 _SunDir;
            float _CloudCover, _CloudSpeed, _Night;
            float _AdCloudOctaves;   // global, set by Quality: 2 on Low up to 5 on Ultra
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }

            float Hash2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise2 (float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1,0)), f.x), lerp(Hash2(i + float2(0,1)), Hash2(i + float2(1,1)), f.x), f.y);
            }
            float Fbm (float2 p)
            {
                float s = 0, a = 0.5;
                float oct = _AdCloudOctaves > 0.5 ? _AdCloudOctaves : 5;
                for (int k = 0; k < 5; k++) { if (k >= oct) break; s += a * Noise2(p); p = p * 2.03 + float2(17.1, 9.4); a *= 0.5; }
                return s;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 sun = normalize(_SunDir.xyz);
                float h = d.y;
                float s = saturate(dot(d, sun));
                float3 c = h > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(h), 0.45)) : lerp(_Horizon.rgb, _Ground.rgb, saturate(-h * 5));
                // the low sun warms the whole sky on its side
                c = lerp(c, _Horizon.rgb * 1.08, pow(saturate(dot(normalize(float3(d.x, 0, d.z) + 1e-4), normalize(float3(sun.x, 0, sun.z) + 1e-4)) * 0.5 + 0.5, 3) * 0.35 * (1 - saturate(h * 1.6)));
                // haze along the horizon
                c = lerp(c, _Horizon.rgb * 1.05, exp(-abs(h) * 18) * 0.45);

                // clouds: a layer overhead, projected onto the sky dome
                float cloud = 0;
                if (h > 0.0)
                {
                    float2 uv = d.xz / (h + 0.18) * 1.8 + _Time.y * _CloudSpeed * float2(1, 0.35);
                    float n = Fbm(uv);
                    float lo = lerp(0.72, 0.38, _CloudCover);
                    cloud = smoothstep(lo, lo + 0.22, n) * smoothstep(0.0, 0.14, h);
                    // light: thin edges facing the sun glow, the thick middle and far side are shaded
                    float toward = pow(s * 0.5 + 0.5, 4);
                    float thick = smoothstep(lo, lo + 0.4, n);
                    float3 cc = lerp(_CloudShade.rgb, _CloudLit.rgb, saturate(toward * 1.3 - thick * 0.35 + 0.2));
                    cc += _SunColor.rgb * pow(s, 12) * (1 - thick) * 1.6;         // silver lining near the sun
                    cc = lerp(cc, _Horizon.rgb, exp(-h * 9) * 0.6);                 // distant clouds fade into the haze
                    c = lerp(c, cc, cloud * 0.92);
                }

                c += _SunColor.rgb * (pow(s, 900) * 8 * (1 - cloud * 0.85) + pow(s, 32) * 0.45 + pow(s, 5) * 0.16);
                // stars at night (DayCycle sets _Night): one in a few hundred cells of a grid on the sky holds a star,
                // twinkling a little, hidden by cloud and fading into the horizon haze
                if (_Night > 0.01 && h > 0)
                {
                    float3 sp = d * 260;
                    float3 cell = floor(sp);
                    float r = frac(sin(dot(cell, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                    float3 f = frac(sp) - 0.5;
                    float star = r > 0.9965 ? saturate(1 - length(f) * 2.6) : 0;
                    float tw = 0.75 + 0.25 * sin(_Time.y * (2 + r * 5) + r * 40);
                    c += star * star * tw * (0.6 + 2.2 * frac(r * 913.7)) * _Night * (1 - cloud) * smoothstep(0.02, 0.2, h);
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
