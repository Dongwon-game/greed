Shader "Greed Last/Run Corridor Fire"
{
    Properties
    {
        [PerRendererData] _CorridorStart ("Corridor start distance", Float) = 0
        _FireTravel ("Run distance", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend One One
            ColorMask RGB

            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _FireTravel;
            float _CorridorStart;

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Surface
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float phase : TEXCOORD1;
                float depth : TEXCOORD2;
            };

            Surface vert(Vertex input)
            {
                Surface result;
                result.position = UnityObjectToClipPos(input.position);
                result.uv = input.uv;
                result.phase = _FireTravel * 3.1 + (_CorridorStart + input.position.z) * 1.14
                    + sign(input.position.x) * 1.8;
                result.depth = -UnityObjectToViewPos(input.position).z;
                return result;
            }

            float Flame(float2 p, float width, float height, float drift)
            {
                float rise = saturate(p.y / height);
                float taper = width * sqrt(rise) * (1.0 - rise) + 0.005;
                float edge = abs(p.x - drift * rise * rise) - taper;
                float softness = max(0.014, fwidth(edge));
                float tip = smoothstep(0.012, 0.085, p.y) * (1.0 - smoothstep(height - 0.065, height, p.y));
                return (1.0 - smoothstep(-softness, softness, edge)) * tip;
            }

            half4 frag(Surface surface) : SV_Target
            {
                float2 p = surface.uv - float2(0.5, 0.263);
                float flicker = sin(surface.phase + p.y * 18.0);
                float drift = 0.05 * flicker + 0.03 * sin(surface.phase * 1.7 - p.y * 11.0);
                float outer = Flame(p, 0.29, 0.50 + 0.04 * flicker, drift);
                float inner = Flame(p, 0.20, 0.34 + 0.025 * flicker, drift * 0.5);
                float2 halo = (p - float2(0.0, 0.18)) * float2(2.0, 2.3);
                float glow = saturate(1.0 - dot(halo, halo) * 1.22);
                float3 color = float3(0.74, 0.23, 0.044) * outer
                    + float3(0.37, 0.44, 0.24) * inner
                    + float3(0.15, 0.056, 0.012) * glow * glow;
                float clarity = 1.0 - smoothstep(12.0, 43.0, surface.depth);
                return half4(color * clarity, 0.0);
            }
            ENDCG
        }
    }
}
