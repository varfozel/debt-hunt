Shader "DebtHunt/Moving Needles"
{
    Properties
    {
        [MainTexture] _BaseMap("Needles",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _Cutoff("Alpha cutoff",Range(0,1))=.46
        _Smoothness("Smoothness",Range(0,1))=.04
        _Metallic("Metallic",Range(0,1))=0
        _EmissionMap("Transmission",2D)="white"{}
        [HDR] _EmissionColor("Transmission tint",Color)=(0,0,0,1)
        [HideInInspector] _Surface("Surface",Float)=0
        [HideInInspector] _Cull("Cull",Float)=0
        [HideInInspector] _AlphaClip("Clip",Float)=1
        [HideInInspector] _SpecularHighlights("Highlights",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #define _ALPHATEST_ON 1
        #define _SPECULARHIGHLIGHTS_OFF 1
        #define _EMISSION 1
        #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

        // One coherent gust per crown. Anchor each spray at the branch and damp motion far away.
        float3 BendSpray(float3 p, float v)
        {
            float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
            float phase = dot(origin.xz,float2(.24,.39)) + .36*p.y + _Time.y*1.36;
            float3 delta = origin - _WorldSpaceCameraPos;
            float strength = saturate(1.0-dot(delta,delta)*.00082);
            float gust = .72 + .28 * sin(dot(origin.xz,float2(.083,.056)) + _Time.y*.62);
            float sway = .024 * v * v * strength * gust * sin(phase);
            return p + TransformWorldToObjectDir(float3(sway,sway*.22,sway*.46),false);
        }
        ENDHLSL
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WindVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            Varyings WindVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                input.positionOS.xyz = BendSpray(input.positionOS.xyz,input.texcoord.y);
                return LitPassVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WindVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            Varyings WindVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                input.positionOS.xyz = BendSpray(input.positionOS.xyz,input.texcoord.y);
                return ShadowPassVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WindVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            Varyings WindVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                input.position.xyz = BendSpray(input.position.xyz,input.texcoord.y);
                return DepthOnlyVertex(input);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex WindVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            Varyings WindVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                input.positionOS.xyz = BendSpray(input.positionOS.xyz,input.texcoord.y);
                return DepthNormalsVertex(input);
            }
            ENDHLSL
        }
    }
}
