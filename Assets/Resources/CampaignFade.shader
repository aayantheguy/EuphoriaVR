Shader "Euphoria/CampaignFade" {
 Properties { _Alpha ("Fade", Range(0,1)) = 0 _InkMotion ("Ink edge",Float)=1 }
 SubShader {
  Tags { "Queue"="Transparent+100" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   struct appdata { float4 vertex:POSITION;float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v2f { float4 pos:SV_POSITION;float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
   float _Alpha,_InkMotion;
   v2f vert(appdata v) { v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o; }
   fixed4 frag(v2f i):SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float n=sin(i.uv.x*29+sin(i.uv.y*25)*1.8)*.5+.5;float ridge=smoothstep(.0,.95,_Alpha+n*.16-.08);float alpha=lerp(_Alpha,lerp(_Alpha,ridge,sin(_Alpha*UNITY_PI)*.45),_InkMotion);return fixed4(0,0,0,alpha); }
   ENDCG
  }
 }
}
