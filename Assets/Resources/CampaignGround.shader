Shader "Euphoria/CampaignGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _ClassicCampSand ("Pale coastal sand",Range(0,1))=0 _SurfaceDetail ("Packed tangent normal XY",2D)="gray"{} _GroundRelief ("Sand relief",Range(0,1))=0 }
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
 #include "UnityCG.cginc"
 #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
 #include "AutoLight.cginc"
 float _CampaignFogStrength,_ClassicCampSand,_GroundRelief,_CampaignDetailQuality;sampler2D _MainTex,_SurfaceDetail; float4 _MainTex_ST,_Color,_CampaignAtmosphere,_CampaignHazeColor,_CampaignSunDirection;
 struct appdata {float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2;SHADOW_COORDS(3) UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.normal=UnityObjectToWorldNormal(v.normal);TRANSFER_SHADOW(o);return o;}
 // Shared world-space material across the beach and collision floor; one optional packed normal sample.
 fixed4 frag(v2f i):SV_Target{
     UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
     float3 n=i.normal*rsqrt(max(dot(i.normal,i.normal),.0001));
     float3 l=_CampaignSunDirection.xyz;l*=rsqrt(max(dot(l,l),.0001));
     float diffuse=.70+.30*saturate(dot(n,l));
     float2 sandUV=float2(dot(i.world.xz,float2(.94,.342)),dot(i.world.xz,float2(-.342,.94)))*.83;
     float2 uv=lerp(i.uv,sandUV,_ClassicCampSand);
     float2 dx=ddx(uv),dy=ddy(uv);float3 dp1=ddx(i.world),dp2=ddy(i.world);
     float3 detail=tex2Dgrad(_MainTex,uv,dx,dy).rgb;
     float3 eye=_WorldSpaceCameraPos-i.world;
     float fade=1-smoothstep(36,324,dot(eye,eye));
     float relief=0;
     if(_ClassicCampSand>.5&&_GroundRelief>.001&&fade>.001){
         float2 slopes=tex2Dgrad(_SurfaceDetail,uv,dx,dy).rg*2-1;
         float3 t=cross(dp2,n)*dx.x+cross(n,dp1)*dy.x;
         float3 b=cross(dp2,n)*dx.y+cross(n,dp1)*dy.y;
         float norm=rsqrt(max(max(dot(t,t),dot(b,b)),.000001));
         float amount=_GroundRelief*fade*_CampaignDetailQuality;
         float3 detailedN=normalize(n+(t*slopes.x+b*slopes.y)*norm*amount*1.8);
         // Signed local lighting variation, not projected shadows or geometry displacement.
         relief=clamp((dot(detailedN,l)-dot(n,l))*1.40,-.28,.20);
     }
     float3 broad=tex2D(_MainTex,i.world.xz*lerp(.037,.085,_ClassicCampSand)+float2(.31,.73)).rgb;
     float macro=lerp(.84,1.13,dot(broad,float3(.33,.34,.33)));
     float3 earth=lerp(float3(1,1,1),detail,.84)*_Color.rgb*diffuse*macro;
     // Pale cream quartz sand with subdued warm variation.
     float grain=saturate(dot(detail,float3(.333,.334,.333)));
     float patch=saturate(dot(broad,float3(.333,.334,.333)));
     float grit=smoothstep(.40,.88,grain);
     float weather=smoothstep(.35,.91,patch);
     float3 sandTint=lerp(float3(.82,.79,.72),float3(1.0,.99,.95),weather);
     float3 sand=_Color.rgb*sandTint*lerp(.94,1.035,grit)*(1+relief*.45);
     return float4(lerp(earth,sand,_ClassicCampSand)*lerp(.72,1,SHADOW_ATTENUATION(i)),1);
 }
 ENDCG
 }
 }
 Fallback Off
}
