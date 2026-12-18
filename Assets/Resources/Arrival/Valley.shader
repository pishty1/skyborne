Shader "Skyborne/Upper valley" {
 Properties { _Rail ("Railway",Float)=0 }
 SubShader { Pass { Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 #include "Dawn.cginc"
 float4 _RoadOrigin;
 float _Rail;
 struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Output { float4 pos:SV_POSITION; half3 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
 Output vert(Input v) {
     Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     o.pos=UnityObjectToClipPos(v.vertex);
     float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
     float3 local=world-_RoadOrigin.xyz;
     float4 haze=DawnMist(world-_WorldSpaceCameraPos,local);
     float3 n=UnityObjectToWorldNormal(v.normal);
     float3 pigment=v.color.rgb;
     float sun=saturate(dot(n,float3(.48,.67,.56)));
     float3 tint=float3(.32,.41,.54)+sun*float3(.72,.42,.18);
     float3 c=pigment*tint*lerp(.74,1.12,saturate(local.y*.32));
     float window=_Rail*step(.9,pigment.r)*step(.48,pigment.g);
     c=lerp(c,float3(1,.76,.39),window);
     o.color=lerp(c,haze.rgb,haze.a*lerp(.92,.41,_Rail));
     #ifndef UNITY_COLORSPACE_GAMMA
     o.color=GammaToLinearSpace(o.color);
     #endif
     return o;
 }
 half4 frag(Output i):SV_Target { return half4(i.color,1); }
 ENDCG
 } } }
