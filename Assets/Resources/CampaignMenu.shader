Shader "Euphoria/CampaignMenu" {
 Properties { _Color ("Tint", Color)=(.055,.048,.043,1) _Cinematic ("Frontier panorama", Float)=0 }
 SubShader {
  Tags { "Queue"="Geometry+20" "RenderType"="Opaque" }
  Pass {
   Cull Off ZWrite On
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color; half _Cinematic;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;half2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float ridge(float x,float f){return sin(x*f)*.045+sin(x*f*2.17+1.2)*.024+sin(x*f*.51+2.0)*.066;}
   fixed4 frag(v2f i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 uv=i.uv,p=uv*2-1;
    float edge=saturate(max(abs(p.x),abs(p.y)));
    float grain=hash(floor(uv*410))-.5;
    if(_Cinematic<.5)return fixed4(_Color.rgb*(1.02-.12*edge*edge+grain*.025),1);
    float t=_Time.y;
    float x=uv.x+sin(t*.045)*.017;
    float3 sky=lerp(float3(.72,.35,.17),float3(.10,.14,.19),smoothstep(.15,1,uv.y));
    float2 sunDelta=(uv-float2(.66,.68))*float2(.78,1);
    float sun=1-smoothstep(.115,.119,length(sunDelta));
    sky+=float3(.23,.10,.025)*(1-smoothstep(.10,.41,length(sunDelta)));
    sky=lerp(sky,float3(.98,.68,.35),sun);
    float farR=.45+ridge(x+.2,12),midR=.32+ridge(x+1.6,19),nearR=.17+ridge(x+.5,10);
    sky=lerp(sky,float3(.37,.22,.17),1-smoothstep(farR-.003,farR+.003,uv.y));
    sky=lerp(sky,float3(.22,.15,.13),1-smoothstep(midR-.003,midR+.003,uv.y));
    sky=lerp(sky,float3(.075,.064,.056),1-smoothstep(nearR-.003,nearR+.003,uv.y));
    float2 dustUV=uv*float2(23,19)+float2(t*.13,-t*.035);
    float2 cell=floor(dustUV);float2 loc=frac(dustUV)-float2(hash(cell),hash(cell+7));
    float dust=(1-smoothstep(.012,.064,length(loc)))*hash(cell+17)*.32;
    sky+=float3(.96,.70,.40)*dust;
    sky*=1-.32*saturate(dot(p,p)*.53);sky+=grain*.024;
    sky=lerp(sky,float3(.045,.039,.034),1-smoothstep(.03,.23,uv.y));
    return fixed4(saturate(sky),1);
   }
   ENDCG
  }
 }
 Fallback Off
}
