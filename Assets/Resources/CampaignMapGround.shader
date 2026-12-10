Shader "Euphoria/CampaignMapGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _SurfaceDetail ("Packed ground relief",2D)="gray"{} _GroundRelief ("Relief strength",Range(0,1))=0 _GroundBaseTex ("Road shoulder earth",2D)="white"{} _GroundBaseColor ("Road shoulder tint",Color)=(1,1,1,1) _MapGroundKind ("Ground type",Float)=0 _MapGroundInkMode ("Ground ink mode",Float)=0 }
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
 half _MapGroundKind,_MapGroundInkMode,_GroundRelief,_CampaignDetailQuality,_CampaignDofMask; sampler2D _MainTex,_SurfaceDetail,_GroundBaseTex; float4 _MainTex_ST,_Color,_GroundBaseColor,_CampaignSunDirection,_FrontierVisual;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 edge:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;float2 edge:TEXCOORD3;SHADOW_COORDS(4) UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);o.edge=v.edge;TRANSFER_SHADOW(o);return o;}
 fixed4 frag(v2f i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 float3 n=normalize(i.normal),l=normalize(_CampaignSunDirection.xyz+float3(.0001,0,0));
 float3 delta=_WorldSpaceCameraPos-i.world;float d=length(delta);
 bool vegetation=_MapGroundInkMode>1.5&&_MapGroundInkMode<2.5;
 bool road=_MapGroundInkMode>2.5;
 float2 uv=vegetation?i.uv:i.world.xz*.44;
 float softNear=_FrontierVisual.w<.5?12:(_FrontierVisual.w<1.5?18:22);
 float softFar=_FrontierVisual.w<.5?40:(_FrontierVisual.w<1.5?50:60);
 half distantSoft=smoothstep(softNear*softNear,softFar*softFar,dot(delta,delta));
 float mipScale=1+distantSoft*5;
 float2 dx=ddx(uv)*mipScale,dy=ddy(uv)*mipScale;
 half3 albedo=tex2Dgrad(_MainTex,uv,dx,dy).rgb;
 half3 broad=tex2D(_MainTex,i.world.xz*.043+float2(.31,.73)).rgb;
 half macro=lerp(.82,1.16,broad.r);
 half3 col=albedo*_Color.rgb;
 if(road){
    float edge=min(i.edge.x,1-i.edge.x);
    float irregular=(broad.r-.65)*.055;
    half shoulder=1-smoothstep(.018,.115,edge+irregular);
    half3 sand=tex2Dgrad(_GroundBaseTex,uv,dx,dy).rgb*_GroundBaseColor.rgb;
    col=lerp(col,sand,shoulder);
 }
 half reliefFade=(1-smoothstep(5,(_FrontierVisual.w<.5?12:(_FrontierVisual.w<1.5?19:25)),d))*_CampaignDetailQuality;
 half3 detailNormal=n;
 half gritHighlight=0;
 if(_GroundRelief>.001&&reliefFade>.002&&!vegetation){
    half4 packed=tex2Dgrad(_SurfaceDetail,uv,dx,dy);
    half2 slope=(packed.rg*2-1)*_GroundRelief*reliefFade;
    detailNormal=normalize(n+float3(slope.x,0,slope.y));
    gritHighlight=smoothstep(.30,.72,dot(detailNormal,normalize(l+delta/max(d,.01))))*(1-packed.b)*.12*reliefFade;
 }
 half illumination=.76+.24*saturate(dot(detailNormal,l));
 col*=illumination*macro*lerp(.60,1,SHADOW_ATTENUATION(i));
 col+=gritHighlight*half3(.80,.67,.40);
 col*=lerp(half3(1,1,1),half3(.94,.86,.73),saturate(_MapGroundKind*.23)*(1-broad.r));
 half ink=0;
 if(vegetation){float2 p=i.uv;float edge=min(p.y,min(p.x-p.y*.5,1-p.x-p.y*.5));ink=(1-smoothstep(.015,.065,edge))*.98;}
 else if(!road&&_MapGroundInkMode>.5&&i.edge.y>.5){float edge=min(i.edge.x,1-i.edge.x);float aa=max(fwidth(edge),.003);ink=(1-smoothstep(.008-aa,.045+aa,edge))*.13;}
 else if(!road){ink=smoothstep(.19,.48,1-n.y)*.24;}
 col=lerp(col,half3(.035,.025,.016),saturate(ink*(1-.55*smoothstep(30,100,d))*(1-distantSoft*.38)));
 half value=dot(col,half3(.299,.587,.114));
 half3 grade=col*lerp(half3(.96,.99,1.035),half3(1.055,1.02,.93),smoothstep(.22,.76,value));
 return half4(saturate(lerp(col,grade,_FrontierVisual.z)),1-saturate(_CampaignDofMask)*distantSoft);
 }
 ENDCG
 }
 }
 Fallback Off
}
