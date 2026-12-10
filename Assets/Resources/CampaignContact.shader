Shader "Euphoria/CampaignContact" {
 Properties { _Color ("Contact shade",Color)=(.18,.12,.13,.45) _ContactStrength ("Local contact strength",Range(0,1))=0 }
 SubShader {
  Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
  Pass {
   ZWrite Off ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color; half _ContactStrength; float4 _CampaignAtmosphere; float4 _CampaignHazeColor;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;half2 uv:TEXCOORD0;float3 world:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;}
   fixed4 frag(v2f i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half2 p=i.uv*2-1;half edge=saturate(1-dot(p,p));edge*=edge;
    half fog=saturate((distance(_WorldSpaceCameraPos,i.world)-_CampaignAtmosphere.x)*_CampaignAtmosphere.y);
    return fixed4(_Color.rgb,_Color.a*edge*max(_ContactStrength,saturate(_CampaignAtmosphere.w*2.5))*(1-fog));
   }
   ENDCG
  }
 }
 Fallback Off
}
