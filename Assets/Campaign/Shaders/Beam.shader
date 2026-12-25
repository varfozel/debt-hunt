// A beam of light that stands in the fog: a friend's flashlight between the trees, one's own lamp, the headlights of the truck.
// The mesh is only a hull. For every pixel under it the light that the mist throws towards the eye is added up along the part of
// the view ray that lies inside of the cone and in front of the scene. The steps are even in the angle seen from the lamp, so the
// falloff with the square of the distance is exact and never sparkles, whatever the number of steps.
// CampaignBeam.cs hands over the numbers of the lamp. There are no material keywords on purpose, as in the rest of the kit.
Shader "DebtHunt/Beam"
{
    Properties
    {
        [Header(Strength)]
        _Gain("Strength",Range(0,20))=7
        _Even("Carries further than real light, 0 is physics",Range(0,1))=.45
        _Forward("Brighter when it points at the eye",Range(0,.95))=.68
        _Limit("Never brighter than",Range(.1,20))=5
        _Wide("The weak wide light around the hot middle",Range(0,1))=.5
        _Bulb("The glass, seen from the front",Range(0,20))=6
        _Halo("Glow around the glass",Range(0,4))=.3
        [Header(Fog)]
        _Clear("Nothing below this density of the fog",Range(0,.03))=.004
        _Drown("Drowns in the fog",Range(0,2))=.6
        _Spread("The hot middle widens in the fog",Range(0,4))=1
        _Near("Weaker near the eye, m",Range(0,20))=8
        [Header(The lamp in the own hand)]
        _Own("Share of the strength",Range(0,1))=.18
        _Blur("The hot middle is softer than for others",Range(0,2))=.3
        _Start("Begins this far from the eye, m",Range(.2,6))=1.5
        [Header(Mist)]
        [NoScaleOffset] _Mist("Patches, made by CampaignBeam",3D)=""{}
        _Patches("Contrast, stops",Range(0,10))=3.5
        _Size("Size, m",Range(2,40))=14
        _Drift("Drift, m per second",Range(0,2))=.35
        [Header(Work)]
        [NoScaleOffset] _Grain("Blue noise, alpha",2D)="gray"{}
        _Steps("Steps of a pixel, four pixels share theirs",Range(1,24))=2
        _Lanes("Shadows cut the beam, 0 is off",Range(0,1))=1
        [HideInInspector] _Lamp("Colour of the light, own hand",Vector)=(0,0,0,0)
        [HideInInspector] _Cone("Cosine of the rim, softness, scale of the lens, reach",Vector)=(.888,11.6,5,33.4)
        [HideInInspector] _Glass("Size, half angle, shines all around",Vector)=(.12,.478,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            // The far side of the hull, once per pixel, from inside too. Its depth is that of the near side, so what stands before the
            // beam costs nothing. All the rest that the scene hides is cut from the ray in the shader.
            Blend One One, Zero One
            ZWrite Off
            ZTest LEqual
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Place
            #pragma fragment Shine
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE3D(_Mist);
            TEXTURE2D(_Grain);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lamp,_Cone,_Glass;
                float _Gain,_Even,_Forward,_Limit,_Wide,_Bulb,_Halo,_Clear,_Drown,_Spread,_Near,_Own,_Blur,_Start,_Patches,_Size,_Drift,_Steps,_Lanes;
            CBUFFER_END
            #if !USE_FORWARD_PLUS
            float4 _FPParams0;  // zw: how many lamps, and how many suns stand before them in the arrays
            #endif

            struct Corner { float3 at:POSITION; };  // xy around the axis, z 0 at the far tip and 1 behind the lamp
            struct Cut
            {
                float4 at:SV_POSITION;
                // The same for the whole beam, worked out once.
                nointerpolation float4 lamp:TEXCOORD0;      // from the eye to the lamp, slice of the shadow atlas
                nointerpolation float4 axis:TEXCOORD1;      // where it points, how much of the shadow counts
                nointerpolation float4 fog:TEXCOORD2;       // strength, how fast light drowns, how fast the middle widens, one over the reach
                nointerpolation float4 first:TEXCOORD3;     // the ray of the first pixel, the width of a pixel one metre away
                nointerpolation float4 right:TEXCOORD4;     // from a pixel to the next one, one over the steps
                nointerpolation float4 down:TEXCOORD5;      // from a row to the next one, the steps
                nointerpolation float4 mist:TEXCOORD6;      // the eye in the mist, the scale of it
            };

            static const float Rings=6,Sides=20;

            Cut Place(Corner v)
            {
                Cut o;
                float4x4 body=GetObjectToWorldMatrix();
                float3 lamp=body._m03_m13_m23,eye=GetCameraPositionWS()-lamp;
                float3 right=normalize(body._m00_m10_m20),up=normalize(body._m01_m11_m21),ahead=normalize(body._m02_m12_m22);
                bool round=_Glass.z>.5;
                // The flat sides must not cut into the round cone. The last ring is a point behind the lamp, for the glow around the
                // glass. The own beam has none of that and begins in front of the eye.
                float bulge=rcp(cos(PI/Sides)),reach=_Cone.w*(round ? 1.04 : 1.02),behind=1.6*(1-_Lamp.w);
                float angle=round ? PI*v.at.z : _Glass.y*min(1,v.at.z*Rings/(Rings-1)),turn,run;
                sincos(angle,turn,run);
                float3 at=(ahead*run+(right*v.at.x+up*v.at.y)*(turn*bulge))*reach;
                if(!round && v.at.z>.99) at=behind>0 ? ahead*-behind : at*(.8*_Start/reach);
                o.at=TransformWorldToHClip(lamp+at);

                #if UNITY_REVERSED_Z
                float3 way=at-eye;
                float2 slope;
                sincos(_Glass.y,slope.y,slope.x);
                // How far the hull comes back towards the plane of the eye.
                float back=dot(UNITY_MATRIX_I_V._m02_m12_m22,ahead),most=reach*bulge;
                if(!round && back<slope.x) most=max(reach*(back*slope.x+sqrt(max(1-back*back,0))*slope.y*bulge),-back*behind);
                if(dot(UNITY_MATRIX_I_V._m02_m12_m22,eye)-most>.1)
                {
                    // All of it lies before the camera. Where the way from the eye to this corner enters the ball around the lamp and
                    // the cone, as a share of that way.
                    float far=dot(way,way),b=-dot(eye,way),c=dot(eye,eye)-reach*reach*bulge*bulge;
                    float enter=c>0 ? c/max(b+sqrt(max(b*b-far*c,0)),1e-4) : 0;
                    if(!round)
                    {
                        float2 wall=normalize(slope*float2(reach,reach*bulge)+float2(behind,0));
                        float3 from=eye+ahead*behind;
                        float deep=dot(from,ahead),along=dot(way,ahead),k=wall.x*wall.x;
                        float inside=deep*deep-k*dot(from,from),mid=deep*along-k*dot(from,way);
                        float d=mid+sqrt(max(mid*mid-(along*along-k*far)*inside,0));
                        if(deep<0 || inside<0) enter=max(enter,abs(d)>1e-5 ? -inside/d : 0);
                    }
                    // A little earlier: the surface is round and the triangles are flat, and the glow around the glass is wider than
                    // the cone.
                    enter=saturate(enter)*.97-(round ? .3 : .9)*rsqrt(max(far,1e-4));
                    o.at.z=enter>1e-3 ? min(UNITY_MATRIX_P._m23/enter-UNITY_MATRIX_P._m22*o.at.w,o.at.w-.01) : o.at.w-.01;
                }
                else
                {
                    // It passes the camera, and a corner behind the eye has no such place. A plane that touches the beam on the side of
                    // the eye does instead. If the eye is too close, only the plane of the eye clips.
                    float3 away=round ? eye : eye-ahead*dot(eye,ahead);
                    away*=rsqrt(max(dot(away,away),1e-6));
                    if(!round) away=away*slope.x-ahead*slope.y;
                    float gap=dot(away,eye)-(round ? most : .9+behind*slope.y);
                    o.at.z=gap>.3 ? UNITY_MATRIX_P._m23*-dot(away,way)/gap-UNITY_MATRIX_P._m22*o.at.w : o.at.w-.01;
                }
                #else
                o.at.z=.01-o.at.w;
                #endif

                float density=unity_FogParams.x*.8325546;
                o.lamp=float4(-eye,0);
                o.axis=float4(ahead,0);
                o.fog=float4(density*smoothstep(_Clear,_Clear*3,density)*_Gain*.25*(1-_Forward*_Forward),_Drown*density*1.4427,
                    _Spread*density+_Blur*_Lamp.w,rcp(_Cone.w));
                // Wisps lie flat.
                o.mist=float4(frac((GetCameraPositionWS()*float3(1,2,1)+float3(.8,-.12,.55)*(_Time.y*_Drift))/_Size),rcp(_Size));

                // The ray of a pixel. The hull can pass close to the eye, its own points are not exact enough for that.
                #if UNITY_UV_STARTS_AT_TOP
                const float flip=-1;
                #else
                const float flip=1;
                #endif
                float2 lens=rcp(UNITY_MATRIX_P._m00_m11),size=_ScaledScreenParams.xy;
                float3x3 world=(float3x3)UNITY_MATRIX_I_V;
                o.first=float4(mul(world,float3((UNITY_MATRIX_P._m02-1)*lens.x,(UNITY_MATRIX_P._m12-flip)*lens.y,-1)),2*abs(lens.y)/size.y);
                o.right=float4(mul(world,float3(2*lens.x/size.x,0,0)),0);
                o.down=float4(mul(world,float3(0,2*flip*lens.y/size.y,0)),0);

                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                // The own lamp needs no shadows: what it does not reach, the eye beside it does not see.
                if(_Lanes>0 && !round && _Lamp.w<.5)
                {
                    int count=(int)(_FPParams0.z+_FPParams0.w);
                    if(count<=0 || count>MAX_VISIBLE_LIGHTS) count=MAX_VISIBLE_LIGHTS;
                    [loop] for(int n=0;n<count;n++)
                    {
                        float3 d=_AdditionalLightsPosition[n].xyz-lamp;
                        if(dot(d,d)<1e-4 && dot(_AdditionalLightsSpotDir[n].xyz,ahead)<-.999)
                        {
                            float4 shade=_AdditionalShadowParams[n];
                            float gone=saturate(dot(eye,eye)*_AdditionalShadowFadeParams.x+_AdditionalShadowFadeParams.y);
                            if(shade.x>0 && shade.z<.5 && shade.w>=0) { o.lamp.w=shade.w; o.axis.w=shade.x*_Lanes*(1-gone); }
                            break;
                        }
                    }
                }
                #endif
                // Shadows of needles want one more step, and a beam that stands further away covers less of the picture and may have more.
                float steps=floor(_Steps+(o.axis.w>0 ? 1 : 0)+2*saturate((length(eye)-_Cone.w)*.1));
                o.right.w=rcp(steps);
                o.down.w=steps;
                return o;
            }

            struct Ray
            {
                float3 mist,drift;          // the eye and the direction, in the measure of the mist
                float mid;                  // how far from the eye that place is
                float2 lean;                // the axis of the beam seen from there: across the ray, along the ray
                float drown,wide,window,grid;
                float4 shadeAt,shadeStep;   // the place and the direction in the shadow map
                float shade;
            };

            // What the lamp gives to a place on the ray, what the mist there turns towards the eye and what of that arrives.
            // The falloff with the distance is not in it. s: the place, 0 is where the ray passes the lamp. d: its distance from
            // the lamp. side: cosine and sine between the way of the light and the shortest way from the lamp to the ray. step: how
            // much of the ray this place stands for.
            float Glow(Ray r,float s,float d,float2 side,float step)
            {
                float away=r.mid+s;
                float c=dot(r.lean,side);
                float rim=saturate((c-_Cone.x)*_Cone.y);
                // Fades out at the end as the light on the ground does.
                float far=d*d*r.window;
                rim*=saturate(1-far*far);
                // The lens of a cheap flashlight, see PlayerFlashlight: a hot middle, a corona and a weak wide glow. The fog
                // scatters the middle outwards.
                float off=max(1-c,0)*_Cone.z,e=off*11,q=1+off*(4.7+e);
                float w=1+r.wide*d,w2=w*w,w4=w2*w2,b=w4+e*e;
                b*=b;
                // Fog throws light mostly forward: a beam towards the eye is much brighter than one that leaves. And mist right
                // before the eye has no shape, it would only be a grey veil over the picture.
                float turn=1+_Forward*side.y;
                float light=rim*rim*(.8*w4*w2*w*q+_Wide*b*(.34+.125*q))*(1+_Even*(d*.25-1))*away;
                light*=rcp(b*q*turn*turn*(away+_Near));
                // The size of the mist that fits to the step: a quick logarithm, read from the bits of the number.
                float size=asint(step*r.grid)*(1./8388608)-127;
                float mist=SAMPLE_TEXTURE3D_LOD(_Mist,sampler_TrilinearRepeat,r.mist+r.drift*away,size).r;
                light*=exp2((mist-.5)*_Patches-r.drown*(d+away));

                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                UNITY_BRANCH
                if(r.shade>0)
                {
                    // Two looks for every step. Needles would leave a grain otherwise.
                    float4 m=r.shadeAt+r.shadeStep*(s-step*.25),n=r.shadeAt+r.shadeStep*(s+step*.25);
                    float k=rcp(m.w*n.w);
                    m.xyz*=n.w*k;
                    n.xyz*=m.w*k;
                    float lit=SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture,sampler_LinearClampCompare,m.xyz);
                    lit+=SAMPLE_TEXTURE2D_SHADOW(_AdditionalLightsShadowmapTexture,sampler_LinearClampCompare,n.xyz);
                    light*=1+(lit*.5-1)*r.shade;
                }
                #endif
                return light;
            }

            half4 Shine(Cut i):SV_Target
            {
                float3 to=i.lamp.xyz,axis=i.axis.xyz;
                float3 along=i.first.xyz+i.right.xyz*i.at.x+i.down.xyz*i.at.y;
                float slant=dot(along,along),shrink=rsqrt(slant);
                along*=shrink;
                uint2 p=(uint2)i.at.xy;
                float scene=LinearEyeDepth(LoadSceneDepth(p),_ZBufferParams)*slant*shrink;

                Ray r;
                r.mid=dot(to,along);
                float3 across=along*r.mid-to;
                // The glass has a size, and far away it covers at least a pixel. This is also what keeps the middle finite.
                float off2=dot(across,across),pixel=r.mid*i.first.w,glass=max(_Glass.x,pixel);
                float miss2=off2+glass*glass,close=rsqrt(miss2),miss=miss2*close;
                r.lean=float2(dot(across,axis)*rsqrt(max(off2,1e-9)),dot(along,axis));
                r.drown=i.fog.y;
                r.wide=i.fog.z;
                r.window=i.fog.w*i.fog.w;
                r.grid=i.mist.w*8;
                r.mist=i.mist.xyz;
                r.drift=along*float3(1,2,1)*i.mist.w;
                r.shade=i.axis.w;
                r.shadeAt=r.shadeStep=0;
                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                UNITY_BRANCH
                if(r.shade>0)
                {
                    float4x4 map=_AdditionalLightsWorldToShadow[(int)i.lamp.w];
                    r.shadeAt=mul(map,float4(GetCameraPositionWS()+along*r.mid,1));
                    r.shadeStep=mul(map,float4(along,0));
                }
                #endif

                // Four pixels that lie together share the work: each starts a quarter of a step further, and they swap results below.
                float2 odd=float2(p&1);
                float grain=LOAD_TEXTURE2D(_Grain,(p>>1)&63).a+_Time.y*37.08,order=dot(odd,float2(.5,.75));
                float jitter=frac(grain+order);
                float sum=0,glow=0,halo=0,part=i.right.w,span;
                int steps=(int)(i.down.w+.5);
                float tint=max(_Lamp.r,max(_Lamp.g,_Lamp.b));

                UNITY_BRANCH
                if(_Lamp.w>.5)
                {
                    // From inside. The steps grow with the distance.
                    span=min(scene,_Cone.w)-_Start;
                    UNITY_BRANCH
                    if(span>0)
                    {
                        [loop] for(int n=0;n<steps;n++)
                        {
                            float u=(n+jitter)*part,s=_Start+span*u*u-r.mid;
                            float d2=miss2+s*s,inv=rsqrt(d2);
                            sum+=Glow(r,s,d2*inv,float2(miss,s)*inv,2*span*part*u)*u*inv*inv;
                        }
                        sum*=2*span*part*_Own;
                    }
                }
                else
                {
                    // Where the ray starts and ends, as the tangent of half the angle seen from the lamp: 0 where it passes, -1 and 1
                    // infinitely far. With this measure the loop needs no trigonometry.
                    float end=_Cone.w-miss2*.5*i.fog.w;
                    float2 ends=clamp(float2(.05,scene)-r.mid,-end,end);
                    ends*=rcp(miss+sqrt(miss2+ends*ends));
                    span=ends.y-ends.x;

                    UNITY_BRANCH
                    if(off2<.64 && _Glass.z<.5 && r.mid>.1)
                    {
                        // Light that has been thrown about more than once: a small glow around the glass, from all sides.
                        float seen=exp2(-r.drown*r.mid),near=1-off2*(1/.64);
                        halo=_Halo*.02*near*near*(.75-.5*dot(to,axis)*rsqrt(dot(to,to)))*max(span,0)*close*seen;
                        // The glass itself, a bright dot that shows from afar where somebody is.
                        float rim=saturate((-r.lean.y-_Cone.x)*_Cone.y);
                        if(r.mid<scene+.2) glow=rim*rim*exp(-off2*rcp(max(.0016,pixel*pixel*1.7)))*seen*saturate(r.mid-.1)*_Bulb*min(.2,rcp(max(tint,1e-3)));
                    }

                    // The steps lie evenly in this measure, x+x*x+x*x*x with these weights bends it.
                    float3 way=float3(1,0,0);
                    if(_Glass.z<.5)
                    {
                        // The two sides of the cone and its axis in the same measure.
                        float whole=dot(r.lean,r.lean),k=max(_Cone.x+r.lean.x,0);
                        float2 roots=sqrt(max(whole-float2(0,_Cone.x*_Cone.x),0));
                        float middle=max(roots.x+r.lean.x,1e-5),both=rcp(max(middle*k,1e-9));
                        float2 rims=(r.lean.y+float2(-roots.y,roots.y))*(middle*both);
                        if(k<=0) rims=0;
                        ends=float2(max(ends.x,rims.x),min(ends.y,rims.y));
                        span=ends.y-ends.x;
                        // The more the ray runs along the beam, the closer lie the steps where it comes near the axis.
                        float x=saturate((r.lean.y*k*both-ends.x)*rcp(max(span,1e-6)));
                        k=.35*r.lean.y*r.lean.y;
                        x=k*(6*x-3);
                        way=float3(1+x+k,-x-3*k,2*k);
                    }
                    way*=span;
                    float3 pace=way*float3(2,4,6)*part;
                    UNITY_BRANCH
                    if(span>0)
                    {
                        [loop] for(int n=0;n<steps;n++)
                        {
                            float x=(n+jitter)*part,w=ends.x+x*(way.x+x*(way.y+x*way.z)),ww=w*w,inv=rcp(max(1-ww*ww,1e-6));
                            float up=(1+ww)*inv,down=(1-ww)*inv;  // one over 1-ww and over 1+ww
                            float d=miss*(1+ww)*up,turn=(pace.x+x*(pace.y+x*pace.z))*down;
                            // The outermost places of the four pixels stand for a little more or less than the others.
                            float tip=min(n+jitter,steps-n-jitter);
                            sum+=Glow(r,2*miss*w*up,d,float2((1-ww)*down,2*w*down),turn*d*(1+ww)*up)*turn*(tip<.25 ? 4*tip+.5 : 1);
                        }
                        sum*=close;
                    }
                }

                // The swap. A neighbour whose ray ends at something else has nothing to say here.
                span=max(span,0);
                float2 side=1-2*odd;
                float there=ddx_fine(span)*side.x;
                sum+=abs(there)*4<min(span,span+there) ? ddx_fine(sum)*side.x*.5 : 0;
                there=ddy_fine(span)*side.y;
                sum+=abs(there)*4<min(span,span+there) ? ddy_fine(sum)*side.y*.5 : 0;

                float light=(sum+halo)*i.fog.x;
                float3 color=_Lamp.rgb*(light*_Limit*rcp(_Limit+tint*light)+glow);
                // The picture is kept in few bits. A little noise hides the bands of dark colours.
                color+=(frac(grain*3)-.5)*(color+unity_FogColor.rgb*saturate(tint*light*8))*(1./48);
                return half4(color,0);
            }
            ENDHLSL
        }
    }
}
