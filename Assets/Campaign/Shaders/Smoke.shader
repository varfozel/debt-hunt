// Smoke, steam and dust. It gives no light of its own: the sky, the sun or the moon and the lamps around light it.
Shader "DebtHunt/Smoke"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Puff: RG lit side, B light inside, A density",2D)="white"{}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        _Haze("Drowns in the fog",Range(0,1))=1
        _Dense("Density",Range(0,4))=2.2
        _Scatter("How much light it catches",Range(0,8))=2.8
        [NoScaleOffset] _Grain("Drifting wisps",2D)="gray"{}
        _Tear("How torn",Range(0,1))=.5
        _Soft("Soft where it meets things, m",Range(.02,2))=.45
        _Near("Gone this close to the eye, m",Range(.05,3))=1.1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Smoke"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Shade
            #pragma multi_compile_vertex _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Haze,_Dense,_Scatter,_Tear;
                float _Soft,_Near;
            CBUFFER_END

            struct Corner { float3 at:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Puff
            {
                float4 at:SV_POSITION;
                half4 color:COLOR;
                float3 uv:TEXCOORD0;    // z: how much of the sun gets through the crowns
                float4 world:TEXCOORD1; // w: distance along the view
            };

            Puff Place(Corner v)
            {
                Puff o;
                float3 world=TransformObjectToWorld(v.at);
                o.at=TransformWorldToHClip(world);
                o.world=float4(world,-TransformWorldToView(world).z);
                // Four looks at the shadow map per puff are enough, smoke has no sharp shadows.
                o.uv=float3(v.uv,MainLightRealtimeShadow(TransformWorldToShadowCoord(world)));
                o.color=v.color;
                return o;
            }

            // The answer of one puff to light from direction l, baked from a small cloud lit from six sides.
            half Catch(half3 puff,half3 l) { return saturate(puff.z+dot(puff.xy,l.xy)+.12*l.z); }

            half4 Shade(Puff i):SV_Target
            {
                float2 uv=i.uv.xy;
                half4 map=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv);
                half body=map.a*smoothstep(1.02,.12,length(uv*2-1));
                // Two layers of noise climb with the smoke, so neighbouring puffs form one ragged cloud.
                float2 at=float2(i.world.x*.8+i.world.z*.6,i.world.y);
                half n=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*.42-float2(_Time.y*.05,_Time.y*.27)).r*.6+
                    SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*1.15-float2(_Time.y*.13,_Time.y*.8)).g*.4;
                body=saturate(body+(n-1)*_Tear*(1-body)*.8)*_Dense;
                half4 tint=_BaseColor*i.color;
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams);
                half alpha=saturate(body*tint.a*saturate((scene-i.world.w)/_Soft)*saturate((i.world.w-.15)/_Near));
                if(alpha<.003) return 0;

                // The frame of the turned sprite, found from how its uv runs over the screen.
                float2 ux=ddx(uv),uy=ddy(uv);
                float3 wx=ddx(i.world.xyz),wy=ddy(i.world.xyz);
                float turn=ux.x*uy.y-ux.y*uy.x<0 ? -1 : 1;
                half3 right=SafeNormalize((wx*uy.y-wy*ux.y)*turn),up=SafeNormalize((wy*ux.x-wx*uy.x)*turn);
                half3 eye=GetWorldSpaceNormalizeViewDir(i.world.xyz);
                half3 puff=half3(map.rg*2-1,map.b);

                half3 side=SafeNormalize(right*puff.x+up*puff.y+half3(0,.35,0)+eye*.25);
                half3 light=SampleSH(side)*(.35+.65*puff.z);
                Light sun=GetMainLight();
                light+=sun.color*(sun.distanceAttenuation*i.uv.z*Catch(puff,half3(dot(sun.direction,right),dot(sun.direction,up),dot(sun.direction,eye))));

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData=(InputData)0;
                inputData.positionWS=i.world.xyz;
                inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.at);
                uint count=GetAdditionalLightsCount();
                #if USE_FORWARD_PLUS
                for(uint d=0;d<min(URP_FP_DIRECTIONAL_LIGHTS_COUNT,MAX_VISIBLE_LIGHTS);d++)
                {
                    Light far=GetAdditionalLight(d,i.world.xyz);
                    light+=far.color*(far.distanceAttenuation*Catch(puff,half3(dot(far.direction,right),dot(far.direction,up),dot(far.direction,eye))));
                }
                #endif
                LIGHT_LOOP_BEGIN(count)
                    Light lamp=GetAdditionalLight(lightIndex,i.world.xyz);
                    // A lamp in the middle of the smoke must not burn it out.
                    half reach=lamp.distanceAttenuation/(1.8+2.5*lamp.distanceAttenuation);
                    light+=lamp.color*(reach*Catch(puff,half3(dot(lamp.direction,right),dot(lamp.direction,up),dot(lamp.direction,eye))));
                LIGHT_LOOP_END
                #endif

                half3 color=tint.rgb*light*_Scatter;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                color=lerp(color,MixFog(color,InitializeInputDataFog(float4(i.world.xyz,1),0)),_Haze);
                #endif
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
