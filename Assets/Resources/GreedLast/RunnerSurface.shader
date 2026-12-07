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
                float3 outfit : TEXCOORD0;
                fixed4 tint : COLOR;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float3 outfit : TEXCOORD1;
                fixed4 tint : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface output;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = input.normal;
                output.outfit = input.outfit;
                output.tint = input.tint;
                return output;
            }

            fixed4 frag(Surface surface, fixed face : VFACE) : SV_Target
            {
                float3 normal = normalize(surface.normal) * (face > 0.0 ? 1.0 : -1.0);
                float facing = dot(normal, normalize(float3(-0.84, 0.78, -0.36)));
                float edge = max(0.035, fwidth(facing));
                float middle = smoothstep(-0.24 - edge, -0.24 + edge, facing);
                float light = smoothstep(0.46 - edge, 0.46 + edge, facing);
                float3 shade = lerp(float3(0.69, 0.55, 0.65), float3(0.91, 0.81, 0.83), middle);

                // Bind-space coordinates keep the slanted linen edge attached through each pose.
                float neckline = surface.outfit.y - (1.155 + surface.outfit.x * 1.48);
                float feather = max(0.002, fwidth(neckline));
                float linen = step(0.5, surface.outfit.z) * smoothstep(0.94, 0.97, surface.outfit.y)
                    * (1.0 - smoothstep(-feather, feather, neckline));
                float3 tint = lerp(surface.tint.rgb, float3(255.0, 232.0, 180.0) / 255.0, linen);
                return fixed4(tint * lerp(shade, 1.0, light), 1.0);
            }
            ENDCG
        }
    }
}
