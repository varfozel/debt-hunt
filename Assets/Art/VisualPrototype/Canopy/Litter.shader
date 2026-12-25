Shader "DebtHunt/Forest litter"
{
    Properties
    {
        _LitterMap("Surface breakup", 2D) = "white" {}
        [NoScaleOffset] _Breakup("Large soft noise, the same as in the ground", 2D) = "grey" {}
        _Through("Light through the blade", Range(0,2)) = .8
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        HLSLINCLUDE
        #include "Assets/Art/VisualPrototype/Canopy/Leaves.hlsl"
        TEXTURE2D(_LitterMap);
        SAMPLER(sampler_LitterMap);
        TEXTURE2D(_Breakup);
        float _CoverDistance;
        float _Meadow;      // 1 for the grass of the clearings, see ForestYard. It has the colour of the ground it stands on
        half _Through;
        struct Input
        {
            float4 position : POSITION;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Output
        {
            float4 position : SV_POSITION;
            half4 color : COLOR;       // a: share of the sky it sees
            float4 world : TEXCOORD0;  // w: fog
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        Output Vert(Input v)
        {
            UNITY_SETUP_INSTANCE_ID(v);
            Output o;
            UNITY_TRANSFER_INSTANCE_ID(v,o);
            // Every clump leaves at a distance of its own, long before its cell is culled, so the cover thins out
            // and never ends at a line. The origin is used in all passes.
            float3 origin=GetObjectToWorldMatrix()._m03_m13_m23;
            float chance=DhHash(origin.xz*13.7);
            float range=max(_CoverDistance,1);
            float distance01=distance(origin,_WorldSpaceCameraPos)/range;
            float gone=lerp(.42,.86,sqrt(chance));
            float fade=1-smoothstep(gone,gone+.14,distance01);
            float3 p=TransformObjectToWorld(v.position.xyz*fade);
            half height=saturate((p.y-origin.y)*2.2);
            float t=DhClock();
            float wind=fade*(1-smoothstep(.28,.9,distance01))*v.color.a;
            float gust=.72+.28*sin(dot(p.xz,float2(.083,.056))+t*.62);
            p.xz+=float2(.029,.012)*wind*((1+_DhWind.x*2.3)*gust*sin(dot(p.xz,float2(.76,1.12))+t*1.8)+_DhWind.x*2.2*gust);
            // Blades give way to the legs of the one who looks.
            float2 away=p.xz-_WorldSpaceCameraPos.xz;
            float press=saturate(1.2-length(away)*1.7)*height;
            p.xz+=normalize(away+.001)*press*.2;
            p.y-=press*.55*max(p.y-origin.y,0);
            o.world=float4(p,0);
            o.position=TransformWorldToHClip(p);
            o.world.w=ComputeFogFactor(o.position.z);

            half3 c=v.color.rgb;
            half green=saturate((c.g-c.r)*12);
            #define NOISE(uv) SAMPLE_TEXTURE2D_LOD(_Breakup,sampler_LinearRepeat,uv,0).rgb
            half3 broad=NOISE(DH_BROAD(origin.xz)),wide=NOISE(DH_WIDE(origin.xz)),fine=NOISE(DH_FINE(origin.xz));
            half2 patch=DhPatches(broad,wide,fine,0);
            half3 meadow=c*DhStraw(patch*.55)*lerp(1,DhMood(broad,wide,fine.r),.55)*(.88+.24*frac(chance*7.3));
            c=lerp(c,Luminance(c).xxx,.22*green);
            c*=lerp(1,half3(1.62,1.18,.86),patch.x*green*.8)*lerp(1,half3(.86,.66,.68),patch.y*green);
            c*=.78+.44*frac(chance*7.3);
            c=_Meadow>.5 ? meadow : c;
            o.color=half4(c*lerp(1,.66,saturate(_DhWet.x)),.62+.38*height);
            return o;
        }
        half3 Flat(float3 p)
        {
            half3 n=normalize(cross(ddy(p),ddx(p)));
            return dot(n,_WorldSpaceCameraPos-p)<0 ? -n : n;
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
            half4 Frag(Output i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 p=i.world.xyz;
                float2 uv=(p.xz+p.y*float2(.65,-.54))*.85;
                half grain=SAMPLE_TEXTURE2D_BIAS(_LitterMap,sampler_LitterMap,uv,.35).g;
                Leaf s;
                s.view=GetWorldSpaceNormalizeViewDir(p);
                // Leaning towards the sky: a tuft is lit like the ground it grows from, not like a sheet of paper.
                s.normal=normalize(Flat(p)+half3(0,.8,0));
                s.albedo=i.color.rgb*(.75+.73*saturate(grain*3.5));
                s.through=s.albedo*half3(1.35,1.45,.5)*_Through;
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
            half Depth(Output i) : SV_Target { return i.position.z; }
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
            half4 Normal(Output i) : SV_Target { return half4(NormalizeNormalPerPixel(Flat(i.world.xyz)),0); }
            ENDHLSL
        }
    }
}
