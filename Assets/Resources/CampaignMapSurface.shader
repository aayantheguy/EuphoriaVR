Shader "Euphoria/CampaignMapSurface" {
 Properties {
  _Color ("Paint tint", Color)=(1,1,1,1)
  _MainTex ("Painted albedo",2D)="white"{}
  _Glossiness ("Graphic highlight",Range(0,1))=.1
  _BloodEnabled ("Surface stains",Float)=0
  _VertexTint ("Approved cast vertex colors",Float)=0
  _CastDetail ("Cloth relief mask",Float)=0
  _AtlasMode ("Original cast tiled atlas",Float)=0
  _ClothTint ("Ambient coat tint",Color)=(1,1,1,1)
  _ClothVariation ("Ambient cloth variation",Range(0,1))=0
  _ContactAO ("Grounded surface occlusion",Range(0,1))=0
  _SurfaceDetail ("Packed normal XY, roughness, occlusion",2D)="gray"{}
  _DetailStrength ("Material relief",Range(0,1))=0
  _WorldTiling ("World-space repeats per metre",Float)=0
  _FocusActor ("Strike focus actor",Float)=0
  _Metallic ("Metal response",Range(0,1))=0
  _Reflection ("Sky reflection",Range(0,1))=.08
  _SkinLight ("Soft skin response",Range(0,1))=0
  _MapWeather ("World weathering",Range(0,1))=.65
  _MapGrainAxis ("Horizontal grain on wall boards",Float)=0
  _MapInk ("Geometric contour ink",Range(0,1))=1
  _MapHull ("Silhouette ink",Range(0,1.5))=1
  _MapEdge ("Architectural edge ink",Range(0,1))=0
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
   #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
   #include "UnityCG.cginc"
   #include "AutoLight.cginc"
   sampler2D _MainTex,_SurfaceDetail; float4 _MainTex_ST; fixed4 _Color;
   half _DetailStrength,_WorldTiling,_CampaignDetailQuality,_CampaignDialogueFocus;
   float4 _CampaignInterior; // office center x,z, half-width, half-depth
   half _Glossiness,_BloodEnabled,_ContactAO,_VertexTint,_CastDetail,_AtlasMode,_FocusActor,_ClothVariation;
   float4 _ClothTint;
   half _StrikeFocus,_ReunionMood,_Metallic,_Reflection,_SkinLight,_RoughnessBias;
   half _MapWeather,_MapInk,_MapEdge,_MapGrainAxis,_CampaignDofMask;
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
    half3 n=normalize(i.n);half3 geometricNormal=n;
    float2 uv=i.uv;
    if(_WorldTiling>.001){float3 a=abs(n);uv=(a.y>a.x&&a.y>a.z?i.world.xz:a.x>a.z?i.world.zy:i.world.xy)*_WorldTiling;}
    if(_MapGrainAxis>.5&&abs(n.y)<.65&&_WorldTiling>.001)uv=uv.yx;
    float2 sampleUV=uv,gradX=ddx(uv),gradY=ddy(uv);
    if(_AtlasMode>.5){
     float2 invGrid=float2(.125,_AtlasMode>1.5?.125:.25);
     sampleUV=(i.tile+float2(.015625,.015625)+frac(uv)*.96875)*invGrid;
     gradX*=.96875*invGrid;gradY*=.96875*invGrid;
    }
    half sceneFocus=saturate(_StrikeFocus)*(1-step(.5,_FocusActor));
    // Distance softening uses existing mipmaps, never an XR screen-space copy.
    float3 eyeDelta=_WorldSpaceCameraPos-i.world;
    float eyeDistanceSq=dot(eyeDelta,eyeDelta);
    float softNear=_FrontierVisual.w<.5?144:(_FrontierVisual.w<1.5?324:484);
    float softFar=_FrontierVisual.w<.5?1600:(_FrontierVisual.w<1.5?2500:3600);
    half distantSoft=smoothstep(softNear,softFar,eyeDistanceSq);
    float mipScale=(1+sceneFocus*17)*(1+distantSoft*5);
    gradX*=mipScale;gradY*=mipScale;
    fixed4 albedo=tex2Dgrad(_MainTex,sampleUV,gradX,gradY);
    half roughness=1-_Glossiness;half materialAO=1;
    half detailFade=1-smoothstep(64,(_FrontierVisual.w<.5?256:(_FrontierVisual.w<1.5?576:900)),eyeDistanceSq);
    if(_DetailStrength>.001&&_CampaignDetailQuality>.001&&detailFade>.002){
     half4 detail=tex2Dgrad(_SurfaceDetail,sampleUV,gradX,gradY);
     // Derivative tangent frame also works on combined meshes with metre-scaled UVs.
     float3 dp1=ddx(i.world),dp2=ddy(i.world);float2 du1=ddx(uv),du2=ddy(uv);
     float3 t=cross(dp2,n)*du1.x+cross(n,dp1)*du2.x;
     float3 b=cross(dp2,n)*du1.y+cross(n,dp1)*du2.y;
     float normFactor=rsqrt(max(max(dot(t,t),dot(b,b)),.000001));
     half skinLike=step(i.tint.g*1.17,i.tint.r)*step(i.tint.b*1.07,i.tint.g)*step(.24,i.tint.r);
     half grainMask=lerp(1,lerp(1,.18,skinLike),_CastDetail);
     half2 slopes=(detail.rg*2-1)*_DetailStrength*grainMask*_CampaignDetailQuality*detailFade*(1-_CampaignDialogueFocus*.95)*(1-sceneFocus*.94);
     n=normalize(n+(t*slopes.x+b*slopes.y)*normFactor);
     roughness=lerp(roughness,detail.b,grainMask*detailFade);materialAO=lerp(1,detail.a,_DetailStrength*.65*grainMask);
    }
    roughness=clamp(roughness+_RoughnessBias,.08,1);
    half3 l=normalize(_CampaignSunDirection.xyz+half3(.001,.001,.001));
    half ndl=dot(n,l);
    // Softened bands retain the inked anime silhouette without noisy full-screen outlines.
    half cast=SHADOW_ATTENUATION(i); // Weak directional shadows on environment only.
    half mid=smoothstep(-.29-_CampaignDialogueFocus*.25,-.08+_CampaignDialogueFocus*.25,ndl);
    half lit=smoothstep(.24-_CampaignDialogueFocus*.25,.49+_CampaignDialogueFocus*.25,ndl);
    half3 shade=lerp(_CampaignShadowTint.rgb*half3(.96,1.00,1.04),half3(.83,.81,.77),mid);
    shade=lerp(shade,half3(1.09,1.035,.94),lit);
    shade=lerp(shade,lerp(_CampaignShadowTint.rgb,half3(1.12,1.08,1.02),saturate(ndl*.72+.28)),.28);
    shade=lerp(shade*half3(.48,.55,.70),shade,cast);
    shade*=lerp(half3(.72,.66,.58),half3(1.06,1.10,1.17),saturate(n.y*.5+.5));
    half3 baseColor=albedo.rgb*_Color.rgb;
    // Broad world-space variation is shared by adjacent boards and masonry, not repeated per cube.
    float2 weatherUV=i.world.xz*.17+float2(i.world.y*.083,i.world.y*.115);
    float2 variation=1-abs(frac(weatherUV*.63)*2-1);
    half weather=.28+.44*smoothstep(.05,.95,variation.x*variation.y)+.19*smoothstep(.1,.9,variation.y);
    float groundLevel=clamp((i.world.x-56)*.08,0,2.56);
    half lower=(1-smoothstep(.10,.90,max(0,i.world.y-groundLevel)))*(1-saturate(geometricNormal.y));
    baseColor*=lerp(1,lerp(.78,1.13,weather),_MapWeather*.72);
    baseColor=lerp(baseColor,baseColor*half3(.68,.59,.48),lower*_MapWeather*.28);
    half blueCloth=smoothstep(.035,.12,min(baseColor.g,baseColor.b)-baseColor.r)*smoothstep(.07,.17,baseColor.g);
    half clothValue=dot(baseColor,half3(.299,.587,.114));
    baseColor=lerp(baseColor,_ClothTint.rgb*clothValue*2,blueCloth*_ClothVariation*_AtlasMode);
    baseColor=lerp(baseColor,half3(.16,.025,.021),saturate(i.wet*_BloodEnabled));
    // Reuse the existing view vector for distance haze, so large floor triangles
    // cannot smear vertex fog across the whole ground. No additional texture sample.
    float3 toEye=eyeDelta;
    float invDistance=rsqrt(max(dot(toEye,toEye),.0001));
    half3 viewDir=toEye*invDistance;
    float distanceToEye=rcp(invDistance);
    half rim=smoothstep(.78,.94,1-saturate(dot(n,viewDir)))*smoothstep(.05,.55,ndl);
    half highlight=smoothstep(.90,.96,dot(n,normalize(l+viewDir)))*(1-roughness);
    half3 reflected=reflect(-viewDir,n);
    half fresnel=1-saturate(dot(n,viewDir));fresnel*=fresnel;fresnel*=fresnel;
    half3 sky=lerp(half3(.23,.16,.11),half3(.63,.76,.91),saturate(reflected.y*.5+.5));
    half3 halfDir=normalize(l+viewDir);
    half specAngle=saturate(dot(n,halfDir));
    half spec=smoothstep(lerp(.68,.94,1-roughness),lerp(.84,.995,1-roughness),specAngle)*(1-roughness)*(1-roughness)*cast;
    spec*=lerp(.42,.85,_Metallic);
    half3 reflectionTint=lerp(half3(.96,.93,.86),baseColor,_Metallic);
    half3 reflectLight=sky*reflectionTint*(fresnel*.35+.065)*min(_Reflection,.75)*(1-roughness*.82);
    half skinHue=smoothstep(.04,.19,baseColor.r-baseColor.b)*smoothstep(.12,.42,baseColor.r);
    half skinResponse=max(_SkinLight,_AtlasMode*skinHue*.34)*(1-_Metallic);
    half wrapDiffuse=saturate((ndl+.45)/1.45)*skinResponse*.12;
    half3 surface=baseColor*shade*(1-_Metallic*.34)+reflectLight+reflectionTint*spec*(.25+_Metallic*.65)+baseColor*(rim*.10+wrapDiffuse);
    half4 c=half4(surface,1);
    // No atmospheric scattering.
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
    // Preserve material color, grain, relief and ink; no artificial contact AO.
    // World-scale ink on actual mesh face borders, with derivative antialiasing and distance fade.
    half inkFade=(1-.32*smoothstep(35,105,distanceToEye))*(1-distantSoft*.38);
    half contour=smoothstep(.10,.34,abs(dot(geometricNormal,viewDir)));
    half ink=(1-contour)*_MapInk*.94;
    if(_MapEdge>.001&&distantSoft<.998){
     float3 wx=ddx(i.world),wy=ddy(i.world);float2 ux=ddx(i.uv),uy=ddy(i.uv);
     float3 cx=cross(wy,geometricNormal),cy=cross(geometricNormal,wx);
     float area=max(abs(dot(wx,cx)),.0000001);
     float2 gradient=float2(length(cx*ux.x+cy*uy.x),length(cx*ux.y+cy*uy.y))/area;
     float2 border=min(saturate(i.uv),1-saturate(i.uv))/max(gradient,.001);
     float edge=min(border.x,border.y);float aa=max(fwidth(edge),.0006);
     float lineWidth=lerp(.0025,.0085,saturate((_MapEdge-.65)/.35));
     ink=max(ink,(1-smoothstep(lineWidth-aa,lineWidth+aa,edge))*_MapEdge);
    }
    c.rgb=lerp(c.rgb,half3(.022,.018,.015),saturate(ink*inkFade));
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
    half3 graded=c.rgb*lerp(half3(.93,.99,1.065),half3(1.065,1.018,.93),smoothstep(.22,.76,luminance));
    graded=lerp(half3(luminance,luminance,luminance),graded,1.075);
    graded=graded/(1+max(0,graded-1)*.65);
    c.rgb=lerp(c.rgb,max(0,graded),_FrontierVisual.z);c.rgb=lerp(c.rgb,inkGold*lerp(.40,1,vignette),sceneFocus*.91);
    if(_FocusActor>1.5&&_StrikeFocus>.001){float3 segment=_StrikeFist.xyz-_StrikeElbow.xyz;float u=saturate(dot(i.world-_StrikeElbow.xyz,segment)/max(.0001,dot(segment,segment)));float distanceToLimb=length(i.world-(_StrikeElbow.xyz+segment*u));half mark=(1-smoothstep(.065,.13,distanceToLimb))*_StrikeFocus;c.rgb=lerp(c.rgb,half3(1,.84,.08)*(1+rim*.35),mark*.90);c.rgb+=half3(.25,.16,.015)*mark*_FrontierVisual.y;}
    // Opaque environment depth mask, only emitted while the optional lens pass is active.
    c.a=1-saturate(_CampaignDofMask)*distantSoft;
    return c;
   }
   ENDCG
  }
  // World-space inverted hull; front surfaces are depth-tested against the original opaque pass.
  Pass {
   Name "MAP_INK_HULL" Tags {"LightMode"="Always"}
   Cull Front ZWrite Off ZTest LEqual
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vertInk
   #pragma fragment fragInk
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   float _MapHull,_CampaignDofMask;float4 _CampaignAtmosphere,_CampaignHazeColor,_FrontierVisual;
   struct a {float4 vertex:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v {float4 pos:SV_POSITION;float3 world:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   v vertInk(a i){v o;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_OUTPUT(v,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 world=mul(unity_ObjectToWorld,i.vertex).xyz;float3 n=UnityObjectToWorldNormal(i.normal);
    float distanceToEye=distance(world,_WorldSpaceCameraPos);
    float width=clamp(distanceToEye*.00115,.0022,.025)*_MapHull*(1-.65*smoothstep(25,65,distanceToEye));
    o.world=world+n*width;o.pos=UnityWorldToClipPos(o.world);return o;}
   half4 fragInk(v i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);clip(_MapHull-.01);
    float3 delta=i.world-_WorldSpaceCameraPos;float d2=dot(delta,delta);
    float softNear=_FrontierVisual.w<.5?144:(_FrontierVisual.w<1.5?324:484);
    float softFar=_FrontierVisual.w<.5?1600:(_FrontierVisual.w<1.5?2500:3600);
    return half4(.014,.010,.009,1-saturate(_CampaignDofMask)*smoothstep(softNear,softFar,d2));}
   ENDCG
  }

  Pass {
   Name "SHADOWCASTER" Tags {"LightMode"="ShadowCaster"}
   ZWrite On ZTest LEqual Cull Back
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vertShadow
   #pragma fragment fragShadow
   #pragma multi_compile_shadowcaster
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   struct shadowOut { V2F_SHADOW_CASTER; };
   shadowOut vertShadow(appdata_base v){shadowOut o;UNITY_SETUP_INSTANCE_ID(v);TRANSFER_SHADOW_CASTER_NORMALOFFSET(o);return o;}
   float4 fragShadow(shadowOut i):SV_Target {SHADOW_CASTER_FRAGMENT(i)}
   ENDCG
  }
 }
 Fallback Off
}
