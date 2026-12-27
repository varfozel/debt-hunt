#define DH_MINI 1
#include "DH_WolfEyePass.hlsl"
float4 ps(EyeV i) : SV_Target { float4 c = EyeFrag(i); return float4(FogMix(c.rgb, i.pw.xyz), 1); }
float4 card(CardV i) : SV_Target { return CardFrag(i); }
