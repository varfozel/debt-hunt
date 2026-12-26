Shader "DebtHunt/Forest fern"
{
    // Ferns and low shrubs of the ground cover: bent cards with a painted sheet, see work/fern. They stand, end, sway and give way exactly like
    // everything in Litter.shader, and the place colours them the same way. The grass keeps its cheaper path there.
    Properties
    {
        [MainTexture] [NoScaleOffset] _BaseMap("Sheet, cut-out in alpha", 2D) = "white" {}
        [NoScaleOffset] _Relief("Normals", 2D) = "bump" {}
        [NoScaleOffset] _Breakup("Large soft noise, the same as in the ground", 2D) = "grey" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Alpha cutoff", Range(0,1)) = .42
        _Through("Light through the leaf", Range(0,2)) = .6
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Assets/Art/VisualPrototype/Canopy/Leaves.hlsl"
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        TEXTURE2D(_Relief);
        SAMPLER(sampler_Relief);
        TEXTURE2D(_Breakup);
        float _CoverDistance;
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Cutoff,_Through;
        CBUFFER_END
        struct Input
        {
            float4 position : POSITION;
            half3 normal : NORMAL;
            half4 tangent : TANGENT;
            half4 color : COLOR;       // rgb: light that reaches this part, a: how far the wind moves it
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output
        {
            float4 position : SV_POSITION;
            half4 color : COLOR;       // a: share of the sky it sees
            float4 world : TEXCOORD0;  // w: fog
            float2 uv : TEXCOORD1;
            half3 normal : TEXCOORD2;
            half4 tangent : TEXCOORD3;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        Output Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Output o=(Output)0;
            UNITY_TRANSFER_INSTANCE_ID(v,o);
            float3 origin=GetObjectToWorldMatrix()._m03_m13_m23;
            float chance=DhHash(origin.xz*13.7);
            // One shape for each kind, but no two plants alike: some stand upright, some lie open.
            float3 grown=lerp(float3(1.12,.82,1.12),float3(.90,1.18,.90),frac(chance*5.3));
            // From here to the fog as in Litter.shader, so that fern and grass end, sway and bend together.
            float range=max(_CoverDistance,1);
            float distance01=distance(origin,_WorldSpaceCameraPos)/range;
            float gone=lerp(.42,.86,sqrt(chance));
            float fade=1-smoothstep(gone,gone+.14,distance01);
            float3 p=TransformObjectToWorld(v.position.xyz*grown*fade);
            half height=saturate((p.y-origin.y)*2.2);
            float t=DhClock();
            float wind=fade*(1-smoothstep(.28,.9,distance01))*v.color.a;
            float gust=.72+.28*sin(dot(p.xz,float2(.083,.056))+t*.62);
            p.xz+=float2(.029,.012)*wind*((1+_DhWind.x*2.3)*gust*sin(dot(p.xz,float2(.76,1.12))+t*1.8)+_DhWind.x*2.2*gust);
            float2 away=p.xz-_WorldSpaceCameraPos.xz;
            float press=saturate(1.2-length(away)*1.7)*height;
            p.xz+=normalize(away+.001)*press*.2;
            p.y-=press*.55*max(p.y-origin.y,0);
            o.world=float4(p,0);
            o.position=TransformWorldToHClip(p);
            o.world.w=ComputeFogFactor(o.position.z);
            o.uv=v.uv;
            o.normal=TransformObjectToWorldNormal(v.normal/grown);
            o.tangent=half4(TransformObjectToWorldDir(v.tangent.xyz),v.tangent.w);

            #define NOISE(uv) SAMPLE_TEXTURE2D_LOD(_Breakup,sampler_LinearRepeat,uv,0).rgb
            half3 broad=NOISE(DH_BROAD(origin.xz)),wide=NOISE(DH_WIDE(origin.xz)),fine=NOISE(DH_FINE(origin.xz));
            half2 patch=DhPatches(broad,wide,fine,0);
            half3 c=v.color.rgb*_BaseColor.rgb;
            // On dry ground they yellow, on heath they stay dark. One in seven is ahead of the others.
            c*=lerp(1,half3(1.34,1.10,.78),saturate(patch.x*.5+.65*step(.86,frac(chance*3.1))))*lerp(1,half3(.84,.72,.74),patch.y);
            c*=.78+.40*frac(chance*7.3);
            o.color=half4(c*lerp(1,.66,saturate(_DhWet.x)),.62+.38*height);
            return o;
        }
        half4 Sheet(Output i)
        {
            half4 map=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
            clip(map.a-_Cutoff);
            return map;
        }
        ENDHLSL
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            half4 Frag(Output i,bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 map=Sheet(i);
                float3 p=i.world.xyz;
                half3 n=normalize(i.normal),t=normalize(i.tangent.xyz);
                half3 r=UnpackNormal(SAMPLE_TEXTURE2D(_Relief,sampler_Relief,i.uv));
                n=(t*r.x+cross(n,t)*i.tangent.w*r.y+n*r.z)*(front ? 1 : -1);
                Leaf s;
                s.view=GetWorldSpaceNormalizeViewDir(p);
                // Leaning towards the sky like the grass, but less: a frond has an upper and a lower side.
                s.normal=normalize(n+half3(0,.45,0));
                s.albedo=map.rgb*i.color.rgb*(front ? 1 : half3(1.08,1.10,1.28));
                s.through=s.albedo*half3(1.25,1.40,.60)*_Through;
                s.open=i.color.a;
                s.crown=0;
                return half4(MixFog(DhShade(s,p,i.position),i.world.w),1);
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
            #pragma vertex Vert
            #pragma fragment Depth
            #pragma multi_compile_instancing
            half Depth(Output i) : SV_Target { Sheet(i); return i.position.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormalsOnly"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Normal
            #pragma multi_compile_instancing
            half4 Normal(Output i,bool front : SV_IsFrontFace) : SV_Target
            {
                Sheet(i);
                return half4(NormalizeNormalPerPixel(i.normal*(front ? 1 : -1)),0);
            }
            ENDHLSL
        }
    }
}
