Shader "Greed Last/Runner Surface"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "CorridorLighting.cginc"

            float4 _RunnerCourse;
            struct Vertex { float4 position : POSITION; float3 normal : NORMAL; fixed4 tint : COLOR; };
            struct Surface
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float3 course : TEXCOORD1;
                float3 view : TEXCOORD2;
                fixed3 tint : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface output;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = input.normal;
                output.course = input.position.xyz + _RunnerCourse.xyz;
                output.view = ObjSpaceViewDir(input.position);
                output.tint = input.tint.rgb;
                return output;
            }

            fixed4 frag(Surface surface) : SV_Target
            {
                float3 normal = normalize(surface.normal);
                float3 view = normalize(surface.view);
                float key = smoothstep(-0.44, 0.94, dot(normal, float3(-0.38, 0.73, -0.57)));
                float rim = 1.0 - saturate(dot(normal, view));
                rim *= rim * saturate(normal.y * 0.44 + 0.56);
                float3 light = GreedCorridorLight(surface.course, normal) + key * float3(0.38, 0.32, 0.28);
                return fixed4(surface.tint * light + rim * float3(0.09, 0.12, 0.13), 1.0);
            }
            ENDCG
        }
    }
}
