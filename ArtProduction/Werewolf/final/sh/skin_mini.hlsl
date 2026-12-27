#define DH_MINI 1
#include "DH_WolfSkinPass.hlsl"
float4 ps(SkinV i, DH_FRONT) : SV_Target { float4 c = SkinFrag(i, front); return float4(FogMix(c.rgb, i.pw.xyz), 1); }
