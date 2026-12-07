Shader "Euphoria/CampaignDialogue" {
 Properties { _Color ("Tint", Color)=(1,1,1,1) _MainTex ("Paper or font atlas",2D)="white"{} _DialogueOpacity ("Opacity",Range(0,1))=1 _Rounded ("Rounded bubble",Float)=0 _ZTest ("Depth test",Float)=4 }
 SubShader {
  Tags { "Queue"="Transparent+200" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off ZTest [_ZTest] Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   sampler2D _MainTex; fixed4 _Color; half _DialogueOpacity,_Rounded;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
   fixed4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);fixed4 c=_Color*i.color;c.a*=tex2D(_MainTex,i.uv).a*_DialogueOpacity;float2 q=max(abs(i.uv-.5)-float2(.465,.37),0)/float2(.035,.13);c.a*=lerp(1,1-smoothstep(.88,1.03,length(q)),_Rounded);return c;}
   ENDCG
  }
 }
 Fallback Off
}
