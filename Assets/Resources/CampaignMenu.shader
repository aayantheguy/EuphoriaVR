Shader "Euphoria/CampaignMenu" {
 Properties { _Color ("Tint", Color)=(.055,.048,.043,1) _Cinematic ("Frontier illustration", Float)=0 _Style ("Element style",Float)=0 _Highlight ("Focus",Range(0,1))=0 }
 SubShader {
  Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color; half _Cinematic,_Style,_Highlight;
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
    if(_Style>4.5){
     float r=length(p);float disk=1-smoothstep(.91,.97,r);float rings=smoothstep(.67,.70,r)-smoothstep(.75,.78,r);float inner=smoothstep(.51,.54,r)-smoothstep(.57,.60,r);
     return fixed4(_Color.rgb*(.84+grain*.14)+float3(.30,.19,.075)*(rings+inner),_Color.a*disk);
    }
    if(_Style>3.5){float paperGrain=hash(floor(uv*250))-.5;float border=smoothstep(.92,.95,edge)-smoothstep(.965,.985,edge);float fibers=sin(uv.y*780+sin(uv.x*91))*.013;
     return fixed4(_Color.rgb*(1-.16*edge*edge+paperGrain*.09+fibers)-border*float3(.17,.11,.06),_Color.a);}
    if(_Style>2.5){float3 c=_Color.rgb*(.96+grain*.11);float slash=1-smoothstep(.055,.095,uv.x+.035*sin(uv.y*31));c+=float3(.22,.09,.035)*slash*(.35+_Highlight*.65);
     return fixed4(c,_Color.a*(1-smoothstep(.985,1,edge)));}
    if(_Cinematic<.5){float3 color=_Color.rgb*(1.02-.12*edge*edge+grain*.035);if(_Style>.5&&_Style<1.5){float edgeLine=smoothstep(.965,.99,edge);color+=float3(.31,.21,.10)*edgeLine*(.23+_Highlight*.65);float scan=exp(-pow((uv.x-.5)*3.3,2))*.025*_Highlight;color+=scan;}return fixed4(color,_Color.a);}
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
