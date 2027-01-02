Shader "Hidden/GreedLab/PapyrusPress"
{
 Properties { _MainTex ("Plate",2D)="white"{} }
 SubShader
 {
  Pass
  {
   ZTest Always Cull Off ZWrite Off
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float4 _MainTex_TexelSize;
   float grain(float2 p)
   {
       float3 u=frac(p.xyx*float3(.1031,.11369,.13787));
       u+=dot(u,u.yzx+19.19);
       return frac((u.x+u.y)*u.z);
   }
   float lum(float2 p){return dot(tex2D(_MainTex,p).rgb,float3(.30,.59,.11));}
   fixed4 frag(v2f_img input):SV_Target
   {
       float2 uv=input.uv;
       float2 texel=abs(_MainTex_TexelSize.xy);
       float2 pos=floor(uv/texel);
       float n=grain(pos);
       float fibre=grain(floor(pos/float2(2,24)))+grain(floor(pos/float2(19,1)))-1;
       float2 stepUV=texel*clamp(1.35/720/texel.y,.93,2.9)*(.8+n*.4);
       float3 c=tex2D(_MainTex,uv).rgb;
       float l=dot(c,float3(.30,.59,.11));
       float a=lum(uv+stepUV*float2(1,0)), b=lum(uv-stepUV*float2(1,0));
       float d=lum(uv+stepUV*float2(0,1)), e=lum(uv-stepUV*float2(0,1));
       float keyline=smoothstep(.115,.46,l-min(min(a,b),min(d,e)));
       float under=smoothstep(.12,.42,max(max(a,b),max(d,e))-l);
       float3 paper=float3(1,.86,.67);
       c=lerp(c,float3(.088,.046,.034),saturate(keyline*.64+under*.48)*(.91+.16*n));
       float wear=smoothstep(1.02,1.14,n+fibre*.19);
       c=lerp(c,paper,wear*.35);
       c+=((n-.5)*.076+fibre*.039)*float3(1,.96,.85);
       return fixed4(saturate(c),1);
   }
   ENDCG
  }
 }
}
