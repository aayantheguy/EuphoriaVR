Shader "Euphoria/CampaignSky" {
 Properties { _Dusk ("Late afternoon",Range(0,1))=0 }
 SubShader {
  Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
  Cull Off ZWrite Off
  Pass {
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   float4 _CampaignSunDirection,_FrontierVisual;half _Dusk,_CampaignDofMask;
   struct appdata {float4 vertex:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.dir=v.vertex.xyz;return o;}
   half4 frag(v2f i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 dir=normalize(i.dir);half altitude=saturate(dir.y);
    half3 horizon=lerp(half3(.83,.79,.70),half3(.89,.66,.42),_Dusk);
    half3 zenith=lerp(half3(.26,.53,.78),half3(.19,.32,.49),_Dusk);
    half3 color=lerp(horizon,zenith,pow(altitude,.55));
    float3 sunDir=normalize(_CampaignSunDirection.xyz+float3(.0001,0,0));
    float sunDot=saturate(dot(dir,sunDir));
    half sun=smoothstep(.9992,.99972,sunDot);
    // Analytic bloom-like glow and animated rays in the sky, no screen copy or fog.
    half coreGlow=smoothstep(.994,.9998,sunDot)*.48;
    half wideGlow=smoothstep(.94,.998,sunDot)*.15;
    float3 tangent=normalize(cross(float3(0,0,1),sunDir)+float3(.0001,0,0));
    float3 bitangent=cross(sunDir,tangent);
    half rays=0;
    if(sunDot>.94&&_FrontierVisual.y>.001){
     float angle=atan2(dot(dir,bitangent),dot(dir,tangent));
     float drift=_Time.y*.075;
     half spokes=smoothstep(.76,.98,sin(angle*9+sin(angle*3+drift)*.45+drift));
     half fine=smoothstep(.91,.999,sin(angle*17-drift*.62));
     half radial=smoothstep(.94,.993,sunDot)*(1-smoothstep(.9987,.9998,sunDot));
     rays=(spokes*.12+fine*.04)*radial*(.88+.12*sin(_Time.y*.46));
    }
    half halo=(coreGlow+wideGlow+rays)*_FrontierVisual.y;
    half clouds=smoothstep(.62,.83,sin(dir.x*13+dir.z*7+sin(dir.z*17)*.8+_Time.y*.012)*.5+.5)*smoothstep(.12,.30,altitude)*(1-smoothstep(.45,.85,altitude));
    color=lerp(color,half3(.94,.89,.79),clouds*.18);color=lerp(color,half3(1,.81,.49),saturate(halo));color=lerp(color,half3(1,.97,.84),sun);
    color=lerp(half3(.56,.48,.40),color,smoothstep(-.12,.015,dir.y));return half4(saturate(color),1-saturate(_CampaignDofMask));
   }
   ENDCG
  }
 }
 Fallback Off
}
