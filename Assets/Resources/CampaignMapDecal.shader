Shader "Euphoria/CampaignMapDecal" {
 SubShader {
  Tags {"Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True"}
  Pass {
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   float4 _CampaignAtmosphere,_CampaignHazeColor;float _CampaignFogStrength;
   struct a {float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;fixed4 tint:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
   v vert(a i){v o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_OUTPUT(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(i.vertex);o.world=mul(unity_ObjectToWorld,i.vertex).xyz;o.uv=i.uv;o.tint=i.color;return o;}
   fixed4 frag(v i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 p=(i.uv-.5)*2;float edge=1-smoothstep(.25,1,dot(p,p));
    float wear=.72+.28*sin(i.world.x*87+i.world.z*131)*sin(i.world.z*61-i.world.x*33);
    float d=distance(_WorldSpaceCameraPos,i.world);float fade=1-smoothstep(13,27,d);
    float fog=smoothstep(0,1,saturate((d-_CampaignAtmosphere.x)*_CampaignAtmosphere.y))*min(.82,_CampaignFogStrength*.64);
    return fixed4(lerp(i.tint.rgb,_CampaignHazeColor.rgb,fog),i.tint.a*edge*wear*fade);
   }
   ENDCG
  }
 }
 Fallback Off
}
