// Shared start of the werewolf shaders. In Unity it is URP 17; with DH_MINI it is the small test renderer of the wolf project.
#ifndef DH_WOLF_COMMON
#define DH_WOLF_COMMON
#ifdef DH_MINI
#include "shim.hlsl"
#define DH_UP float3(0, 0, 1)
#define DH_SUN SunDir.xyz
#define DH_FRONT bool front : SV_IsFrontFace
#define DH_SIDE (front ? 1. : -1.)
#define DH_LODFADE(p)
#else
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#define DH_LODFADE(p) LODFadeCrossFade(p)
#else
#define DH_LODFADE(p)
#endif
#ifndef USE_CLUSTER_LIGHT_LOOP                 // name of the light loop before URP 17.1
#define USE_CLUSTER_LIGHT_LOOP USE_FORWARD_PLUS
#define CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
#endif
#define DH_UP float3(0, 1, 0)
#define DH_SUN _MainLightPosition.xyz
#define DH_FRONT FRONT_FACE_TYPE front : FRONT_FACE_SEMANTIC          // surfaces seen from behind (the tongue is built inside out) are lit on the side one sees
#define DH_SIDE IS_FRONT_VFACE(front, 1., -1.)
#define DH_PROJX abs(UNITY_MATRIX_P._m00)
#define DH_PROJY abs(UNITY_MATRIX_P._m11)
half DH_FogKeep(float f) { return 1 - MixFogColor(half3(0, 0, 0), half3(1, 1, 1), f).r; }          // share of light that fog lets through
float3 _LightDirection, _LightPosition;
float4 DH_ShadowClip(float3 p, float3 n)
{
#if _CASTING_PUNCTUAL_LIGHT_SHADOW
    float3 l = normalize(_LightPosition - p);
#else
    float3 l = _LightDirection;
#endif
    return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, l)));
}
half4 DH_PackNormal(float3 n)
{
#if defined(_GBUFFER_NORMALS_OCT)
    float2 o = PackNormalOctQuadEncode(normalize(n)); return half4(PackFloat2To888(saturate(o * .5 + .5)), 0);
#else
    return half4(NormalizeNormalPerPixel(n), 0);
#endif
}
#endif
// Light on hair, the same for the coat and for short hair painted on the skin.
half3 DH_Knee(half3 rad, half knee) { float m = max(knee * max(rad.r, max(rad.g, rad.b)), 1e-5); return rad / pow(1 + m * sqrt(m), .6667); }          // a lamp close by must not bleach a black coat, a weak light far away stays as it is
// Light that reaches round the body (Wrap) falls on hair that already turns away. There the wolf's own shadow would cut black blotches into it, so the shadow is looked up behind the thickness of the limb; shadows of trees and of other limbs stay.
float3 DH_SunPoint(float3 p, float3 N, float reach) { return p + DH_SUN * (reach + .30 * saturate(-dot(N, DH_SUN))); }
half DH_Edge(float3 N, float3 V) { half e = 1 - saturate(abs(dot(N, V))); return e * e * sqrt(e); }
half3 DH_SkyRim(float3 N, float3 V, half3 albedo, half3 sheen) { return SampleSH(normalize(N * .5 - V + DH_UP * .35)) * (sheen * .16 + albedo) * DH_Edge(N, V); }          // sky from behind him, through and along the outer hair
half3 DH_BackRim(float3 N, float3 V, float3 L, half3 albedo, half3 sheen) { half b = saturate(dot(V, -L)); return (sheen * .20 + albedo * 1.6) * (b * b * b) * DH_Edge(N, V); }          // sun, moon or a lamp behind him
struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
#endif
