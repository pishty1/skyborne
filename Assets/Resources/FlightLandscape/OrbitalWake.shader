Shader "Flock/Orbital Wake"
{
    Properties { _PassWeights ("Encounter light", Vector) = (0,0,0,0) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct Input
            {
                float4 vertex : POSITION;
                float3 tangentAlongPath : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                half2 edgeAndLight : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float4 _PassWeights;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 view = UnityObjectToViewPos(v.vertex);
                float3 tangent = mul((float3x3)UNITY_MATRIX_MV, v.tangentAlongPath);
                float3 side = cross(view, tangent);
                side *= rsqrt(max(dot(side, side), .0001));
                float encounterLight = v.color.a < .25 ? _PassWeights.x : v.color.a < .75 ? _PassWeights.y : _PassWeights.z;
                float age = v.uv.y;
                float taper = 1. - smoothstep(.12, 1., age);
                float width = (.32 + .18 * encounterLight) * (.1 + .9 * taper);
                float3 edge = view + side * (v.uv.x * width);
                o.vertex = mul(UNITY_MATRIX_P, float4(edge, 1));
                // Orbit traces soften before crossing either eye, even in a close flyby.
                float nearFade = smoothstep(2.7, 8.0, length(view));
                float ink = smoothstep(0.,.045,age) * taper * nearFade;
                o.color = fixed4(v.color.rgb, ink * (.48 + .26 * encounterLight));
                float beat = .5 + .5 * cos(age * 10.2 + _Time.y * 1.1);
                o.edgeAndLight = half2(v.uv.x, (.19 + .36 * encounterLight) * beat * beat);
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                half across = abs(i.edgeAndLight.x);
                half core = 1. - smoothstep(.12, .62, across);
                fixed3 color = lerp(i.color.rgb, fixed3(1,.95,.79), i.edgeAndLight.y + core * .16);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color = GammaToLinearSpace(color);
                #endif
                return fixed4(color, i.color.a * (1. - smoothstep(.15, 1., across)));
            }
            ENDCG
        }
    }
}
