// Werewolf skin, lips, mouth, teeth and claws. Like URP/Lit, but folds and the inside of the mouth do not mirror the sky, and thin parts glow a little red against the light.
// _MaskMap: G occlusion, B how much light goes through, A smoothness.
#ifndef DH_WOLF_SKIN_PASS
#define DH_WOLF_SKIN_PASS
#include "DH_WolfCommon.hlsl"
TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap); TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
CBUFFER_START(UnityPerMaterial)
float4 _BaseColor, _SubColor;
float _BumpScale, _SmoothMul, _Occlusion, _Sub, _EnvSpec, _Knee, _Painted, _Bright, _Wrap, _SkyRim, _Back, _SkinPad0;
CBUFFER_END
struct SkinV { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 nw : TEXCOORD1; float3 tw : TEXCOORD2; float3 bw : TEXCOORD3; float4 pw : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
SkinV SkinVert(Attributes v)
{
    SkinV o = (SkinV)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS); float3 p = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(p); o.uv = v.uv0; o.nw = n.normalWS; o.tw = n.tangentWS; o.bw = n.bitangentWS; o.pw = float4(p, ComputeFogFactor(o.positionCS.z)); return o;
}
struct Skin { half3 albedo; half rough, ao, sub, bare; float3 N, G; };          // bare: 0 where short hair is painted on the skin, it mirrors nothing
void SkinLight(Skin s, float3 V, float3 L, half3 rad, inout half3 c)
{
    rad = DH_Knee(rad, _Knee);
    float nl = dot(s.N, L), NL = saturate(nl); float3 H = SafeNormalize(L + V); float nh = saturate(dot(s.N, H)), lh = saturate(dot(L, H)); float a = max(s.rough * s.rough, .0020), a2 = a * a, d = nh * nh * (a2 - 1) + 1.00001;
    float sp = min(.04 * a2 / (d * d * max(.1, lh * lh) * (a * 4 + 2)), 40); c += (s.albedo * .96 * lerp(saturate((nl + _Wrap) / (1 + _Wrap)), NL, s.bare) + sp * s.bare * lerp(.25, 1, s.ao) * NL) * rad;          // painted hair catches light from the side like the coat beside it
    half w = saturate((nl + .45) / 1.45) - NL; half through = pow(saturate(dot(V, -normalize(L + s.G * .45))), 3); c += _SubColor.rgb * (sqrt(s.albedo) * .35 * w + through * .25) * s.sub * _Sub * rad * lerp(.4, 1, s.ao); c += DH_BackRim(s.N, V, L, s.albedo, half3(.75, .80, .90)) * _Back * (1 - s.bare) * s.ao * rad;
}
half4 SkinFrag(SkinV i, DH_FRONT) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); float3 P = i.pw.xyz, V = GetWorldSpaceNormalizeViewDir(P), G = normalize(i.nw) * DH_SIDE; half4 m = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv); Skin s; float3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
    s.N = normalize(t.x * normalize(i.tw) + t.y * normalize(i.bw) + max(t.z, .05) * G); s.G = G; s.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb; s.rough = 1 - saturate(m.a * _SmoothMul); s.ao = lerp(1, m.g, _Occlusion); s.sub = m.b; s.bare = smoothstep(.10, .28, 1 - s.rough); s.albedo *= lerp(_Painted * _Bright, 1, s.bare);
    float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
#if defined(_SCREEN_SPACE_OCCLUSION)
    s.ao = min(s.ao, GetScreenSpaceAmbientOcclusion(suv).indirectAmbientOcclusion);
#endif
    float nv = saturate(dot(s.N, V)); float3 R = reflect(-V, s.N); half so = saturate(pow(max(nv + s.ao, 1e-4), exp2(-10 * s.rough - 1)) - 1 + s.ao); so *= so; half hz = saturate(1 + 1.4 * dot(R, G)); hz *= hz;      // reflections die out in folds and in the mouth
    half3 c = SampleSH(s.N) * s.albedo * s.ao * (1 + .8 * saturate(s.sub * 3));          // tongue and gums: they see the jaws, not the sky, and light wanders through the flesh
    c += GlossyEnvironmentReflection(R, s.rough, 1) * so * hz * s.bare * lerp(1, .12, saturate(s.sub * 3)) * (.04 + (max(1 - s.rough, .04) - .04) * pow(1 - nv, 5)) / (s.rough * s.rough * s.rough * s.rough + 1) * _EnvSpec;
    c += _SkyRim * (1 - s.bare) * s.ao * DH_SkyRim(s.N, V, s.albedo, half3(.75, .80, .90));
    float4 sc = TransformWorldToShadowCoord(lerp(DH_SunPoint(P + G * .004, G, .002), P + G * .004, s.bare)); uint layers = GetMeshRenderingLayer(); Light a = GetMainLight(sc, P, half4(1, 1, 1, 1));
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(a.layerMask, layers))
#endif
    SkinLight(s, V, a.direction, a.color * (a.distanceAttenuation * a.shadowAttenuation), c);
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0; inputData.positionWS = P; inputData.normalizedScreenSpaceUV = suv; uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++) { CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK Light d = GetAdditionalLight(k, P, half4(1, 1, 1, 1)); SkinLight(s, V, d.direction, d.color * (d.distanceAttenuation * d.shadowAttenuation), c); }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light b = GetAdditionalLight(lightIndex, P, half4(1, 1, 1, 1));
#ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(b.layerMask, layers))
#endif
        SkinLight(s, V, b.direction, b.color * (b.distanceAttenuation * b.shadowAttenuation), c);
    LIGHT_LOOP_END
#endif
    return half4(MixFog(c, i.pw.w), 1);
}
half4 SkinDepth(SkinV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); return 0; }
#ifndef DH_MINI
half4 SkinDepthNormals(SkinV i, DH_FRONT) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); float3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale); return DH_PackNormal(t.x * normalize(i.tw) + t.y * normalize(i.bw) + max(t.z, .05) * normalize(i.nw) * DH_SIDE); }
SkinV SkinShadowVert(Attributes v) { SkinV o = SkinVert(v); o.positionCS = DH_ShadowClip(o.pw.xyz, normalize(o.nw)); return o; }
#endif
#endif
