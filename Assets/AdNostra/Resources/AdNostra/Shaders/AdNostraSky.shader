// The sky over Ad-Nostra, for every hour (DayCycle sets its colours and the sun and moon each few seconds).
//
//  - The air: a gradient from the horizon to the zenith in the hour's colours, brighter and paler toward the horizon
//    where the light passes through more air, and the light scattered around the sun (a tight bright halo and a
//    broad glow, both bigger when the sun is low).
//  - Sunrise and sunset: a warm band along the horizon on the sun's side.
//  - Twilight: while the sun is just below the horizon, the Earth's shadow rises as a blue-grey band on the opposite
//    horizon with the pink Belt of Venus above it.
//  - The sun: a small, limb-darkened disc that reddens toward the horizon, with a corona.
//  - The moon: a lit sphere showing the real phase (lit on the sun's side), with its seas and a faint earthshine on
//    the dark part; a soft halo; it shows faintly by day too.
//  - Night: stars of different sizes and colours that twinkle (more near the horizon), and the Milky Way.
//  - Clouds: drifting cumulus lit from the sun (or the moon), pink from below at sunset, covering the sun, moon and
//    stars behind them.
// Everything is analytic: no textures, one pass, a cost that suits low-end machines (cloud detail is set by tier).
//
// Photographed sky (_Photo 1, the default once World gives it the photos): four photos of one sky, by day, at
// sunrise, at sunset and at night, wrapped seamlessly round the horizon twice and reaching 70 degrees up, above which
// they fade into their own zenith colour. DayCycle crossfades them by the sun's height (_SkyW: day, night, sunrise,
// sunset), so the same clouds move through the day's colours. The photos' setting sun is turned to face the real sun;
// on the far side of the sky the twilight photos are sampled from higher up, so their sun glow shows only once, where
// the sun is. They replace the drawn air, clouds and stars; the sun's disc and corona and the moon, with its real
// phase, are still drawn over them. The analytic sky stays as the fallback (_Photo 0).
Shader "AdNostra/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.30,0.42,0.60,1)
        _Horizon ("Horizon", Color) = (1.0,0.70,0.40,1)
        _Ground ("Below the horizon", Color) = (0.42,0.32,0.22,1)
        _SunDir ("Direction to the sun", Vector) = (0.3,0.2,1,0)
        _SunColor ("Sun", Color) = (1,0.78,0.48,1)
        _MoonDir ("Direction to the moon", Vector) = (-0.3,0.5,-1,0)
        _MoonPhase ("Moon phase (0 new, 0.5 full)", Range(0,1)) = 0.5
        _MoonColor ("Moon", Color) = (0.95,0.93,0.88,1)
        _CloudLit ("Clouds, sunlit", Color) = (1.0,0.86,0.70,1)
        _CloudShade ("Clouds, shaded", Color) = (0.44,0.42,0.52,1)
        _CloudCover ("Cloud cover", Range(0,1)) = 0.45
        _CloudSpeed ("Cloud drift", Float) = 0.006
        _Night ("Night (stars)", Range(0,1)) = 0
        _SkyDay ("Photo: day", 2D) = "black" {}
        _SkyNight ("Photo: night", 2D) = "black" {}
        _SkySunrise ("Photo: sunrise", 2D) = "black" {}
        _SkySunset ("Photo: sunset", 2D) = "black" {}
        _SkyW ("Photo weights (day, night, sunrise, sunset)", Vector) = (1,0,0,0)
        _Photo ("Photographed sky", Range(0,1)) = 0
        _PhotoSunU ("Where the photos' sun is (u)", Float) = 0.612
        _PhotoTop ("Photo's top edge (elevation, radians)", Float) = 1.22
        _PhotoExposure ("Photo brightness", Float) = 1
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
            half4 _Top, _Horizon, _Ground, _SunColor, _CloudLit, _CloudShade, _MoonColor;
            float4 _SunDir, _MoonDir;
            float _CloudCover, _CloudSpeed, _Night, _MoonPhase;
            float _AdCloudOctaves;   // global, set by Quality: 2 on Low up to 5 on Ultra
            sampler2D _SkyDay, _SkyNight, _SkySunrise, _SkySunset;
            float4 _SkyW;
            float _Photo, _PhotoSunU, _PhotoTop, _PhotoExposure;

            // the colour at the top of a photo, averaged round the sky (what it fades into toward the zenith)
            float3 PhotoZenith (sampler2D t) { return (tex2Dlod(t, float4(0.25, 0.97, 0, 6)).rgb + tex2Dlod(t, float4(0.75, 0.97, 0, 6)).rgb) * 0.5; }
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }

            float Hash2 (float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise2 (float2 x)
            {
                float2 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash2(i), Hash2(i + float2(1,0)), f.x), lerp(Hash2(i + float2(0,1)), Hash2(i + float2(1,1)), f.x), f.y);
            }
            float Hash3 (float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float Noise3 (float3 x)
            {
                float3 i = floor(x), f = frac(x);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1,0,0)), f.x), lerp(Hash3(i + float3(0,1,0)), Hash3(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(Hash3(i + float3(0,0,1)), Hash3(i + float3(1,0,1)), f.x), lerp(Hash3(i + float3(0,1,1)), Hash3(i + float3(1,1,1)), f.x), f.y), f.z);
            }
            float Fbm (float2 p)
            {
                float s = 0, a = 0.5;
                float oct = _AdCloudOctaves > 0.5 ? _AdCloudOctaves : 5;
                for (int k = 0; k < 5; k++) { if (k >= oct) break; s += a * Noise2(p); p = p * 2.03 + float2(17.1, 9.4); a *= 0.5; }
                return s;
            }
            // Henyey-Greenstein phase function: how much light scatters toward the eye at cos-angle mu from the sun
            float HG (float mu, float g) { float g2 = g * g; return (1 - g2) / (12.566 * pow(max(1e-4, 1 + g2 - 2 * g * mu), 1.5)); }

            // one layer of stars on a grid over the sky: a few cells in a thousand hold one, of its own size and colour
            float3 Stars (float3 d, float scale, float density, float size)
            {
                float3 sp = d * scale, cell = floor(sp);
                float r = Hash3(cell);
                if (r < 1 - density) return 0;
                float3 jitter = float3(Hash3(cell + 7.1), Hash3(cell + 3.3), Hash3(cell + 5.7)) - 0.5;
                float3 f = frac(sp) - 0.5 - jitter * 0.6;
                float k = saturate(1 - length(f) * size);
                float t = frac(r * 913.7);
                // colour from the star's temperature: red, yellow, white, blue
                float3 col = t < 0.15 ? float3(1, 0.7, 0.55) : t < 0.45 ? float3(1, 0.92, 0.8) : t < 0.85 ? float3(0.95, 0.97, 1) : float3(0.75, 0.85, 1);
                return col * k * k * k * (0.5 + 3 * frac(r * 491.3));
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float3 S = normalize(_SunDir.xyz), M = normalize(_MoonDir.xyz);
                float h = d.y, sunH = S.y;
                float mu = dot(d, S);
                float day = saturate((sunH + 0.10) * 7);             // the sun's light in the air (fades out below -6 degrees)
                float low = 1 - saturate(sunH * 2.2);                // 1 for a low sun, 0 above ~27 degrees
                float2 dFlat = normalize(d.xz + 1e-4), sFlat = normalize(S.xz + 1e-4);
                float toward = dot(dFlat, sFlat) * 0.5 + 0.5;        // 1 facing the sun's side of the sky, 0 facing away

                // ---- the air
                float up = saturate(h);
                float3 c = h > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(up, 0.5)) : lerp(_Horizon.rgb, _Ground.rgb, saturate(-h * 6));
                // more air toward the horizon: paler and brighter
                float airmass = exp(-abs(h) * 10);
                c = lerp(c, _Horizon.rgb * 1.06 + 0.02, airmass * 0.45);
                // the zenith a little deeper when the sun is high (clear-day blue)
                c *= 1 - 0.12 * (1 - low) * pow(up, 1.5);
                // light scattered around the sun: a tight halo and a broad glow, bigger and warmer when it is low
                float3 sunTint = _SunColor.rgb;
                c += sunTint * (HG(mu, 0.82) * 0.10 + HG(mu, 0.45) * (0.35 + 0.9 * low)) * day * (1 - 0.5 * saturate(h * 1.5));
                // sunrise and sunset: a warm band along the horizon on the sun's side
                c = lerp(c, _Horizon.rgb * 1.2, pow(toward, 3) * 0.45 * low * day * exp(-max(h, 0) * 7));

                // ---- twilight: the Earth's shadow and the Belt of Venus on the side away from the sun
                float tw = saturate(1 - abs(sunH + 0.06) / 0.16);   // strongest with the sun ~3 degrees down
                float away = pow(1 - toward, 1.5);
                float shadowBand = smoothstep(0.11, 0.0, h) * step(0, h);
                float belt = exp(-pow((h - 0.15) / 0.075, 2));
                c = lerp(c, c * float3(0.5, 0.58, 0.85), shadowBand * away * tw * 0.75);
                c += float3(0.95, 0.5, 0.6) * belt * away * tw * 0.22;
                // after sunset, the last glow on the sun's side of the horizon
                c += float3(1.0, 0.45, 0.2) * pow(toward, 4) * exp(-max(h, 0) * 9) * tw * 0.35 * (1 - day * 0.5);

                float above = smoothstep(-0.02, 0.01, h);           // the land hides what's below the horizon

                // ---- night: the Milky Way and the stars (dimmed by twilight and a bright moon)
                float moonUp = saturate(M.y * 6 + 0.3);
                float illum = 0.5 - 0.5 * cos(_MoonPhase * 6.2831853);  // the lit fraction of the moon
                float starK = _Night * (1 - _Photo) * above * (1 - 0.55 * illum * moonUp) * smoothstep(0.0, 0.12, h);
                float3 night = 0;
                if (starK > 0.01)
                {
                    float3 gal = normalize(float3(0.35, 0.55, 0.76));    // the galaxy's pole: its band is the great circle around it
                    float gb = dot(d, gal);
                    float band = exp(-gb * gb / 0.03);
                    float dust = Noise3(d * 6) * 0.6 + Noise3(d * 14 + 3) * 0.4;
                    float lanes = smoothstep(0.35, 0.75, Noise3(d * 9 + 11));
                    night += float3(0.55, 0.6, 0.78) * band * (0.25 + dust) * (1 - lanes * band * 0.7) * 0.10;
                    night += float3(0.95, 0.85, 0.75) * exp(-gb * gb / 0.008) * dust * 0.04;   // its brighter core line
                    float tw2 = 0.65 + 0.35 * sin(_Time.y * (2.5 + 6 * Hash3(floor(d * 300))) + Hash3(floor(d * 300)) * 40);
                    float twinkle = lerp(1, tw2, saturate(1 - h * 3) * 0.8 + 0.2);
                    night += (Stars(d, 300, 0.0045, 2.6) + Stars(d, 160, 0.0018, 2.2) * 1.5 + Stars(d, 520, 0.012, 3.2) * 0.5) * twinkle;
                    night *= starK;
                }

                // ---- the moon
                float moonDisc = 0; float3 moonCol = 0;
                const float RM = 0.0175;   // its apparent size (a little larger than life, as the eye sees it)
                float muM = dot(d, M);
                if (muM > 0.999)
                {
                    float3 R = normalize(cross(float3(0, 1, 0), M) + float3(1e-4, 0, 0)), U = cross(M, R);
                    float x = dot(d, R) / RM, y = dot(d, U) / RM, r2 = x * x + y * y;
                    if (r2 < 1.05)
                    {
                        float z = sqrt(saturate(1 - r2));
                        float3 N = x * R + y * U - z * M;                                      // the surface, facing us
                        float3 Sp = normalize(S - M * dot(S, M) + R * 1e-3);                  // toward the sun, across its face
                        float th = _MoonPhase * 6.2831853;
                        float3 L = sin(th) * Sp + cos(th) * M;                                 // new: lit from behind; full: from us
                        float lit = smoothstep(-0.04, 0.2, dot(N, L));
                        float2 q = float2(x, y);
                        float seas = smoothstep(0.38, 0.62, Noise2(q * 2.1 + 3.7) * 0.65 + Noise2(q * 4.3 + 8.1) * 0.35);
                        float craters = Noise2(q * 13 + 1.3) * 0.5 + Noise2(q * 27 + 5.1) * 0.5;
                        float albedo = lerp(0.55, 1.0, seas) * (0.88 + 0.24 * craters) * (0.75 + 0.25 * z);   // darker toward its edge
                        moonDisc = smoothstep(1.0, 0.94, r2) * above;
                        moonCol = _MoonColor.rgb * albedo * (lit * 1.1 + 0.03 * _Night) * moonDisc;   // the dark part: earthshine
                    }
                }
                // its glow (stronger at night and when full)
                float3 moonGlow = _MoonColor.rgb * (pow(saturate(muM), 3000) * 0.18 + pow(saturate(muM), 60) * 0.05 * _Night) * illum * above;

                // ---- the sun's disc: small, darker toward its edge, redder low down, with a corona
                const float RS = 0.0105;
                float ang = sqrt(max(0, 2 - 2 * mu));
                float t = saturate(ang / RS);
                float limb = 1 - 0.55 * (1 - sqrt(saturate(1 - t * t)));
                float sunDisc = smoothstep(RS, RS * 0.82, ang) * smoothstep(-0.015, 0.004, h);
                float3 discCol = normalize(sunTint + 1e-3) * 1.7 * lerp(float3(1, 0.98, 0.95), float3(1, 0.55, 0.3), low * low);
                float3 sunCol = discCol * 26 * limb * sunDisc;
                float3 corona = sunTint * (pow(saturate(mu), 1400) * 2.5 + pow(saturate(mu), 180) * 0.35) * smoothstep(-0.05, 0.01, h);

                // the sky behind the clouds: air, stars (hidden by the moon's disc), moon, sun
                c += night * (1 - moonDisc) + moonCol + moonGlow * (1 - moonDisc) + sunCol;
                c = lerp(c, c * 0.25 + moonCol, moonDisc * _Night * 0.9);   // the moon's dark part hides the sky behind it at night

                // ---- clouds: a layer overhead, projected onto the dome
                float cloud = 0;
                if (h > 0.0 && _Photo < 0.99)
                {
                    float2 uv = d.xz / (h + 0.18) * 1.8 + _Time.y * _CloudSpeed * float2(1, 0.35);
                    float n = Fbm(uv);
                    float lo = lerp(0.72, 0.38, _CloudCover);
                    cloud = smoothstep(lo, lo + 0.22, n) * smoothstep(0.0, 0.14, h);
                    float thick = smoothstep(lo, lo + 0.4, n);
                    // lit from the sun's side: bright thin edges toward it, shaded thick middles
                    float facing = pow(saturate(mu) * 0.5 + 0.5, 4);
                    float3 cc = lerp(_CloudShade.rgb, _CloudLit.rgb, saturate(facing * 1.3 - thick * 0.35 + 0.2));
                    cc += sunTint * pow(saturate(mu), 12) * (1 - thick) * 1.6 * day;              // silver lining near the sun
                    // at sunset and in twilight, lit pink and gold from below
                    cc += float3(1.0, 0.5, 0.35) * (tw * 0.55 + low * day * 0.25) * (1 - thick * 0.6) * (0.4 + 0.6 * toward);
                    // at night, moonlit edges
                    cc += _MoonColor.rgb * pow(saturate(muM), 20) * (1 - thick) * 0.5 * _Night * illum * moonUp;
                    cc = lerp(cc, _Horizon.rgb, exp(-h * 9) * 0.6);                                // distant clouds fade into the haze
                    c = lerp(c, cc, cloud * 0.94);
                }
                // the sun's glow still shows through thin cloud
                c += corona * (1 - cloud * 0.8);

                // ---- the photographed sky
                if (_Photo > 0.001)
                {
                    // round the horizon from the sun (two copies of the photo, the first centred on the sun), and up
                    float a = atan2(dFlat.x * sFlat.y - dFlat.y * sFlat.x, dot(dFlat, sFlat));
                    float u = a / 3.14159265 + _PhotoSunU;
                    float el = asin(saturate(h));
                    float v = el / _PhotoTop;
                    // on the far side, the twilight photos from higher up (their sun glow belongs on the sun's side)
                    float vT = lerp(v, 0.4 + v * 0.6, smoothstep(0.38, 0.08, toward));
                    // gradients that ignore the seam where the angle wraps (else a line of the smallest mip shows there)
                    float uB = frac(u + 0.25);
                    float dxu = ddx(u), dyu = ddy(u), dxb = ddx(uB), dyb = ddy(uB);
                    dxu = abs(dxu) < abs(dxb) ? dxu : dxb; dyu = abs(dyu) < abs(dyb) ? dyu : dyb;
                    float2 uv = float2(u, v), uvT = float2(u, vT);
                    float2 dx = float2(dxu, ddx(v)), dy = float2(dyu, ddy(v)), dxT = float2(dxu, ddx(vT)), dyT = float2(dyu, ddy(vT));
                    float3 P = 0, Z = 0;
                    if (_SkyW.x > 0.001) { P += _SkyW.x * tex2Dgrad(_SkyDay, uv, dx, dy).rgb; Z += _SkyW.x * PhotoZenith(_SkyDay); }
                    if (_SkyW.y > 0.001) { P += _SkyW.y * tex2Dgrad(_SkyNight, uv, dx, dy).rgb; Z += _SkyW.y * PhotoZenith(_SkyNight); }
                    if (_SkyW.z > 0.001) { P += _SkyW.z * tex2Dgrad(_SkySunrise, uvT, dxT, dyT).rgb; Z += _SkyW.z * PhotoZenith(_SkySunrise); }
                    if (_SkyW.w > 0.001) { P += _SkyW.w * tex2Dgrad(_SkySunset, uvT, dxT, dyT).rgb; Z += _SkyW.w * PhotoZenith(_SkySunset); }
                    P = lerp(P, Z, smoothstep(_PhotoTop * 0.7, 1.5708, el)) * _PhotoExposure;
                    P = lerp(P, _Ground.rgb, saturate(-h * 6));                      // the land below the horizon
                    // the sun and the moon over the photo
                    float3 pc = P * (1 - moonDisc * _Night * 0.75) + moonCol + moonGlow * (1 - moonDisc) + sunCol * above + corona;
                    c = lerp(c, pc, _Photo);
                }
                return fixed4(max(c, 0), 1);
            }
            ENDCG
        }
    }
}
