// Low sun above the pass. Evaluate directions in world space for both eyes.
static const float3 MorningSun = float3(.048,.127,.9907);
float4 DawnMist(float3 ray, float3 local)
{
    float d = max(.01,length(ray));
    float3 dir = ray/d;
    float elevation = saturate(dir.y);
    float streaks = .5 + .25*sin(local.x*.39+local.z*.116) + .25*sin(local.z*.29-local.x*.18);
    float ground = exp2(-max(0.,local.y)*.33);
    float density = .011 + ground*(.008+.015*streaks);
    float fog = 1-exp2(-max(0.,d-1)*density);
    float3 blue = lerp(float3(.36,.445,.55),float3(.115,.175,.29),smoothstep(.04,.54,elevation));
    float horizon = saturate(1-abs(dir.y-.09)*3.9);
    float facing = saturate(dot(dir,MorningSun));
    float light = exp2((facing-1)*12);
    float3 sky = lerp(blue,float3(.97,.535,.336),horizon*(.18+.72*light)*smoothstep(9.,86.,d));
    sky += float3(.34,.238,.114)*exp2((facing-1)*120)*smoothstep(8.,66.,d);
    return float4(sky,fog);
}
