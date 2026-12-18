Shader "Skyborne/Hotel at first light" {

 SubShader { Pass { Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 #include "Dawn.cginc"
 float4 _RoadOrigin;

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
     float sunlight=saturate(dot(n,float3(-.53,.75,.25)));
     float3 c=pigment*(float3(.51,.47,.47)+sunlight*float3(.42,.32,.23));
     float3 d=local-float3(10.5,2.6,115.8);
     d.x-=4*clamp(round(d.x*.25),-1.,1.);
     c+=float3(.4,.18,.056)*exp2(-dot(d,d)*.21);
     float pane=step(.97,pigment.r)*step(pigment.b,.42);
     c=lerp(c,float3(1,.724,.35),pane);
     o.color=lerp(c,haze.rgb,haze.a*(.81-.45*pane));
     #ifndef UNITY_COLORSPACE_GAMMA
     o.color=GammaToLinearSpace(o.color);
     #endif
     return o;
 }
 half4 frag(Output i):SV_Target { return half4(i.color,1); }
 ENDCG
 } } }
