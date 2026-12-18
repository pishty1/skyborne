Shader "Skyborne/Condensation on cabin two"
{
    Properties { _Cloth("Cloth centre and sweep", Vector) = (.5,.5,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            float4 _Cloth;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                float2 uv = i.uv;
                float2 d = uv - _Cloth.xy;
                // Preserve a wider trailing arc for a moment between strokes.
                float wipe = (1-smoothstep(.06,.145,length(d*float2(1.85,1.0)))) * _Cloth.z;
                float trail = (1-smoothstep(.065,.15,length((uv-_Cloth.wy)*float2(1.5,1.1)))) * _Cloth.z;
                float edge = smoothstep(.30,.50,max(abs(uv.x-.5),abs(uv.y-.5)));
                float waver = .5+.5*sin(uv.x*387. + .5*sin(uv.y*21.) + 2.1*sin(uv.x*57.));
                float runoff = pow(waver,12.) * (.5+.5*sin(uv.y*13.+11.*sin(uv.x*36.)));
                float mist = (.37+.23*edge+.08*runoff)*(1.-max(wipe,.74*trail));
                return half4(.60,.70,.69,mist+.075);
            }
            ENDCG
        }
    }
}
