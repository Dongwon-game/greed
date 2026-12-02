Shader "Greed Last/Runner Cast Shadow"
{
    Properties
    {
        _GroundY ("Ground height", Float) = 0
        _LightSlope ("Shadow displacement per meter of height", Vector) = (0, 0, 0, 0)
        _ShadowCenter ("Projected shadow center", Vector) = (0, 0, 0, 0)
        _Opacity ("Opacity", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-30" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        CGINCLUDE
        #include "UnityCG.cginc"

        float _GroundY;
        float4 _LightSlope;
        float4 _ShadowCenter;
        float _Opacity;

        float4 ShadowPosition(float4 vertex, float scale)
        {
            float3 world = mul(unity_ObjectToWorld, vertex).xyz;
            float height = max(0.0, world.y - _GroundY);
            world.xz += height * _LightSlope.xz;
            world.xz = _ShadowCenter.xz + (world.xz - _ShadowCenter.xz) * scale;
            world.y = _GroundY + 0.007;
            return UnityWorldToClipPos(world);
        }
        ENDCG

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
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return ShadowPosition(vertex, 1.065);
            }
            fixed4 frag() : SV_Target
            {
                return fixed4(0.045, 0.035, 0.035, _Opacity * 0.36);
            }
            ENDCG
        }
        Pass
        {
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return ShadowPosition(vertex, 1.0);
            }
            fixed4 frag() : SV_Target
            {
                return fixed4(0.045, 0.035, 0.035, _Opacity * 0.59);
            }
            ENDCG
        }
    }
}
