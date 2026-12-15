Shader "DebtHunt/Forest litter"
{
    Properties { _LitterMap("Surface breakup", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_LitterMap);
        SAMPLER(sampler_LitterMap);
        float _CoverDistance;
        struct Input
        {
            float4 position : POSITION;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output
        {
            float4 position : SV_POSITION;
            half3 color : COLOR;
            float3 world : TEXCOORD0;
            float fog : TEXCOORD1;
        };
        Output Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Output o;
            // Use the instance origin in all passes, so clumps disappear before cell culling.
            float range = max(_CoverDistance, 1.0);
            float distance01 = distance(GetObjectToWorldMatrix()._m03_m13_m23, _WorldSpaceCameraPos) / range;
            float fade = 1.0 - smoothstep(.82, 1.0, distance01);
            float3 p = TransformObjectToWorld(v.position.xyz * fade);
            float wind = fade * (1.0 - smoothstep(.28, .9, distance01));
            float gust = .72 + .28 * sin(dot(p.xz,float2(.083,.056)) + _Time.y*.62);
            p.xz += float2(.029,.012) * v.color.a * wind * gust * sin(dot(p.xz,float2(.76,1.12)) + _Time.y*1.8);
            o.world = p;
            o.position = TransformWorldToHClip(p);
            half green = saturate((v.color.g - v.color.r) * 12.0);
            o.color = lerp(v.color.rgb, Luminance(v.color.rgb).xxx, .16h * green);
            o.fog = ComputeFogFactor(o.position.z);
            return o;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            half4 Frag(Output i) : SV_Target
            {
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 n = normalize(cross(ddy(i.world), ddx(i.world)));
                half3 diffuse = SampleSH(half3(0,1,0))*.85 + sun.color * sun.shadowAttenuation *
                    (.24 + .62*abs(dot(n,sun.direction)));
                float2 uv = (i.world.xz + i.world.y * float2(.65,-.54)) * .85;
                half grain = SAMPLE_TEXTURE2D_BIAS(_LitterMap,sampler_LitterMap,uv,.35).g;
                half relief = .75 + .73*saturate(grain*3.5);
                return half4(MixFog(i.color*diffuse*relief,i.fog),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half4 Depth(Output i) : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Normal
            #pragma multi_compile_instancing
            half4 Normal(Output i) : SV_Target { return half4(normalize(cross(ddy(i.world),ddx(i.world))),0); }
            ENDHLSL
        }
    }
}
