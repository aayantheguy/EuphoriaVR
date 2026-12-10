Shader "Hidden/Euphoria/CampaignDistanceBlur" {
 Properties { _MainTex ("Opaque color and distance mask",2D)="white"{} }
 SubShader {
  Cull Off ZWrite Off ZTest Always
  Pass {
   CGPROGRAM
   #pragma target 3.5
   #pragma vertex vert_img
   #pragma fragment frag
   #pragma multi_compile_local __ EUPHORIA_DOF_ARRAY
   #include "UnityCG.cginc"
   #if defined(EUPHORIA_DOF_ARRAY)
    UNITY_DECLARE_TEX2DARRAY(_MainTex);
   #else
    sampler2D _MainTex;
   #endif
   float4 _MainTex_TexelSize;
   float _EyeSlice;
   half4 readColor(float2 uv){
    uv=clamp(uv,abs(_MainTex_TexelSize.xy)*.5,1-abs(_MainTex_TexelSize.xy)*.5);
    #if defined(EUPHORIA_DOF_ARRAY)
     return UNITY_SAMPLE_TEX2DARRAY(_MainTex,float3(uv,_EyeSlice));
    #else
     return tex2D(_MainTex,uv);
    #endif
   }
   void gather(float2 uv,inout half3 sum,inout half total){
    half4 tap=readColor(uv);
    // Do not pull sharp foreground hands/actors into a distant surface.
    half weight=smoothstep(.02,.35,1-tap.a);
    sum+=tap.rgb*weight;total+=weight;
   }
   half4 frag(v2f_img i):SV_Target{
    half4 center=readColor(i.uv);
    half blur=saturate(1-center.a);
    if(blur<.012)return half4(center.rgb,1);
    // Radius grows with depth. At full strength about 7–10 pixels on Quest eye targets.
    float2 radius=abs(_MainTex_TexelSize.xy)*clamp(_MainTex_TexelSize.w*.0045,4,10)*blur;
    half3 sum=center.rgb*2;half weight=2;
    gather(i.uv+float2(radius.x,0),sum,weight);
    gather(i.uv-float2(radius.x,0),sum,weight);
    gather(i.uv+float2(0,radius.y),sum,weight);
    gather(i.uv-float2(0,radius.y),sum,weight);
    gather(i.uv+radius*.7071,sum,weight);
    gather(i.uv-radius*.7071,sum,weight);
    gather(i.uv+float2(radius.x,-radius.y)*.7071,sum,weight);
    gather(i.uv+float2(-radius.x,radius.y)*.7071,sum,weight);
    return half4(lerp(center.rgb,sum/max(weight,.001),smoothstep(.02,.8,blur)),1);
   }
   ENDCG
  }
 }
 Fallback Off
}
