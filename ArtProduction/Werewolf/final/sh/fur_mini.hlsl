#define DH_MINI 1
#include "DH_WolfFurPass.hlsl"
float4 core(FurV i) : SV_Target { float4 c = FurCore(i); return float4(FogMix(c.rgb, i.pw.xyz), 1); }
float4 fringe(FurV i) : SV_Target { float4 c = FurFringe(i); return float4(FogMix(c.rgb, i.pw.xyz), c.a); }
float4 depth(FurV i) : SV_Target { return FurDepth(i); }
