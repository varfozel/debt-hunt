Shader "DebtHunt/Moving Needles"
{
    Properties
    {
        [MainTexture] _BaseMap("Needles",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _Cutoff("Alpha cutoff",Range(0,1))=.46
        _Through("Light through the needles",Range(0,2))=.5
        _Vary("Difference between trees",Range(0,1))=.6
        [HideInInspector] _Smoothness("Smoothness",Range(0,1))=.04
        [HideInInspector] _Metallic("Metallic",Range(0,1))=0
        [HideInInspector] _EmissionMap("Transmission",2D)="white"{}
        [HideInInspector] [HDR] _EmissionColor("Transmission tint",Color)=(0,0,0,1)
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
        #include "Assets/Art/VisualPrototype/Canopy/Leaves.hlsl"
        #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
        #endif
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor,_EmissionColor;
            half _Cutoff,_Through,_Vary,_Smoothness,_Metallic,_Surface;
        CBUFFER_END

        struct Spray
        {
            float3 position : POSITION;
            float3 normal : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Seen
        {
            float4 clip : SV_POSITION;
            float2 uv : TEXCOORD0;
            float4 world : TEXCOORD1;   // w: fog
            half4 out_ : TEXCOORD2;     // away from the trunk, w: how near to the outside of the crown
            half3 tint : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // One coherent gust per crown. Anchor each spray at the branch and damp motion far away.
        float3 Bend(float3 p,float v,float3 origin)
        {
            float t=DhClock();
            float3 delta=origin-_WorldSpaceCameraPos;
            float strength=saturate(1-dot(delta,delta)*.00082);
            float phase=dot(origin.xz,float2(.24,.39))+.36*p.y+t*1.36;
            float gust=.72+.28*sin(dot(origin.xz,float2(.083,.056))+t*.62);
            float sway=.024*v*v*strength*gust*(1+_DhWind.x*2.4)*sin(phase);
            float3 world=TransformObjectToWorld(p)+float3(sway,sway*.22,sway*.46);
            world.xz+=DhLean(origin.xz,world.y-origin.y);
            return world;
        }
        // Who walks through a young fir has needles right before his eyes, and a single spray would lie over the whole picture as a smeared
        // sheet. They dissolve between 90 and 35 centimetres. In the shadow pass the sun is one metre away from everything and keeps its
        // shadows, only the lamp in his hand shines through what he pushes aside.
        void Part(float away,float2 pixel) { clip(smoothstep(.35,.9,away)-frac(52.9829189*frac(dot(pixel,float2(.06711056,.00583715))))-.001); }
        void Cut(float2 uv,float4 clip_,float away)
        {
            Part(away,clip_.xy);
            clip(SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a*_BaseColor.a-_Cutoff);
            #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(clip_);
            #endif
        }
        Seen Place(Spray v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Seen o=(Seen)0;
            UNITY_TRANSFER_INSTANCE_ID(v,o);
            float3 origin=GetObjectToWorldMatrix()._m03_m13_m23;
            float3 p=Bend(v.position,v.uv.y,origin);
            o.clip=TransformWorldToHClip(p);
            o.world=float4(p,ComputeFogFactor(o.clip.z));
            o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
            // The crown is a cone. Its inside sees little sky, its rim is young and lighter.
            float r=length(v.position.xz),wide=max(.45,2.7*(1-v.position.y/17.5));
            half rim=smoothstep(.05,.95,r/wide)*lerp(.72,1,v.uv.y);
            o.out_=half4(normalize(TransformObjectToWorldDir(float3(v.position.x,.35*r+.05,v.position.z),false)),lerp(.30,1,rim));
            half a=DhHash(origin.xz*3.1),b=DhHash(origin.zx*5.3+7);
            half3 tree=lerp(half3(.84,.96,1.06),half3(1.22,1.06,.74),a)*lerp(.74,1.24,b);
            o.tint=_BaseColor.rgb*lerp(1,tree,_Vary)*lerp(.82,1.16,rim)*(.86+.28*DhNoise(v.position.xz*1.6+v.position.y*.9+a*31))*lerp(1,.74,saturate(_DhWet.x));
            return o;
        }
        ENDHLSL
        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Shade
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            half4 Shade(Seen i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Part(distance(i.world.xyz,_WorldSpaceCameraPos),i.clip.xy);
                half4 map=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                clip(map.a*_BaseColor.a-_Cutoff);
                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(i.clip);
                #endif
                float3 p=i.world.xyz;
                Leaf s;
                s.view=GetWorldSpaceNormalizeViewDir(p);
                half3 card=normalize(cross(ddy(p),ddx(p)));
                card*=dot(card,s.view)<0 ? -1 : 1;
                // Mostly the shape of the crown, a little of the single spray.
                s.normal=normalize(card*.55+i.out_.xyz*.9);
                s.albedo=map.rgb*i.tint*DhTint(_DhNeedles);
                s.through=s.albedo*half3(1.25,1.3,.72)*_Through*i.out_.w;
                s.open=i.out_.w;
                s.crown=i.out_.xyz;
                return half4(MixFog(DhShade(s,p,i.clip),i.world.w),1);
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
            #pragma vertex Cast
            #pragma fragment Hole
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection,_LightPosition;
            Seen Cast(Spray v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Seen o=(Seen)0;
                UNITY_TRANSFER_INSTANCE_ID(v,o);
                float3 p=Bend(v.position,v.uv.y,GetObjectToWorldMatrix()._m03_m13_m23);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 light=normalize(_LightPosition-p);
                #else
                    float3 light=_LightDirection;
                #endif
                o.clip=ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p,TransformObjectToWorldNormal(v.normal),light)));
                o.uv=TRANSFORM_TEX(v.uv,_BaseMap);
                return o;
            }
            half4 Hole(Seen i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Cut(i.uv,i.clip,i.clip.w);
                return 0;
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
            #pragma vertex Place
            #pragma fragment Depth
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            half Depth(Seen i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Cut(i.uv,i.clip,distance(i.world.xyz,_WorldSpaceCameraPos));
                return i.clip.z;
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Normal
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            half4 Normal(Seen i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Cut(i.uv,i.clip,distance(i.world.xyz,_WorldSpaceCameraPos));
                float3 p=i.world.xyz;
                half3 n=normalize(cross(ddy(p),ddx(p)));
                n*=dot(n,_WorldSpaceCameraPos-p)<0 ? -1 : 1;
                return half4(NormalizeNormalPerPixel(n),0);
            }
            ENDHLSL
        }
    }
}
