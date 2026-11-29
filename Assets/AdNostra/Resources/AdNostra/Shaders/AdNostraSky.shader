// Golden-hour sky: a gradient from a warm horizon to a dusty blue zenith, with the low sun and its glow.
Shader "AdNostra/Sky"
{
    Properties
    {
        _Top ("Zenith", Color) = (0.30,0.42,0.60,1)
        _Horizon ("Horizon", Color) = (1.0,0.70,0.40,1)
        _Ground ("Below the horizon", Color) = (0.42,0.32,0.22,1)
        _SunDir ("Direction to the sun", Vector) = (0.3,0.2,1,0)
        _SunColor ("Sun", Color) = (1,0.78,0.48,1)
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
            #include "UnityCG.cginc"
            fixed4 _Top, _Horizon, _Ground, _SunColor;
            float4 _SunDir;
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.dir = v.vertex.xyz; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float h = d.y;
                float3 c = h > 0 ? lerp(_Horizon.rgb, _Top.rgb, pow(saturate(h), 0.45)) : lerp(_Horizon.rgb, _Ground.rgb, saturate(-h * 5));
                float s = saturate(dot(d, normalize(_SunDir.xyz)));
                c += _SunColor.rgb * (pow(s, 900) * 8 + pow(s, 32) * 0.45 + pow(s, 5) * 0.16);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
