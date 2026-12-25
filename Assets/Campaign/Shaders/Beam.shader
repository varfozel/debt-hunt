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
        _Steps("Steps of a pixel, four pixels share theirs",Range(2,24))=4
        _Lanes("Shadows cut the beam, 0 is off",Range(0,1))=1
        [HideInInspector] _Lamp("Colour of the light, own hand",Vector)=(0,0,0,0)
        [HideInInspector] _Cone("Cosine of the rim, softness, rim scale, range",Vector)=(.8,8,5,38)
        [HideInInspector] _Glass("Size, half angle, shines all around",Vector)=(.1,.6458,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" "PreviewType"="Plane" }
        Pass
        {
            Name "Beam"
            Tags { "LightMode"="UniversalForward" }
            // The far side of the hull, once per pixel, from inside too. The scene cuts the ray, not the hull.
            Blend One One, Zero One
            ZWrite Off
            ZTest Always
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
                nointerpolation float4 lamp:TEXCOORD0;  // from the eye to the lamp, slice of the shadow atlas or -1
                nointerpolation float4 axis:TEXCOORD1;  // where it points, how much of the shadow counts
                nointerpolation float4 fog:TEXCOORD2;   // strength, how fast light drowns, how fast the middle widens, scale of the mist
            };

            static const float Rings=6,Sides=20;

            Cut Place(Corner v)
            {
                Cut o;
                float4x4 body=GetObjectToWorldMatrix();
                float3 lamp=body._m03_m13_m23;
                float3 right=normalize(body._m00_m10_m20),up=normalize(body._m01_m11_m21),ahead=normalize(body._m02_m12_m22);
                float angle,reach=_Cone.w*1.04;
                if(_Glass.z>.5) angle=PI*v.at.z;
                else
                {
                    // The flat sides must not cut into the round cone. The last ring is a point behind the lamp.
                    angle=(_Glass.y+.03)*min(1,v.at.z*Rings/(Rings-1));
                    if(v.at.z>.99) { angle=PI; reach=1.6; }
                }
                float turn,run;
                sincos(angle,turn,run);
                o.at=TransformWorldToHClip(lamp+(ahead*run+(right*v.at.x+up*v.at.y)*(turn*rcp(cos(PI/Sides))))*reach);
                // Nothing but the plane of the eye clips the hull, neither the near nor the far one. The depth is never tested.
                o.at.z=o.at.w-.01;

                float density=unity_FogParams.x*.8325546;
                o.lamp=float4(lamp-GetCameraPositionWS(),-1);
                o.axis=float4(ahead,0);
                o.fog=float4(density*smoothstep(_Clear,_Clear*3,density),_Drown*density*1.4427,_Spread*density+_Blur*_Lamp.w,rcp(_Size));

                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                // The own lamp needs no shadows: what it does not reach, the eye beside it does not see.
                if(_Lanes>0 && _Glass.z<.5 && _Lamp.w<.5)
                {
                    int count=(int)(_FPParams0.z+_FPParams0.w);
                    if(count<=0 || count>MAX_VISIBLE_LIGHTS) count=MAX_VISIBLE_LIGHTS;
                    [loop] for(int n=0;n<count;n++)
                    {
                        float3 d=_AdditionalLightsPosition[n].xyz-lamp;
                        if(dot(d,d)<1e-4 && dot(_AdditionalLightsSpotDir[n].xyz,ahead)<-.999)
                        {
                            float4 shade=_AdditionalShadowParams[n];
                            float gone=saturate(dot(o.lamp.xyz,o.lamp.xyz)*_AdditionalShadowFadeParams.x+_AdditionalShadowFadeParams.y);
                            if(shade.x>0 && shade.z<.5 && shade.w>=0) { o.lamp.w=shade.w; o.axis.w=shade.x*_Lanes*(1-gone); }
                            break;
                        }
                    }
                }
                #endif
                return o;
            }

            struct Ray
            {
                float3 mist,drift;          // the place where it passes the lamp and its direction, in the measure of the mist
                float mid;                  // how far from the eye that place is
                float2 lean;                // the axis of the beam seen from there: across the ray, along the ray
                float drown,wide,window,blur;
                float4 shadeAt,shadeStep;   // the place and the direction in the shadow map
                float shade;
            };

            // What the lamp gives to a place on the ray, what the mist there turns towards the eye and what of that arrives.
            // The falloff with the distance is not in it. s: the place, 0 is where the ray passes the lamp. d: its distance from
            // the lamp. side: cosine and sine between the way of the light and the shortest way from the lamp to the ray. step: how
            // much of the ray this place stands for. dice: chooses between two sizes of the mist, so that no line is seen between them.
            float Glow(Ray r,float s,float d,float2 side,float step,float dice)
            {
                float away=max(r.mid+s,0);
                float c=dot(r.lean,side);
                float rim=saturate((c-_Cone.x)*_Cone.y);
                // Fades out at the range as the light on the ground does.
                float far=d*d*r.window;
                far=saturate(1-far*far);
                rim*=far;
                // The lens of a cheap flashlight, see PlayerFlashlight: a hot middle, a corona and a weak wide glow. The fog
                // scatters the middle outwards.
                float off=max(1-c,0)*_Cone.z,e=off*11,q=1+off*(4.7+e);
                float w=1+r.wide*d,w2=w*w,w4=w2*w2,b=w4+e*e;
                b*=b;
                // Fog throws light mostly forward: a beam towards the eye is much brighter than one that leaves. And mist right
                // before the eye has no shape, it would only be a grey veil over the picture.
                float turn=1+_Forward*side.y;
                float light=rim*rim*(.8*w4*w2*w*q+_Wide*b*(.34+.125*q))*(1+_Even*(d*.25-1))*away;
                light*=(1-_Forward*_Forward)*rcp(b*q*turn*turn*(away+_Near));
                float mist=SAMPLE_TEXTURE3D_LOD(_Mist,sampler_LinearRepeat,r.mist+r.drift*s,floor(r.blur+dice)).r;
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
                    light*=lerp(1,lit*.5,r.shade);
                }
                #endif
                return light;
            }

            half4 Shine(Cut i):SV_Target
            {
                float3 to=i.lamp.xyz,axis=i.axis.xyz;
                // The ray of the pixel itself. The hull can pass close to the eye, its own points are not exact enough there.
                float2 spot=i.at.xy/_ScaledScreenParams.xy*2-1;
                #if UNITY_UV_STARTS_AT_TOP
                spot.y=-spot.y;
                #endif
                float3 along=float3((spot+UNITY_MATRIX_P._m02_m12)/UNITY_MATRIX_P._m00_m11,-1);
                float slant=length(along);
                along=mul((float3x3)UNITY_MATRIX_I_V,along)/slant;
                float scene=LinearEyeDepth(SampleSceneDepth(GetNormalizedScreenSpaceUV(i.at)),_ZBufferParams)*slant;

                Ray r;
                r.mid=dot(to,along);
                float3 across=along*r.mid-to;
                float off2=dot(across,across);
                across*=rsqrt(max(off2,1e-9));
                // The glass has a size, and far away it covers at least a pixel. This is also what keeps the middle finite.
                float pixel=2*abs(r.mid)*rcp(abs(UNITY_MATRIX_P._m11)*_ScaledScreenParams.y);
                float glass=max(_Glass.x,pixel);
                float miss2=off2+glass*glass,miss=sqrt(miss2);
                r.lean=float2(dot(across,axis),dot(along,axis));
                r.drown=i.fog.y;
                r.wide=i.fog.z;
                r.window=rcp(_Cone.w*_Cone.w);
                float3 from=GetCameraPositionWS()+along*r.mid;
                // Wisps lie flat.
                float3 scale=float3(1,2,1)*i.fog.w;
                r.mist=from*scale+float3(.8,-.12,.55)*(_Time.y*_Drift*i.fog.w);
                r.drift=along*scale;
                r.shade=i.axis.w;
                r.shadeAt=r.shadeStep=0;
                #if defined(ADDITIONAL_LIGHT_CALCULATE_SHADOWS)
                UNITY_BRANCH
                if(r.shade>0)
                {
                    float4x4 map=_AdditionalLightsWorldToShadow[(int)i.lamp.w];
                    r.shadeAt=mul(map,float4(from,1));
                    r.shadeStep=mul(map,float4(along,0));
                }
                #endif

                // Four pixels that lie together share the work: each starts a quarter of a step further, and they swap results below.
                uint2 p=(uint2)i.at.xy;
                float grain=LOAD_TEXTURE2D(_Grain,(p>>1)&63).a+_Time.y*37.08;
                float order=((p.x^p.y)&1)*.5+(p.y&1)*.25,jitter=frac(grain+order),dice=grain*5+order;

                // Where the ray starts and ends, as the tangent of half the angle seen from the lamp: 0 where it passes, -1 and 1
                // infinitely far. With this measure the loop needs no trigonometry.
                float2 ends=float2(.05-r.mid,scene-r.mid);
                ends*=rcp(miss+sqrt(miss2+ends*ends));

                float sum=0;
                int steps=(int)_Steps;
                float part=rcp(steps);
                UNITY_BRANCH
                if(_Lamp.w>.5)
                {
                    // From inside. The steps grow with the distance.
                    float span=min(scene,_Cone.w)-_Start;
                    r.blur=max(log2(max(span,1e-3)*part*i.fog.w*32)-2,0);
                    UNITY_BRANCH
                    if(span>0)
                    {
                        [loop] for(int n=0;n<steps;n++)
                        {
                            float u=(n+jitter)*part,s=_Start+span*u*u-r.mid;
                            float d2=miss2+s*s,inv=rsqrt(d2);
                            sum+=Glow(r,s,d2*inv,float2(miss,s)*inv,0,frac(dice+n*.4375))*u*inv*inv;
                        }
                        sum*=2*span*part*_Own;
                    }
                }
                else
                {
                    float far=sqrt(max(_Cone.w*_Cone.w-miss2,0))*rcp(miss+_Cone.w);
                    float lo=max(ends.x,-far),hi=min(ends.y,far),core=0,left=1,right=1,even=1;
                    if(_Glass.z<.5)
                    {
                        // The two sides of the cone and its axis in the same measure.
                        float root=dot(r.lean,r.lean),k=_Cone.x+r.lean.x;
                        core=r.lean.y*rcp(max(sqrt(root)+r.lean.x,1e-6));
                        root=sqrt(max(root-_Cone.x*_Cone.x,0));
                        k=k>0 ? rcp(max(k,1e-6)) : 0;
                        lo=max(lo,(r.lean.y-root)*k);
                        hi=min(hi,(r.lean.y+root)*k);
                        left=max(core-(r.lean.y-root)*k,1e-6);
                        right=max((r.lean.y+root)*k-core,1e-6);
                        even=.3;    // more steps near the axis, where the light is
                    }
                    UNITY_BRANCH
                    if(hi>lo)
                    {
                        // A place y between the axis and a side stands for y*(even+(1-even)*|y|) of the way.
                        float2 ways=float2(lo,hi)-core,y=ways*rcp(ways<0 ? left : right),bend=max(1-even,1e-3);
                        y=sign(y)*(sqrt(even*even+4*bend*abs(y))-even)/(2*bend);
                        y.y=(y.y-y.x)*part;
                        float2 path=2*miss*float2(lo,hi)*rcp(1-float2(lo,hi)*float2(lo,hi));
                        r.blur=max(log2((path.y-path.x)*part*i.fog.w*32)-2,0);
                        [loop] for(int n=0;n<steps;n++)
                        {
                            float x=y.x+y.y*(n+jitter),side=x<0 ? left : right,k=(1-even)*abs(x);
                            float w=core+x*(even+k)*side,ww=w*w,inv=rcp(max(1-ww*ww,1e-6));
                            float up=(1+ww)*inv,down=(1-ww)*inv;  // one over 1-ww and over 1+ww
                            float d=miss*(1+ww)*up,turn=2*(even+2*k)*side*y.y*down;
                            sum+=Glow(r,2*miss*w*up,d,float2((1-ww)*down,2*w*down),turn*d*(1+ww)*up,frac(dice+n*.4375))*turn;
                        }
                        sum/=miss;
                    }
                }
                float light=sum*i.fog.x*_Gain*.25;

                // The swap. A neighbour on the other side of an edge has nothing to say here.
                float edge=min(scene,r.mid+_Cone.w);
                float2 side=1-2*float2(p&1);
                float there=edge+ddx_fine(edge)*side.x;
                float trust=saturate(1.5-abs(there-edge)*4/min(there,edge));
                light=(light+trust*(light+ddx_fine(light)*side.x))/(1+trust);
                there=edge+ddy_fine(edge)*side.y;
                trust=saturate(1.5-abs(there-edge)*4/min(there,edge));
                light=(light+trust*(light+ddy_fine(light)*side.y))/(1+trust);

                float glow=0;
                UNITY_BRANCH
                if(off2<.64 && _Lamp.w+_Glass.z<.5 && r.mid>.1)
                {
                    // Light that has been thrown about more than once: a small glow around the glass, from all sides.
                    float seen=exp2(-r.drown*r.mid),near=1-off2*(1/.64);
                    float front=.5-.5*dot(to,axis)*rsqrt(max(dot(to,to),1e-6));
                    light+=_Halo*.02*i.fog.x*near*near*(.25+front)*max(ends.y-ends.x,0)*rcp(miss)*seen;
                    // The glass itself, a bright dot that shows from afar where somebody is.
                    float rim=saturate((-dot(along,axis)-_Cone.x)*_Cone.y);
                    if(r.mid<scene+.2) glow=rim*rim*exp(-off2*rcp(max(.0016,pixel*pixel*1.7)))*seen*saturate(r.mid-.1)*_Bulb;
                }
                float tint=max(_Lamp.r,max(_Lamp.g,_Lamp.b)),most=tint*light;
                float3 color=_Lamp.rgb*(light*rcp(1+most/_Limit)+glow*saturate(tint*.2)*rcp(max(tint,1e-3)));

                // The picture is kept in few bits. A little noise hides the bands of dark colours.
                color+=(frac(grain*3)-.5)*(color+unity_FogColor.rgb*saturate(most*8))*(1./48);
                return half4(max(color,0),0);
            }
            ENDHLSL
        }
    }
}
