// Werewolf coat. One mesh of thin layers (and guard-hair locks) is drawn twice: a solid core that writes depth, then a soft fringe over it.
// Vertex data: uv0 strand tile (v runs root to tip), uv1 flow atlas, colour R height in the coat (locks: along the hair), G density, B mane, A clumping.
#ifndef DH_WOLF_FUR_PASS
#define DH_WOLF_FUR_PASS
#include "DH_WolfCommon.hlsl"
TEXTURE2D(_StrandMap); SAMPLER(sampler_StrandMap); TEXTURE2D(_FlowMap); SAMPLER(sampler_FlowMap); TEXTURE2D(_LockMap); SAMPLER(sampler_LockMap); TEXTURE2D(_ShadeMap); SAMPLER(sampler_ShadeMap);
CBUFFER_START(UnityPerMaterial)
float4 _RootColor, _TipColor, _PaleRoot, _PaleTip, _FrostColor, _SheenColor, _FurForce;
float _Frost, _Tone, _Streak, _Clump, _RootDark, _Lift, _Spec, _Spec2, _Gloss, _Gloss2, _Back, _Wind, _WindSpeed, _Soft, _Wet, _LockBright, _Knee, _Ambient, _Relief, _Band, _LockShade, _Bright, _Wrap, _SkyRim, _BodyShade, _FurPad0, _FurPad1, _FurPad2;
CBUFFER_END
struct FurV { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; float4 c : TEXCOORD1; float4 nw : TEXCOORD2; float4 tw : TEXCOORD3; float3 bw : TEXCOORD4; float4 pw : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
// wind and body motion bend the outer hair only; _FurForce (world space, metres) may be fed by a script from the speed of the beast
float3 FurSway(float3 p, float h)
{
    float t = _Time.y * _WindSpeed; float3 w = float3(sin(t * 1.7 + p.x * 4.1 + p.y * 2.3), .35 * sin(t * 2.9 + p.y * 5.3), cos(t * 1.3 + p.z * 3.7 + p.x * 1.9));
    return (w * _Wind + _FurForce.xyz) * h * h;
}
FurV FurVert(Attributes v)
{
    FurV o = (FurV)0; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS); float3 p = TransformObjectToWorld(v.positionOS.xyz); p += FurSway(p, v.color.r);
    o.positionCS = TransformWorldToHClip(p); o.uv = float4(v.uv0, v.uv1); o.c = v.color; o.nw = float4(n.normalWS, 0); o.tw = float4(n.tangentWS, 0); o.bw = n.bitangentWS; o.pw = float4(p, ComputeFogFactor(o.positionCS.z)); return o;
}
struct Fur { float3 N, T; half3 albedo; half alpha, ao, tip, shift, glint, rim, open; };          // rim: share of the light from behind this hair lets through, single hairs instead of whole blades
// spread of hair heights inside one pixel of the strand tile, by mip level: keeps the coat closed and soft at any distance
float FurSpread(float lod) { return .21 * smoothstep(.0, 5.0, lod); }
Fur FurSurface(FurV i)
{
    Fur o; float h = i.c.r, K = i.c.g, mane = i.c.b, amp = i.c.a; half4 f = SAMPLE_TEXTURE2D(_FlowMap, sampler_FlowMap, i.uv.zw); float rel, tone, slope, ln = 1 - (1 - f.r) * _Clump * amp; half shade = 1;
#ifdef _LOCKS
    half4 l = SAMPLE_TEXTURE2D(_LockMap, sampler_LockMap, i.uv.xy); rel = .34 + .66 * h; tone = l.b * 2; slope = l.a * 2 - 1; shade = l.g * (.74 + K * .42) * _LockBright; o.alpha = saturate(l.r * 1.35 * smoothstep(.02, .22, h));
#else
    half4 s = SAMPLE_TEXTURE2D(_StrandMap, sampler_StrandMap, i.uv.xy); float2 d = max(abs(ddx(i.uv.xy)), abs(ddy(i.uv.xy))) * 2048; float lod = log2(max(max(d.x, d.y), 1)); float sg = sqrt(s.g * s.g * .25 + FurSpread(lod) * FurSpread(lod));
    float top = (s.r - (1 - K) * .85) * ln; o.alpha = saturate((top - h) / (max(sg * 2.5 * ln, .02) + _Soft) + .5); rel = saturate(h / ln); tone = s.b * 2; slope = s.a * 2 - 1;
#endif
    // flow map: R height of the locks, G streaks, B colour zone (0 dark back .. 1 pale belly), A slope of the skin folds along the hair
    half t = smoothstep(.30, .97, rel), bd = (rel - .56) * 4.5; half3 c = lerp(lerp(_RootColor.rgb, _PaleRoot.rgb, f.b), lerp(_TipColor.rgb, _PaleTip.rgb, f.b), t) * (1 + _Band * exp2(-bd * bd)); c = lerp(c, _FrostColor.rgb, saturate(mane * rel * rel * rel * _Frost * (.35 + 1.3 * f.g)));
    o.ao = lerp(lerp(1, _RootDark, smoothstep(.30, .92, K)), 1, smoothstep(.05, .95, rel));          // where the coat thins out its roots lie in the light
#ifdef _LOCKS
    o.ao = lerp(.72, 1, h);          // a lock lies on top of the coat, its root is not in the dark
#endif
    o.ao *= lerp(1, lerp(.50, 1.12, f.r), _LockShade * amp);
    half free = SAMPLE_TEXTURE2D(_ShadeMap, sampler_ShadeMap, i.uv.zw).r; o.open = lerp(1, free, _BodyShade); free *= free;          // where jaw, arms and legs keep the sky off the coat
    o.rim = saturate(tone * tone * .72) * free * free;          // light from behind needs open sky behind the hair, not his own chest
#ifdef _LOCKS
    o.rim *= smoothstep(.30, 1, h) * .55;
#else
    o.rim *= smoothstep(.25, 1, rel);
#endif
    c *= (1 - _Tone + _Tone * tone) * (1 - _Streak * .5 + _Streak * f.g) * shade; o.albedo = c * _Bright * (1 - .35 * _Wet);
    float3 N = normalize(i.nw.xyz), B = normalize(i.bw), X = normalize(i.tw.xyz); o.N = normalize(N + .30 * slope * X + B * ((f.r - .5) * _Lift * amp - (f.a - .5) * 3 * _Relief)); o.T = normalize(B + X * slope * .8); o.tip = rel; o.shift = (tone - 1) * .5 + (f.g - .5) * .35; o.glint = .22 + 2.1 * smoothstep(1.0, 1.55, tone) * (.4 + 1.2 * f.g); return o;
}
half3 FurLight(Fur s, float3 V, float3 L, half3 rad)          // two highlights across the hair, wrapped body light, glow through the outer hair against the light
{
    rad = DH_Knee(rad, _Knee);
    float NL = dot(s.N, L); float TL = dot(s.T, L); half wrap = saturate((NL + _Wrap) / (1 + _Wrap)); half3 col = s.albedo * wrap * lerp(1, sqrt(saturate(1 - TL * TL)), .45) * s.ao;
    float3 H = SafeNormalize(L + V); float3 T1 = normalize(s.T + s.N * (.06 + s.shift * .22)), T2 = normalize(s.T + s.N * (-.10 + s.shift * .30)); float a = dot(T1, H), b = dot(T2, H);
    half e1 = pow(saturate(sqrt(saturate(1 - a * a))), _Gloss), e2 = pow(saturate(sqrt(saturate(1 - b * b))), _Gloss2); half vis = saturate(NL * 1.35 + .18) * s.ao * smoothstep(.0, .75, s.tip);
    half fr = .55 + .9 * pow(1 - saturate(dot(V, H)), 4); col += (_SheenColor.rgb * _Spec * s.glint * (1 + _Wet * 2.2) * e1 * fr + sqrt(max(s.albedo, 0)) * _Spec2 * e2) * vis;
    col += DH_BackRim(s.N, V, L, s.albedo, _SheenColor.rgb) * s.rim * _Back; return col * rad;
}
half3 FurShade(FurV i, Fur s)
{
    float3 P = i.pw.xyz, V = GetWorldSpaceNormalizeViewDir(P); float2 suv = GetNormalizedScreenSpaceUV(i.positionCS); half3 c = 0; half ssao = 1;
    float3 Ps = P + s.N * .012 + s.T * (s.shift * .055); float4 sc = TransformWorldToShadowCoord(DH_SunPoint(Ps, normalize(i.nw.xyz), .004 + .020 * i.c.a * i.c.a));          // edges of shadows run ragged along the hair; sun and moon reach into long hair, but do not shine through an ear
    ssao = s.open;
#if defined(_SCREEN_SPACE_OCCLUSION)
    AmbientOcclusionFactor ao_ = GetScreenSpaceAmbientOcclusion(suv); ssao *= lerp(1, ao_.indirectAmbientOcclusion, .5);
#endif
    float3 E = normalize(V - s.T * dot(V, s.T) + s.N * .6); c += _Ambient * (SampleSH(s.N) * s.albedo + SampleSH(E) * _SheenColor.rgb * .044 * smoothstep(.2, 1, s.tip)) * s.ao * ssao;       // light of the sky
    c += _SkyRim * s.rim * ssao * DH_SkyRim(s.N, V, s.albedo, _SheenColor.rgb);
    uint layers = GetMeshRenderingLayer(); Light m = GetMainLight(sc, P, half4(1, 1, 1, 1));
#ifdef _LIGHT_LAYERS
    if (IsMatchingLightLayer(m.layerMask, layers))
#endif
    c += FurLight(s, V, m.direction, m.color * (m.distanceAttenuation * m.shadowAttenuation));
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0; inputData.positionWS = P; inputData.normalizedScreenSpaceUV = suv; uint pixelLightCount = GetAdditionalLightsCount();
#if USE_CLUSTER_LIGHT_LOOP
    [loop] for (uint k = 0; k < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); k++) { CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK Light d = GetAdditionalLight(k, Ps, half4(1, 1, 1, 1)); c += FurLight(s, V, d.direction, d.color * (d.distanceAttenuation * d.shadowAttenuation)); }
#endif
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light a = GetAdditionalLight(lightIndex, Ps, half4(1, 1, 1, 1));
#ifdef _LIGHT_LAYERS
        if (IsMatchingLightLayer(a.layerMask, layers))
#endif
        c += FurLight(s, V, a.direction, a.color * (a.distanceAttenuation * a.shadowAttenuation));
    LIGHT_LOOP_END
#endif
    return MixFog(c, i.pw.w);
}
half4 FurCore(FurV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); Fur s = FurSurface(i); clip(s.alpha - .5); return half4(FurShade(i, s), 1); }
half4 FurFringe(FurV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); Fur s = FurSurface(i); clip(s.alpha - .03); clip(.985 - s.alpha); return half4(FurShade(i, s), saturate(s.alpha)); }
half4 FurDepth(FurV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); clip(FurSurface(i).alpha - .5); return 0; }
#ifndef DH_MINI
half4 FurDepthNormals(FurV i) : SV_Target { UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i); DH_LODFADE(i.positionCS); Fur s = FurSurface(i); clip(s.alpha - .5); return DH_PackNormal(s.N); }
FurV FurShadowVert(Attributes v) { FurV o = FurVert(v); o.positionCS = DH_ShadowClip(o.pw.xyz, normalize(o.nw.xyz)); return o; }
#endif
#endif
