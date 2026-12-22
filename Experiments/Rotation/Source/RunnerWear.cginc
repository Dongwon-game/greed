// Flecks follow bind-space coordinates, never the camera or the floor.
// Two broad strokes and sparse sand at the edges keep the poster palette.
float _RunnerWear;

float SandStroke(float2 coords, float2 pivot, float2 span, float tilt, float grain)
{
    float2 q = coords - pivot;
    q.y += q.x * tilt;
    q /= span;
    float d = abs(q.x) + 0.65 * abs(q.y);
    return 1.0 - smoothstep(0.7, 1.05, d + grain * 0.4);
}

float3 WornLinen(float3 tint, float3 outfit, float linen)
{
    float2 uv = outfit.xy;
    float2 cell = floor(uv * float2(80, 125));
    float grain = frac(52.982 * frac(dot(cell, float2(0.06711, 0.00584)))) - 0.5;
    float light = smoothstep(0.04, 0.55, _RunnerWear);
    float heavy = smoothstep(0.4, 0.96, _RunnerWear);
    float dust = SandStroke(uv, float2(0.118,1.258),float2(.125,.031),.48,grain);
    dust += SandStroke(uv, float2(0.076,1.195),float2(.079,.019),.57,grain)*.75;
    float shoulders = SandStroke(uv,float2(-.118,1.384),float2(.102,.037),-.25,grain);
    shoulders += .6*SandStroke(uv,float2(-.103,1.335),float2(.065,.014),-.31,grain);
    float edge = SandStroke(uv,float2(-.048,1.013),float2(.156,.053),-.22,grain);
    float fabric = saturate(light*dust+heavy*edge) * linen;
    float skin = saturate(shoulders)*(1-linen)*step(.45,tint.r)*(.45*light+.55*heavy);
    tint = lerp(tint,float3(.46,.27,.20),fabric*(.68+.25*grain));
    tint = lerp(tint,float3(.32,.17,.22),skin*(.66+.35*grain));
    // A small, dry mark on the shoulder and absorbed colour on the linen.
    // No spray or pulsing. Both fade with recovery in the same bind space.
    float mark = SandStroke(uv,float2(-.12,1.382),float2(.080,.017),-.25,grain);
    float stain = SandStroke(uv,float2(.114,1.263),float2(.076,.039),.52,grain);
    stain += .68*SandStroke(uv,float2(.078,1.207),float2(.046,.018),.63,grain);
    float soak = saturate(stain+heavy*.66*edge)*linen*smoothstep(.05,.66,_RunnerWear);
    tint = lerp(tint,float3(.58,.095,.096),soak*(.88+.19*grain));
    return lerp(tint,float3(.49,.045,.056),mark*light*(1-linen)*step(.38,tint.r));
}
