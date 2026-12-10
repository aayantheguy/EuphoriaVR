Shader "Euphoria/CampaignGround" {
 Properties { _Color ("Earth color", Color)=(1,1,1,1) _MainTex ("Earth texture",2D)="white"{} _ClassicCampSand ("Pale coastal sand",Range(0,1))=0 _SurfaceDetail ("Packed tangent normal XY",2D)="gray"{} _GroundRelief ("Sand relief",Range(0,1))=0 _SandGrain ("Packed grain normal roughness height",2D)="gray"{} }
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
 #include "CampaignPorchLighting.cginc"
 float _CampaignFogStrength,_ClassicCampSand,_GroundRelief,_CampaignDetailQuality;sampler2D _MainTex,_SurfaceDetail,_SandGrain; float4 _MainTex_ST,_Color,_CampaignAtmosphere,_CampaignHazeColor,_CampaignSunDirection;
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
     float relief=0;float microShade=0;float grainTone=0;float rippleShade=0;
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
     // A shallow, stereo-correct parallax offset only at close range. Two packed samples, no ray marching.
     if(_ClassicCampSand>.5){
         float2 grainUV=i.world.xz*5.0;
         float2 gx=ddx(grainUV),gy=ddy(grainUV);
         float grainFootprint=max(length(gx),length(gy))*512;
         float nearFade=(1-smoothstep(6.25,64,dot(eye,eye)))*(1-smoothstep(.8,3.0,grainFootprint));
         // A stationary second octave survives the pixel footprint at standing eye level.
         float2 standingUV=i.world.xz*1.45;
         float2 sx=ddx(standingUV),sy=ddy(standingUV);
         float standingFootprint=max(length(sx),length(sy))*512;
         float standingFade=(1-smoothstep(81,324,dot(eye,eye)))*(1-smoothstep(1.6,5.5,standingFootprint))*(1-nearFade*.76);
         float rippleFade=1-smoothstep(64,400,dot(eye,eye));
         // Low-amplitude wind ripples, curved and broken by broad variation, fixed in world space.
         float2 axis=normalize(float2(.89,.46));
         float2 crossAxis=float2(-axis.y,axis.x);
         float along=dot(i.world.xz,axis),across=dot(i.world.xz,crossAxis);
         float wave=along*29+sin(across*2.4)*.75+sin(across*.77+along*.71)*.48;
         float slope=(cos(wave)+.22*cos(wave*2+.6))*.095*rippleFade;
         float3 rippleN=normalize(n+float3(axis.x*slope,0,axis.y*slope));
         rippleShade=clamp(dot(rippleN,l)-dot(n,l),-.08,.08)*.70;
         if(_GroundRelief>.001){
             float3 viewDir=normalize(eye+float3(0,.0001,0));
             float2 viewSlope=viewDir.xz/max(.38,abs(viewDir.y));
             if(standingFade>.002){
                 float4 midHeight=tex2Dgrad(_SandGrain,standingUV,sx,sy);
                 float2 standingOffset=clamp(viewSlope*(midHeight.a-.5)*.012,-.013,.013)*standingFade;
                 float4 midPacked=tex2Dgrad(_SandGrain,standingUV+standingOffset,sx,sy);
                 float2 midSlope=(midPacked.rg*2-1)*_GroundRelief*standingFade*2.15;
                 float3 standingN=normalize(rippleN+float3(midSlope.x,0,midSlope.y));
                 microShade+=clamp(dot(standingN,l)-dot(rippleN,l),-.28,.23)*.93;
                 grainTone+=(midPacked.a-.5)*.18*standingFade;
             }
             if(nearFade>.002){
                 float4 first=tex2Dgrad(_SandGrain,grainUV,gx,gy);
                 float2 offset=clamp(viewSlope*(first.a-.5)*.012,-.013,.013)*nearFade;
                 float4 packed=tex2Dgrad(_SandGrain,grainUV+offset,gx,gy);
                 float2 sl=(packed.rg*2-1)*_GroundRelief*nearFade*1.22;
                 float3 grainN=normalize(rippleN+float3(sl.x,0,sl.y));
                 microShade+=clamp(dot(grainN,l)-dot(rippleN,l),-.24,.19)*.76;
                 grainTone+=(packed.a-.5)*.12*nearFade;
             }
             microShade=clamp(microShade,-.32,.26);
         }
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
     float3 sand=_Color.rgb*sandTint*lerp(.97,1.025,grit)*(1+relief*.26+rippleShade+microShade+grainTone);
     float sunVisibility=min(SHADOW_ATTENUATION(i),CampPorchSunVisibility(i.world,l));
     return float4(lerp(earth,sand,_ClassicCampSand)*lerp(float3(.52,.57,.66),float3(1,1,1),sunVisibility),1);
 }
 ENDCG
 }
 }
 Fallback Off
}
