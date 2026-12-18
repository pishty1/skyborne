Shader "Skyborne/Station lithograph"
{
    Properties { _MainTex("Printed paper", 2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../FlightLandscape/ValleyLighting.cginc"
            sampler2D _MainTex;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 light:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.uv;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.light=ValleyIrradiance(FacingSurface(v.normal,p),SunExposure(p));
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                half3 ink=tex2D(_MainTex,i.uv).rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                ink=LinearToGammaSpace(ink);
                #endif
                return half4(ValleyOutputColor(ink*i.light),1.);
            }
            ENDCG
        }
    }
}
