// The few URP names the wolf shaders use, for the small test renderer (world space with Z up)
#define REG__StrandMap t0
#define REG__FlowMap t1
#define REG__LockMap t2
#define REG__ShadeMap t3
#define REG__IrisMap t0
#define REG__EyeNormal t1
#define REG__BaseMap t0
#define REG__BumpMap t1
#define REG__MaskMap t2
#define TEXTURE2D(n) Texture2D n : register(REG_##n)
#define SAMPLER(n)
#define SAMPLE_TEXTURE2D(t,s,u) t.Sample(S_##t,u)
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v)
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(v)
#define CBUFFER_START(n) cbuffer n : register(b1) {
#define CBUFFER_END };
#define half4 float4
#define half3 float3
#define half2 float2
#define half float
#define USE_CLUSTER_LIGHT_LOOP 0
#define _ADDITIONAL_LIGHTS 1
SamplerState S_wrap : register(s0); SamplerState S_clamp : register(s1); SamplerState S_lin : register(s2); SamplerComparisonState S_cmp : register(s3);
#define S__StrandMap S_wrap
#define S__FlowMap S_clamp
#define S__LockMap S_clamp
#define S__ShadeMap S_clamp
#define S__BaseMap S_wrap
#define S__BumpMap S_wrap
#define S__MaskMap S_wrap
#define S__IrisMap S_clamp
cbuffer Frame : register(b0) { float4x4 VP; float4x4 SunVP; float4x4 SpotVP; float4 Cam, Screen, SunDir, SunCol, SpotPos, SpotDir, SpotCol, SkyUp, SkyMid, SkyLow, FogCol, _Time, GlowDir; };
Texture2D SunMap : register(t10); Texture2D SpotMap : register(t11);
struct VertexNormalInputs { float3 tangentWS, bitangentWS, normalWS; };
VertexNormalInputs GetVertexNormalInputs(float3 n, float4 t) { VertexNormalInputs o; o.normalWS = n; o.tangentWS = t.xyz; o.bitangentWS = cross(n, t.xyz) * t.w; return o; }
float3 TransformObjectToWorld(float3 p) { return p; } float4 TransformWorldToHClip(float3 p) { return mul(VP, float4(p, 1)); }
float ComputeFogFactor(float z) { return 0; } float3 GetWorldSpaceNormalizeViewDir(float3 p) { return normalize(Cam.xyz - p); } float2 GetNormalizedScreenSpaceUV(float4 p) { return p.xy * Screen.zw; } float3 SafeNormalize(float3 v) { return v * rsqrt(max(dot(v, v), 1e-9)); }
float pcf(Texture2D t, float4x4 m, float3 p, float r) { float4 q = mul(m, float4(p, 1)); q.xyz /= q.w; float2 u = q.xy * float2(.5, -.5) + .5; if (any(u < 0) || any(u > 1) || q.z > 1) return 1; float s = 0; [unroll] for (int x = -1; x < 2; x++) [unroll] for (int y = -1; y < 2; y++) s += t.SampleCmpLevelZero(S_cmp, u + float2(x, y) * r, q.z); return s / 9; }
struct Light { float3 direction, color; float distanceAttenuation, shadowAttenuation; uint layerMask; };
float4 TransformWorldToShadowCoord(float3 p) { return float4(p, 1); } uint GetMeshRenderingLayer() { return 1; }
Light GetMainLight(float4 sc, float3 p, float4 m) { Light l; l.direction = SunDir.xyz; l.color = SunCol.rgb; l.distanceAttenuation = 1; l.shadowAttenuation = pcf(SunMap, SunVP, sc.xyz, SunDir.w); l.layerMask = 1; return l; }
float Lens(float c, float co) { if (co > .82) return 1; float r = sqrt(max(1 - c * c, 0)) / max(c, 1e-3) / (sqrt(1 - co * co) / co); return saturate(exp(-pow(max(r, 1e-4) / .235, 2.6)) * .8 + .34 * exp(-r * r / .16) + .13) * (1 - smoothstep(.87, .93, r)); }          // the flashlight of the game (PlayerFlashlight.cs, Lens)
uint GetAdditionalLightsCount() { return SpotCol.a > 0 ? 1 : 0; }
Light GetAdditionalLight(uint i, float3 p, float4 m) { Light l; float3 d = SpotPos.xyz - p; float r2 = dot(d, d); l.direction = d * rsqrt(r2); l.color = SpotCol.rgb; float c = dot(-l.direction, SpotDir.xyz), rg = SpotPos.w; float f = saturate(1 - pow(r2 / (rg * rg), 2)); l.distanceAttenuation = f * f / max(r2, .01) * pow(saturate((c - SpotDir.w) / (SpotCol.a - SpotDir.w)), 2); l.color *= Lens(c, SpotDir.w); l.shadowAttenuation = pcf(SpotMap, SpotVP, p + l.direction * .012, 1. / 2048); l.layerMask = 1; return l; }
float3 UnpackNormalScale(float4 p, float s) { float3 n; n.xy = (p.xy * 2 - 1); n.z = sqrt(max(1 - dot(n.xy, n.xy), 1e-4)); n.xy *= s; return n; }
struct InputData { float3 positionWS; float2 normalizedScreenSpaceUV; };
#define LIGHT_LOOP_BEGIN(n) for (uint lightIndex = 0; lightIndex < n; lightIndex++) {
#define LIGHT_LOOP_END }
float3 SkyRamp(float3 n) { float z = n.z; return z > 0 ? lerp(SkyMid.rgb, SkyUp.rgb, pow(z, .7)) : lerp(SkyMid.rgb, SkyLow.rgb, pow(-z, .6)); }
float3 SampleSH(float3 n) { return SkyRamp(n * .72); }
float3 GlossyEnvironmentReflection(float3 r, float rough, float occ) { float g = saturate(dot(r, GlowDir.xyz)); return (SkyRamp(r * lerp(1, .7, rough)) + GlowDir.w * SunCol.rgb * pow(g, lerp(400, 6, sqrt(rough)))) * occ; }
#define _WorldSpaceCameraPos Cam.xyz
#define _ScreenParams float4(Screen.xy, 1 + Screen.zw)
#define DH_PROJX length(float3(VP._m00, VP._m01, VP._m02))
#define DH_PROJY length(float3(VP._m10, VP._m11, VP._m12))
float DH_FogKeep(float f) { return 1; }
float3 MixFog(float3 c, float f) { return c; }
float3 FogMix(float3 c, float3 p) { float d = length(Cam.xyz - p); return lerp(FogCol.rgb, c, exp(-pow(d * FogCol.a, 2))); }
