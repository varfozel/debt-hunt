// A soft additive spot of light: lamp halos, the beacon on the mast, flames, sparks, the will-o'-the-wisp.
// Drawn on a quad that faces the camera or by a particle system, stretched too.
// There are no material keywords on purpose: clones made at run time never miss a variant in a build.
Shader "DebtHunt/Glow"
{
    Properties
    {
        [MainTexture][NoScaleOffset] _BaseMap("Spot, alpha is the shape",2D)="white"{}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        _Haze("Drowns in the fog",Range(0,1))=1
        [Header(Quads)]
        _Gain("Halo",Range(0,8))=2
        _Core("Hot middle",Range(0,16))=6
        _Lift("Pulled out of the lamp, m",Range(0,.5))=.2
        [Header(Particles)]
        _Flame("Flames",Range(0,8))=2.4
        _Spark("Sparks",Range(0,32))=9
        [NoScaleOffset] _Grain("Torn edges",2D)="gray"{}
        _Tear("How torn",Range(0,1))=.6
        [Header(Edges)]
        _Soft("Soft where it meets things, part of its size",Range(.05,1))=.35
        _Near("Gone this close to the eye, m",Range(.05,2))=.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Place
            #pragma fragment Shine
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Grain); SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Haze,_Gain,_Core,_Flame,_Spark,_Tear;
                float _Lift,_Soft,_Near;
            CBUFFER_END

            struct Corner { float3 at:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Spot
            {
                float4 at:SV_POSITION;
                half4 color:COLOR;
                float3 uv:TEXCOORD0;    // z: 1 for a quad, 0 for a particle
                float4 world:TEXCOORD1; // w: distance along the view
            };

            Spot Place(Corner v)
            {
                Spot o;
                float3 world=TransformObjectToWorld(v.at);
                float3 view=TransformWorldToView(world);
                // Particles come in world space under an identity matrix, a quad stands where its lamp is.
                float3 own=GetObjectToWorldMatrix()._m03_m13_m23;
                float quad=dot(own,own)>1e-6 ? 1 : 0;
                // The spot sits inside of the lamp. Slid towards the eye it stays where it was on the screen,
                // but the glass and the frame of the lamp no longer cover it.
                float away=max(-view.z,.01);
                float slide=unity_OrthoParams.w>.5 ? 1 : 1-quad*min(_Lift,away*.5)/away;
                o.at=TransformWViewToHClip(view*slide);
                o.world=float4(world,-view.z*slide);
                o.uv=float3(v.uv,quad);
                o.color=v.color;
                return o;
            }

            half4 Shine(Spot i):SV_Target
            {
                float2 uv=i.uv.xy;
                // The rim keeps it round when nobody gave it a texture.
                half shape=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).a*saturate((1-length(uv*2-1))*6);

                // The short side of the sprite in metres, right for turned and stretched ones too.
                float2 ux=ddx(uv),uy=ddy(uv);
                float3 wx=ddx(i.world.xyz),wy=ddy(i.world.xyz);
                float area=ux.x*uy.y-ux.y*uy.x;
                area=abs(area)<1e-12 ? 1e-12 : area;
                float3 a=(wx*uy.y-wy*ux.y)/area,b=(wy*ux.x-wx*uy.x)/area;
                float wide=sqrt(min(dot(a,a),dot(b,b)));

                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams);
                float seen=saturate((scene-i.world.w)/(_Soft*clamp(wide,.12,4)))*saturate((i.world.w-.1)/_Near);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                if(IsFogEnabled()) seen*=lerp(1,ComputeFogIntensity(InitializeInputDataFog(float4(i.world.xyz,1),0)),_Haze);
                #endif

                half3 tint=_BaseColor.rgb*i.color.rgb;
                half most=max(tint.r,max(tint.g,max(tint.b,1e-4)));
                half3 light;
                UNITY_BRANCH
                if(i.uv.z>.5)
                {
                    // A wide weak halo, a denser one inside and a middle that is nearly white.
                    // A faint colour is the haze over a fire: there is no bulb in the middle of it.
                    half bulb=smoothstep(.42,.58,_BaseColor.a),s2=shape*shape,s4=s2*s2,s8=s4*s4;
                    light=tint*(s2*.3+s4*s2*(.7*bulb))*_Gain+lerp(tint,most,.5)*(s8*s8*s8*_Core*bulb);
                }
                else
                {
                    half3 hot=PositivePow(tint/most,.45)*most;
                    // A flame is drawn upright on its sprite however that is turned: x across, y from the foot to the tip.
                    float2 on=mul((float3x3)GetWorldToViewMatrix(),a*(uv.x-.5)+b*(uv.y-.5)).xy*(2/wide);
                    float2 at=float2(i.world.x*.8+i.world.z*.6,i.world.y);
                    half2 n=half2(SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*float2(.9,.5)-float2(0,_Time.y*.75)).r,
                        SAMPLE_TEXTURE2D(_Grain,sampler_Grain,at*float2(2.3,1.4)-float2(.37,_Time.y*2.3)).g);
                    float y=on.y*.5+.5;
                    float side=(on.x+(n.x-.5)*1.5*y+(n.y-.5)*.7*y)/(.66*(.5+.5*smoothstep(0,.3,y))*sqrt(saturate(1-y))+.02);
                    half torn=saturate((1-side*side)*saturate((1-length(on))*4)*1.5+(n.x*.5+n.y*.5-1)*_Tear*(1.35-i.color.a))*smoothstep(0,.35,y);
                    // A spark is a dot, a stretched one a thin line along its flight. Far away the line takes
                    // the whole width of the sprite, or it would fall between the pixels and look dotted.
                    float2 line2=dot(a,a)<dot(b,b) ? uv.yx*2-1 : uv*2-1;
                    half stretch=sqrt(max(dot(a,a),dot(b,b)))/wide;
                    half thin=saturate(1-abs(line2.y)*clamp(1/max(length(float2(ddx(line2.y),ddy(line2.y))),1e-3),1,2.2));
                    half tail=saturate(1-line2.x*line2.x);
                    half spark=lerp(shape*shape*shape,thin*thin*tail*tail,saturate(stretch*3-3.5));
                    // Flames are round sprites. What is long is a spark or a bolt of lightning, however wide.
                    light=lerp(lerp(tint,hot,torn)*(torn*_Flame),lerp(tint,hot,spark*.7)*(spark*_Spark),max(smoothstep(.075,.05,wide),saturate(stretch*.5-2)));
                }
                return half4(light*(_BaseColor.a*i.color.a*seen),0);
            }
            ENDHLSL
        }
    }
}
