Shader "Flock/Outer Highlands"
{
    Properties { [HideInInspector] _RockGrain ("Cliff grain", 2D) = "gray" {}
                 [HideInInspector] _Quarter ("Town quarter", Float) = 0
                 [HideInInspector] _ScoutLamp ("Scout lantern", Color) = (0,0,0,0)
                 [HideInInspector] _LampLitAt ("Lantern lit at", Float) = 0 }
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
            #include "UnityCG.cginc"
            #include "ValleyLighting.cginc"
            sampler2D _RockGrain;
            half _Quarter;
            half4 _ScoutLamp;
            float _LampLitAt;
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
                half3 tint : COLOR;
                float4 bedding : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Interpolator vert(Input v)
            {
                Interpolator o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Interpolator, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                float3 p = mul(unity_ObjectToWorld, v.vertex).xyz;
                half exposure = SunExposure(p);
                half3 lit = v.color.rgb * ValleyIrradiance(FacingSurface(v.normal, p), exposure);
                half alpine = step(.25, v.color.a) * (1. - step(.75, v.color.a));
                half snow = alpine * smoothstep(.60, .74, v.color.g);
                half alpenglow = snow * (.38 + .62 * exposure) * (.26 * _SkyCycle.y + .36 * _SkyCycle.z);
                lit = lerp(lit, lerp(half3(1.,.77,.61), half3(.99,.58,.57), _SkyCycle.z), alpenglow);
                half lamp = (1. - step(.25, v.color.a)) * (1. - smoothstep(-.18, .06, _SkySun.y));
                if (_Quarter > 0. && v.color.a > .015 && v.color.a < .25)
                {
                    half bedtime = .56 + .48*v.color.a + .015*_Quarter;
                    half wake = .85 + .33*v.color.a + .013*_Quarter;
                    half asleep = smoothstep(bedtime,bedtime+.015,_SkyCycle.x)*(1.-smoothstep(wake,wake+.02,_SkyCycle.x));
                    lamp *= 1.-asleep;
                }
                lit = lerp(lit, half3(1.,.71,.38), lamp);
                if (v.color.a > .006 && v.color.a < .010)
                    lit = lerp(lit, _ScoutLamp.rgb, _ScoutLamp.a * smoothstep(0., 1.2, _Time.y - _LampLitAt));
                float density = lerp(.0037, .0019, lamp);
                half haze = 1. - exp2(-length(p - _WorldSpaceCameraPos) * density);
                o.tint = lerp(lit, _ValleyHaze.rgb, haze * haze);
                // Broad folded strata continue across adjacent rock faces. Snow
                // softens their relief. The coordinates stay fixed in the land.
                o.bedding.xy = float2(.015*p.x + .021*p.z, .018*p.y - .008*p.z);
                o.bedding.z = .047*p.y + .014*p.x - .009*p.z +
                    .54*sin(.024*p.x + .017*p.z) + .29*sin(.048*p.x - .031*p.z);
                o.bedding.w = alpine * (1. - .88*snow) * (1. - .72*haze*haze);
                return o;
            }
            half4 frag(Interpolator i) : SV_Target
            {
                half3 color = i.tint;
                if (i.bedding.w > .001)
                {
                    half grain = tex2D(_RockGrain, i.bedding.xy).r;
                    float level = i.bedding.z + 1.05*grain;
                    half band = frac(level);
                    half seam = smoothstep(.03,.13,band) * (1. - smoothstep(.18,.34,band));
                    half dark = smoothstep(.39,.49,band) * (1. - smoothstep(.62,.78,band));
                    half filterWidth = saturate(1. - 5.*fwidth(level));
                    half exposed = .20 + .80*smoothstep(.34,.68,grain);
                    half relief = (.14*seam - .09*dark)*filterWidth*exposed + .25*(grain - .50);
                    color *= 1. + i.bedding.w * relief;
                }
                return half4(ValleyOutputColor(color), 1.);
            }
            ENDCG
        }
    }
}
