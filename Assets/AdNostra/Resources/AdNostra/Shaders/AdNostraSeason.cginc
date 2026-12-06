// The savannah's seasons (Season.cs sets _AdGreen from the real date): gold through the dry months, green through the
// rains. A spot's greenness is the season broken into broad patches, so as the rains come the green spreads across
// the plains rather than switching on, and the last of the gold lingers in patches as it dries. Shared by the lit
// shader (the open ground and the savannah's trees, marked by vertex alpha) and the grass.
#ifndef ADNOSTRA_SEASON_INCLUDED
#define ADNOSTRA_SEASON_INCLUDED

half _AdGreen;   // global: 0 the dry season's gold .. 1 the height of the rains

float SeasonHash (float2 p) { p = frac(p * float2(127.1, 311.7)); p += dot(p, p + 34.23); return frac(p.x * p.y); }
float SeasonNoise (float2 x)
{
    float2 i = floor(x), f = frac(x);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(SeasonHash(i), SeasonHash(i + float2(1, 0)), f.x), lerp(SeasonHash(i + float2(0, 1)), SeasonHash(i + float2(1, 1)), f.x), f.y);
}

// how green this spot of ground is now (0..1)
half SeasonAt (float2 xz)
{
    float n = SeasonNoise(xz * 0.011) * 0.65 + SeasonNoise(xz * 0.043 + 13.1) * 0.35;
    return smoothstep(0, 1, saturate(_AdGreen * 1.7 - n * 0.8));
}

// a dry-season colour (gold, straw, olive) as the rains would have it
half3 SeasonColour (half3 c, half g)
{
    half l = dot(c, half3(0.3, 0.59, 0.11));
    half3 lush = half3(c.r * 0.4, c.g * 0.8 + l * 0.05, c.b * 0.5);   // a deep green, not lime, even under the low sun
    return lerp(c, lush, g);
}

#endif
