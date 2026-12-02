Shader "Greed Last/Run Corridor Stone"
{
    Properties
    {
        [NoScaleOffset] _Relief ("Carved sandstone", 2D) = "white" {}
        [NoScaleOffset] _StoneSurface ("Sandstone surface", 2D) = "gray" {}
        [NoScaleOffset] _PavingSurface ("Rose sandstone paving", 2D) = "gray" {}
        [NoScaleOffset] _BronzeSurface ("Weathered bronze", 2D) = "gray" {}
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
            sampler2D _StoneSurface;
            sampler2D _PavingSurface;
            sampler2D _BronzeSurface;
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
                float3 view : TEXCOORD4;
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
                result.view = ObjSpaceViewDir(input.position);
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
                float emissive = step(0.75, surface.color.a);
                float metal = step(0.25, surface.color.a) * (1.0 - emissive);
                float honed = step(0.64, surface.color.a) * (1.0 - emissive);
                float3 footprint = fwidth(position);
                float pixelWidth = max(footprint.x, max(footprint.y, footprint.z));
                float mineral = stoneNoise(position * float3(0.82, 1.74, 0.72));
                float strata = stoneNoise(position * float3(0.72, 7.1, 1.48) + mineral * 1.3);
                float pores = stoneNoise(position * 12.5) - 0.5;
                float fineDetail = 1.0 - smoothstep(0.025, 0.10, pixelWidth);
                float weathering = 0.84 + mineral * 0.22 + (strata - 0.5) * 0.18 + pores * 0.11 * fineDetail;
                float horizontal = smoothstep(0.3, 0.94, normal.y);
                float settledDust = horizontal * smoothstep(0.46, 0.82, mineral);
                float wallContact = horizontal * smoothstep(2.85, 3.77, abs(position.x));
                float lowerWall = (1.0 - smoothstep(0.02, 0.74, position.y)) * (1.0 - horizontal);
                float contact = 1.0 - max(wallContact * 0.49, lowerWall * 0.25);
                float3 projection = abs(normal);
                projection *= projection;
                projection *= projection;
                projection /= max(0.001, dot(projection, float3(1.0, 1.0, 1.0)));
                float3 tex = position * 0.55;
                float3 stone = tex2D(_StoneSurface, tex.yz).rgb * projection.x
                    + tex2D(_StoneSurface, tex.xz).rgb * projection.y
                    + tex2D(_StoneSurface, tex.xy).rgb * projection.z;
                float floorSurface = horizontal * (1.0 - smoothstep(0.04, 0.20, abs(position.y))) * (1.0 - metal);
                float3 paving = tex2D(_PavingSurface, position.xz * 0.73).rgb;
                float3 bronze = tex2D(_BronzeSurface, position.xy * float2(0.48, 1.22) + position.z * float2(0.11, 0.18)).rgb;
                float surfaceGrain = lerp(stone.g, paving.g, floorSurface);
                float materialGrain = lerp(surfaceGrain, bronze.g, metal);
                float height = (mineral * 0.019 + strata * 0.010 + pores * 0.004) * fineDetail;
                height += (materialGrain - 0.5) * lerp(0.040, 0.009, metal) * fineDetail;
                height *= lerp(1.0, 0.17, metal);
                float3 reliefNormal = StoneSurfaceNormal(position, normal, height);
                float3 albedo = surface.color.rgb * lerp(0.65 + surfaceGrain * 0.81, 0.72 + bronze * 0.58, metal);
                albedo = lerp(albedo, albedo * lerp(float3(0.97, 0.90, 0.84), paving * 1.50, 0.23), floorSurface * 0.65);
                albedo = lerp(albedo, surface.color.rgb * 0.97, honed);
                if (surface.relief.z > 0.5)
                {
                    float3 relief = tex2D(_Relief, surface.relief.xy).rgb;
                    albedo = lerp(albedo * 0.91, relief * float3(1.03, 0.99, 0.94), 0.85);
                    reliefNormal = StoneSurfaceNormal(position, reliefNormal, relief.g * 0.043 * fineDetail);
                }
                float3 color = albedo * GreedCorridorLight(position, reliefNormal)
                    * lerp(weathering * contact, 0.93 + pores * 0.13, metal);
                if (metal > 0.5)
                {
                    float3 view = normalize(surface.view);
                    float side = position.x < 0.0 ? -1.0 : 1.0;
                    float lampZ = round((position.z - 1.0) * 0.25) * 4.0 + 1.0;
                    float3 lamp = float3(side * 3.0, 2.96, lampZ) - position;
                    float3 halfLamp = normalize(normalize(lamp) + view);
                    float polish = saturate(bronze.r * 1.85 + strata * 0.14);
                    float gloss = pow(saturate(dot(reliefNormal, halfLamp)), lerp(13.0, 52.0, polish)) / (1.0 + dot(lamp, lamp) * 0.10);
                    float staticBounce = pow(saturate(dot(reliefNormal, normalize(view + float3(0.36, 0.70, -0.56)))),
                        lerp(15.0, 30.0, honed));
                    float rim = pow(1.0 - saturate(dot(reliefNormal, view)), 4.0);
                    color += float3(0.86, 0.56, 0.28) * gloss * GreedGalleryTorch(lampZ, side)
                        + float3(0.20, 0.17, 0.13) * (rim + staticBounce * (0.40 + polish * 0.55));
                    color += honed * float3(0.52, 0.40, 0.26) * (0.22 + 0.56 * rim + 0.55 * gloss);
                }
                color += float3(0.048, 0.037, 0.023) * settledDust * (1.0 - metal);
                color += float3(0.34, 0.099, 0.031) * _TrapWarning;
                color += float3(0.036, 0.32, 0.29) * _TrapTelegraph;
                color = GreedCorridorAir(color, surface.distance);
                float shaft = GreedShaftFog(position, surface.view);
                color = lerp(color, float3(0.64, 0.73, 0.79), shaft * 0.67);
                return fixed4(lerp(color, surface.color.rgb * 1.19, emissive), 1.0);
            }
            ENDCG
        }
    }
}
