Shader "Flock/Valley Flow"
{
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
            #include "ValleyLighting.cginc"
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                float3 position = mul(unity_ObjectToWorld, v.vertex).xyz;
                float eyeDistance = length(position - _WorldSpaceCameraPos);
                half3 normal = FacingSurface(v.normal, position);
                half3 light = ValleyIrradiance(normal, SunExposure(position));
                half3 water = v.color.rgb * light;
                // Cool skylight still penetrates the cascades after dark.
                water = lerp(water, v.color.rgb * half3(.33,.49,.73), .38 * _SkyCycle.w);
                half alpha = v.color.a;
                if (v.uv.y > 1.5)
                {
                    half3 seed = lerp(v.color.rgb, half3(.65,.81,.94), _SkyCycle.w);
                    water = seed * (.58 + .42 * light);
                    alpha *= smoothstep(5., 11., eyeDistance);
                }
                float haze = 1. - exp2(-eyeDistance * .004);
                o.color = half4(ValleyOutputColor(lerp(water, _ValleyHaze.rgb, haze * haze)), alpha);
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                fixed4 color = i.color;
                if (i.uv.y > 1.5)
                {
                    // Short golden drifts travel upwards with several metres
                    // of clear air between them.
                    float drift = frac((i.uv.y - 2.) * 4.2 - _Time.y * .23 + i.uv.x * .61);
                    color.a *= smoothstep(.56, .73, drift) * (1. - smoothstep(.83, .99, drift));
                }
                else
                {
                    float strand = sin(i.uv.x * 32. + 2.1 * i.uv.y) * .36;
                    float spill = frac(i.uv.y * 4.5 + strand - _Time.y * .53);
                    color.rgb *= 1. + (.10 + .10 * sin(i.uv.x * 43.)) * smoothstep(.54, .73, spill) * (1. - smoothstep(.78, .97, spill));
                }
                return color;
            }
            ENDCG
        }
    }
}
