Shader "Euphoria/CampaignAtmosphericBeam" {
 SubShader {
  Tags {"Queue"="Transparent-5" "RenderType"="Transparent"}
  Pass {
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha One
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   float4 _FrontierVisual;half _StrikeFocus;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
   half4 frag(v2f i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half edge=smoothstep(0,.18,i.uv.x)*(1-smoothstep(.78,1,i.uv.x))*pow(saturate(1-abs(i.uv.y*2-1)),2);
    half nearFade=smoothstep(.45,1.5,distance(_WorldSpaceCameraPos,i.world));
    half fade=edge*nearFade*_FrontierVisual.y*(1-_StrikeFocus*.8)*.105;
    return half4(.95,.70,.35,fade);
   }
   ENDCG
  }
 }
 Fallback Off
}
