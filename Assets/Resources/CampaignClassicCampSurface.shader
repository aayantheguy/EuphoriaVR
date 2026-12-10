Shader "Euphoria/CampaignClassicCampSurface" {
 Properties {
  _Color ("Paint tint", Color)=(1,1,1,1)
  _MainTex ("Painted albedo",2D)="white"{}
  _Glossiness ("Graphic highlight",Range(0,1))=.1
  _BloodEnabled ("Surface stains",Float)=0
  _VertexTint ("Approved cast vertex colors",Float)=0
  _CastDetail ("Cloth relief mask",Float)=0
  _AtlasMode ("Original cast tiled atlas",Float)=0
  _ContactAO ("Grounded surface occlusion",Range(0,1))=0
  _SurfaceDetail ("Packed normal XY, roughness, occlusion",2D)="gray"{}
  _DetailStrength ("Material relief",Range(0,1))=0
  _CampRelief ("Environment relief: normal, parallax, cavity, tint",Vector)=(1,0,0,0)
  _CampDetailOnly ("Independent detail UV scale",Float)=0
  _WorldTiling ("World-space repeats per metre",Float)=0
  _FocusActor ("Strike focus actor",Float)=0
  _Metallic ("Metal response",Range(0,1))=0
  _Reflection ("Sky reflection",Range(0,1))=.08
  _SkinLight ("Soft skin response",Range(0,1))=0
  _RoughnessBias ("Roughness adjustment",Range(-.6,.6))=0
 }
 SubShader {
  Tags { "RenderType"="Opaque" "Queue"="Geometry" }
  Pass {
   Tags { "LightMode"="ForwardBase" }
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
   #include "AutoLight.cginc"
   #include "CampaignPorchLighting.cginc"
   sampler2D _MainTex,_SurfaceDetail; float4 _MainTex_ST; fixed4 _Color;
   half _DetailStrength,_WorldTiling,_CampaignDetailQuality,_CampaignDialogueFocus;
   float4 _CampRelief;float _CampDetailOnly;
   float4 _CampaignInterior; // office center x,z, half-width, half-depth
   half _Glossiness,_BloodEnabled,_ContactAO,_VertexTint,_CastDetail,_AtlasMode,_FocusActor;
   half _StrikeFocus,_ReunionMood,_Metallic,_Reflection,_SkinLight,_RoughnessBias;
   float _FrontierFogFloor;
   float4 _FrontierRoom,_FrontierRoomAxis,_FrontierRoomLamp,_FrontierVisual; // center xz, half extents; axis xz, floor, ceiling; lamp xyz, intensity; fog, glow, grading, quality
   float4 _StrikeFist,_StrikeElbow,_StrikeView,_ReunionAnchor;
   float4 _CampaignAtmosphere; // start, inverse range, low haze density, AO strength
   float4 _CampaignHazeColor;
   float4 _CampaignSunDirection;
   float4 _CampaignShadowTint;
   struct appdata { float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;float2 tile:TEXCOORD1;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v2f { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;float3 world:TEXCOORD2;half wet:TEXCOORD3; fixed3 tint:TEXCOORD5;float2 tile:TEXCOORD6; SHADOW_COORDS(7) UNITY_VERTEX_OUTPUT_STEREO };
   v2f vert(appdata v){
    v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);
    o.n=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.wet=v.color.a;o.tint=v.color.rgb;o.tile=v.tile;TRANSFER_SHADOW(o);
    return o;
   }
   fixed4 frag(v2f i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.n);
    float2 uv=i.uv;
    if(_WorldTiling>.001){float3 a=abs(n);uv=(a.y>a.x&&a.y>a.z?i.world.xz:a.x>a.z?i.world.zy:i.world.xy)*_WorldTiling;}
    float2 sampleUV=uv,gradX=ddx(uv),gradY=ddy(uv);
    if(_AtlasMode>.5){
     float2 invGrid=float2(.125,.25);
     sampleUV=(i.tile+float2(.015625,.015625)+frac(uv)*.96875)*invGrid;
     gradX*=.96875*invGrid;gradY*=.96875*invGrid;
    }
    half sceneFocus=saturate(_StrikeFocus)*(1-step(.5,_FocusActor));
    // Mip-gradient softening avoids an XR full-screen texture copy; fighters retain native detail.
    gradX*=1+sceneFocus*17;gradY*=1+sceneFocus*17;
    float2 paintUV=sampleUV;
    half roughness=1-_Glossiness;half materialAO=1;half reliefTone=1;
    half3 baseNormal=n;float3 eyeDelta=_WorldSpaceCameraPos-i.world;float eyeDistance2=dot(eyeDelta,eyeDelta);half detailFade=1-smoothstep(100,484,eyeDistance2);
    float3 dp1=ddx(i.world),dp2=ddy(i.world);float2 du1=ddx(uv),du2=ddy(uv);
    if(_DetailStrength>.001&&_CampaignDetailQuality>.001&&detailFade>.002){
     float detailScale=max(1,_CampDetailOnly);float2 detailUV=sampleUV*detailScale;
     float2 detailDX=gradX*detailScale,detailDY=gradY*detailScale;
     half4 detail=tex2Dgrad(_SurfaceDetail,detailUV,detailDX,detailDY);
     // Derivative tangent frame also works on combined meshes with metre-scaled UVs.
     float3 t=cross(dp2,n)*du1.x+cross(n,dp1)*du2.x;
     float3 b=cross(dp2,n)*du1.y+cross(n,dp1)*du2.y;
     float normFactor=rsqrt(max(max(dot(t,t),dot(b,b)),.000001));
     // One bounded parallax step for nearby opaque hero/architecture surfaces only.
     // Existing packed A is cavity/occlusion, used as a conservative height proxy.
     float nearFade=(1-smoothstep(9,49,eyeDistance2))*(1-sceneFocus);
     if(_CampRelief.y>.0001&&nearFade>.002&&_AtlasMode<.5){
         float3 eyeDir=normalize(eyeDelta+float3(.0001,0,0));
         float2 viewSlope=float2(dot(eyeDir,t*normFactor),dot(eyeDir,b*normFactor))/max(.38,abs(dot(eyeDir,baseNormal)));
         float2 shift=clamp(viewSlope*(detail.a-.85)*_CampRelief.y,-.009,.009)*nearFade;
         detail=tex2Dgrad(_SurfaceDetail,detailUV+shift,detailDX,detailDY);
         if(_CampDetailOnly<.5)paintUV+=shift;
     }
     half skinLike=step(i.tint.g*1.17,i.tint.r)*step(i.tint.b*1.07,i.tint.g)*step(.24,i.tint.r);
     half grainMask=lerp(1,lerp(1,.18,skinLike),_CastDetail);
     half2 slopes=(detail.rg*2-1)*_DetailStrength*grainMask*_CampaignDetailQuality*detailFade*(1-sceneFocus*.94)*1.55*_CampRelief.x;
     slopes*=rsqrt(max(1,dot(slopes,slopes)*1.15));
     half normalZ=sqrt(max(.15,1-dot(slopes,slopes)));
     n=normalize(n*normalZ+(t*slopes.x+b*slopes.y)*normFactor);
     roughness=lerp(roughness,detail.b,grainMask*detailFade);materialAO=lerp(1,detail.a,saturate(_DetailStrength*(.24+_CampRelief.z)*grainMask*detailFade));
     reliefTone=1+clamp((detail.a-.87)*_CampRelief.w,-.13,.09)*detailFade;
    }
    fixed4 albedo=tex2Dgrad(_MainTex,paintUV,gradX,gradY);
    roughness=clamp(roughness+_RoughnessBias,.08,1);
    half3 l=normalize(_CampaignSunDirection.xyz+half3(.001,.001,.001));
    half ndl=dot(n,l);half reliefLighting=clamp((ndl-dot(baseNormal,l))*.80,-.18,.20);
    // Softened bands retain the inked anime silhouette without noisy full-screen outlines.
    half cast=min(SHADOW_ATTENUATION(i),CampPorchSunVisibility(i.world,l));
    half mid=smoothstep(-.22-_CampaignDialogueFocus*.25,-.13+_CampaignDialogueFocus*.25,ndl);
    half lit=smoothstep(.32-_CampaignDialogueFocus*.25,.42+_CampaignDialogueFocus*.25,ndl);
    half3 shade=lerp(_CampaignShadowTint.rgb,half3(.78,.76,.72),mid);
    shade=lerp(shade,half3(1.08,1.01,.90),lit);
    shade=lerp(shade,lerp(_CampaignShadowTint.rgb,half3(1.12,1.08,1.02),saturate(ndl*.72+.28)),.45);
    shade=lerp(shade*half3(.42,.49,.60),shade,cast);
    shade*=lerp(half3(.72,.66,.58),half3(1.06,1.10,1.17),saturate(n.y*.5+.5))*(1+reliefLighting);
    half3 baseColor=albedo.rgb*_Color.rgb*lerp(half3(1,1,1),i.tint,_VertexTint);
    baseColor=lerp(baseColor,half3(.16,.025,.021),saturate(i.wet*_BloodEnabled));
    // Reuse the existing view vector for distance haze, so large floor triangles
    // cannot smear vertex fog across the whole ground. No additional texture sample.
    float3 toEye=_WorldSpaceCameraPos-i.world;
    float invDistance=rsqrt(max(dot(toEye,toEye),.0001));
    half3 viewDir=toEye*invDistance;
    float distanceToEye=rcp(invDistance);
    half rim=smoothstep(.78,.94,1-saturate(dot(n,viewDir)))*smoothstep(.05,.55,ndl);
    half highlight=smoothstep(.90,.96,dot(n,normalize(l+viewDir)))*(1-roughness);
    half3 reflected=reflect(-viewDir,n);
    half fresnel=pow(1-saturate(dot(n,viewDir)),4);
    half3 sky=lerp(half3(.23,.16,.11),half3(.63,.76,.91),saturate(reflected.y*.5+.5));
    half3 halfDir=normalize(l+viewDir);
    half spec=pow(saturate(dot(n,halfDir)),lerp(12,96,1-roughness))*(1-roughness)*cast;
    half3 reflectionTint=lerp(half3(.90,.93,1),baseColor,_Metallic);
    half3 reflectLight=sky*reflectionTint*(fresnel*.52+.09)*_Reflection*(1-roughness*.72);
    half skinHue=smoothstep(.04,.19,baseColor.r-baseColor.b)*smoothstep(.12,.42,baseColor.r);
    half skinResponse=max(_SkinLight,_AtlasMode*skinHue*.34)*(1-_Metallic);
    half wrapDiffuse=saturate((ndl+.45)/1.45)*skinResponse*.12;
    half3 surface=baseColor*shade*(1-_Metallic*.34)+reflectLight+reflectionTint*spec*(.25+_Metallic*.65)+baseColor*(rim*.10+wrapDiffuse);
    half4 c=half4(surface,1);
    // No fog; directional shadow attenuation and spatial indoor lighting only.
    half inside=(_CampaignInterior.z>.01)?(1-smoothstep(_CampaignInterior.z-.12,_CampaignInterior.z+.12,abs(i.world.x-_CampaignInterior.x)))*(1-smoothstep(_CampaignInterior.w-.12,_CampaignInterior.w+.12,abs(i.world.z-_CampaignInterior.y)))*step(i.world.y,2.95):0;
    // Cheap spatial interior fill: doorway light and a warm local lantern gradient, not extra render passes.
    half lamp=saturate(1-length(i.world-float3(.91,1.32,5.17))*.48);
    c.rgb=lerp(c.rgb,c.rgb*half3(.76,.70,.65)+baseColor*half3(.20,.13,.07)*lamp,inside);
    // Nearby authored room volume: oriented bounds, height and soft doorway transition.
    if(_FrontierRoom.z>.01){
     float2 delta=i.world.xz-_FrontierRoom.xy;
     float2 local=float2(dot(delta,_FrontierRoomAxis.xy),dot(delta,float2(-_FrontierRoomAxis.y,_FrontierRoomAxis.x)));
     half room=(1-smoothstep(_FrontierRoom.z-.35,_FrontierRoom.z+.12,abs(local.x)))*(1-smoothstep(_FrontierRoom.w-.55,_FrontierRoom.w+.12,abs(local.y)));
     room*=smoothstep(_FrontierRoomAxis.z-.08,_FrontierRoomAxis.z+.18,i.world.y)*(1-smoothstep(_FrontierRoomAxis.w-.30,_FrontierRoomAxis.w+.12,i.world.y));
     half doorway=exp(-abs(local.x)*.72)*exp(-max(0,local.y+_FrontierRoom.w)*.63);
     float3 lampDelta=_FrontierRoomLamp.xyz-i.world;
     half lampFall=rcp(1+dot(lampDelta,lampDelta)*.42)*_FrontierRoomLamp.w;
     half lampDiffuse=saturate(dot(n,normalize(lampDelta+float3(.001,.001,.001)))*.65+.35);
     half3 indoor=c.rgb*half3(.56,.59,.69)+baseColor*(half3(.26,.15,.065)*doorway+half3(.55,.28,.09)*lampFall*lampDiffuse);
     c.rgb=lerp(c.rgb,indoor,room*.88);
    }
    c.rgb*=materialAO*reliefTone*CampFacadeOcclusion(i.world,baseNormal);
    c.rgb=lerp(c.rgb,dot(c.rgb,half3(.299,.587,.114))*half3(1.08,.98,.86),_CampaignDialogueFocus*.23);
    // Local, gradual alley color and light shaping; no full-screen pass or forced camera.
    float3 alleyDelta=i.world-_ReunionAnchor.xyz;
    half reunion=saturate(1-length(alleyDelta.xz)*.13)*_ReunionMood;
    half slant=smoothstep(-.3,.35,alleyDelta.x+.36*alleyDelta.z);
    half movingShade=(.5+.5*sin(alleyDelta.x*3.4+alleyDelta.z*1.8+_Time.y*.42))*reunion*.055;
    c.rgb*=lerp(half3(1,1,1),lerp(half3(.66,.72,.86),half3(1.13,.96,.71),slant),reunion*.74);
    c.rgb*=1-movingShade;
    half value=dot(c.rgb,half3(.299,.587,.114));
    half3 inkGold=lerp(half3(.025,.018,.008),half3(1,.73,.11),smoothstep(.12,.82,value));
    float3 strikeView=_StrikeView.xyz;strikeView*=rsqrt(max(dot(strikeView,strikeView),.0001));
    half vignette=smoothstep(.62,.96,dot(-viewDir,strikeView));
    half luminance=dot(c.rgb,half3(.299,.587,.114));
    half3 graded=lerp(c.rgb,c.rgb*lerp(half3(.92,.98,1.08),half3(1.10,1.025,.90),smoothstep(.24,.80,luminance)),_FrontierVisual.z);
    c.rgb=lerp(c.rgb,graded,_FrontierVisual.z);c.rgb=lerp(c.rgb,inkGold*lerp(.40,1,vignette),sceneFocus*.91);
    if(_FocusActor>1.5&&_StrikeFocus>.001){float3 segment=_StrikeFist.xyz-_StrikeElbow.xyz;float u=saturate(dot(i.world-_StrikeElbow.xyz,segment)/max(.0001,dot(segment,segment)));float distanceToLimb=length(i.world-(_StrikeElbow.xyz+segment*u));half mark=(1-smoothstep(.065,.13,distanceToLimb))*_StrikeFocus;c.rgb=lerp(c.rgb,half3(1,.84,.08)*(1+rim*.35),mark*.90);c.rgb+=half3(.25,.16,.015)*mark*_FrontierVisual.y;}
    return c;
   }
   ENDCG
  }
  UsePass "Euphoria/CampaignMapSurface/SHADOWCASTER"
 }
 Fallback Off
}
