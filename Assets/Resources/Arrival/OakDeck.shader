Shader "Skyborne/Weathered landing boards"
{
    Properties { _Grain("Oak figure",2D)="gray"{} _Occlusion("Sky visibility at deck level",2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "../FlightLandscape/ValleyLighting.cginc"
            sampler2D _Grain, _Occlusion;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 pos:SV_POSITION; half3 painted:COLOR; float4 coords:TEXCOORD0; half up:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos=UnityObjectToClipPos(v.vertex);
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                half3 normal=FacingSurface(v.normal,p);
                half3 lit=v.color.rgb * ValleyIrradiance(normal,SunExposure(p));
                half mist=1.-exp2(-length(p-_WorldSpaceCameraPos)*.005);
                o.painted=lerp(lit,_ValleyHaze.rgb,mist*mist);
                o.coords=float4(v.uv,(v.uv*float2(18,11)-float2(7,4))/float2(2.3,1.03));
                o.up=saturate(normal.y);
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                half ambient=tex2D(_Occlusion,i.coords.xy).r;
                half grain=tex2D(_Grain,i.coords.zw).r;
                half finish=lerp(1.,(.65+.35*ambient)*(.68+.63*grain),i.up);
                return half4(ValleyOutputColor(i.painted*finish),1.);
            }
            ENDCG
        }
    }
}
