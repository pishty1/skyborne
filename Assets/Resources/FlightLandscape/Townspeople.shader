Shader "Flock/Townspeople"
{
    Properties { _Stride ("Step",Float) = 0 }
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
            #include "ValleyLighting.cginc"
            float _Stride;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 vertex:SV_POSITION; fixed3 tint:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                v.vertex.z += .19*v.uv.x*_Stride;
                v.vertex.y += .045*max(0.,v.uv.x*_Stride);
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                half3 light=ValleyIrradiance(FacingSurface(v.normal,p),SunExposure(p));
                half3 tint=lerp(v.color.rgb*light,half3(1.,.75,.43),(1.-step(.25,v.color.a))*_SkyCycle.w);
                float haze=1.-exp2(-length(p-_WorldSpaceCameraPos)*.0037);
                o.tint=ValleyOutputColor(lerp(tint,_ValleyHaze.rgb,haze*haze));
                o.vertex=UnityObjectToClipPos(v.vertex); return o;
            }
            fixed4 frag(Output i):SV_Target { return fixed4(i.tint,1); }
            ENDCG
        }
    }
}
