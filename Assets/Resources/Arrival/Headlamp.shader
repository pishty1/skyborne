Shader "Skyborne/Headlamp in mist" {
 Properties { _Strength ("Intensity", Float)=1
 _Beam ("Beam",Float)=0 }
 SubShader { Tags { "DisableBatching"="True" "Queue"="Transparent" "RenderType"="Transparent" } Pass {
 Cull Back ZWrite Off Blend One One
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 half _Strength, _Beam;
 struct Input {float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
 Output vert(Input v) {Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
 float3 lampVertex=v.vertex.xyz;
 if(_Beam<.5 && _Strength>.9) lampVertex*=1+min(1.4,length(UnityObjectToViewPos(float3(0,0,0)))*.016);
 o.pos=UnityObjectToClipPos(float4(lampVertex,1)); o.uv=v.uv*2-1; return o;}

 half4 frag(Output i):SV_Target {float r=dot(i.uv,i.uv);
 float light=saturate(1-r)*(.19*exp2(-6*r)+1.37*exp2(-100*r));
 if(_Beam>.5) {
     float t=i.uv.y*.5+.5;
     float width=.11+.89*t;
     float crossSection=i.uv.x/width;
     light=exp2(-5*crossSection*crossSection)*(1-t)*(1-t)*smoothstep(0.,.06,t);
 }
 return half4(float3(1,.79,.47)*light*_Strength,1);}
 ENDCG
 } } }
