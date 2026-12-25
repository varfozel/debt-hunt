Shader "DebtHunt/Forest Ground"
{
    // Terrain material of the campaign. The four painted layers keep their order and meaning, moss, meadow and wheel
    // tracks are added here from the habitat map, so worlds made by older generators only look different.
    Properties
    {
        [NoScaleOffset] _Moss("Moss", 2D) = "grey" {}
        [NoScaleOffset] _MossNormal("Moss normal", 2D) = "bump" {}
        [NoScaleOffset] _MossMask("Moss mask", 2D) = "grey" {}
        [NoScaleOffset] _Meadow("Meadow", 2D) = "grey" {}
        [NoScaleOffset] _MeadowNormal("Meadow normal", 2D) = "bump" {}
        [NoScaleOffset] _MeadowMask("Meadow mask", 2D) = "grey" {}
        [NoScaleOffset] _Breakup("Large soft noise (RGB)", 2D) = "grey" {}
        _MossSize("Moss tile, metres", Float) = 3.1
        _MeadowSize("Meadow tile, metres", Float) = 2.7
        _MossAmount("Moss amount", Range(0,1)) = .5
        _BlendDepth("Height blend depth", Range(.02,1)) = .22
        _Macro("Large colour variation", Range(0,1)) = .55
        _Tracks("Wheel tracks", Range(0,1)) = 1
        _Water("Water always standing in swamp mud", Range(0,1)) = .34
        [HideInInspector] [PerRendererData] _NumLayersCount("Total Layer Count", Float) = 1
        [HideInInspector] _Control("Control (RGBA)", 2D) = "red" {}
        [HideInInspector] _Splat3("Layer 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Splat2("Layer 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Splat1("Layer 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Splat0("Layer 0 (R)", 2D) = "grey" {}
        [HideInInspector] _Normal3("Normal 3 (A)", 2D) = "bump" {}
        [HideInInspector] _Normal2("Normal 2 (B)", 2D) = "bump" {}
        [HideInInspector] _Normal1("Normal 1 (G)", 2D) = "bump" {}
        [HideInInspector] _Normal0("Normal 0 (R)", 2D) = "bump" {}
        [HideInInspector] _Mask3("Mask 3 (A)", 2D) = "grey" {}
        [HideInInspector] _Mask2("Mask 2 (B)", 2D) = "grey" {}
        [HideInInspector] _Mask1("Mask 1 (G)", 2D) = "grey" {}
        [HideInInspector] _Mask0("Mask 0 (R)", 2D) = "grey" {}
        [HideInInspector][Gamma] _Metallic0("Metallic 0", Range(0,1)) = 0
        [HideInInspector][Gamma] _Metallic1("Metallic 1", Range(0,1)) = 0
        [HideInInspector][Gamma] _Metallic2("Metallic 2", Range(0,1)) = 0
        [HideInInspector][Gamma] _Metallic3("Metallic 3", Range(0,1)) = 0
        [HideInInspector] _Smoothness0("Smoothness 0", Range(0,1)) = 1
        [HideInInspector] _Smoothness1("Smoothness 1", Range(0,1)) = 1
        [HideInInspector] _Smoothness2("Smoothness 2", Range(0,1)) = 1
        [HideInInspector] _Smoothness3("Smoothness 3", Range(0,1)) = 1
        [HideInInspector] _HeightTransition("Height Transition", Range(0,1)) = 0
        [HideInInspector] _MainTex("BaseMap (RGB)", 2D) = "grey" {}
        [HideInInspector] _BaseColor("Main Color", Color) = (1,1,1,1)
        [HideInInspector] _TerrainHolesTexture("Holes Map (RGB)", 2D) = "white" {}
    }
    HLSLINCLUDE
    #pragma multi_compile_fragment __ _ALPHATEST_ON
    ENDHLSL
    SubShader
    {
        // After everything that stands on it: most of the soil is hidden by grass and trees, and its shader is the dearest of all.
        Tags { "Queue"="AlphaTest+40" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" "IgnoreProjector"="False" "TerrainCompatible"="True" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex SplatmapVert
            #pragma fragment Ground
            #define _NORMALMAP 1
            #define _MASKMAP 1
            #define _TERRAIN_INSTANCED_PERPIXEL_NORMAL 1
            // Terrain triangles are large, so fog is worked out for every pixel.
            #define _FOG_FRAGMENT 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            #include "Assets/Art/VisualPrototype/Canopy/Weather.hlsl"

            TEXTURE2D(_Moss); TEXTURE2D(_MossNormal); TEXTURE2D(_MossMask);
            TEXTURE2D(_Meadow); TEXTURE2D(_MeadowNormal); TEXTURE2D(_MeadowMask);
            TEXTURE2D(_Breakup);
            float _MossSize,_MeadowSize,_MossAmount,_BlendDepth,_Macro,_Tracks,_Water;

            struct Soil { half3 albedo; half3 normal; half3 mask; }; // mask: occlusion, height, smoothness
            struct Scatter { float2 a,b; half blend; };

            // Two copies of the texture, moved by a number that changes from place to place, hide the repeat of the tile.
            Scatter Shuffle(half noise)
            {
                Scatter s;
                float k=noise*9,i=floor(k),f=k-i;
                s.a=sin(float2(3,7)*i);
                s.b=sin(float2(3,7)*(i+1));
                s.blend=saturate((f-.3)/.4);
                return s;
            }

            Soil Tap(TEXTURE2D_PARAM(map,smp),TEXTURE2D(bump),TEXTURE2D(mask),float2 uv,float2 dx,float2 dy,half scale)
            {
                Soil s;
                s.albedo=SAMPLE_TEXTURE2D_GRAD(map,smp,uv,dx,dy).rgb;
                s.normal=UnpackNormalScale(SAMPLE_TEXTURE2D_GRAD(bump,sampler_Normal0,uv,dx,dy),scale);
                s.mask=SAMPLE_TEXTURE2D_GRAD(mask,sampler_Mask0,uv,dx,dy).gba;
                return s;
            }

            Soil Mix(Soil a,Soil b,half t)
            {
                a.albedo=lerp(a.albedo,b.albedo,t);
                a.normal=lerp(a.normal,b.normal,t);
                a.mask=lerp(a.mask,b.mask,t);
                return a;
            }

            Soil Lay(TEXTURE2D_PARAM(map,smp),TEXTURE2D(bump),TEXTURE2D(mask),float2 uv,half scale,Scatter s)
            {
                float2 dx=ddx(uv),dy=ddy(uv);
                Soil a=(Soil)0;
                UNITY_BRANCH if(s.blend<1) a=Tap(TEXTURE2D_ARGS(map,smp),bump,mask,uv+s.a,dx,dy,scale);
                UNITY_BRANCH if(s.blend>0)
                {
                    Soil b=Tap(TEXTURE2D_ARGS(map,smp),bump,mask,uv+s.b,dx,dy,scale);
                    if(s.blend<1) b=Mix(a,b,saturate((s.blend-.5+(b.mask.y-a.mask.y)*.4)*2+.5));
                    a=b;
                }
                return a;
            }

            void Add(inout Soil sum,inout half total,Soil s,half weight,half top)
            {
                weight*=max(0,s.mask.y+weight-top)+.001;
                sum.albedo+=s.albedo*weight;
                sum.normal+=s.normal*weight;
                sum.mask+=s.mask*weight;
                total+=weight;
            }

            half4 Ground(Varyings IN):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);
                #ifdef _ALPHATEST_ON
                    ClipHoles(IN.uvMainAndLM.xy);
                #endif
                float3 p=IN.positionWS;
                #if defined(ENABLE_TERRAIN_PERPIXEL_NORMAL)
                    float2 nuv=(IN.uvMainAndLM.xy/_TerrainHeightmapRecipSize.zw+.5)*_TerrainHeightmapRecipSize.xy;
                    half3 up=normalize(TransformObjectToWorldNormal(SAMPLE_TEXTURE2D(_TerrainNormalmapTexture,sampler_TerrainNormalmapTexture,nuv).rgb*2-1));
                #else
                    half3 up=normalize(IN.normal.xyz);
                #endif
                half3 along=normalize(cross(up,half3(0,0,1))),across=cross(along,up);

                half3 broad=SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,DH_BROAD(p.xz)).rgb;
                half3 wide=SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,DH_WIDE(p.xz)).rgb;
                half3 fine=SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,DH_FINE(p.xz)).rgb;
                float2 tq=p.xz*.29+fine.rg*.21;
                half2 tuft=SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,tq).rg;
                half4 place=DhHabitat(p.xz);

                // The painted mask has one value per metre. Bent by noise and read a little wider, it gives no hard borders.
                float2 cuv=((IN.uvMainAndLM.xy+(fine.rg-.5)*.0058)*(_Control_TexelSize.zw-1)+.5)*_Control_TexelSize.xy,cr=_Control_TexelSize.xy*.8;
                half4 paint=(SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+cr)+SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv-cr)
                    +SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+float2(cr.x,-cr.y))+SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+float2(-cr.x,cr.y)))*.25;
                // The world cuts a swamp off within one metre where the pad of a place begins, a line drawn with a ruler. Near such a rim
                // the mud gives way to the floor, sooner here and later there. Steps still sound as the world was painted.
                UNITY_BRANCH if(paint.b>.02)
                {
                    float2 wd=_Control_TexelSize.xy*4.5;
                    half round_=(SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+wd*float2(1,.3)).b+SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+wd*float2(-.3,1)).b
                        +SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+wd*float2(-1,-.3)).b+SAMPLE_TEXTURE2D(_Control,sampler_Control,cuv+wd*float2(.3,-1)).b)*.25;
                    half keep=smoothstep(.42,.95,round_/paint.b+(fine.r-.5)*.55+(tuft.r-.5)*.3);
                    paint.r+=paint.b*(1-keep);
                    paint.b*=keep;
                }
                half steep=saturate((.93-up.y)*7);
                half dirt=smoothstep(.16,.74,paint.g+(fine.r-.5)*.36+(tuft.r-.5)*.16);
                // Around houses: paths and bare earth, and a dark damp strip at the foot of walls, posts and crates.
                half2 yard=DhYard(p.xz);
                dirt=max(dirt,smoothstep(.36,.72,yard.y+(fine.r-.5)*.42+(tuft.r-.5)*.34)*.94);
                half foot=saturate(1-yard.x*3.3+(tuft.g-.5)*.55);
                foot*=foot;

                // Wheel tracks: wet and bare, with needles and grass between them.
                half middle=(place.a-.502)*12,track=0,ridge=0;
                if(_DhWorld.w>.5 && place.a>.01)
                {
                    half wander=abs(middle+(fine.b-.5)*.55);
                    track=saturate(1.25-abs(wander-.82)*2.7)*dirt*_Tracks;
                    ridge=(saturate(1-wander*2.1)+saturate(wander-1.35)*.7)*dirt*_Tracks;
                }

                // Open slopes carry pale straw and dark heath, the floor under crowns is needles.
                half crown=place.r;
                half meadow=smoothstep(.36,.64,place.g*(1.05-.5*smoothstep(.25,.75,crown))+(broad.g-.5)*.55+(fine.r-.5)*.4);
                half moss=smoothstep(.98-_MossAmount,1.3-_MossAmount,broad.r*.55+fine.g*.62+place.b*.42+crown*.1-meadow*.3-steep*.1);
                // Dead leaves and needles gather along walls.
                meadow*=1-foot*.75;
                half2 patch=DhPatches(broad,wide,fine+half3(0,tuft.r-.5,tuft.g-.5)*.34,crown);
                half litter=saturate(fine.b*2.4-.7);
                half floor_=paint.r+paint.a*.5*(1-steep)*litter+ridge*.5*dirt;
                half stone=paint.a*(1-.5*(1-steep)*litter);
                half bare=dirt*(1-ridge*.5);
                floor_*=1-dirt*.9+ridge*.5; stone*=1-dirt*.9;
                half4 w0=half4(floor_*(1-meadow)*(1-moss),floor_*meadow*(1-moss*.6),floor_*moss*(1-meadow*.4),stone);
                half2 w1=half2(bare,paint.b);

                Scatter s=Shuffle(broad.b);
                Soil needles=(Soil)0,grass=(Soil)0,green=(Soil)0,rock=(Soil)0,trail=(Soil)0,mud=(Soil)0;
                UNITY_BRANCH if(w0.x>.004) { needles=Lay(TEXTURE2D_ARGS(_Splat0,sampler_Splat0),_Normal0,_Mask0,IN.uvSplat01.xy,_NormalScale0,s); needles.albedo*=_DiffuseRemapScale0.rgb; }
                UNITY_BRANCH if(w0.y>.004) { grass=Lay(TEXTURE2D_ARGS(_Meadow,sampler_Splat0),_MeadowNormal,_MeadowMask,p.xz/_MeadowSize,1,s); grass.albedo*=DhStraw(patch*_Macro); }
                UNITY_BRANCH if(w0.z>.004) green=Lay(TEXTURE2D_ARGS(_Moss,sampler_Splat0),_MossNormal,_MossMask,p.xz/_MossSize,1,s);
                UNITY_BRANCH if(w0.w>.004) { rock=Lay(TEXTURE2D_ARGS(_Splat3,sampler_Splat0),_Normal3,_Mask3,IN.uvSplat23.zw,_NormalScale3,s); rock.albedo*=_DiffuseRemapScale3.rgb; }
                UNITY_BRANCH if(w1.x>.004) { trail=Lay(TEXTURE2D_ARGS(_Splat1,sampler_Splat0),_Normal1,_Mask1,IN.uvSplat01.zw,_NormalScale1,s); trail.albedo*=_DiffuseRemapScale1.rgb; }
                UNITY_BRANCH if(w1.y>.004) { mud=Lay(TEXTURE2D_ARGS(_Splat2,sampler_Splat0),_Normal2,_Mask2,IN.uvSplat23.xy,_NormalScale2,s); mud.albedo*=_DiffuseRemapScale2.rgb; }

                half3 h0=half3(needles.mask.y+w0.x,grass.mask.y+w0.y,green.mask.y+w0.z)*step(.004,w0.xyz);
                half3 h1=half3(rock.mask.y+w0.w,trail.mask.y+w1.x,mud.mask.y+w1.y)*step(.004,half3(w0.w,w1));
                half top=max(max(h0.x,max(h0.y,h0.z)),max(h1.x,max(h1.y,h1.z)))-_BlendDepth;
                Soil soil=(Soil)0;
                half total=0;
                Add(soil,total,needles,w0.x,top);
                Add(soil,total,grass,w0.y,top);
                Add(soil,total,green,w0.z,top);
                Add(soil,total,rock,w0.w,top);
                Add(soil,total,trail,w1.x,top);
                Add(soil,total,mud,w1.y,top);
                soil.albedo/=total; soil.normal/=total; soil.mask/=total;

                half3 mood=DhMood(broad,wide,fine.r)*lerp(1,.66,crown);
                half hump=(tuft.r-.5)*(floor_+stone*.6)*(1-dirt);
                half3 albedo=soil.albedo*lerp(1,mood*(1+hump*.75),_Macro)*lerp(1,.60,track)*lerp(1,.56,foot);
                half smoothness=soil.mask.z,occlusion=soil.mask.x*(1+min(hump,0)*.5)*lerp(1,.55,foot);

                // Rain soaks in, then fills the lowest parts. Roads and swamps hold water longest, and first in the ruts.
                half wet=saturate(_DhWet.x*(1-crown*.35)+track*.5+paint.b*.5+foot*.2);
                half level=saturate(_Water*paint.b*1.35+_DhWet.y*(.10*paint.r+.28*dirt+.95*track+.6*paint.b)-(1-up.y)*9);
                half pool=smoothstep(0,.16,level-soil.mask.y*.34-(fine.b*.62+fine.g*.38)*.52);
                half dry=smoothness;
                DhWetten(wet,1-smoothness*.5,albedo,smoothness);
                smoothness=lerp(dry,smoothness,.6);
                albedo=lerp(albedo,albedo*.35,pool);
                smoothness=lerp(smoothness,.94,pool);
                occlusion=lerp(occlusion,1,pool);
                half3 bump=soil.normal;
                // Tussocks one can see in low light further away than any grain of the soil.
                half2 tufts=half2(SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,tq+float2(.05,0)).r,SAMPLE_TEXTURE2D(_Breakup,sampler_LinearRepeat,tq+float2(0,.05)).r);
                bump.xy+=(tuft.r-tufts)*(floor_*.75+stone*.45)*(1-dirt)*_Macro*1.5;
                bump=lerp(bump,half3(0,0,1),pool);
                UNITY_BRANCH if(pool*_DhWet.z>.02) bump.xy+=DhRipples(p.xz,_Time.y)*.22*pool*_DhWet.z;
                half3 normal=normalize(along*bump.x+across*bump.y+up*max(bump.z,.05));
                // Soil scatters: without this every grain turned to the moon looks like frost. Only water shines.
                half gloss=lerp(.12,1,max(pool,wet*wet*.14));

                InputData i=(InputData)0;
                i.positionWS=p;
                i.positionCS=IN.clipPos;
                i.normalWS=normal;
                i.viewDirectionWS=GetWorldSpaceNormalizeViewDir(p);
                i.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(IN.clipPos);
                i.bakedGI=SampleSH(normal);
                i.fogCoord=InitializeInputDataFog(float4(p,1),0);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    i.shadowCoord=TransformWorldToShadowCoord(p);
                #endif

                BRDFData brdf;
                half alpha=1;
                InitializeBRDFData(albedo,0,half3(.04,.04,.04),smoothness,alpha,brdf);
                AmbientOcclusionFactor ao=CreateAmbientOcclusionFactor(i.normalizedScreenSpaceUV,occlusion);
                // Crowns hide part of the sky. Far away, where shadows end, they also stand for the shadows of the trees.
                ao.indirectAmbientOcclusion*=1-.45*place.r;
                brdf.specular*=gloss;
                // Seen flat, soil shows its own shade and the feet of the trees, not the pale sky. Water shows the sky.
                brdf.grazingTerm*=gloss*gloss;
                // Behind clouds there is no disc in the sky that could glitter in the puddles.
                BRDFData direct=brdf;
                direct.specular*=1-_DhWet.w;
                Light sun=GetMainLight(i,half4(1,1,1,1),ao);
                half far_=GetMainLightShadowFade(p);
                sun.shadowAttenuation*=lerp(1,1-.8*place.r,far_);
                half3 color=GlobalIllumination(brdf,brdf,0,i.bakedGI*lerp(1,.8,track),ao.indirectAmbientOcclusion,p,normal,i.viewDirectionWS,i.normalizedScreenSpaceUV);
                color+=LightingPhysicallyBased(direct,sun,normal,i.viewDirectionWS);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint layers=GetMeshRenderingLayer();
                    uint count=GetAdditionalLightsCount();
                    InputData inputData=i;
                    LIGHT_LOOP_BEGIN(count)
                        Light light=GetAdditionalLight(lightIndex,i,half4(1,1,1,1),ao);
                        #ifdef _LIGHT_LAYERS
                        if(IsMatchingLightLayer(light.layerMask,layers))
                        #endif
                            color+=LightingPhysicallyBased(brdf,light,normal,i.viewDirectionWS);
                    LIGHT_LOOP_END
                #endif
                return half4(MixFog(color,i.fogCoord),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthNormalOnlyVertex
            #pragma fragment DepthNormalOnlyFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitDepthNormalsPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "SceneSelectionPass"
            Tags { "LightMode"="SceneSelectionPass" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #define SCENESELECTIONPASS
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/Terrain/TerrainLitPasses.hlsl"
            ENDHLSL
        }
        UsePass "Hidden/Nature/Terrain/Utilities/PICKING"
    }
    Dependency "AddPassShader"="Hidden/Universal Render Pipeline/Terrain/Lit (Add Pass)"
    Dependency "BaseMapShader"="Hidden/Universal Render Pipeline/Terrain/Lit (Base Pass)"
    Dependency "BaseMapGenShader"="Hidden/Universal Render Pipeline/Terrain/Lit (Basemap Gen)"
    Fallback "Universal Render Pipeline/Terrain/Lit"
}
