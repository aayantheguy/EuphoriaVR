Shader "Euphoria/Surface" {
 Properties { _Color ("Color", Color) = (1,1,1,1) _BloodEnabled ("Surface stain", Float) = 0 }
 SubShader {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Cull Off
   CGPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color; float _BloodEnabled;
   struct appdata { float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; float2 injury:TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v2f { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; fixed4 color:COLOR; float2 injury:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
   v2f vert(appdata v) { v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); o.pos=UnityObjectToClipPos(v.vertex);o.normal=UnityObjectToWorldNormal(v.normal);o.color=v.color;o.injury=v.injury;return o; }
   fixed4 frag(v2f i):SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float shade=.78+.22*saturate(dot(normalize(i.normal),normalize(float3(.35,.85,.4))));float stain=saturate(i.color.a*_BloodEnabled);float coverage=smoothstep(.025,.78,stain);fixed3 fluid=lerp(fixed3(.56,.065,.055),fixed3(.30,.015,.025),stain);float skin=smoothstep(.04,.20,_Color.r-_Color.b)*smoothstep(.22,.58,_Color.r);fixed3 baseColor=lerp(_Color.rgb,_Color.rgb*fixed3(.58,.43,.64),saturate(i.injury.x*_BloodEnabled*skin)*.70);fluid=lerp(fixed3(.19,.035,.027),fluid,saturate(i.injury.y*_BloodEnabled));fixed3 col=lerp(baseColor,fluid,coverage);return fixed4(col*shade,1); }
   ENDCG
  }
 }
 Fallback Off
}
