#ifndef DEBTHUNT_WEATHER_INCLUDED
#define DEBTHUNT_WEATHER_INCLUDED

// Written by CampaignWeather every frame. Everything is zero in other scenes: dry, calm, no world map.
float4 _DhWet;          // x wet surfaces, y water standing in hollows, z rain falling now, w glitter of sun or moon that clouds take away
float4 _DhWind;         // x extra strength of a storm, y its own clock in seconds, z 1 when that clock runs
float4 _DhWorld;        // xy corner of the maps, z one over their size in metres, w 1 when the habitat map exists, 2 when the yards do, too
float4x4 _DhHome;       // world to the inside of the cabin, which becomes the box -1..1
float4 _DhShelter;      // x 1 when there is a cabin, y share of the sky's light that enters it
float4 _DhHearth;       // what the walls of the cabin throw back from its fire and its lamps
float4 _DhMoonDir;      // towards the moon, w its size, 0 when the sun lights the forest
// Numbers of CampaignLook.asset that can only be judged on the screen. w is 1 when they are set.
float4 _DhTune;         // x sun left on the far side of a distant crown, y how much painted moss is darkened, z light through needles and blades
float4 _DhNeedles;      // tint of all needles
float4 _DhMeadow;       // tint of the meadow, blades and ground alike
TEXTURE2D(_DhHabitat);  // r tree crowns, g open meadow, b moist ground, a distance from the middle of a road
TEXTURE2D(_DhYard);     // r distance to the next thing that stands on the ground, 1 is three metres, g trodden bare

float DhHash(float2 p)
{
    float3 f=frac(p.xyx*.1031);
    f+=dot(f,f.yzx+33.33);
    return frac((f.x+f.y)*f.z);
}

float DhNoise(float2 p)
{
    float2 c=floor(p),f=frac(p);
    f=f*f*(3-2*f);
    return lerp(lerp(DhHash(c),DhHash(c+float2(1,0)),f.x),lerp(DhHash(c+float2(0,1)),DhHash(c+1),f.x),f.y);
}

half4 DhHabitat(float2 xz)
{
    if(_DhWorld.w<.5) return half4(.35,.25,.3,0);
    return SAMPLE_TEXTURE2D_LOD(_DhHabitat,sampler_LinearClamp,(xz-_DhWorld.xy)*_DhWorld.z,0);
}

half2 DhYard(float2 xz)
{
    if(_DhWorld.w<1.5) return half2(1,0);
    return SAMPLE_TEXTURE2D_LOD(_DhYard,sampler_LinearClamp,(xz-_DhWorld.xy)*_DhWorld.z,0).rg;
}

// Straw on open slopes and dark heath. The ground and the plants on it read the same patches.
half2 DhPatches(half3 broad,half3 wide,half3 fine,half crown)
{
    half straw=smoothstep(.40,.68,broad.g*.55+wide.g*.45+(fine.g-.5)*.34-crown*.2);
    return half2(straw,smoothstep(.50,.66,broad.b*.6+wide.r*.4+(fine.b-.5)*.36)*(1-straw*.8));
}
#define DH_BROAD(xz) ((xz)*.0113)        // patches of 8 to 40 metres
#define DH_WIDE(xz) ((xz).yx*.0041+.21)  // whole slopes
#define DH_FINE(xz) ((xz)*.071+.37)

// Large patches of different light and colour, so that a hillside is not one carpet. The grass of the clearings has the same.
half3 DhMood(half3 broad,half3 wide,half fine)
{
    return lerp(half3(1.14,1.04,.88),half3(.82,.94,.98),broad.r)*lerp(.62,1.38,wide.b*.45+broad.g*.35+fine*.2);
}
half3 DhTune() { return _DhTune.w>.5 ? _DhTune.xyz : half3(.05,1,1); }
half3 DhTint(float4 t) { return t.w>.5 ? t.rgb : 1; }
half3 DhStraw(half2 patch) { return DhTint(_DhMeadow)*lerp(1,half3(1.62,1.40,1.10),patch.x)*lerp(1,half3(.50,.38,.40),patch.y); }

float DhClock() { return _DhWind.z>.5 ? _DhWind.y : _Time.y; }

// How far a tree leans in a storm, in metres, at a height above its foot. Trunk and needles must agree.
float2 DhLean(float2 foot,float height)
{
    if(_DhWind.x<.01) return 0;
    float t=DhClock(),turn=dot(foot,float2(.031,.053));
    float h=max(height-.6,0);
    return float2(.93,.37)*(_DhWind.x*h*h*.00085*(1+.55*sin(t*.83+turn)+.25*sin(t*2.1+turn*3.7)));
}

// 1 inside the cabin, with a soft edge of a few centimetres so that the wall line does not flicker.
half DhIndoors(float3 p)
{
    if(_DhShelter.x<.5) return 0;
    float3 q=abs(mul(_DhHome,float4(p,1)).xyz);
    return saturate((1-max(q.x,max(q.y,q.z)))*40);
}

// From inside a lit window is a black mirror and not a lamp. 1 when the eye is in the cabin and this belongs to its walls.
half DhPane(float3 p)
{
    if(_DhShelter.x<.5) return 0;
    float3 q=abs(mul(_DhHome,float4(p,1)).xyz);
    float wall=max(q.x,max(q.y,q.z));
    return DhIndoors(_WorldSpaceCameraPos)*step(.9,wall)*step(wall,1.2);
}

// Water darkens porous matter and fills its small hollows, so it reflects more evenly.
void DhWetten(half wet,half porous,inout half3 albedo,inout half smoothness)
{
    albedo*=lerp(1,.46,wet*porous);
    smoothness=lerp(smoothness,max(smoothness,.74),wet*(.35+.65*porous));
}

// Rings of single drops: one drop per cell and turn. Returns the slope of the water.
half2 DhRipples(float2 p,float t)
{
    half2 slope=0;
    for(int i=0;i<2;i++)
    {
        float2 q=p*(4.1+i*1.9)+i*7.3,c=floor(q),f=frac(q)-.5;
        float h=DhHash(c+i*31),turn=t*1.35+h,k=frac(turn);
        float2 o=(float2(DhHash(c+floor(turn)*3.1),DhHash(c.yx+floor(turn)*5.7))-.5)*.5;
        float2 d=f-o;
        float r=length(d),ring=r-k*.46;
        slope+=sin(ring*70)*exp(-abs(ring)*26)*(1-k)*saturate((.5-r)*8)*d/max(r,.001);
    }
    return slope;
}
#endif
