Shader "Flock/Painted Land"
{
    Properties
    {
        [HideInInspector] _CloudSea ("Cloud sea", Float) = 0
        [HideInInspector] _SelfLit ("Crystal light", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ SKYBORNE_STAR_FADE
            #include "UnityCG.cginc"
            #include "ValleyLighting.cginc"
            half _CloudSea, _SelfLit;

            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Interpolator
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                #if defined(SKYBORNE_STAR_FADE)
                    float3 fromHead : TEXCOORD0;
                    float3 surface : TEXCOORD1;
                #endif
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Interpolator vert(Input v)
            {
                Interpolator o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Interpolator, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                float3 position = mul(unity_ObjectToWorld, v.vertex).xyz;
                #if defined(SKYBORNE_STAR_FADE)
                    #if defined(USING_STEREO_MATRICES)
                        float3 head = .5 * (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]);
                    #else
                        float3 head = _WorldSpaceCameraPos;
                    #endif
                    o.fromHead = position - head;
                    o.surface = v.vertex.xyz;
                #endif
                half3 normal = FacingSurface(v.normal, position);
                half exposure = SunExposure(position);
                half3 lit = v.color.rgb * ValleyIrradiance(normal, exposure);
                if (_CloudSea > .5)
                {
                    half crest = saturate((position.y + 29.) * .069);
                    half edge = exposure * (.24 + .54 * crest + .22 * saturate(dot(normal, _SkySun.xyz)));
                    // Pink at first light, amber above the cloud tops as the sun
                    // clears the ridge. Dusk leaves cooler lavender in the troughs.
                    half3 dawn = lerp(half3(.81,.43,.56), half3(1.,.82,.50), crest);
                    half3 dusk = lerp(half3(.54,.34,.56), half3(1.,.56,.36), crest);
                    lit = lerp(lit, dawn, _SkyCycle.y * edge * .59);
                    lit = lerp(lit, dusk, _SkyCycle.z * edge * .51);
                }
                lit = lerp(lit, v.color.rgb, _SelfLit);
                float distanceToEye = length(position - _WorldSpaceCameraPos);
                float haze = 1.0 - exp2(-distanceToEye * .005);
                lit = lerp(lit, _ValleyHaze.rgb, haze * haze * (1. - .7 * _SelfLit));
                o.color = half4(ValleyOutputColor(lit), v.color.a);
                return o;
            }
            fixed4 frag(Interpolator i) : SV_Target
            {
                #if defined(SKYBORNE_STAR_FADE)
                    // Dissolve the approaching surface from 7 m to 3.5 m, with
                    // a pattern attached to the mesh so the eyes see the same gaps.
                    float distanceSquared = dot(i.fromHead, i.fromHead);
                    if (distanceSquared < 49.)
                    {
                        float coverage = smoothstep(3.5 * 3.5, 49., distanceSquared);
                        float3 cell = floor(i.surface * 64.);
                        float threshold = frac(dot(cell, float3(.75487767, .56984029, .43857902)));
                        clip(coverage - max(threshold, .0001));
                    }
                #endif
                return i.color;
            }
            ENDCG
        }
    }
}
