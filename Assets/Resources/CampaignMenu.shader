Shader "Euphoria/CampaignMenu" {
 Properties { _Color ("Tint", Color)=(.055,.048,.043,1) _Cinematic ("Frontier illustration", Float)=0 _Style ("Element style",Float)=0 _Highlight ("Focus",Range(0,1))=0 _Still ("Reduced motion",Float)=0 _Reveal ("Entrance",Range(0,1))=1 }
 SubShader {
  Tags { "Queue"="Transparent+10" "RenderType"="Transparent" }
  Pass {
   Cull Off ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
   CGPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   fixed4 _Color; half _Cinematic,_Style,_Highlight,_Still,_Reveal;
   struct appdata {float4 vertex:POSITION;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct v2f {float4 pos:SV_POSITION;half2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
   v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;return o;}
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float ridge(float x,float f){return sin(x*f)*.045+sin(x*f*2.17+1.2)*.024+sin(x*f*.51+2.0)*.066;}
   fixed4 frag(v2f i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float2 uv=i.uv,p=uv*2-1;
    float edge=saturate(max(abs(p.x),abs(p.y)));
    float grain=hash(floor(uv*410))-.5;
    // Original procedural race art. All marks are UV-local, stereo-safe and use no texture samples.
    if(_Style>12.5){
     float r=length(p);float a=atan2(p.y,p.x);float spokes=pow(abs(cos(a*4)),14)*(1-smoothstep(.71,.79,r));
     float ring=smoothstep(.72,.76,r)-smoothstep(.80,.84,r);float core=1-smoothstep(.10,.15,r);
     return fixed4(_Color.rgb,_Color.a*saturate(spokes+ring+core)*(1-smoothstep(.90,.95,r)));
    }
    if(_Style>11.5){float r=length(p*float2(1,.87));float ring=smoothstep(.51,.55,r)*(1-smoothstep(.78,.82,r));float cut=step(.16,p.y)* (1-step(.47,abs(p.x)));ring*=1-cut;float angle=atan2(p.y,p.x);float nails=step(.90,cos(angle*12))*smoothstep(.59,.62,r)*(1-smoothstep(.70,.73,r));return fixed4(_Color.rgb*(1-.35*nails),_Color.a*ring);}
    if(_Style>10.5){float r=length(p);float disk=1-smoothstep(.95,.98,r);float groove=sin(r*165)*.065;float shine=smoothstep(.88,.99,cos(atan2(p.y,p.x)-_Time.y*.35*(1-_Still)))*.10;float label=1-smoothstep(.27,.29,r);return fixed4(lerp(_Color.rgb+groove+shine,float3(.28,.36,.25),label),disk*_Color.a);}
    if(_Style>9.5){float2 q=abs(p);float body=1-smoothstep(.30,.34,length((q-float2(.38,.06))*float2(1,.68)));float handle=1-smoothstep(.13,.17,abs(q.x-.46));handle*=step(-.74,p.y)*step(p.y,.10);float ring=abs(length((q-float2(.38,.33))*float2(1,.65))-.27);float hoop=1-smoothstep(.025,.045,ring);return fixed4(_Color.rgb,_Color.a*saturate(body+handle+hoop));}
    if(_Style>8.5){float notch=smoothstep(.89,.92,abs(p.x))*smoothstep(.72,.80,cos(p.y*19));float border=smoothstep(.87,.90,edge)-smoothstep(.94,.97,edge);float guilloche=pow(saturate(.5+.5*sin(p.x*105+sin(p.y*45)*2.0)),7)*(1-smoothstep(.10,.14,abs(abs(p.y)-.86)));return fixed4(_Color.rgb*(.97+grain*.09-border*.25-guilloche*.12),_Color.a*(1-notch));}
    if(_Style>7.5){
      float2 g=uv*float2(10,6);float grid=max(1-smoothstep(.015,.045,abs(frac(g.x)-.5)),1-smoothstep(.015,.045,abs(frac(g.y)-.5)));
      float route=.19+.57*uv.x+.08*sin(uv.x*19)+.055*sin(uv.x*38);float road=1-smoothstep(.011,.026,abs(uv.y-route));float dots=1-smoothstep(.08,.19,length(float2(frac(uv.x*7)-.5,(uv.y-route)*7)));
      float land=sin(uv.x*20+uv.y*10)*sin(uv.y*23-uv.x*8);float contour=1-smoothstep(.03,.075,abs(frac(land*5)-.5));
      float hatch=pow(saturate(.5+.5*sin((uv.x+uv.y*.45)*260)),9)*smoothstep(.12,.8,land)*.07;float3 c=_Color.rgb*(1+grain*.07-grid*.07-contour*.08-hatch);float progress=smoothstep(uv.x-.06,uv.x+.02,_Reveal);c=lerp(c,float3(.45,.13,.07),saturate(road+dots)*.90*progress);return fixed4(c,_Color.a);
    }
    if(_Style>6.5){float r=length(p);float disk=1-smoothstep(.93,.97,r);float3 n=normalize(float3(p,sqrt(max(.001,1-dot(p,p)))));float light=saturate(dot(n,normalize(float3(-.4,.5,.8))));float turn=atan2(p.y,p.x)+_Time.y*.30*(1-_Still);float ridges=smoothstep(.70,.88,cos(turn*6+r*9));float rim=smoothstep(.80,.86,r)-smoothstep(.89,.93,r);float engraving=pow(saturate(.5+.5*cos(turn*18-r*28)),12)*smoothstep(.55,.63,r)*(1-smoothstep(.79,.83,r));float gloss=pow(saturate(dot(n,normalize(float3(-.48,.58,.75)))),18)*.32;float3 col=_Color.rgb*(.48+light*.95-ridges*.19-engraving*.16)+rim*float3(.42,.32,.13)+gloss*float3(.83,.87,.56);return fixed4(col,disk*_Color.a);}
    if(_Style>5.5){float torn=abs(p.x+.13*p.y);float edgeNoise=hash(float2(floor(uv.y*75),1))*.025;float mask=1-smoothstep(.92+edgeNoise,.96+edgeNoise,torn);float rays=sin(atan2(p.y+.40,p.x+.65)*38);return fixed4(_Color.rgb*(.93+grain*.15+rays*.055),mask*_Color.a);}
    if(_Style>4.5){
     float r=length(p);float disk=1-smoothstep(.91,.97,r);float rings=smoothstep(.67,.70,r)-smoothstep(.75,.78,r);float inner=smoothstep(.51,.54,r)-smoothstep(.57,.60,r);
     return fixed4(_Color.rgb*(.84+grain*.14)+float3(.30,.19,.075)*(rings+inner),_Color.a*disk);
    }
    if(_Style>3.5){float paperGrain=hash(floor(uv*250))-.5;float border=smoothstep(.92,.95,edge)-smoothstep(.965,.985,edge);float fibers=sin(uv.y*780+sin(uv.x*91))*.013;
     return fixed4(_Color.rgb*(1-.16*edge*edge+paperGrain*.09+fibers)-border*float3(.17,.11,.06),_Color.a);}
    if(_Style>2.5){float3 c=_Color.rgb*(.96+grain*.11);float slash=1-smoothstep(.055,.095,uv.x+.035*sin(uv.y*31));float sweep=(1-smoothstep(.0,.22,abs(uv.x-lerp(-.15,1.15,_Highlight))))*_Highlight*.11;c+=float3(.22,.09,.035)*slash*(.35+_Highlight*.65)+sweep*float3(.8,.48,.21);
     return fixed4(c,_Color.a*(1-smoothstep(.985,1,edge)));}
    if(_Cinematic<.5){float3 color=_Color.rgb*(1.02-.12*edge*edge+grain*.035);if(_Style>.5&&_Style<1.5){float edgeLine=smoothstep(.965,.99,edge);color+=float3(.31,.21,.10)*edgeLine*(.23+_Highlight*.65);float scan=exp(-pow((uv.x-.5)*3.3,2))*.025*_Highlight;color+=scan;}return fixed4(color,_Color.a);}
    float t=_Time.y;
    float x=uv.x+sin(t*.045)*.017;
    float3 sky=lerp(float3(.72,.35,.17),float3(.10,.14,.19),smoothstep(.15,1,uv.y));
    float2 sunDelta=(uv-float2(.66,.68))*float2(.78,1);
    float sun=1-smoothstep(.115,.119,length(sunDelta));
    sky+=float3(.23,.10,.025)*(1-smoothstep(.10,.41,length(sunDelta)));
    sky=lerp(sky,float3(.98,.68,.35),sun);
    float farR=.45+ridge(x+.2,12),midR=.32+ridge(x+1.6,19),nearR=.17+ridge(x+.5,10);
    sky=lerp(sky,float3(.37,.22,.17),1-smoothstep(farR-.003,farR+.003,uv.y));
    sky=lerp(sky,float3(.22,.15,.13),1-smoothstep(midR-.003,midR+.003,uv.y));
    sky=lerp(sky,float3(.075,.064,.056),1-smoothstep(nearR-.003,nearR+.003,uv.y));
    float2 dustUV=uv*float2(23,19)+float2(t*.13,-t*.035);
    float2 cell=floor(dustUV);float2 loc=frac(dustUV)-float2(hash(cell),hash(cell+7));
    float dust=(1-smoothstep(.012,.064,length(loc)))*hash(cell+17)*.32;
    sky+=float3(.96,.70,.40)*dust;
    sky*=1-.32*saturate(dot(p,p)*.53);sky+=grain*.024;
    sky=lerp(sky,float3(.045,.039,.034),1-smoothstep(.03,.23,uv.y));
    return fixed4(saturate(sky),1);
   }
   ENDCG
  }
 }
 Fallback Off
}
