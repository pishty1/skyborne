Shader "Flock/First Light"
{
    Properties
    {
        _Cirrus ("Planet bands and sun shafts", 2D) = "black" {}
        _SkyAtlas ("Cloud banks, high cirrus and night dust", 2D) = "black" {}
        [NoScaleOffset] _StarCatalog ("Stellar directions, magnitudes and colours", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _Cirrus, _SkyAtlas, _StarCatalog;
            float4 _StarCatalog_TexelSize;
            float4 _SkySun, _SkyCycle, _SkyWind;
            half4 _SkyHorizon, _SkyMid, _SkyZenith, _SkySunColor;

            struct Input
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 vertex : SV_POSITION;
                float3 ray : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Input v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(Varyings, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.ray = v.vertex.xyz;
                return o;
            }
            // Render the distant body in sky coordinates so both eyes see it at infinity.
            // Its inclined ring plane crosses in front of the lower hemisphere.
            float3 Celestial(float3 sky, float3 d)
            {
                const float3 axis = float3(.4313,.3651,.8250);
                const float3 right = float3(.8862,0,-.4633);
                const float3 up = float3(-.1692,.9310,-.3236);
                float depth = dot(d,axis);
                if (depth < .938) return sky;
                float2 screen = float2(dot(d,right),dot(d,up)) / (.142*depth);
                float2 p = float2(.9713*screen.x+.2377*screen.y,-.2377*screen.x+.9713*screen.y);
                float disc = dot(p,p);
                float flatten = .265;
                float radius = length(float2(p.x,p.y/flatten));
                float ring = smoothstep(1.29,1.35,radius)*(1.-smoothstep(2.02,2.07,radius));
                ring *= .78 - .57*(1.-smoothstep(.004,.012,abs(radius-1.72)));
                ring *= 1.-.57*(1.-smoothstep(.004,.018,abs(radius-1.87)));
                float dust = .5 + .5*cos(radius*210.);
                float3 sand = lerp(float3(.65,.57,.65),float3(.98,.800,.639),dust*.63+.23);
                // The night-side portion of the ring passes through the body's shadow.
                float3 ringP = float3(p,-p.y/flatten*.964);
                // Project the valley's sun into the tilted planet's local axes.
                float2 tangent = float2(dot(_SkySun.xyz, right), dot(_SkySun.xyz, up));
                float3 lightDir = float3(.9713*tangent.x+.2377*tangent.y,
                                        -.2377*tangent.x+.9713*tangent.y, -dot(_SkySun.xyz, axis));
                float alongLight = dot(ringP,lightDir);
                float impact = dot(ringP,ringP)-alongLight*alongLight;
                float shadow = (1.-smoothstep(.77,1.08,impact))*saturate(-alongLight*4.);
                sand *= (1.-shadow*.48) * lerp(float3(1,1,1), float3(.59,.63,.80), _SkyCycle.w);
                if (p.y >= 0.) sky = lerp(sky,sand,ring*.83);
                if (disc < 1.)
                {
                    float3 n = float3(p,sqrt(saturate(1.-disc)));
                    float lat = n.y*.964 + n.z*flatten;
                    half noise = tex2D(_Cirrus,float2(n.x*.23+lat*.32+.17,lat*1.18)).r;
                    float streak = .48 + .28*sin(lat*22. + noise*2.8) + .20*sin(lat*53.+noise*3.);
                    float3 clouds = lerp(float3(.64,.41,.40),float3(.97,.776,.585),saturate(streak));
                    float illumination = smoothstep(-.29,.82,dot(n,lightDir));
                    float3 shade = lerp(float3(.278,.335,.469),float3(.075,.095,.19),_SkyCycle.w);
                    float3 body = lerp(shade,clouds,illumination);
                    float limb = (1.-n.z)*(1.-n.z);
                    body = lerp(body,lerp(float3(.891,.75,.70),float3(.45,.62,.91),_SkyCycle.w),limb*.30);
                    sky = lerp(sky,body,lerp(.87,1.,_SkyCycle.w)*(1.-smoothstep(.986,1.,disc)));
                }
                if (p.y < 0.) sky = lerp(sky,sand,ring*.86);
                return sky;
            }

            // Upper-hemisphere address used by the atmosphere and the catalogue.
            float2 SkyUv(float3 dir)
            {
                return .5 + .5 * dir.xz / (abs(dir.x) + abs(dir.y) + abs(dir.z));
            }

            float3 Starlight(float3 ray, float night, float2 clouds)
            {
                // The lookup only identifies the nearest star. Draw its point
                // spread in angular units, independent of the lookup projection.
                float2 cell = floor(SkyUv(ray) * _StarCatalog_TexelSize.zw) + .5;
                float4 entry = tex2D(_StarCatalog, cell * _StarCatalog_TexelSize.xy);
                float3 dx = ddx(ray), dy = ddy(ray);
                float pixelVariance = (dot(dx,dx) + dot(dy,dy)) / 24.;
                if (entry.b < .005 || ray.y <= .014) return 0.;
                float2 offsetCells = (entry.rg*255. - 128.) / 32.;
                float2 uv = (cell + offsetCells) * _StarCatalog_TexelSize.xy;
                float2 oct = 2.*uv - 1.;
                float3 center = normalize(float3(oct.x,1.-abs(oct.x)-abs(oct.y),oct.y));
                float3 separation = ray-center;
                float angleSquared = dot(separation,separation);

                float power = entry.b;
                float sigma = lerp(.00053,.00125,power);
                float coreVariance = sigma*sigma;
                float variance = coreVariance + pixelVariance;
                // Convolving with the pixel footprint preserves light as a
                // subpixel star crosses pixels during a slow head turn.
                float core = (coreVariance/variance)*exp2(-.72135*angleSquared/variance);
                float haloVariance = 5.5*coreVariance;
                float halo = (haloVariance/(haloVariance+pixelVariance)) *
                    exp2(-.72135*angleSquared/(haloVariance+pixelVariance));
                float intensity = (.25+.81*power)*core + .065*power*power*halo;
                float3 pearl = float3(.91,.94,1.);
                float3 tint = lerp(float3(.68,.81,1.),pearl,smoothstep(.02,.57,entry.a));
                tint = lerp(tint,float3(1.,.82,.64),smoothstep(.68,.98,entry.a));
                float atmosphere = smoothstep(.014,.23,ray.y) *
                    (1.-.75*smoothstep(.12,.81,clouds.x)) * (1.-.26*clouds.y);
                return tint*intensity*atmosphere*lerp(night*night,sqrt(night),power);
            }

            // A curtain over the observatory has a defined lower edge and long,
            // softer rays above it. Sky directions keep it at infinity in both eyes.
            half3 Aurora(float3 d)
            {
                float north = dot(d.xz, float2(-.866, .50));
                if (north < .24 || d.y < .12 || d.y > .76) return 0.;
                float u = dot(d.xz, float2(.50, .866)) * rsqrt(max(.01, dot(d.xz, d.xz)));
                float drift = _Time.y * .022;
                float fold = sin(5.4*u + .46*sin(8.1*u - drift));
                float lower = .315 + .078*fold + .044*sin(11.2*u + .7*fold + .6*drift);
                float h = d.y - lower;
                half noise = tex2D(_Cirrus, float2(u*1.67 + h*.095 - drift*.046, .39 + h*.12)).r;
                half rays = smoothstep(.27, .71, noise);
                half hem = exp2(-abs(h - .012)*65.);
                half veil = smoothstep(-.008,.025,h) * (1.-smoothstep(.025,.14+.14*rays,h));
                half secondFold = exp2(-abs(h - .061 - .028*cos(7.*u - drift))*49.);
                half aperture = smoothstep(.24,.76,north) * smoothstep(.12,.20,d.y);
                half3 tint = lerp(half3(.055,.32,.19), half3(.17,.12,.28), smoothstep(.03,.16,h));
                half3 light = tint * veil * (.18 + .82*rays);
                light += half3(.052,.19,.11) * hem * (.23 + .77*rays);
                light += half3(.047,.090,.12) * secondFold * rays;
                return light * aperture;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float3 sun = _SkySun.xyz;
                half dawn = _SkyCycle.y, dusk = _SkyCycle.z, night = _SkyCycle.w;
                half twilight = saturate(dawn + dusk);
                half facing = saturate(dot(d,sun));
                half sunward = facing * facing;
                half3 horizon = lerp(_SkyHorizon.rgb, _SkySunColor.rgb, sunward * (.08 * _SkySun.w + .37 * twilight));
                half3 sky = lerp(horizon, _SkyMid.rgb, smoothstep(-.04,.37,d.y));
                sky = lerp(sky,_SkyZenith.rgb,smoothstep(.18,.90,d.y));
                sky = lerp(sky,_SkyHorizon.rgb * .72,smoothstep(.01,.47,-d.y));

                float3 windRay = d;
                windRay.xz = float2(_SkyWind.x*d.x - _SkyWind.y*d.z, _SkyWind.y*d.x + _SkyWind.x*d.z);
                half2 clouds = tex2D(_SkyAtlas, SkyUv(windRay)).rg;
                if (night > .001)
                {
                    half dust = tex2D(_SkyAtlas, SkyUv(d)).b;
                    half above = smoothstep(.025,.17,d.y);
                    sky += night * above * dust * half3(.055,.112,.133);
                    sky += Starlight(d, night, clouds);
                    sky += night * Aurora(d);
                }
                sky = Celestial(sky, d);

                float3 offset = d - sun;
                // The low sun broadens in the haze and flattens at the horizon.
                float low = 1. - smoothstep(.0,.32,abs(sun.y));
                offset.y *= 1. + .21 * low;
                float sunDistance = length(offset);
                half horizonLight = smoothstep(-.22,.025,sun.y);
                half3 halo = lerp(_SkySunColor.rgb,half3(1.,.92,.73),.27 * dawn);
                sky = lerp(sky,halo,horizonLight * (1.-smoothstep(.02,.40,sunDistance)) * (.19+.42*twilight));
                if (twilight > .001 && facing > .55 && d.y > .015)
                {
                    float3 side = float3(sun.z,0,-sun.x);
                    float fan = dot(d,side) / (.14 + max(.0, d.y - sun.y));
                    half ridge = tex2D(_Cirrus,float2(fan*.26+.70,.36)).r;
                    half shafts = smoothstep(.44,.61,ridge) * smoothstep(.55,.93,facing);
                    shafts *= smoothstep(.015,.11,d.y) * (1.-smoothstep(.33,.79,d.y));
                    sky = lerp(sky, halo, shafts * twilight * (.19 + dawn*.12));
                }
                float radius = .020 + .015*low;
                half disk = 1. - smoothstep(radius-.0012,radius+.0012,sunDistance);
                sky = lerp(sky,lerp(_SkySunColor.rgb,half3(1.,.985,.83),.68),
                           disk * smoothstep(-.014,-.003,d.y));

                // High filaments catch the first light. Lower cloud banks pass in
                // front of the disc, with a colored rim around their dense cores.
                half3 highDay = lerp(_SkyMid.rgb, half3(.94,.95,.98), .78);
                half3 highLit = lerp(half3(1.,.81,.67),half3(1.,.48,.52),dusk);
                half3 highColor = lerp(highDay,highLit,twilight);
                highColor = lerp(highColor,_SkyMid.rgb * .85,night);
                sky = lerp(sky,highColor, clouds.g * (.35 + twilight * .22) * (1. - .66 * night));

                half3 shade = lerp(half3(.60,.66,.76),half3(.49,.46,.62),dawn);
                shade = lerp(shade, half3(.40,.26,.47), dusk);
                shade = lerp(shade, _SkyMid.rgb * .66, night);
                half3 hot = lerp(half3(.91,.91,.93),half3(1.,.83,.54), dawn);
                hot = lerp(hot,half3(1.,.42,.31), dusk);
                hot = lerp(hot,_SkyMid.rgb*1.25,night);
                half rim = (1. - smoothstep(.18,.91,clouds.r)) * (.42 + .58 * sunward);
                half3 bank = lerp(shade,hot,rim);
                sky = lerp(sky,bank,smoothstep(.02,.86,clouds.r) * (.58+.22*twilight));
                #ifndef UNITY_COLORSPACE_GAMMA
                    sky = GammaToLinearSpace(sky);
                #endif
                return half4(sky,1);
            }
            ENDCG
        }
    }
}
