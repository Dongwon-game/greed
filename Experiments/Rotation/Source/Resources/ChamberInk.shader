Shader "GreedLab/Ink" {
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct V { float4 vertex:POSITION; float4 color:COLOR; };
   struct I { float4 vertex:SV_POSITION; float4 col:COLOR; };
   I vert(V v) {
     I o;
     o.vertex = UnityObjectToClipPos(v.vertex);
     float depth = -UnityObjectToViewPos(v.vertex).z;
     float haze = v.color.a == 0 ? 0 : smoothstep(12,46,depth)*.77;
     o.col = float4(lerp(v.color.rgb, float3(.78,.25,.48), haze),1);
     return o;
   }
   fixed4 frag(I i):SV_Target {return i.col;}
   ENDCG
  }
 }
}
