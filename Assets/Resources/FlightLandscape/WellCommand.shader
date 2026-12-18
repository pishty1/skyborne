Shader "Flock/Well Command"
{
    Properties
    {
        _Hold ("Gather strength", Range(0,1)) = 0
        _WaveFront ("Release front in metres", Float) = -1
        _WaveRadius ("Release radius", Float) = 49
        _Voice ("Star", Float) = 0
        _Resonance ("Harmonic strength", Range(0,1)) = 0
        _VoiceColor ("Star pigment", Color) = (1,.9,.7,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+2" "RenderType"="Transparent" "IgnoreProjector"="True" }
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
            float _Hold, _WaveFront, _WaveRadius, _Voice, _Resonance;
            fixed4 _VoiceColor;
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Output, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = v.vertex.xyz;
                o.color = v.color;
                o.uv = v.uv;
                fixed3 pearl = lerp(_VoiceColor.rgb, fixed3(1.,.98,.90), .68);
                o.color.rgb = lerp(.62 * _VoiceColor.rgb, pearl, smoothstep(.62, .94, v.color.g));
                if (v.uv.y < .5)
                {
                    float twist = _Time.y * .55 + _Hold * (1.3 + v.uv.x * 1.4);
                    float s, c;
                    sincos(twist, s, c);
                    p.xz = float2(c * p.x - s * p.z, s * p.x + c * p.z) * (1.2 - .45 * _Hold);
                    p.y *= 1.1 - .5 * _Hold;
                    o.color.a *= .62 + .38 * _Hold;
                    if (_Hold <= 0.) p = 0.;
                }
                else if (v.uv.y < 1.5)
                {
                    float travel = saturate(_WaveFront / max(1., _WaveRadius));
                    p *= _WaveFront + v.uv.x * (.34 + .68 * travel);
                    p.y += v.uv.x * (.32 + .35 * travel);
                    o.color.a *= 1. - smoothstep(.78 * _WaveRadius, _WaveRadius + 20., _WaveFront);
                    if (_WaveFront < 0.) p = 0.;
                }
                else
                {
                    // The slowly rotating standing-wave shape opens with the chord.
                    float s, c;
                    sincos(_Time.y * .18 + _Voice, s, c);
                    p.xz = float2(c * p.x - s * p.z, s * p.x + c * p.z);
                    p *= .68 + _Resonance * .66;
                    o.color.rgb = lerp(_VoiceColor.rgb, fixed3(1,.97,.90), .36);
                    o.color.a *= _Resonance * .91;
                    if (abs(v.uv.y - 2. - _Voice) > .25 || _Resonance <= 0.) p = 0.;
                }
                o.color.a *= smoothstep(3.5, 8.5, length(UnityObjectToViewPos(p)));
                #ifndef UNITY_COLORSPACE_GAMMA
                    o.color.rgb = GammaToLinearSpace(o.color.rgb);
                #endif
                o.vertex = UnityObjectToClipPos(float4(p, 1));
                return o;
            }
            fixed4 frag(Output i) : SV_Target
            {
                fixed4 color = i.color;
                if (i.uv.y < .5)
                {
                    float inward = frac(i.uv.x * 2.4 - _Time.y * .72);
                    color.a *= .16 + .84 * smoothstep(.12, .47, inward) * (1. - smoothstep(.73, .93, inward));
                    color.a *= smoothstep(0., .065, i.uv.x) * (1. - smoothstep(.97, 1., i.uv.x));
                }
                return color;
            }
            ENDCG
        }
    }
}
