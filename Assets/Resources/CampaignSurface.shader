Shader "Euphoria/CampaignSurface" {
 Properties {
  _Color ("Paint tint", Color)=(1,1,1,1)
  _MainTex ("Painted albedo",2D)="white"{}
  _Glossiness ("Graphic highlight",Range(0,1))=.1
  _BloodEnabled ("Surface stains",Float)=0
  _ContactAO ("Grounded surface occlusion",Range(0,1))=0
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
   sampler2D _MainTex; float4 _MainTex_ST; fixed4 _Color;
   half _Glossiness,_BloodEnabled,_ContactAO;
   float4 _CampaignAtmosphere; // start, inverse range, low haze density, AO strength
   float4 _CampaignHazeColor;
   float4 _CampaignSunDirection;
   float4 _CampaignShadowTint;
   struct appdata { float4 vertex:POSITION;float3 normal:NORMAL;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct v2f { float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;float3 world:TEXCOORD2;half wet:TEXCOORD3; SHADOW_COORDS(4) UNITY_VERTEX_OUTPUT_STEREO };
   v2f vert(appdata v){
    v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=UnityObjectToClipPos(v.vertex);o.uv=TRANSFORM_TEX(v.uv,_MainTex);
    o.n=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;o.wet=v.color.a;
    TRANSFER_SHADOW(o)
    return o;
   }
   fixed4 frag(v2f i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.n);
    half3 l=normalize(_CampaignSunDirection.xyz+half3(.001,.001,.001));
    half ndl=dot(n,l);
    // Softened bands retain the inked anime silhouette without noisy full-screen outlines.
    half cast=SHADOW_ATTENUATION(i);
    half mid=smoothstep(-.22,-.13,ndl);
    half lit=smoothstep(.32,.42,ndl);
    half3 shade=lerp(_CampaignShadowTint.rgb,half3(.81,.79,.78),mid);
    shade=lerp(shade,half3(1.08,1.01,.90),lit);
    shade=lerp(shade*half3(.56,.60,.71),shade,cast);
    half3 baseColor=tex2D(_MainTex,i.uv).rgb*_Color.rgb;
    baseColor=lerp(baseColor,half3(.16,.025,.021),saturate(i.wet*_BloodEnabled));
    // Reuse the existing view vector for distance haze, so large floor triangles
    // cannot smear vertex fog across the whole ground. No additional texture sample.
    float3 toEye=_WorldSpaceCameraPos-i.world;
    float invDistance=rsqrt(max(dot(toEye,toEye),.0001));
    half3 viewDir=toEye*invDistance;
    float distanceToEye=rcp(invDistance);
    half rim=smoothstep(.78,.94,1-saturate(dot(n,viewDir)))*smoothstep(.05,.55,ndl);
    half highlight=smoothstep(.90,.96,dot(n,normalize(l+viewDir)))*_Glossiness;
    fixed4 c=fixed4(baseColor*shade+baseColor*(rim*.12+highlight*.19)*cast,1);
    half distanceFog=saturate((distanceToEye-_CampaignAtmosphere.x)*_CampaignAtmosphere.y);
    half lowHaze=saturate(1-i.world.y*.32)*saturate((distanceToEye-2)*.075)*_CampaignAtmosphere.z;
    half haze=saturate(distanceFog*(.75+.25*distanceFog)+lowHaze*(1-distanceFog));
    half ao=1-_ContactAO*_CampaignAtmosphere.w*saturate(1-i.world.y*1.6)*(1-saturate(n.y));
    c.rgb*=ao;
    c.rgb=lerp(c.rgb,_CampaignHazeColor.rgb,haze);return c;
   }
   ENDCG
  }
  UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
 Fallback Off
}
