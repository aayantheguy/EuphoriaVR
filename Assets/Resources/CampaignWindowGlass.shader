Shader "Euphoria/CampaignWindowGlass" {
 Properties { _Color ("Weathered glass tint",Color)=(.38,.48,.45,.20) }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha
   ZWrite Off Cull Back
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color;
   float4 _CampaignHazeColor,_CampaignAtmosphere;
   struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 normal:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);return o;}
   fixed4 frag(v2f i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 view=normalize(_WorldSpaceCameraPos-i.world);half edge=1-saturate(abs(dot(normalize(i.normal),view)));
    half shine=edge*edge;half rim=smoothstep(.60,.96,edge);half alpha=saturate(_Color.a+shine*.38+rim*.40);
    half3 tint=lerp(_Color.rgb,half3(.82,.76,.58),shine*.65);tint=lerp(tint,half3(.018,.014,.012),rim);
    float dist=distance(_WorldSpaceCameraPos,i.world);
    half fog=saturate((dist-_CampaignAtmosphere.x)*_CampaignAtmosphere.y);
    return fixed4(lerp(tint,_CampaignHazeColor.rgb,fog),alpha);
   }
   ENDCG
  }
 }
 Fallback Off
}
