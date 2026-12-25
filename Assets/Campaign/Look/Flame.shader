// The flames of an open fire: upright tongues of a particle system. A particle only says where a tongue stands, how high and how old
// it is, everything else is drawn here. Vertex streams: Position, Color, UV, AgePercent, StableRandom.x, Center, Size.x.
Shader "DebtHunt/Flame"
{
    Properties
    {
        [NoScaleOffset] _Grain("Torn shape",2D)="gray"{}
        _Power("Brightness",Range(0,6))=1
        _Cover("Hides what is behind it",Range(0,1))=.58
        _Haze("Drowns in the fog",Range(0,1))=.45
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Flame"
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Burn
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                half _Power,_Cover,_Haze;
            CBUFFER_END

            struct Corner { float3 at:POSITION; half4 color:COLOR; float4 uv:TEXCOORD0; float4 foot:TEXCOORD1; };
            struct Tongue
            {
                float4 at:SV_POSITION;
                half alpha:COLOR;
                float4 on:TEXCOORD0;    // metres to the side of the foot and above it, height of the tongue, a number of its own
                float4 world:TEXCOORD1; // w: age, 0 to 1
                float away:TEXCOORD2;
            };

            Tongue Place(Corner v)
            {
                Tongue o;
                float high=v.foot.w;
                float3 out_=_WorldSpaceCameraPos-v.foot.xyz;
                float3 side=normalize(cross(float3(0,1,0),float3(out_.x,0,out_.z)+float3(1e-4,0,0)));
                // Wide enough for a tongue that bends.
                float2 on=float2((v.uv.x-.5)*.9,v.uv.y)*high;
                float3 world=v.foot.xyz+side*on.x+float3(0,on.y,0);
                o.at=TransformWorldToHClip(world);
                o.on=float4(on,high,v.uv.w);
                o.world=float4(world,v.uv.z);
                o.away=-TransformWorldToView(world).z;
                o.alpha=v.color.a;
                return o;
            }

            half4 Burn(Tongue i):SV_Target
            {
                float2 at=i.on.xy;
                float high=i.on.z,seed=i.on.w,wide=.25*high;
                float y=saturate(at.y/high),t=_Time.y+seed*31.7;
                // Three sizes of the same rising noise. The largest one bends the tongue, the others tear it.
                half g1=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(at.x*.50+seed*7.3,at.y*.24-t*.40)).r;
                half g2=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(at.x*1.25-seed*5.1,at.y*.42-t*.78)).g;
                half g3=SAMPLE_TEXTURE2D(_Grain,sampler_Grain,float2(at.x*2.9+seed*3.7,at.y*1.05-t*1.5)).r;
                half e=g2*.72+g3*.28;
                float bend=((g1-.5)*1.5*pow(y,1.4)+(g2-.5)*.35*y)*wide*2;
                float room=wide*(.34+.66*smoothstep(0,.26,y))*pow(1-y,.72)+1e-4;
                half age=i.world.w;
                half cut=smoothstep(.40,1,age)*.95+smoothstep(.25,0,age)*.6;
                half body=(1-abs(at.x+bend)/room)*1.25-(1-e)*(.55+.85*y)-cut;
                half alpha=smoothstep(0,.62,body)*smoothstep(0,.16,y)*i.alpha;
                half heat=saturate(body*1.15+.34-.50*y-.25*age);
                half3 light=lerp(half3(.34,.022,.002),half3(1.25,.27,.022),saturate(heat*2.2));
                light=lerp(light,half3(2.5,1.15,.22),smoothstep(.40,1,heat));

                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams);
                alpha*=saturate((scene-i.away)*9)*saturate((i.away-.3)*2);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if(IsFogEnabled()) alpha*=lerp(1,ComputeFogIntensity(InitializeInputDataFog(float4(i.world.xyz,1),0)),_Haze);
                #endif
                return half4(light*(alpha*_Power),alpha*_Cover);
            }
            ENDHLSL
        }
    }
}
