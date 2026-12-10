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
 // Two mip-filtered samples, shared across the archived sand and the flat collision floor.
 fixed4 frag(v2f i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 n=i.normal*rsqrt(max(dot(i.normal,i.normal),.0001));
     float3 l=_CampaignSunDirection.xyz;l*=rsqrt(max(dot(l,l),.0001));
     float diffuse=.70+.30*saturate(dot(n,l));
     float2 sandUV=float2(dot(i.world.xz,float2(.94,.342)),dot(i.world.xz,float2(-.342,.94)))*.83;
     float3 detail=tex2D(_MainTex,lerp(i.uv,sandUV,_ClassicCampSand)).rgb;
     float3 broad=tex2D(_MainTex,i.world.xz*lerp(.037,.085,_ClassicCampSand)+float2(.31,.73)).rgb;
     float macro=lerp(.84,1.13,dot(broad,float3(.33,.34,.33)));
     float3 earth=lerp(float3(1,1,1),detail,.84)*_Color.rgb*diffuse*macro;
     // Golden ochre in packed sand, warm pale gold on raised-looking grains.
     float grain=saturate(dot(detail,float3(.333,.334,.333)));
     float patch=saturate(dot(broad,float3(.333,.334,.333)));
     float grit=smoothstep(.40,.88,grain);
     float weather=smoothstep(.35,.91,patch);
     float3 sandTint=lerp(float3(.82,.65,.43),float3(1.0,.96,.78),weather);
     float3 sand=_Color.rgb*sandTint*lerp(.87,1.13,grit);
     return float4(lerp(earth,sand,_ClassicCampSand),1);
 }
 ENDCG
 }
 }
 Fallback Off
}
