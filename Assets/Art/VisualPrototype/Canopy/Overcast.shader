Shader "DebtHunt/Overcast"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Sky { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Sky Vert(float3 vertex:POSITION)
            {
                Sky o;
                o.pos=TransformObjectToHClip(vertex);
                o.ray=vertex;
                return o;
            }
            float hash21(float2 p)
            {
                float3 f=frac(p.xyx*float3(.1031,.103,.0973));
                f+=dot(f,f.yzx+33.33);
                return frac((f.x+f.y)*f.z);
            }
            float valueNoise(float2 p)
            {
                float2 c=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash21(c),hash21(c+float2(1,0)),f.x),
                    lerp(hash21(c+float2(0,1)),hash21(c+1),f.x),f.y);
            }
            half4 Frag(Sky input):SV_Target
            {
                float3 d=normalize(input.ray);
                float2 uv=d.xz*float2(1.9,3.7)/max(.1,d.y+.13);
                float clouds=valueNoise(uv)*.56+valueNoise(uv*2.1)*.28+valueNoise(uv*4.6)*.12+valueNoise(uv*9.8)*.04;
                float halo=pow(saturate(dot(d,normalize(float3(-.60,.53,.60)))),8);
                float3 base=lerp(float3(.135,.227,.301),float3(.045,.117,.19),saturate(d.y));
                float3 color=lerp(base,float3(.39,.435,.46),smoothstep(.36,.78,clouds));
                color+=float3(1.2,.78,.41)*halo*(1-clouds*.64);
                return half4(lerp(unity_FogColor.rgb,color,smoothstep(-.03,.42,d.y)),1);
            }
            ENDHLSL
        }
    }
}
