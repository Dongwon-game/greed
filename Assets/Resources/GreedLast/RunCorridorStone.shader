Shader "Greed Last/Run Corridor Stone"
{
    Properties
    {
        [NoScaleOffset] _Relief ("Carved sandstone", 2D) = "white" {}
        [PerRendererData] _CorridorStart ("Corridor start distance", Float) = 0
        [PerRendererData] _TrapWarning ("Trap timing", Range(0, 1)) = 0
        [PerRendererData] _TrapTelegraph ("Trap telegraph", Range(0, 1)) = 0
    }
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

            float _CorridorStart;
            float _TrapWarning;
            float _TrapTelegraph;
            sampler2D _Relief;
            struct Vertex
            {
                float4 position : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 course : TEXCOORD0;
                float3 relief : TEXCOORD1;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                float3 course : TEXCOORD0;
                float distance : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float3 relief : TEXCOORD3;
                fixed4 color : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface result;
                result.position = UnityObjectToClipPos(input.position);
                // Use course coordinates so patterns and lighting follow the stone around turns.
                result.course = float3(input.course.x, input.position.y, input.course.y + _CorridorStart);
                result.distance = -UnityObjectToViewPos(input.position).z;
                result.normal = input.normal;
                result.relief = input.relief;
                result.color = input.color;
                return result;
            }

            float stoneHash(float3 cell)
            {
                cell = frac(cell * 0.1031);
                cell += dot(cell, cell.yzx + 33.33);
                return frac((cell.x + cell.y) * cell.z);
            }

            float stoneNoise(float3 samplePosition)
            {
                float3 cell = floor(samplePosition);
                float3 blend = frac(samplePosition);
                blend = blend * blend * (3.0 - 2.0 * blend);
                float nearA = lerp(stoneHash(cell), stoneHash(cell + float3(1, 0, 0)), blend.x);
                float nearB = lerp(stoneHash(cell + float3(0, 1, 0)), stoneHash(cell + float3(1, 1, 0)), blend.x);
                float farA = lerp(stoneHash(cell + float3(0, 0, 1)), stoneHash(cell + float3(1, 0, 1)), blend.x);
                float farB = lerp(stoneHash(cell + float3(0, 1, 1)), stoneHash(cell + float3(1, 1, 1)), blend.x);
                return lerp(lerp(nearA, nearB, blend.y), lerp(farA, farB, blend.y), blend.z);
            }

            float3 StoneSurfaceNormal(float3 position, float3 normal, float height)
            {
                float3 alongX = ddx(position);
                float3 alongY = ddy(position);
                float3 tangentX = cross(alongY, normal);
                float3 tangentY = cross(normal, alongX);
                float det = dot(alongX, tangentX);
                float3 gradient = ddx(height) * tangentX + ddy(height) * tangentY;
                return normalize((abs(det) + 0.0000001) * normal - sign(det) * gradient);
            }

            fixed4 frag(Surface surface) : SV_Target
            {
                float3 position = surface.course;
                float3 normal = normalize(surface.normal);
                float3 footprint = fwidth(position);
                float pixelWidth = max(footprint.x, max(footprint.y, footprint.z));
                float mineral = stoneNoise(position * float3(0.82, 1.74, 0.72));
                float strata = stoneNoise(position * float3(0.72, 7.1, 1.48) + mineral * 1.3);
                float pores = stoneNoise(position * 12.5) - 0.5;
                float fineDetail = 1.0 - smoothstep(0.025, 0.10, pixelWidth);
                float weathering = 0.91 + mineral * 0.15 + (strata - 0.5) * 0.13 + pores * 0.11 * fineDetail;
                float horizontal = smoothstep(0.3, 0.94, normal.y);
                float settledDust = horizontal * smoothstep(0.46, 0.82, mineral);
                float wallContact = horizontal * smoothstep(2.85, 3.77, abs(position.x));
                float lowerWall = (1.0 - smoothstep(0.02, 0.74, position.y)) * (1.0 - horizontal);
                float contact = 1.0 - max(wallContact * 0.32, lowerWall * 0.20);
                float height = (mineral * 0.014 + strata * 0.007 + pores * 0.003) * fineDetail;
                float3 reliefNormal = StoneSurfaceNormal(position, normal, height);
                float3 albedo = surface.color.rgb;
                if (surface.relief.z > 0.5)
                {
                    float3 relief = tex2D(_Relief, surface.relief.xy).rgb;
                    albedo = lerp(albedo * 0.91, relief * float3(0.96, 1.02, 1.13), 0.86);
                }
                float3 color = albedo * GreedCorridorLight(position, reliefNormal) * (weathering * contact);
                color += float3(0.048, 0.037, 0.023) * settledDust;
                color += float3(0.34, 0.099, 0.031) * _TrapWarning;
                color += float3(0.036, 0.32, 0.29) * _TrapTelegraph;
                color = lerp(color, surface.color.rgb * 1.16, surface.color.a);
                return fixed4(GreedCorridorAir(color, surface.distance), 1.0);
            }
            ENDCG
        }
    }
}
