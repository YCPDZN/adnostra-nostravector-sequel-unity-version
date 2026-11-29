// Savannah grass: vertex-coloured blades that sway in the wind. Vertex alpha is how far up the blade a vertex is
// (0 at the root, 1 at the tip), so only the tips move.
Shader "AdNostra/Grass"
{
    Properties
    {
        _Wind ("Wind", Float) = 0.22
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:vert addshadow
        #pragma target 3.0
        half _Wind;
        struct Input { float4 color : COLOR; };
        void vert (inout appdata_full v)
        {
            float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
            float k = v.color.a;
            float s = sin(_Time.y * 1.7 + wp.x * 0.15 + wp.z * 0.11) + 0.5 * sin(_Time.y * 3.1 + wp.x * 0.4 + wp.z * 0.23);
            v.vertex.x += s * _Wind * k;
            v.vertex.z += s * _Wind * 0.6 * k;
        }
        void surf (Input IN, inout SurfaceOutput o)
        {
            o.Albedo = IN.color.rgb;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
