// The sea: rolling swell built from a sum of travelling waves (analytic normals, so the flat quad needs no
// tessellation or tangents), the sky reflected with a Fresnel term, a sun glitter path toward the low sun, and fog.
// Waves calm with distance so the horizon doesn't shimmer.
Shader "AdNostra/Water"
{
    Properties
    {
        _Deep ("Deep water", Color) = (0.05,0.17,0.22,1)
        _Shallow ("Wave crests", Color) = (0.13,0.36,0.40,1)
        _Wave ("Wave strength", Range(0,1)) = 0.55
        _Glitter ("Sun glitter", Range(0,4)) = 1.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            fixed4 _Deep, _Shallow;
            half _Wave, _Glitter;
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; UNITY_FOG_COORDS(1) };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            // one travelling wave's slope (d height / d xz) and height
            void Wave (float2 p, float2 dir, float len, float amp, float speed, inout float2 slope, inout float height)
            {
                float k = 6.2831853 / len;
                float ph = dot(normalize(dir), p) * k + _Time.y * speed;
                slope += normalize(dir) * amp * k * cos(ph);
                height += amp * sin(ph);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 toCam = _WorldSpaceCameraPos - i.wp;
                float dist = length(toCam);
                float3 V = toCam / dist;
                float2 p = i.wp.xz;
                float2 slope = 0; float height = 0;
                Wave(p, float2(1.0, 0.35), 31, 0.32, 0.9, slope, height);
                Wave(p, float2(-0.4, 1.0), 17, 0.16, 1.3, slope, height);
                Wave(p, float2(0.7, -0.6), 9.5, 0.07, 1.9, slope, height);
                Wave(p, float2(-0.9, -0.3), 4.3, 0.035, 2.7, slope, height);
                Wave(p, float2(0.2, 0.9), 2.1, 0.012, 3.6, slope, height);
                float calm = saturate(1 - dist / 900);
                slope *= _Wave * calm;
                float3 n = normalize(float3(-slope.x, 1, -slope.y));

                // the sky in the water
                float3 R = reflect(-V, n);
                R.y = abs(R.y);   // never reflect what's below the horizon
                half4 env = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, 1);
                half3 sky = DecodeHDR(env, unity_SpecCube0_HDR);
                half fres = 0.02 + 0.98 * pow(1 - saturate(dot(n, V)), 5);
                fres = lerp(fres, 0.55, saturate(dist / 1400));   // far water is mostly reflection

                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                half crest = saturate(height * 1.2 + 0.5);
                half3 body = lerp(_Deep.rgb, _Shallow.rgb, crest * calm) * (_LightColor0.rgb * saturate(L.y + 0.3) * 0.55 + 0.25);
                half3 c = lerp(body, sky, fres);

                // the sun: a hard glint on wave faces and a broad glitter path
                float3 H = normalize(L + V);
                float nh = saturate(dot(n, H));
                c += _LightColor0.rgb * (pow(nh, 900) * 30 + pow(nh, 90) * 0.5) * _Glitter;

                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
