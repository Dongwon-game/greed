Shader "Greed Last/Runner Cast Shadow"
{
    Properties
    {
        _GroundY ("Ground height", Float) = 0
        _LightSlope ("Shadow displacement per meter of height", Vector) = (0, 0, 0, 0)
        _Opacity ("Opacity", Range(0, 1)) = 0.82
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Stencil
            {
                Ref 32
                ReadMask 32
                WriteMask 32
                Comp NotEqual
                Pass Replace
            }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _GroundY;
            float4 _LightSlope;
            float _Opacity;

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                float3 world = mul(unity_ObjectToWorld, vertex).xyz;
                world.xz += max(0.0, world.y - _GroundY) * _LightSlope.xz;
                world.y = _GroundY + 0.007;
                return UnityWorldToClipPos(world);
            }

            fixed4 frag() : SV_Target
            {
                return fixed4(0.30, 0.12, 0.28, _Opacity);
            }
            ENDCG
        }
    }
}
