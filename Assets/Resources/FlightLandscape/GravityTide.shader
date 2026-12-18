Shader "Flock/Gravity Tide"
{
    Properties
    {
        _TideColor ("Charged gas", Color) = (.42,.87,.79,1)
        _Phase ("Well phase", Range(0,1)) = 0
        _Surge ("Field strength", Range(0,1)) = 0
    }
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
            struct Input { float4 vertex:POSITION; fixed4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 vertex:SV_POSITION; fixed4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO };
            float _Surge, _Phase;
            fixed4 _TideColor;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output,o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.vertex.xyz;
                float visibility = v.color.a * _Surge;
                float glow;
                if (v.uv.y > .5)
                {
                    float travel = frac(_Phase * 3.0 + v.uv.y * .5);
                    p.xz *= lerp(2.9,46.0,travel);
                    p.y += travel * 2.9;
                    visibility *= smoothstep(0,.08,travel) * (1.-smoothstep(.55,1.,travel));
                    glow = .4;
                }
                else
                {
                    p.xz *= .56 + .44 * _Surge;
                    p.y *= .32 + .68 * _Surge;
                    glow = .5 + .5 * cos(v.uv.x*17.0 - _Phase*19.0);
                    visibility *= .45 + glow*.46;
                }
                visibility *= smoothstep(3.0, 9.0, length(UnityObjectToViewPos(p)));
                o.vertex = UnityObjectToClipPos(float4(p,1));
                o.color = fixed4(lerp(_TideColor.rgb, fixed3(1,.965,.815), glow * .66),visibility);
                return o;
            }
            fixed4 frag(Output i):SV_Target { return i.color; }
            ENDCG
        }
    }
}
