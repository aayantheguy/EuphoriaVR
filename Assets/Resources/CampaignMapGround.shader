Shader "Euphoria/CampaignMapGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _MapGroundKind ("Ground type",Float)=0 _MapGroundInkMode ("Ground ink mode",Float)=0 }
 SubShader {
 Tags { "Queue"="Geometry" "RenderType"="Opaque" }
 Pass {
 Tags { "LightMode"="ForwardBase" }
 Cull Off ZWrite On ZTest LEqual
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
 #include "UnityCG.cginc"
 #include "AutoLight.cginc"
 half _MapGroundKind,_MapGroundInkMode;float _CampaignFogStrength; sampler2D _MainTex; float4 _MainTex_ST,_Color,_CampaignAtmosphere,_CampaignHazeColor,_CampaignSunDirection;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 edge:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;float2 edge:TEXCOORD3;SHADOW_COORDS(4) UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);o.edge=v.edge;TRANSFER_SHADOW(o) return o;}
 fixed4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float3 n=i.normal*rsqrt(max(dot(i.normal,i.normal),.0001));float3 l=_CampaignSunDirection.xyz; l*=rsqrt(max(dot(l,l),.0001));float diffuse=.70+.30*saturate(dot(n,l));float3 detail=tex2D(_MainTex,i.uv).rgb;float3 broad=tex2D(_MainTex,i.world.xz*.037+float2(.31,.73)).rgb;float macro=lerp(.68,1.22,dot(broad,float3(.33,.34,.33)));float3 col=lerp(float3(1,1,1),detail,.92)*_Color.rgb*diffuse*macro;col*=lerp(float3(1,1,1),float3(.86,.79,.68),saturate(_MapGroundKind*.25)*(1-broad.r));float d=distance(_WorldSpaceCameraPos,i.world);float fog=smoothstep(0,1,saturate((d-_CampaignAtmosphere.x)*_CampaignAtmosphere.y))*min(.82,_CampaignFogStrength*.64);
 half cast=SHADOW_ATTENUATION(i);col*=lerp(half3(.52,.57,.68),half3(1,1,1),cast);
 float ink=0;
 if(_MapGroundInkMode>1.5){float2 p=i.uv;float edge=min(p.y,min(p.x-p.y*.5,1-p.x-p.y*.5));ink=(1-smoothstep(.015,.065,edge))*.98;}
 else if(_MapGroundInkMode>.5&&i.edge.y>.5){float edge=min(i.edge.x,1-i.edge.x);float aa=max(fwidth(edge),.0001);ink=(1-smoothstep(.004-aa,.004+aa,edge))*.94;}
 else {ink=smoothstep(.17,.42,1-n.y)*.30;}
 col=lerp(col,float3(.024,.017,.012),saturate(ink*(1-.55*smoothstep(30,100,d))));return float4(lerp(col,_CampaignHazeColor.rgb,fog),1);}
 ENDCG
 }
 }
 Fallback Off
}
