Shader "Euphoria/CampaignMenuInk" {
 Properties {_MainTex("Font atlas",2D)="white"{} _Color("Tint",Color)=(1,1,1,1) _ZTest("Depth",Float)=4 _LogoInk("Stamped logo",Float)=0}
 SubShader { Tags {"Queue"="Transparent+125" "RenderType"="Transparent"}
 Pass { Cull Off ZWrite Off ZTest [_ZTest] Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 sampler2D _MainTex;fixed4 _Color;float _LogoInk;
 struct appdata{float4 vertex:POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct v2f{float4 pos:SV_POSITION;float2 uv:TEXCOORD0;fixed4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
 v2f vert(appdata v){v2f o;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_OUTPUT(v2f,o);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.uv;o.color=v.color;return o;}
 fixed4 frag(v2f i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);fixed4 c=i.color*_Color;c.a*=tex2D(_MainTex,i.uv).a;float grain=frac(sin(dot(floor(i.uv*2400),float2(127.1,311.7)))*43758.5453);c.rgb*=lerp(1,.92+grain*.095,_LogoInk);return c;}
 ENDCG
 } } Fallback Off
}
