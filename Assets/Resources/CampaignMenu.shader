Shader "Euphoria/CampaignMenu" {
 Properties { _Color ("Printed tint", Color)=(.12,.07,.045,1) }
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
   fixed4 _Color;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;half2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   fixed4 frag(v2f i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half2 p=i.uv*2-1;
    half edge=saturate(max(abs(p.x),abs(p.y)));
    half grain=frac(sin(dot(i.uv*512,half2(12.9898,78.233)))*43758.5453);
    half tone=1.025-.15*edge*edge+(grain-.5)*.025;
    return fixed4(_Color.rgb*tone,1);
   }
   ENDCG
  }
 }
 Fallback Off
}
