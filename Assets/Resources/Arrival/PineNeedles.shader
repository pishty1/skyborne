Shader "Skyborne/Roadside pine needles" {
 Properties { _MainTex ("Pine atlas", 2D) = "white" {} }
 SubShader { Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
 Pass { Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 #include "Dawn.cginc"
 sampler2D _MainTex;
 struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 haze:TEXCOORD1; fixed shade:COLOR; half rim:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
 Output vert(Input v) {
     Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
     o.pos=UnityObjectToClipPos(v.vertex); o.uv=v.uv; o.shade=v.color.r;
     float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
     float3 ray=world-_WorldSpaceCameraPos; float d=length(ray);
     o.haze=DawnMist(ray,v.vertex.xyz);
     o.rim=exp2(-11*(1-saturate(dot(normalize(ray),MorningSun))))*smoothstep(0,12,v.vertex.y);
     #ifndef UNITY_COLORSPACE_GAMMA
     o.haze.rgb=GammaToLinearSpace(o.haze.rgb);
     #endif
     return o;
 }
 half4 frag(Output i):SV_Target {
     half4 pine=tex2D(_MainTex,i.uv); clip(pine.a-.32);
     half3 needles=pine.rgb*i.shade*half3(.29,.38,.50);
     needles+=half3(.37,.138,.041)*i.rim*(.29+1-pine.a);
     return half4(lerp(needles,i.haze.rgb,i.haze.a),1);
 }
 ENDCG
 } } }
