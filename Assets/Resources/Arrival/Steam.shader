Shader "Skyborne/Exhaust" {
 SubShader { Tags { "DisableBatching"="True" "Queue"="Transparent" "RenderType"="Transparent" }
 Pass { Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 float _Elapsed;
 struct Input {float4 vertex:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 pos:SV_POSITION; half3 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO};
 Output vert(Input v) {
    Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float phase=v.vertex.z*251.33;
    float age=frac(_Elapsed/3.2+v.vertex.z);
    float radius=.23+age*(3.8+sin(phase*1.73));
    float3 p=float3(-30*age,5.2*sqrt(age)+age*sin(phase*1.31),age*(1.4+cos(phase*1.7)));
    float3 world=mul(unity_ObjectToWorld,float4(p,1)).xyz;
    world+=mul((float3x3)UNITY_MATRIX_I_V,float3(v.vertex.xy*radius,0));
    o.pos=UnityWorldToClipPos(world);
    o.uv=half3(v.vertex.xy,age);
    return o;
 }
 half4 frag(Output i):SV_Target {
    half a=saturate(1-dot(i.uv.xy,i.uv.xy));
    return half4(lerp(half3(.68,.62,.59),half3(.99,.79,.65),i.uv.z),a*a*(1-i.uv.z)*.58);
 }
 ENDCG
 } } }
