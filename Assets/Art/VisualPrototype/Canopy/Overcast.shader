Shader "DebtHunt/Overcast"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "RenderPipeline"="UniversalPipeline" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // CampaignWeather writes these every frame. While they are empty the sky is the fixed grey noon of the prototype.
            float4 _DhZenith;    // w 1 when the campaign drives the sky
            float4 _DhHorizon;   // w how high the haze of the fog climbs
            float4 _DhCloud;     // lit side, w share of the sky they cover
            float4 _DhShade;     // side away from the light, w how far the wind has moved them
            float4 _DhGlow;      // light around the sun, w how tight it is
            float4 _DhSunDir;    // towards the sun, also when it is under the horizon
            float4 _DhBand;      // burning strip where the sun went down, w its height
            float4 _DhMoonDir;   // towards the moon, w its radius in radians
            float4 _DhMoon;      // colour, w lit share from new moon 0 to full moon 1
            float4 _DhStars;     // x brightness, y seconds for the twinkle
            float4 _DhFlash;     // xyz direction of the lightning, w its brightness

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
            // Every octave is turned against the one before. In one direction their lattices add up to streaks like combed hair.
            // Two octaves are folded: folded noise has round lumps with narrow gaps, which is how a layer of cloud breaks up.
            float Billow(float2 p)
            {
                const float2x2 turn=float2x2(.8,.6,-.6,.8);
                float sum=valueNoise(p)*.44;
                p=mul(turn,p)*2.03+3.1; sum+=(.18+abs(valueNoise(p)*2-1)*.95)*.27;
                p=mul(turn,p)*2.11+7.7; sum+=(.18+abs(valueNoise(p)*2-1)*.95)*.16;
                p=mul(turn,p)*2.05+1.3; sum+=valueNoise(p)*.09;
                p=mul(turn,p)*2.09;     return sum+valueNoise(p)*.04;
            }

            half4 Prototype(float3 d)
            {
                float2 uv=d.xz*float2(1.9,3.7)/max(.1,d.y+.13);
                float clouds=valueNoise(uv)*.56+valueNoise(uv*2.1)*.28+valueNoise(uv*4.6)*.12+valueNoise(uv*9.8)*.04;
                float halo=pow(saturate(dot(d,normalize(float3(-.60,.53,.60)))),8);
                float3 base=lerp(float3(.135,.227,.301),float3(.045,.117,.19),saturate(d.y));
                float3 color=lerp(base,float3(.39,.435,.46),smoothstep(.36,.78,clouds));
                color+=float3(1.2,.78,.41)*halo*(1-clouds*.64);
                return half4(lerp(unity_FogColor.rgb,color,smoothstep(-.03,.42,d.y)),1);
            }

            half4 Frag(Sky input):SV_Target
            {
                float3 d=normalize(input.ray);
                if(_DhZenith.w<.5) return Prototype(d);
                float y=saturate(d.y);
                float3 color=lerp(_DhHorizon.rgb,_DhZenith.rgb,pow(y,.55));

                // The strip of colour hugs the horizon on the side of the sun.
                float towards=dot(normalize(d.xz+1e-4),normalize(_DhSunDir.xz+1e-4))*.5+.5;
                color+=_DhBand.rgb*exp(-y/max(_DhBand.w,.01))*towards*towards*towards;
                float sun=saturate(dot(d,_DhSunDir.xyz));

                // Clouds are lit from the side of the light: compare the thickness here with the thickness a step closer to it.
                // Clouds are as high as they are wide. A flat ceiling (a small number here) would draw them out into threads above the forest.
                float2 uv=d.xz*float2(2.5,2.9)/(y+.46)+_DhShade.w*float2(1,.35);
                float3 light=_DhMoonDir.w>0 ? _DhMoonDir.xyz : _DhSunDir.xyz;
                float thick=Billow(uv),near=Billow(uv+light.xz*.17);
                float edge=1-_DhCloud.w;
                float cover=smoothstep(edge-.16,edge+.2,thick);
                float relief=saturate(.5+(thick-near)*3.2);
                float glow=pow(sun,_DhGlow.w);

                float moonAngle=acos(clamp(dot(d,_DhMoonDir.xyz),-1,1)),size=max(_DhMoonDir.w,1e-4);
                float halo=_DhMoonDir.w>0 ? exp(-moonAngle*9)*.35+exp(-moonAngle*34)*.6 : 0;

                // Few bright stars and thousands at the edge of sight. One is never narrower than a pixel, it turns
                // dimmer instead, so nothing glitters when the head moves. Thin cloud and the haze of the horizon hide them.
                float clear=(1-smoothstep(.06,.25,cover))*smoothstep(.17,.36,d.y);
                if(_DhMoonDir.w>0) clear*=1-exp(-moonAngle*3.5);
                if(_DhStars.x*clear>.004)
                {
                    float2 s=d.xz/(1+d.y)*46,c=floor(s);
                    float2 at=float2(hash21(c+17.3),hash21(c+41.9))*.7+.15;
                    float rare=hash21(c+5.1),bright=.0165*pow(max(rare,.0006),-.72);
                    float r=length(frac(s)-at)*(1+d.y)/46,wide=max(.0006,length(fwidth(d))*.36);
                    float twinkle=.8+.2*sin(_DhStars.y*(1.5+frac(rare*37)*4)+rare*900);
                    color+=lerp(float3(.72,.84,1),float3(1,.87,.70),pow(hash21(c+77),2))*bright*exp(-r*r/(2*wide*wide))*(3.6e-7/(wide*wide)*1.6)*twinkle*_DhStars.x*clear;
                }
                if(_DhMoonDir.w>0 && moonAngle<size*1.02)
                {
                    float3 side=normalize(cross(_DhMoonDir.xyz,float3(0,1,0))),over=cross(side,_DhMoonDir.xyz);
                    float2 q=float2(dot(d,side),dot(d,over))/sin(size);
                    float z=sqrt(saturate(1-dot(q,q)));
                    float seas=smoothstep(.42,.62,valueNoise(q*2.3+9.2)*.62+valueNoise(q*5.1+2.7)*.26+valueNoise(q*12+4)*.12);
                    float rays=valueNoise(q*21)*.1;
                    float phase=_DhMoon.w*2-1;
                    float lit=smoothstep(-.06,.16,q.x*sqrt(saturate(1-phase*phase))+z*phase);
                    float disc=saturate((1-length(q))*size*900);
                    float3 face=_DhMoon.rgb*(1.05-.42*seas+rays)*(.55+.45*sqrt(z))*(lit*.985+.015);
                    color=lerp(color,face,disc*(1-cover*.86));
                }
                float3 cloud=lerp(_DhShade.rgb,_DhCloud.rgb,relief);
                cloud+=_DhGlow.rgb*glow*(1.15-thick)+_DhBand.rgb*exp(-y*3.2)*towards*towards*.55*(1-relief*.4);
                cloud+=_DhMoon.rgb*halo*(1.25-thick)*.32;
                color+=_DhGlow.rgb*glow*.8+_DhMoon.rgb*halo*.10;
                color=lerp(color,cloud,cover*.94);
                color+=_DhFlash.w*float3(.72,.8,1)*(.18+.9*pow(saturate(dot(d,_DhFlash.xyz)*.5+.5),5))*(.35+cover*thick);

                // The same fog that hides the far trees lies in front of the sky, thin overhead and thick along the ground.
                float haze=saturate(1-exp(-_DhHorizon.w/(max(d.y,0)+.045)));
                return half4(lerp(color,unity_FogColor.rgb,max(haze,saturate(1-d.y*40)*step(d.y,.025))),1);
            }
            ENDHLSL
        }
    }
}
