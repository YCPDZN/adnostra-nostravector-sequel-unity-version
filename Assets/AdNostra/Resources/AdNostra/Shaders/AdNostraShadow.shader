// Contact shadows (the title pedestal): darkens what is beneath by a soft round sprite, multiplied in, so it never
// glows or washes out. _Color's alpha is the strength, its rgb the shade at full strength.
Shader "AdNostra/Shadow"
{
    Properties
    {
        _Color ("Shade (alpha: strength)", Color) = (0,0,0,0.6)
        _MainTex ("Texture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend DstColor Zero
        ZWrite Off
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; fixed4 _Color;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed a = tex2D(_MainTex, i.uv).a * _Color.a;
                return fixed4(lerp(fixed3(1, 1, 1), _Color.rgb, a), 1);
            }
            ENDCG
        }
    }
}
