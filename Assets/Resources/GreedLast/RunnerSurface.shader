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
            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                fixed4 tint : COLOR;
                float2 weaveUv : TEXCOORD0;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float3 course : TEXCOORD1;
                float3 view : TEXCOORD2;
                float2 weaveUv : TEXCOORD3;
                fixed4 tint : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface output;
                output.position = UnityObjectToClipPos(input.position);
                output.normal = input.normal;
                output.course = input.position.xyz + _RunnerCourse.xyz;
                output.view = ObjSpaceViewDir(input.position);
                output.weaveUv = input.weaveUv;
                output.tint = input.tint;
                return output;
            }

            fixed4 frag(Surface surface) : SV_Target
            {
                float3 normal = normalize(surface.normal);
                float3 view = normalize(surface.view);
                float key = smoothstep(-0.44, 0.94, dot(normal, float3(-0.38, 0.73, -0.57)));
                float rim = 1.0 - saturate(dot(normal, view));
                rim *= rim * saturate(normal.y * 0.44 + 0.56);
                float2 clothUv = surface.weaveUv * float2(210.0, 238.0);
                float2 thread = cos(clothUv);
                float pixelWidth = max(fwidth(clothUv.x), fwidth(clothUv.y));
                float weave = thread.x * thread.y * (1.0 - smoothstep(0.95, 2.6, pixelWidth));
                float textile = surface.tint.a;
                float3 color = surface.tint.rgb * (1.0 + 0.14 * weave * textile);
                float3 light = GreedCorridorLight(surface.course, normal) + key * float3(0.38, 0.32, 0.28);
                float3 sheen = rim * lerp(float3(0.07, 0.09, 0.10), float3(0.12, 0.11, 0.085), textile);
                return fixed4(color * light + sheen, 1.0);
            }
            ENDCG
        }
    }
}
