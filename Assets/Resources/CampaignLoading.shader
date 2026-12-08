Shader "Euphoria/CampaignLoading" {
 Properties {_Color("Tint",Color)=(1,1,1,1) _TitleMode("Title scene",Float)=0 _Motion("Decorative motion",Float)=1 _Reveal("Logo reveal",Range(0,1))=0}
 SubShader { Tags {"Queue"="Transparent+800" "RenderType"="Transparent"}
 Pass { Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 fixed4 _Color;float _TitleMode,_Motion,_Reveal;
 struct appdata{float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
 float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
 float box(float2 p,float2 c,float2 s){float2 q=abs(p-c)-s;return 1-smoothstep(-.002,.002,max(q.x,q.y));}
 float ridge(float x,float f){return sin(x*f)*.055+sin(x*f*2.3+1.2)*.025+sin(x*f*.5+2)*.06;}
 fixed4 frag(v2f i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);float2 uv=i.uv;float time=_Time.y*_Motion;float2 p=(uv-float2(.245,.53))*float2(2.1,1);
 float grain=hash(floor(uv*float2(730,430)))-.5;float3 ink=float3(.035,.028,.024);float3 sky=lerp(float3(.73,.34,.15),float3(.13,.17,.21),smoothstep(.16,.95,uv.y));
 float sun=1-smoothstep(.112,.116,length((uv-float2(.27,.71))*float2(1.8,1)));sky=lerp(sky,float3(.94,.67,.35),sun);
 float x=uv.x+sin(time*.04)*.006;float r1=.42+ridge(x+1,17),r2=.31+ridge(x+2,23);
 sky=lerp(sky,float3(.35,.20,.16),1-smoothstep(r1-.003,r1+.003,uv.y));sky=lerp(sky,float3(.18,.125,.105),1-smoothstep(r2-.003,r2+.003,uv.y));
 // Hand-authored architectural silhouettes and telegraph lines; all original vector shader geometry.
 float town=0;for(int j=0;j<5;j++){float xx=.045+j*.083;float h=.075+hash(float2(j,3))*.08;town=max(town,box(uv,float2(xx,.20+h*.5),float2(.034,h*.5)));town=max(town,box(uv,float2(xx,.20+h+.007),float2(.039,.009)));}
 sky=lerp(sky,ink,town);float windows=0;for(int j=0;j<5;j++){float xx=.045+j*.083;windows=max(windows,box(uv,float2(xx-.012,.23),float2(.006,.012)));windows=max(windows,box(uv,float2(xx+.012,.23),float2(.006,.012)));}
 sky+=float3(.70,.37,.11)*windows*town*.75;float poles=box(uv,float2(.065,.34),float2(.002,.18))+box(uv,float2(.42,.34),float2(.002,.18))+box(uv,float2(.065,.49),float2(.024,.003))+box(uv,float2(.42,.49),float2(.024,.003));
 float wire=1-smoothstep(.001,.003,abs(uv.y-(.49-.025*sin(saturate((uv.x-.065)/.355)*UNITY_PI))));sky=lerp(sky,ink,saturate(poles+wire*step(.065,uv.x)*step(uv.x,.42)));
 sky=lerp(sky,ink,1-smoothstep(.16,.21,uv.y));float2 cell=floor(uv*float2(35,22)+float2(time*.10,0));float2 d=frac(uv*float2(35,22)+float2(time*.10,0))-float2(hash(cell),hash(cell+7));sky+=float3(.85,.56,.24)*(1-smoothstep(.016,.07,length(d)))*hash(cell+9)*.22;
 float artMask=(1-smoothstep(.43,.58,uv.x))*lerp(1,.5,_TitleMode);float3 color=lerp(ink,sky,artMask);float edge=saturate(max(abs(uv.x*2-1),abs(uv.y*2-1)));color*=1-.32*edge*edge;color+=grain*.018;
 float rule=smoothstep(.978,.985,edge)*(1-smoothstep(.990,.997,edge));color=lerp(color,float3(.58,.39,.20),rule*.65);return fixed4(color*_Color.rgb,_Color.a);
 }
 ENDCG
 } } Fallback Off
}
