// Werewolf eye: iris under a wet cornea, vertical pupil, and the cold shine of an animal's eye when a lamp stands near the viewer.
// uv0 is a round map: centre (.5,.5), edge of the iris at radius .25. _IrisMap: RGB colour, A fibres that glow.
#ifndef DH_WOLF_EYE_PASS
#define DH_WOLF_EYE_PASS
#include "DH_WolfCommon.hlsl"
TEXTURE2D(_IrisMap); SAMPLER(sampler_IrisMap);
CBUFFER_START(UnityPerMaterial)
float4 _IrisTint, _GlowColor, _ShineColor;
float _Glow, _Shine, _ShineWidth, _PupilW, _PupilH, _Depth, _Smooth, _LidShade, _GlowFar, _CardSize, _EyePad0, _EyePad1;
CBUFFER_END
struct EyeV { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 nw : TEXCOORD1; float3 tw : TEXCOORD2; float3 bw : TEXCOORD3; float4 pw : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
EyeV EyeVert(Attributes v)
{
    EyeV o = (EyeV)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS); float3 p = TransformObjectToWorld(v.positionOS.xyz); o.positionCS = TransformWorldToHClip(p); o.uv = v.uv0; o.nw = n.normalWS; o.tw = n.tangentWS; o.bw = n.bitangentWS; o.pw = float4(p, ComputeFogFactor(o.positionCS.z)); return o;
}
struct Eye { half3 albedo; half glow, pupil, ao; float3 N, G; };
void EyeLight(Eye e, float3 V, float3 L, half3 rad, half lamp, inout half3 c)
{
    float NL = saturate(dot(e.N, L)), GL = saturate(dot(e.G, L) * .8 + .2); c += e.albedo * GL * rad * e.ao;
    float3 H = SafeNormalize(L + V); float nh = saturate(dot(e.N, H)), lh = saturate(dot(L, H)), r = 1 - _Smooth, a = max(r * r, .0025), a2 = a * a, d = nh * nh * (a2 - 1) + 1.00001; c += min(.04 * a2 / (d * d * max(.1, lh * lh) * (a * 4 + 2)), 60) * NL * rad * lerp(.45, 1, e.ao);
    float s = pow(saturate(dot(V, L)), _ShineWidth) * saturate(dot(e.G, V) * 1.6 - .1); c += _ShineColor.rgb * (e.pupil + e.glow * .22) * s * _Shine * lamp * (rad / (.07 + max(rad.r, max(rad.g, rad.b))));       // light thrown back from the bottom of the eye, strong even from a far lamp
}
half4 EyeFrag(EyeV i) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); float3 P = i.pw.xyz, V = GetWorldSpaceNormalizeViewDir(P), N = normalize(i.nw), T = normalize(i.tw), B = normalize(i.bw); float2 q = (i.uv - .5) * 4; float r0 = length(q); float3 vt = float3(dot(V, T), dot(V, B), max(dot(V, N), .25));
    float2 p = q - vt.xy / vt.z * _Depth * saturate(1 - r0 * r0); float r = length(p); half4 t = SAMPLE_TEXTURE2D(_IrisMap, sampler_IrisMap, p * .25 + .5); half iris = smoothstep(1.02, .95, r);
    float2 w = p / float2(_PupilW, _PupilH); float k = length(w); float aa = max(fwidth(k), .06); Eye e; e.pupil = smoothstep(1 + aa, 1 - aa, k) * iris; e.albedo = t.rgb * lerp(1, _IrisTint.rgb, iris) * (1 - e.pupil * .985); e.glow = t.a * iris * (1 - e.pupil);
    e.ao = lerp(1, saturate(1.15 - .55 * smoothstep(.55, 1.75, r0) - .45 * smoothstep(.15, 1.1, q.y)), _LidShade); e.N = N; e.G = normalize(N - (T * p.x + B * p.y) * .55 * iris);
    half3 c = SampleSH(e.G) * e.albedo * e.ao; float3 R = reflect(-V, N); float nv = saturate(dot(N, V)); c += GlossyEnvironmentReflection(R, 1 - _Smooth, 1) * (.035 + .55 * pow(1 - nv, 5)) * lerp(.4, 1, e.ao); c += _GlowColor.rgb * (e.glow + .12 * iris) * _Glow * e.ao;
    float4 sc = TransformWorldToShadowCoord(P + N * .004); Light m = GetMainLight(sc, P, half4(1, 1, 1, 1)); EyeLight(e, V, m.direction, m.color * (m.distanceAttenuation * m.shadowAttenuation), .08, c);
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0; inputData.positionWS = P; inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS); uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint j = 0; j < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); j++) { CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK Light d = GetAdditionalLight(j, P, half4(1, 1, 1, 1)); EyeLight(e, V, d.direction, d.color * (d.distanceAttenuation * d.shadowAttenuation), .08, c); }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light a = GetAdditionalLight(lightIndex, P, half4(1, 1, 1, 1)); EyeLight(e, V, a.direction, a.color * (a.distanceAttenuation * a.shadowAttenuation), 1, c);
    LIGHT_LOOP_END
#endif
    return half4(MixFog(c, i.pw.w), 1);
}
half4 EyeDepth(EyeV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); return 0; }
// Glow card: one small quad per eye that always faces the viewer and never gets smaller than a few pixels, so that two amber points are seen in the dark from far away.
// All four corners sit in the middle of the eye, uv0 tells the corner, the normal is the direction of the gaze.
struct CardV { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float2 k : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
CardV CardVert(Attributes v)
{
    CardV o = (CardV)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o); float3 p = TransformObjectToWorld(v.positionOS.xyz), g = GetVertexNormalInputs(v.normalOS, v.tangentOS).normalWS, V = GetWorldSpaceNormalizeViewDir(p); float d = length(_WorldSpaceCameraPos - p); float4 c = TransformWorldToHClip(p + V * min(.05, d * .3));
    float2 size = max(_CardSize * float2(DH_PROJX, DH_PROJY) / c.w, 2.6 * (_ScreenParams.zw - 1) * 2); c.xy += (v.uv0 * 2 - 1) * size * c.w; o.positionCS = c; o.uv = v.uv0 * 2 - 1; o.k = float2(saturate(dot(normalize(g), V) * 2.2 - .35) * smoothstep(3.5, 13, d) * _GlowFar, ComputeFogFactor(c.z)); return o;
}
half4 CardFrag(CardV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); float r = dot(i.uv, i.uv); half a = saturate(1 - r); a *= a; half f = DH_FogKeep(i.k.y); return half4(_GlowColor.rgb * (a * .35 + exp(-r * 11) * 1.1) * i.k.x * f, 0); }
#ifndef DH_MINI
half4 EyeDepthNormals(EyeV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); return DH_PackNormal(i.nw); }
#endif
#endif
