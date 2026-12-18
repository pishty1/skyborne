Shader "Skyborne/Reception" {
 SubShader { Pass { Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 float _Keeper, _Speech, _Nod;
 struct Input {float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 pos:SV_POSITION; float3 p:TEXCOORD0; half3 rgb:COLOR; UNITY_VERTEX_OUTPUT_STEREO};
 Output vert(Input v) {
    Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=v.vertex.xyz;
    if(_Keeper>.5) {
        // Nod about the neck. The mouth and chin follow the voice envelope.
        float head=smoothstep(1.411,1.48,p.y);
        float jaw=smoothstep(1.425,1.5,p.y)*(1-smoothstep(1.5,1.535,p.y))*step(p.z,.247);
        float lips=step(abs(p.y-1.505),.006)*step(p.z,.202)*step(abs(p.x),.032);
        p.y+=_Speech*(lips*(p.y-1.505)*1.65-jaw*.006);
        float a=head*_Nod;
        p.yz=mul(float2x2(cos(a),-sin(a),sin(a),cos(a)),p.yz-float2(1.45,.28))+float2(1.45,.28);
    }
    o.pos=UnityObjectToClipPos(float4(p,1));
    o.p=p;
    float side=saturate(dot(v.normal,float3(-.42,.77,-.47)));
    o.rgb=v.color.rgb*(.64+.36*side);
    return o;
 }
 half4 frag(Output i):SV_Target {
    float3 p=i.p;
    float3 d=float3(abs(p.x)-1.87,p.y-1.82,p.z+.15);
    float3 key=p-float3(-.38,1.67,-.37);
    float3 light=float3(.43,.47,.54)+float3(1.45,.79,.3)*exp2(-dot(d,d)*2.1)
        +float3(.84,.58,.32)*exp2(-dot(key,key)*.97);
    float glow=exp2(-dot(d*float3(1.8,1,2),d*float3(1.8,1,2))*13);
    float3 c=i.rgb*light+float3(.62,.41,.17)*glow;
    if(_Keeper>.5) c+=i.rgb*float3(.20,.17,.14);
    #ifndef UNITY_COLORSPACE_GAMMA
    c=GammaToLinearSpace(c);
    #endif
    return half4(c,1);
 }
 ENDCG
 } } }
