// Stand-in for URP/Lit in the test renderer (same formulas), skin, teeth, claws, mouth; ground and backdrop
#define DH_MINI 1
#include "DH_WolfCommon.hlsl"
Texture2D _BaseMap : register(t0); Texture2D _BumpMap : register(t1); Texture2D _MaskMap : register(t2);
cbuffer Mat : register(b1) { float4 Tint; float4 Opt; };      // Opt: x normal strength, y smooth mul, z mode (0 textures, 1 flat colour, 2 ground, 3 weights), w smooth
struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 t : TEXCOORD2; float3 b : TEXCOORD3; float3 w : TEXCOORD4; float4 c : TEXCOORD5; };
V vs(Attributes v) { V o; o.w = v.positionOS.xyz; o.p = TransformWorldToHClip(o.w); o.uv = v.uv0; o.n = v.normalOS; o.t = v.tangentOS.xyz; o.b = cross(v.normalOS, v.tangentOS.xyz) * v.tangentOS.w; o.c = v.color; return o; }
V vsS(Attributes v) { return vs(v); }
float3 brdf(float3 alb, float3 f0, float r, float3 N, float3 V_, float3 L) { float3 H = SafeNormalize(L + V_); float nh = saturate(dot(N, H)), lh = saturate(dot(L, H)); float a = max(r * r, .002), a2 = a * a; float d = nh * nh * (a2 - 1) + 1.00001; float s = a2 / (d * d * max(.1, lh * lh) * (a * 4 + 2)); return alb + f0 * s; }
float4 ps(V i) : SV_Target
{
    float3 alb = Tint.rgb, N = normalize(i.n), W = i.w; float sm = Opt.w, ao = 1;
    if (Opt.z < .5) { alb *= _BaseMap.Sample(S_wrap, i.uv).rgb; float3 t = _BumpMap.Sample(S_wrap, i.uv).xyz * 2 - 1; t.xy *= Opt.x; N = normalize(t.x * i.t + t.y * i.b + max(t.z, .05) * N); float4 m = _MaskMap.Sample(S_wrap, i.uv); sm = m.a * Opt.y; ao = m.g; }
    if (Opt.z > 1.5 && Opt.z < 2.5) { float2 g = abs(frac(W.xy * 1.0) - .5); float l = step(.492, max(g.x, g.y)); alb = lerp(alb, alb * .55, l); }
    if (Opt.z > 2.5) { alb = i.c.rgb; sm = .35; }
    float3 V_ = GetWorldSpaceNormalizeViewDir(W); if (dot(N, V_) < -.35 && Opt.z > .5) N = -N; float r = 1 - sm; float3 f0 = .04, dif = alb * .96; float3 R = reflect(-V_, N); float nv = saturate(dot(N, V_)); float fr = pow(1 - nv, 4);
    float3 c = SampleSH(N) * dif * ao + GlossyEnvironmentReflection(R, r, ao) * lerp(f0, saturate(sm + .04), fr) / (r * r * r * r + 1);
    Light m = GetMainLight(TransformWorldToShadowCoord(W + N * .010), W, 1); c += brdf(dif, f0, r, N, V_, m.direction) * m.color * saturate(dot(N, m.direction)) * m.shadowAttenuation;
    for (uint k = 0; k < GetAdditionalLightsCount(); k++) { Light a = GetAdditionalLight(k, W, 1); c += brdf(dif, f0, r, N, V_, a.direction) * a.color * saturate(dot(N, a.direction)) * a.distanceAttenuation * a.shadowAttenuation; }
    return float4(FogMix(c, W), 1);
}
float4 sky(V i) : SV_Target { float3 d = normalize(i.w - Cam.xyz); return float4(SkyRamp(d) + SunCol.rgb * GlowDir.w * .02 * pow(saturate(dot(d, GlowDir.xyz)), 60), 1); }
