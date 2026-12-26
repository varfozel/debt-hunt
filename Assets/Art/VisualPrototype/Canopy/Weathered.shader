Shader "DebtHunt/Weathered"
{
    // URP Lit for things that stand in the forest. The same properties and the same look, and three things more:
    // rain makes it dark and shiny, inside of the cabin the sky gives little light, bark leans with its tree in a storm.
    // While the globals of Weather.hlsl are zero it is Lit with darker moss.
    Properties
    {
        _WorkflowMode("WorkflowMode", Float) = 1.0
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1,1,1,1)
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.5
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0
        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}
        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}
        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}
        _Parallax("Scale", Range(0.005, 0.08)) = 0.005
        _ParallaxMap("Height Map", 2D) = "black" {}
        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}
        [HDR] _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}
        _DetailMask("Detail Mask", 2D) = "white" {}
        _DetailAlbedoMapScale("Scale", Range(0.0, 2.0)) = 1.0
        _DetailAlbedoMap("Detail Albedo x2", 2D) = "linearGrey" {}
        _DetailNormalMapScale("Scale", Range(0.0, 2.0)) = 1.0
        [Normal] _DetailNormalMap("Normal Map", 2D) = "bump" {}
        [Toggle(_LEANS)] _Leans("Trunk that leans in a storm", Float) = 0.0
        [HideInInspector] _ClearCoatMask("_ClearCoatMask", Float) = 0.0
        [HideInInspector] _ClearCoatSmoothness("_ClearCoatSmoothness", Float) = 0.0
        _Surface("__surface", Float) = 0.0
        _Blend("__blend", Float) = 0.0
        _Cull("__cull", Float) = 2.0
        [ToggleUI] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _SrcBlendAlpha("__srcA", Float) = 1.0
        [HideInInspector] _DstBlendAlpha("__dstA", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _BlendModePreserveSpecular("_BlendModePreserveSpecular", Float) = 1.0
        [HideInInspector] _AlphaToMask("__alphaToMask", Float) = 0.0
        [ToggleUI] _ReceiveShadows("Receive Shadows", Float) = 1.0
        _QueueOffset("Queue offset", Float) = 0.0
        [HideInInspector] _MainTex("BaseMap", 2D) = "white" {}
        [HideInInspector] _Color("Base Color", Color) = (1, 1, 1, 1)
        [HideInInspector] _GlossMapScale("Smoothness", Float) = 0.0
        [HideInInspector] _Glossiness("Smoothness", Float) = 0.0
        [HideInInspector] _GlossyReflections("EnvironmentReflections", Float) = 0.0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "IgnoreProjector"="True" }
        LOD 300
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
        #include "Assets/Art/VisualPrototype/Canopy/Weather.hlsl"
        // Trunk and needles of one tree move alike.
        void Lean(inout float3 position)
        {
            #if defined(_LEANS)
                float3 foot=GetObjectToWorldMatrix()._m03_m13_m23;
                float2 lean=DhLean(foot.xz,TransformObjectToWorld(position).y-foot.y);
                position+=TransformWorldToObjectDir(float3(lean.x,0,lean.y),false);
            #endif
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Blend[_SrcBlend][_DstBlend], [_SrcBlendAlpha][_DstBlendAlpha]
            ZWrite[_ZWrite]
            Cull[_Cull]
            AlphaToMask[_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Stand
            #pragma fragment Shade
            #pragma shader_feature_local_vertex _LEANS
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _RECEIVE_SHADOWS_OFF
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local_fragment _SURFACE_TYPE_TRANSPARENT
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _ALPHAPREMULTIPLY_ON _ALPHAMODULATE_ON
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature_local_fragment _OCCLUSIONMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            // URP gives rough matter a bright rim: at a flat angle a dry board returns a quarter of the sky, so every edge of a plank looks
            // like a gap with light behind it. This is the usual fit of the real curve, five times less for wood and the same for water.
            #define EnvironmentBRDF UrpEnvironmentBRDF
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/BRDF.hlsl"
            #undef EnvironmentBRDF
            half3 EnvironmentBRDF(BRDFData brdf,half3 indirectDiffuse,half3 indirectSpecular,half fresnelTerm)
            {
                half facing=1-sqrt(sqrt(fresnelTerm));
                half4 r=brdf.perceptualRoughness*half4(-1,-.0275,-.572,.022)+half4(1,.0425,1.04,-.04);
                half a=min(r.x*r.x,exp2(-9.28*facing))*r.x+r.y;
                return indirectDiffuse*brdf.diffuse+indirectSpecular*max(0,brdf.specular*(r.z-1.04*a)+(1.04*a+r.w));
            }
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings Stand(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Lean(input.positionOS.xyz);
                return LitPassVertex(input);
            }

            half4 Shade(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                SurfaceData surface;
                InitializeStandardLitSurfaceData(input.uv,surface);
                // Moss is painted on many props as bright as a road sign. The real one is dark and has more red in it.
                half3 paint=surface.albedo;
                half moss=smoothstep(.34,.14,paint.b/max(paint.g,.001))*smoothstep(.04,.2,1-paint.r/max(paint.g,.001))*DhTune().y;
                surface.albedo=paint*lerp(1,half3(.52,.43,.78),moss);
                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif
                InputData data;
                InitializeInputData(input,surface.normalTS,data);
                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(input.positionCS,surface,data);
                #endif
                InitializeBakedGIData(input,data);

                float3 p=data.positionWS;
                half inside=DhIndoors(p),strength=_DhWet.x*(1-inside);
                UNITY_BRANCH if(strength>.01)
                {
                    // Water runs down in streaks: what faces the sky is soaked, walls stay dry in places.
                    half3 up=normalize(input.normalWS);
                    float2 along=abs(up.x)>abs(up.z) ? p.zy : p.xy;
                    half streak=DhNoise(float2(along.x*5.3,along.y*.55))*.6+DhNoise(along*1.3+7)*.4;
                    half wet=saturate(strength*(saturate(up.y*1.2+.15)+saturate(.75-abs(up.y))*smoothstep(.95-strength*.8,1.1-strength*.6,streak+.25)));
                    DhWetten(wet,(1-surface.metallic)*(1-surface.smoothness*.6),surface.albedo,surface.smoothness);
                    surface.normalTS=lerp(surface.normalTS,half3(0,0,1),wet*.25);
                }
                #if defined(_EMISSION)
                    surface.emission*=1-.95*DhPane(p);
                #endif
                half ao=GetScreenSpaceAmbientOcclusion(data.normalizedScreenSpaceUV).indirectAmbientOcclusion*surface.occlusion;
                surface.occlusion*=lerp(1,_DhShelter.y,inside);
                half4 color=UniversalFragmentPBR(data,surface);
                #if !defined(_SPECULARHIGHLIGHTS_OFF)
                UNITY_BRANCH if(_DhWet.w>.01)
                {
                    // Behind clouds there is no disc in the sky that could glitter on wet wood and stone: its reflection goes again.
                    BRDFData brdf;
                    InitializeBRDFData(surface,brdf);
                    Light sun=GetMainLight(data,CalculateShadowMask(data),CreateAmbientOcclusionFactor(data,surface));
                    #ifdef _LIGHT_LAYERS
                    if(IsMatchingLightLayer(sun.layerMask,GetMeshRenderingLayer()))
                    #endif
                        color.rgb=max(0,color.rgb-brdf.specular*sun.color*(DirectBRDFSpecular(brdf,data.normalWS,sun.direction,data.viewDirectionWS)
                            *sun.distanceAttenuation*sun.shadowAttenuation*saturate(dot(data.normalWS,sun.direction))*_DhWet.w));
                }
                #endif
                // Light that the boards throw at each other. It comes from everywhere, a little more from the lit middle of the room.
                color.rgb+=surface.albedo*(1-surface.metallic)*_DhHearth.rgb*(inside*ao*ao*(.75+.25*data.normalWS.y));
                #if defined(_ALPHAPREMULTIPLY_ON)
                    // Clear glass takes the fog only where it is seen itself.
                    color.rgb=MixFogColor(color.rgb,unity_FogColor.rgb*color.a,data.fogCoord);
                #else
                    color.rgb=MixFog(color.rgb,data.fogCoord);
                #endif
                color.a=OutputAlpha(color.a,IsSurfaceTypeTransparent(_Surface));
                return color;
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Stand
            #pragma fragment ShadowPassFragment
            #pragma shader_feature_local_vertex _LEANS
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings Stand(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Lean(input.positionOS.xyz);
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Stand
            #pragma fragment DepthOnlyFragment
            #pragma shader_feature_local_vertex _LEANS
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings Stand(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Lean(input.position.xyz);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull[_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Stand
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local_vertex _LEANS
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ _DETAIL_MULX2 _DETAIL_SCALED
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_fragment _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            Varyings Stand(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Lean(input.positionOS.xyz);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex UniversalVertexMeta
            #pragma fragment UniversalFragmentMetaLit
            #pragma shader_feature EDITOR_VISUALIZATION
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local_fragment _METALLICSPECGLOSSMAP
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitMetaPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
    CustomEditor "UnityEditor.Rendering.Universal.ShaderGUI.LitShader"
}
