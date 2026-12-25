// One low bank of mist. It has the colour of the fog itself, so it never shines and never shows an outline:
// what stands in it only grows paler. Lamps do not light it, their beams have a shader of their own.
Shader "DebtHunt/Veil"
{
    Properties
    {
        [NoScaleOffset] _Grain("Drifting wisps",2D)="gray"{}
        _Soft("Soft where it meets things, m",Range(.1,4))=1.7
        _Near("Gone this close to the eye, m",Range(.5,8))=4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Veil"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Shade
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                float _Soft,_Near;
            CBUFFER_END

            struct Corner { float3 at:POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; };   // zw: two numbers of this bank alone
            struct Bank { float4 at:SV_POSITION; half alpha:COLOR; float4 uv:TEXCOORD0; float away:TEXCOORD1; };

            Bank Place(Corner v)
            {
                Bank o;
                float3 world=TransformObjectToWorld(v.at);
                o.at=TransformWorldToHClip(world);
                o.away=-TransformWorldToView(world).z;
                o.uv=v.uv;
                o.alpha=v.color.a;
                return o;
            }

            half4 Shade(Bank i):SV_Target
            {
                float2 uv=i.uv.xy;
                // Four times as wide as high. Two layers of wisps drift through each other.
                float2 at=float2(uv.x*1.9,uv.y*.55)+i.uv.zw*7;
                half n=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*.31+_Time.y*float2(.0051,.0012)).r*.62
                    +SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*.83-_Time.y*float2(.0083,.0021)).g*.38;
                half side=saturate(4*uv.x*(1-uv.x));
                half top=uv.y+(n-.5)*.9;
                half alpha=side*side*smoothstep(.95,.25,top)*smoothstep(0,.22,uv.y)*smoothstep(.18,.72,n)*i.alpha;
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams);
                alpha*=saturate((scene-i.away)/_Soft)*saturate((i.away-1)/_Near);
                return half4(unity_FogColor.rgb,alpha);
            }
            ENDHLSL
        }
    }
}
