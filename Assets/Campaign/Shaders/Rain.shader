// Falling drops. A drop has no colour of its own, it bends the light of the sky and of the lamps near it.
// Meant for a particle system in stretched mode, works on any quad.
Shader "DebtHunt/Rain"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Drop, alpha is the shape",2D)="white"{}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        _Haze("Drowns in the fog",Range(0,1))=1
        _Thin("Thin",Range(0,.9))=.4
        _Sky("Light of the sky",Range(0,4))=1.6
        _Lamp("Light of lamps",Range(0,4))=1
        _Near("Gone this close to the eye, m",Range(.05,3))=.9
        _Far("Gone this far, m",Range(4,80))=26
        _Soft("Soft at the ground, m",Range(.01,1))=.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Rain"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Shade
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Haze,_Thin,_Sky,_Lamp;
                float _Near,_Far,_Soft;
            CBUFFER_END

            struct Corner { float3 at:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Drop { float4 at:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; float4 world:TEXCOORD1; };

            Drop Place(Corner v)
            {
                Drop o;
                float3 world=TransformObjectToWorld(v.at);
                o.at=TransformWorldToHClip(world);
                o.world=float4(world,-TransformWorldToView(world).z);
                o.uv=v.uv;
                o.color=v.color;
                return o;
            }

            half4 Shade(Drop i):SV_Target
            {
                half shape=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).a*saturate((1-length(i.uv*2-1))*6);
                half4 tint=_BaseColor*i.color;
                float away=i.world.w;
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams);
                half alpha=saturate((shape-_Thin)/(1-_Thin))*tint.a*saturate((away-.15)/_Near)*saturate((_Far-away)/(_Far*.6))*saturate((scene-away)/_Soft);
                if(alpha<.004) return 0;

                half3 look=-GetWorldSpaceNormalizeViewDir(i.world.xyz);
                // A drop shows the sky from above it. The lamp behind it shines through, the one beside it only glints.
                half3 light=SampleSH(half3(0,.8,0)+look*.6)*_Sky;
                Light sun=GetMainLight();
                light+=sun.color*(sun.distanceAttenuation*(.08+.5*pow(saturate(dot(look,sun.direction)),6)));

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world.xyz;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.at);
                uint count=GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,i.world.xyz);
                    half reach=lamp.distanceAttenuation/(1+.4*lamp.distanceAttenuation);
                    light+=lamp.color*(reach*(.18+1.1*pow(saturate(dot(look,lamp.direction)),4))*_Lamp);
                LIGHT_LOOP_END
                #endif

                // The added light drowns in the fog, the little that a drop covers takes the colour of the fog.
                half clear=1;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if(IsFogEnabled()) clear=lerp(1,ComputeFogIntensity(InitializeInputDataFog(float4(i.world.xyz,1),0)),_Haze);
                #endif
                const half cover=.45;
                return half4((tint.rgb*light*clear+unity_FogColor.rgb*((1-clear)*cover))*alpha,alpha*cover);
            }
            ENDHLSL
        }
    }
}
