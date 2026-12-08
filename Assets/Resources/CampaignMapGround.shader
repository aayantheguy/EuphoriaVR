Shader "Euphoria/CampaignMapGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _MapGroundKind ("Ground type",Float)=0 }
 SubShader {
 Tags { "Queue"="Geometry" "RenderType"="Opaque" }
 Pass {
 Cull Off ZWrite On ZTest LEqual
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 half _MapGroundKind; sampler2D _MainTex; float4 _MainTex_ST,_Color,_CampaignAtmosphere,_CampaignHazeColor,_CampaignSunDirection;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);return o;}
 fixed4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 n=i.normal*rsqrt(max(dot(i.normal,i.normal),.0001));float3 l=_CampaignSunDirection.xyz; l*=rsqrt(max(dot(l,l),.0001));float diffuse=.70+.30*saturate(dot(n,l));float3 detail=tex2D(_MainTex,i.uv).rgb;float3 broad=tex2D(_MainTex,i.world.xz*.037+float2(.31,.73)).rgb;float macro=lerp(.68,1.22,dot(broad,float3(.33,.34,.33)));float3 col=lerp(float3(1,1,1),detail,.92)*_Color.rgb*diffuse*macro;col*=lerp(float3(1,1,1),float3(.86,.79,.68),saturate(_MapGroundKind*.25)*(1-broad.r));float fog=saturate((distance(_WorldSpaceCameraPos,i.world)-_CampaignAtmosphere.x)*_CampaignAtmosphere.y);return float4(lerp(col,_CampaignHazeColor.rgb,fog*.84),1);}
 ENDCG
 }
 }
 Fallback Off
}
