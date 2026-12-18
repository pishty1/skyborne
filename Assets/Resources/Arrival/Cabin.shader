Shader "Skyborne/Saloon cabin" {
 Properties {
    _MainTex ("Face", 2D) = "white" {}
    _Lit ("Backlit", Float) = 0
 }
 SubShader { Tags { "RenderType"="Opaque" }
 Pass {
 Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 half _Lit;
 float4 _Morning;
 struct Input {float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Output {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; float3 local:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
 Output vert(Input v) {
    Output o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(Output,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos=UnityObjectToClipPos(v.vertex);
    o.uv=v.uv;
    o.local=v.vertex.xyz;
    half3 n=UnityObjectToWorldNormal(v.normal);
    half3 view=normalize(WorldSpaceViewDir(v.vertex));
    half edge=pow(1-saturate(abs(dot(n,view))),3);
    half sky=saturate(.48+.52*n.y);
    half spec=pow(saturate(dot(n,normalize(view+half3(-.45,.8,.35)))),20);
    half3 finish=v.color.rgb*(half3(.48,.41,.35)+half3(.36,.46,.57)*sky);
    finish+=half3(.11,.13,.15)*edge+spec*.14;
    finish+=half3(.071,.035,.008)*saturate(-n.y);
    // Cool skylight under the viaduct, then low warm sun through the passenger window.
    half chrome=1-step(.02,length(v.color.rgb-half3(.659,.639,.592)));
    half highlight=pow(saturate(dot(n,normalize(view+half3(.6,.68,-.33)))),12);
    finish+=chrome*(half3(.36,.29,.19)*highlight+half3(.06,.085,.12)*sky);
    finish*=1-.43*_Morning.x;
    finish+=half3(.17,.076,.022)*(_Morning.y+.055*_Morning.z)*sky*(.5+v.color.r);
    // Only the walnut stock carries grain. Leather and paper keep their own finishes.
    half walnut=1-step(.006,length(v.color.rgb-half3(.412,.271,.184)));
    o.color=half4(lerp(finish,v.color.rgb,_Lit),walnut);
    #ifndef UNITY_COLORSPACE_GAMMA
    o.color.rgb=GammaToLinearSpace(o.color.rgb);
    #endif
    return o;
 }
 half4 frag(Output i):SV_Target {
    half3 c=tex2D(_MainTex,i.uv).rgb*i.color.rgb;
    if(_Lit<.5) {
        float2 p=i.local.xy+i.local.z*float2(.52,.09);
        float grain=frac(52.982*frac(dot(floor(p*1100.),float2(.06711,.00584))));
        float footprint=max(fwidth(p.x),fwidth(p.y));
        c*=1+.095*(grain-.5)*(1-smoothstep(.0005,.002,footprint));
        float wood=sin(p.y*924+3*sin(p.x*28+p.y*88)+.9*sin(p.x*119));
        c*=1+.09*wood*i.color.a*(1-smoothstep(.002,.008,footprint));
    }
    return half4(c,1);
 }
 ENDCG
 } } }
