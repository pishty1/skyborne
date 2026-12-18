Shader "Skyborne/Mist on the town road"
{
 SubShader { Tags { "RenderType"="Opaque" } Pass {
 Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "UnityCG.cginc"
 #include "Dawn.cginc"
 float _Travel;
 float4 _RoadOrigin;
 half _Daylight, _LightsOn;
 float4x4 _ToCar;
 struct In {float4 vertex:POSITION; float3 normal:NORMAL; fixed4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct Out {float4 pos:SV_POSITION; float3 world:TEXCOORD0; half3 color:COLOR; float3 local:TEXCOORD1; float3 car:TEXCOORD2; half3 normal:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO};
 Out vert(In v) {
   Out o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(Out,o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
   o.pos=UnityObjectToClipPos(v.vertex); o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
   o.car=mul(_ToCar,float4(o.world,1)).xyz;
   o.normal=UnityObjectToWorldNormal(v.normal);
   float light=saturate(dot(UnityObjectToWorldNormal(v.normal),normalize(float3(-.45,.86,.23))));
   o.local=v.vertex.xyz; o.color=v.color.rgb*(.55+.45*light); return o;
 }
 half4 frag(Out i):SV_Target {
   float3 r=i.world-_WorldSpaceCameraPos;
   float4 mist=DawnMist(r,i.world-_RoadOrigin.xyz);
   float3 dir=normalize(r);
   float3 road=i.world-_RoadOrigin.xyz;
   float h=road.y;
   // The far sky shell carries successive ridgelines and a disc softened by haze.
   if(h>58 || abs(road.x)>203 || abs(road.z)>237) {
       float3 sky=mist.rgb;
       float disc=length(dir-MorningSun);
       sky+=float3(.48,.52,.36)*(1-smoothstep(.016,.019,disc));
       sky+=float3(.17,.075,.044)*exp2(-disc*21.);
       float az=atan2(dir.x,dir.z);
       float ridges=.047+.026*sin(az*17)+.011*sin(az*37)+.004*sin(az*128);
       sky=lerp(sky,float3(.475,.396,.438),1-smoothstep(ridges+.017,ridges+.021,dir.y));
       float nearHill=.013+.027*sin(az*11+.8)+.009*sin(az*31);
       sky=lerp(sky,float3(.30,.341,.412),1-smoothstep(nearHill,nearHill+.004,dir.y));
       float falloff=1-smoothstep(-.03,.079,dir.y);
       sky=lerp(sky, float3(.38,.455,.55)+float3(.28,.115,.025)*exp2(-10*abs(dir.x)),falloff);
       #ifndef UNITY_COLORSPACE_GAMMA
       sky=GammaToLinearSpace(sky);
       #endif
       return half4(sky,1);
   }
   half3 surface=i.color*lerp(half3(.43,.53,.67),half3(1,.96,.88),_Daylight);
   if(abs(i.local.y)<.035 && i.world.y-_RoadOrigin.y<.05) {
       float2 p=i.local.xz;
       float2 cell=floor(p*37.);
       float grit=frac(52.982*frac(dot(cell,float2(.06711,.00584))));
       grit=lerp(grit,.5,saturate(length(r)*.055));
       surface*=.78+.23*grit;
       float patches=sin(p.x*1.4+p.y*.22+sin(p.y*.77))*sin(p.x*.95+p.y*.38);
       surface+=half3(.022,.027,.033)*saturate(.47+.34*patches+grit*.24);
   }
   float3 view=-dir;
   // Nearest lamp on the pole line, including its warm pool on road and verge.
   float poleZ=clamp(round(road.z/34.),-4.,2.)*34.;
   float bend=1-cos(min(poleZ,0.)*.041);
   float3 lamp=float3(1.12*bend*bend-2.15,4.47,poleZ);
   float3 offsetLamp=road-lamp;
   float pool=exp2(-.105*dot(offsetLamp.xz,offsetLamp.xz));
   surface+=half3(.36,.193,.065)*pool*saturate(1-h*.22);
   // Light catches the dressed stone on the eastern face of the railway.
   if(abs(road.z+51)<2.55 && h>1) {
       float mortar=step(.952,frac(h*2.2));
       float joints=step(.98,frac(road.x*.92+.5*floor(h*2.2)));
       surface*=1-.28*max(mortar,joints);
       surface+=half3(.25,.114,.047)*smoothstep(4.,15.,h);
   }
   float forward=i.car.z-2.14;
   // Project the two dipped beams onto actual surfaces, including the verges.
   if(_LightsOn>.5 && forward>0 && forward<48 && h<3) {
       float lateral=abs(i.car.x)-.68;
       float width=.56+forward*.29;
       float vertical=(h-.65+forward*.052)/(.34+forward*.086);
       float spread=exp2(-1.45*(lateral*lateral/(width*width)+vertical*vertical));
       float cutoff=1-smoothstep(.42,1.5,h-forward*.004);
       float beam=spread*cutoff*smoothstep(0.,3.,forward)*(1-smoothstep(8.,46.,forward));
       surface+=half3(.49,.388,.225)*beam*(.45+surface*1.7);
   }
   if(h>=-.01 && h<.025 && abs(i.normal.y)>.8) {
       // Trace the reflected view ray to the height of the headlights.
       float3 localView=mul((float3x3)_ToCar,view);
       float3 mirrored=float3(-localView.x,localView.y,-localView.z);
       float3 hit=i.car+mirrored*(.66/max(.015,mirrored.y));
       float offset=abs(hit.x)-.67;
       float dz=hit.z-2.14;
       float2 grainCell=floor(i.local.xz*float2(12.,48.));
       float noise=frac(52.982*frac(dot(grainCell,float2(.06711,.00584))));
       float ripple=.52+.23*noise+.085*sin(i.local.x*1.63+sin(i.local.z*.8));
       float shine=exp2(-offset*offset*1.35-dz*dz*.019)*smoothstep(.1,2.,forward);
       surface+=half3(.46,.33,.18)*shine*ripple*_LightsOn;
       surface+=half3(.075,.081,.097)*pow(1-saturate(view.y),5.)*ripple;
       // Wet streaks under the rear lights and the long amber glint of dawn.
       float2 tail=float2(abs(hit.x)-.688,hit.z+2.42);
       float red=exp2(-11*tail.x*tail.x-.72*tail.y*tail.y);
       surface+=half3(.88,.073,.014)*red*ripple*_LightsOn;
       float3 reflected=reflect(dir,float3(0,1,0));
       float glint=exp2(-68*abs(reflected.x-.048)-8*abs(reflected.y-.127))*saturate(reflected.z);
       surface+=half3(.46,.24,.09)*glint*ripple;
       float3 lampHit=road+float3(dir.x,-dir.y,dir.z)*(4.47/max(.02,-dir.y));
       float2 gap=lampHit.xz-lamp.xz;
       surface+=half3(.64,.32,.12)*exp2(-2.5*gap.x*gap.x-.023*gap.y*gap.y)*ripple;
       float2 shadow=max(abs(i.car.xz-float2(0,-.12))-float2(.81,1.9),0.);
       surface*=1-.68*exp2(-dot(shadow,shadow)*6.);
   }
   if(h>.12 && h<1.8 && abs(i.car.x)<1.3 && abs(i.car.z)<2.5) {
       half fresnel=pow(1-saturate(abs(dot(view,i.normal))),3.);
       surface+=half3(.092,.115,.15)*fresnel;
       surface+=half3(.065,.056,.052)*saturate(i.normal.y)*.65;
       float3 reflected=reflect(dir,normalize(i.normal));
       float roof=smoothstep(.79,.92,h)*smoothstep(.26,.63,abs(i.normal.y));
       float skyBand=smoothstep(.03,.36,reflected.y);
       float pine=sin(road.z*1.07+road.x*3.2)+.4*sin(road.z*3.8-road.x*2);
       float tint=skyBand*smoothstep(-1.3,.8,pine+1.6-abs(i.car.x)*2.6);
       surface+=roof*(half3(.067,.112,.147)*tint + half3(.38,.21,.105)*exp2(-13*length(reflected-MorningSun)));
       // Reflections follow the curvature of the saloon, including the warm pole lights.
       surface+=half3(.20,.094,.035)*exp2(-.40*offsetLamp.z*offsetLamp.z)*roof;
       if(h>1.526 && abs(i.car.x)<.79 && abs(i.car.z+.48)<.72) {
           float2 uv=i.car.xz*float2(1.272,1.4)+float2(0,.672);
           float3 crown=normalize(float3(.122*uv.x*(1-uv.y*uv.y),1,.135*uv.y*(1-uv.x*uv.x)));
           float3 ray=reflect(dir,crown);
           float streak=exp2(-9*abs(ray.x-.05)-6*abs(ray.y-.16));
           float2 drops=i.car.xz*90;
           float seed=frac(52.982*frac(dot(floor(drops),float2(.06711,.00584))));
           float bead=length(frac(drops)-float2(.19+.62*seed,.2+.6*frac(13*seed)));
           float dew=(1-smoothstep(.035,.125,bead))*smoothstep(.4,.9,seed);
           surface+=half3(.27,.122,.043)*streak+half3(.185,.183,.165)*dew*(1-smoothstep(1.,3.,length(r)));
           surface*=1-.21*pow(abs(uv.x),4);
       }
       surface*=1-.57*exp2(-.053*(_Travel+51)*(_Travel+51));
   }
   half3 c=lerp(surface,mist.rgb,mist.a);
   #ifndef UNITY_COLORSPACE_GAMMA
   c=GammaToLinearSpace(c);
   #endif
   return half4(c,1);
 }
 ENDCG
 } }
}
