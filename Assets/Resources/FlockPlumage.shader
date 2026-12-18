Shader "Flock/Plumage"
{
    Properties
    {
        [HideInInspector] _ReplyA ("First singer", Vector) = (0,0,0,0)
        [HideInInspector] _ReplyB ("Second singer", Vector) = (0,0,0,0)
        [HideInInspector] _ReplyColorA ("First note", Color) = (1,1,1,1)
        [HideInInspector] _ReplyColorB ("Second note", Color) = (1,1,1,1)
        [HideInInspector] _WaveColor ("Released star", Color) = (1,1,1,1)
        [PerRendererData] _WingResponse ("Wave on wings", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling forcemaxcount:128
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "FlightLandscape/ValleyLighting.cginc"
            float4 _ReplyA, _ReplyB;
            half4 _ReplyColorA, _ReplyColorB;
            half4 _WaveColor;
            UNITY_INSTANCING_BUFFER_START(Bird)
                UNITY_DEFINE_INSTANCED_PROP(float, _WingResponse)
            UNITY_INSTANCING_BUFFER_END(Bird)

            struct AppData
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed3 tint : COLOR;
                UNITY_FOG_COORDS(0)
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(AppData v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Size is an immutable per-bird trait, so the phase and feather band
                // persist when a bird switches LOD or moves between instance batches.
                float seed = saturate((length(unity_ObjectToWorld._m00_m10_m20) - .88) / .25);
                float plumage = min(floor(seed * 12.), 11.);
                float wings = floor(plumage / 3.);
                float tail = plumage - wings * 3.;
                if (v.uv.y < 0. && v.vertex.z < -.8)
                {
                    bool outer = abs(v.vertex.x) > .2;
                    if (tail == 1.)
                    {
                        v.vertex.z = outer ? -1.18 : -1.33;
                        v.vertex.x *= 1.50;
                    }
                    if (tail == 2.)
                    {
                        v.vertex.z = outer ? -.87 : -1.55;
                        v.vertex.x *= .79;
                    }
                }
                float wing = saturate(v.uv.y);
                float beat = _Time.y * (4.05 + 1.1 * seed) + 23.31 * seed;
                float activity = smoothstep(-.2, .65, sin(_Time.y * .65 + 17.83 * seed));
                float span = max(abs(v.vertex.x) - .12, 0);
                float tip = smoothstep(.70, 1.80, span);
                half response = UNITY_ACCESS_INSTANCED_PROP(Bird, _WingResponse);
                float angle = wing * (.025 + (.04 + .26 * activity) * sin(beat - .55 * tip));
                angle = lerp(angle, wing * (.23 - .13 * tip), response);
                float sine, cosine;
                sincos(angle, sine, cosine);
                float side = sign(v.vertex.x);
                float localY = v.vertex.y - .09;
                v.vertex.x += side * (span * (cosine - 1) - localY * sine);
                v.vertex.y += span * sine + localY * (cosine - 1);
                float3 normal = v.normal;
                normal.xy = float2(cosine * normal.x - side * sine * normal.y,
                                   side * sine * normal.x + cosine * normal.y);
                normal = UnityObjectToWorldNormal(normal);
                fixed3 baseColor = v.color.rgb;
                fixed3 accent = seed < .25 ? fixed3(1,.64,.26) : seed < .50 ? fixed3(.25,.77,.70) :
                                seed < .75 ? fixed3(.94,.75,.32) : fixed3(.95,.49,.36);
                baseColor = lerp(baseColor, accent, v.uv.x);
                if (v.uv.y > 1.5)
                {
                    bool pale = wings == 3. || (side < 0. ? wings == 1. : wings == 2.);
                    baseColor = lerp(baseColor, pale ? fixed3(.99,.94,.77) : fixed3(.08,.15,.21), .90);
                }
                float3 centre = unity_ObjectToWorld._m03_m13_m23;
                half3 light = ValleyIrradiance(normal, SunExposure(centre));
                // A little blue skylight passes through the primaries. Banking
                // birds remain readable from below on the dark half of the orbit.
                half transmission = (.14 + .18 * saturate(-normal.y)) * wing * _SkyCycle.w;
                light += half3(.22,.29,.47) * transmission;
                half3 lit = baseColor * light;
                float3 toEye = centre - _WorldSpaceCameraPos;
                // Thin air softens the value contrast of distant flights. Near
                // wings keep their dark primary feathers against the cloud sea.
                half haze = smoothstep(55. * 55., 170. * 170., dot(toEye, toEye));
                o.tint = ValleyOutputColor(lerp(lit, _ValleyHaze.rgb, .29 * haze));
                // The crest opens the primaries into a glide. The inner wing
                // catches the star's pigment and the outer feathers catch pearl.
                half feather = wing * smoothstep(.33, 1.28, span);
                half3 sheen = lerp(_WaveColor.rgb, half3(1., .98, .88), .44 * tip);
                o.tint = lerp(o.tint, sheen, response * feather);
                // The two sources follow their actual singing birds' interpolated poses.
                if (_ReplyA.w + _ReplyB.w > 0.)
                {
                    float3 a = centre - _ReplyA.xyz, b = centre - _ReplyB.xyz;
                    half first = _ReplyA.w * step(dot(a, a), .001);
                    half second = _ReplyB.w * step(dot(b, b), .001);
                    o.tint = lerp(o.tint, _ReplyColorA.rgb, first * feather);
                    o.tint = lerp(o.tint, _ReplyColorB.rgb, second * feather);
                }
                o.position = UnityObjectToClipPos(v.vertex);
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }
            fixed4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 col = fixed4(i.tint, 1);
                UNITY_APPLY_FOG(i.fogCoord, col);
                return col;
            }
            ENDCG
        }
    }
}
