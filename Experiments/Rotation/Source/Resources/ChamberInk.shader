Shader "GreedLab/Ink" {
 Properties {
    _Horizon("Papyrus horizon",2D)="white"{}
    _Relief("Temple relief",2D)="white"{}
 }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _Horizon, _Relief;
   struct V { float4 vertex:POSITION; float4 color:COLOR; float3 uv:TEXCOORD0; };
   struct I { float4 vertex:SV_POSITION; float4 col:COLOR; float3 uv:TEXCOORD0; float4 local:TEXCOORD1; };
   I vert(V v) {
     I o;
     o.vertex = UnityObjectToClipPos(v.vertex);
     o.local=float4(v.vertex.xyz,-UnityObjectToViewPos(v.vertex).z);
     o.col=v.color;
     o.uv=v.uv;
     return o;
   }
   float mottling(float2 pos)
   {
      float2 f=frac(pos);
      float2 idx=floor(pos);
      f=f*f*(3-2*f);
      float4 h=frac(float4(0, .1031, .13787, .24097)+dot(idx,float2(.1031,.13787)));
      h=frac(97.73*h*(h+13.31));
      return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
   }
   fixed4 frag(I i):SV_Target {
      const float3 dust=float3(.975,.838,.677);
      if(i.uv.z>.5 && i.uv.z<1.5)
      {
         float2 uv=float2(i.local.x/35+.5,(i.local.y+.7)/24.5);
         float fade=smoothstep(.40,.5,abs(uv.x-.5));
         float3 sky=tex2D(_Horizon,uv).rgb;
         return fixed4(lerp(sky,dust,fade),1);
      }
      float3 c=i.col.rgb;
      if(i.uv.z>1.5)c=tex2D(_Relief,i.uv.xy).rgb;
      float2 stone=i.local.xy+float2(.33,1)*i.local.z;
      float patchiness=mottling(stone*float2(5.4,2.5));
      float detail=mottling(stone*float2(89,45)+patchiness);
      float wear=smoothstep(.82,1.08,detail*.73+patchiness*.47);
      c+=(patchiness-.5)*.058+(detail-.5)*.064;
      c=lerp(c,dust,wear*.54);
      float haze=i.col.a==0?0:smoothstep(5,30,i.local.w)*.96;
      return fixed4(lerp(c,dust,haze),1);
   }
   ENDCG
  }
 }
}
