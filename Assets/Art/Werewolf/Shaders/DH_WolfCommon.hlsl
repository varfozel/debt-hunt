// Shared start of the werewolf shaders. In Unity it is URP 17; with DH_MINI it is the small test renderer of the wolf project.
#ifndef DH_WOLF_COMMON
#define DH_WOLF_COMMON
#ifdef DH_MINI
#include "shim.hlsl"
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
struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
#endif
