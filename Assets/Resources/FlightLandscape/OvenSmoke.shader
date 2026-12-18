Shader "Flock/Oven smoke"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "ValleyLighting.cginc"
            struct Input { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 vertex:SV_POSITION; half3 uv:TEXCOORD0; half3 tint:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Output,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float life=frac(_Time.y*.13+v.uv.x+v.uv.y);
                float2 corner=float2(v.color.r*2.-1.,v.color.g);
                float3 p=v.vertex.xyz-float3(corner.x,corner.y,0.);
                p.x+=life*life*3.8+.30*life*sin(life*5.+v.uv.y);
                p.y+=life*4.5;
                float3 world=mul(unity_ObjectToWorld,float4(p,1)).xyz;
                float spread=.20+life*.95;
                float3 right=normalize(cross(float3(0,1,0),_WorldSpaceCameraPos-world));
                world+=(right*corner.x+float3(0,corner.y*2.-1.,0))*spread;
                o.vertex=mul(UNITY_MATRIX_VP,float4(world,1));
                o.uv=half3(corner.x,corner.y*2.-1.,sin(life*3.14159));
                o.tint=ValleyOutputColor(lerp(half3(.76,.74,.69),_ValleyAmbient.rgb,.38));
                return o;
            }
            half4 frag(Output i):SV_Target
            {
                half soft=saturate(1.-dot(i.uv.xy,i.uv.xy));
                return half4(i.tint,.28*soft*soft*i.uv.z);
            }
            ENDCG
        }
    }
}
