Shader "Euphoria/CampaignGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _ClassicCampSand ("Bright golden camp sand",Range(0,1))=0 }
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
 float _CampaignFogStrength,_ClassicCampSand;sampler2D _MainTex; float4 _MainTex_ST,_Color,_CampaignAtmosphere,_CampaignHazeColor,_CampaignSunDirection;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);return o;}
 fixed4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 n=i.normal*rsqrt(max(dot(i.normal,i.normal),.0001));float3 l=_CampaignSunDirection.xyz; l*=rsqrt(max(dot(l,l),.0001));float diffuse=.70+.30*saturate(dot(n,l));float2 sandUV=lerp(i.uv,i.world.xz*.42,_ClassicCampSand);float3 detail=tex2D(_MainTex,sandUV).rgb;float3 broad=tex2D(_MainTex,i.world.xz*.037+float2(.31,.73)).rgb;float macro=lerp(.84,1.13,dot(broad,float3(.33,.34,.33)));float3 col=lerp(float3(1,1,1),detail,lerp(.84,.28,_ClassicCampSand))*_Color.rgb*lerp(diffuse,.98,_ClassicCampSand)*lerp(macro,lerp(.96,1.04,saturate(macro)),_ClassicCampSand);return float4(col,1);}
 ENDCG
 }
 }
 Fallback Off
}
