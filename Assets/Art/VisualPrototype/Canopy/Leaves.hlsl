#ifndef DEBTHUNT_LEAVES_INCLUDED
#define DEBTHUNT_LEAVES_INCLUDED

// Needles and grass cover most of the screen, and their edges hide the grain of a shadow. Four taps are enough for them.
#if defined(_SHADOWS_SOFT) || defined(_SHADOWS_SOFT_MEDIUM) || defined(_SHADOWS_SOFT_HIGH)
    #undef _SHADOWS_SOFT
    #undef _SHADOWS_SOFT_MEDIUM
    #undef _SHADOWS_SOFT_HIGH
    #define _SHADOWS_SOFT_LOW 1
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Assets/Art/VisualPrototype/Canopy/Weather.hlsl"

struct Leaf
{
    half3 albedo;
    half3 through;   // colour of the light that comes through
    half3 normal;    // turned to the eye
    half3 view;      // towards the eye
    half3 crown;     // away from the trunk, zero for everything that is no tree
    half open;       // share of the sky it sees
};

half3 DhLit(Light l,Leaf s)
{
    half d=dot(s.normal,l.direction);
    // A lamp behind the blade makes it glow, most of all when one looks into the lamp.
    half glow=pow(saturate(dot(s.view,-l.direction)),5);
    half3 c=s.albedo*saturate(d*.72+.28)+s.through*(saturate(.35-d*.65)*.55+glow*.8);
    return c*l.color*(l.distanceAttenuation*l.shadowAttenuation);
}

half3 DhShade(Leaf s,float3 p,float4 clip)
{
    InputData inputData=(InputData)0;
    inputData.positionWS=p;
    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(clip);
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        inputData.shadowCoord=TransformWorldToShadowCoord(p);
    #endif
    AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(inputData.normalizedScreenSpaceUV,s.open);
    half3 tune=DhTune();
    s.through*=tune.z;
    half3 color=(SampleSH(s.normal)*s.albedo+SampleSH(-s.normal)*s.through*.5)*ao.indirectAmbientOcclusion;
    Light sun=GetMainLight(inputData,half4(1,1,1,1),ao);
    // Deep in a crown little of the sun is left even where the shadow map says nothing.
    sun.shadowAttenuation*=lerp(.35,1,s.open);
    // Behind the end of the shadow map a crown still has a dark side, and its neighbours still stand in its light.
    half side=saturate(dot(s.crown,sun.direction)*.7+.3);
    sun.shadowAttenuation*=lerp(1,tune.x+.5*side,GetMainLightShadowFade(p)*saturate(dot(s.crown,s.crown)));
    // The eye sees hardly any colour by moonlight, green needles would look painted.
    Leaf far_=s;
    half moon=step(1e-4,_DhMoonDir.w);
    far_.albedo=lerp(s.albedo,Luminance(s.albedo)*half3(.88,1,1.08),moon*.45);
    far_.through=lerp(s.through,Luminance(s.through)*half3(.88,1,1.08),moon*.65);
    color+=DhLit(sun,far_);
    #if defined(_ADDITIONAL_LIGHTS)
        uint layers=GetMeshRenderingLayer();
        uint count=GetAdditionalLightsCount();
        LIGHT_LOOP_BEGIN(count)
            Light light=GetAdditionalLight(lightIndex,inputData,half4(1,1,1,1),ao);
            #ifdef _LIGHT_LAYERS
            if(IsMatchingLightLayer(light.layerMask,layers))
            #endif
                color+=DhLit(light,s);
        LIGHT_LOOP_END
    #endif
    return color;
}
#endif
