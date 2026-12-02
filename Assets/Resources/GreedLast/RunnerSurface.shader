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
                float3 keyDirection = normalize(float3(-0.38, 0.73, -0.57));
                float key = smoothstep(-0.44, 0.94, dot(normal, keyDirection));
                float rim = 1.0 - saturate(dot(normal, view));
                rim *= rim * saturate(normal.y * 0.44 + 0.56);

                float material = surface.tint.a;
                float textile = smoothstep(0.80, 0.95, material);
                float bronze = smoothstep(0.49, 0.59, material) * (1.0 - smoothstep(0.67, 0.75, material));
                float hair = smoothstep(0.26, 0.33, material) * (1.0 - smoothstep(0.40, 0.46, material));
                float skin = 1.0 - smoothstep(0.02, 0.08, material);
                float2 thread = surface.weaveUv * float2(360.0, 460.0);
                thread += sin(thread.yx * 0.13) * 0.4;
                float footprint = max(fwidth(thread.x), fwidth(thread.y));
                float grain = (cos(thread.x) * 0.55 + cos(thread.y) * 0.45)
                    * (1.0 - smoothstep(0.7, 2.4, footprint));

                float fabricVariation = sin(surface.weaveUv.x * 32.0 + sin(surface.weaveUv.y * 38.0) * 1.7)
                    * sin(surface.weaveUv.y * 28.0 - surface.weaveUv.x * 12.0);
                float3 color = surface.tint.rgb * (1.0 + (0.046 * grain + 0.059 * fabricVariation) * textile);
                float3 light = GreedCorridorLight(surface.course, normal) + key * float3(0.27, 0.24, 0.22);
                float3 sheen = rim * lerp(float3(0.044, 0.049, 0.055), float3(0.065, 0.059, 0.049), textile);
                float highlight = saturate(dot(normal, normalize(view + keyDirection)));
                sheen += bronze * (pow(highlight, 22.0) + rim * 0.24) * float3(0.34, 0.19, 0.072);
                sheen += hair * pow(highlight, 18.0) * float3(0.090, 0.060, 0.042);
                sheen += skin * (pow(highlight, 13.0) * 0.13 + rim * 0.06) * float3(0.62, 0.35, 0.23);
                return fixed4(color * light + sheen, 1.0);
            }
            ENDCG
        }
    }
}
