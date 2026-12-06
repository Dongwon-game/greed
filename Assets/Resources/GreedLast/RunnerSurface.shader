Shader "Greed Last/Runner Surface"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                fixed4 tint : COLOR;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                fixed4 tint : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface output;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = input.normal;
                output.tint = input.tint;
                return output;
            }

            fixed4 frag(Surface surface, fixed face : VFACE) : SV_Target
            {
                float3 normal = normalize(surface.normal) * (face > 0.0 ? 1.0 : -1.0);
                float facing = dot(normal, normalize(float3(-0.67, 0.78, 0.30)));
                float edge = max(0.035, fwidth(facing));
                float middle = smoothstep(-0.24 - edge, -0.24 + edge, facing);
                float light = smoothstep(0.46 - edge, 0.46 + edge, facing);
                float3 shade = lerp(float3(0.69, 0.55, 0.65), float3(0.91, 0.81, 0.83), middle);
                return fixed4(surface.tint.rgb * lerp(shade, 1.0, light), 1.0);
            }
            ENDCG
        }
    }
}
