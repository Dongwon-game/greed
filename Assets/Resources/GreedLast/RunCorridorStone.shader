Shader "Greed Last/Run Corridor Stone"
{
    Properties
    {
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

            float _TrapWarning;
            float _TrapTelegraph;
            struct Vertex
            {
                float4 position : POSITION;
                half3 normal : NORMAL;
                fixed4 color : COLOR;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                half3 normal : TEXCOORD0;
                float distance : TEXCOORD1;
                fixed4 color : COLOR;
            };

            Surface vert(Vertex input)
            {
                Surface result;
                result.position = UnityObjectToClipPos(input.position);
                result.normal = input.normal;
                result.distance = -UnityObjectToViewPos(input.position).z;
                result.color = input.color;
                return result;
            }

            fixed4 frag(Surface surface) : SV_Target
            {
                // Baked colors are the principal shapes. The facing band only divides large side faces.
                half3 light = half3(-0.43, 0.84, -0.33);
                half facing = dot(normalize(surface.normal), light);
                half edge = step(0.64, surface.color.a);
                half3 shadow = half3(0.78, 0.66, 0.81);
                half3 color = surface.color.rgb * lerp(shadow, 1.0, smoothstep(-0.22, 0.15, facing));
                color = lerp(color, surface.color.rgb, edge);
                half telegraph = max(_TrapWarning * 0.64, _TrapTelegraph);
                color = lerp(color, half3(1.0, 0.32, 0.15), telegraph);
                half distanceFade = smoothstep(19.0, 58.0, surface.distance) * 0.74;
                color = lerp(color, half3(0.46, 0.18, 0.38), distanceFade * (1.0 - telegraph));
                // Sky and graphic emblems use the palette directly.
                color = lerp(color, surface.color.rgb, step(0.88, surface.color.a));

                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }
}
