using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The bunk in the cabin. His eyes fall shut: half of the way while others are still up, to a slit when the hours run.
    // The clock is what one looks at then, so it grows, and everything that only rests goes out.
    internal sealed partial class CampaignHud
    {
        Block lids,bed;
        HudLids skin;
        TextMeshProUGUI others;
        bool lies,stirred;
        int down=-1,crew=-1,laidDay;
        bool laidNight;
        float nextBed,shut,shutFrom,shutTo,shutAge=9,shutTime=1,othersShown,spoken=-9;

        void BuildLids()
        {
            lids=Make("Eyelids",root);
            skin=Whole(lids.rect,"Lids").gameObject.AddComponent<HudLids>();
            skin.raycastTarget=false;
            bed=Make("Bunk",root);
            Text(Box(bed.rect,"Key",lowerMiddle,0,HudLook.GlassWords,400,22),HudLook.LineSize,Of(HudLook.Light,.7f),
                TextAlignmentOptions.Capline,HudWords.Bunk);
            others=Text(Box(bed.rect,"Others",lowerMiddle,0,HudLook.BedWords,600,22),HudLook.LineSize,Of(HudLook.Light,.92f),
                TextAlignmentOptions.Capline);
            others.canvasRenderer.SetAlpha(0);
        }

        void Bunk(bool dead,float dt)
        {
            // The answer builds its key anew each time, so it is asked for when something in the state has changed, and now and then
            // for those who join and leave.
            if(stirred || Time.time>=nextBed)
            {
                stirred=false;
                nextBed=Time.time+.5f;
                bool now=state.Lies(player);
                if(now && !lies)
                {
                    laidDay=state.Clock.CurrentDay;
                    laidNight=state.Clock.IsNight;
                }
                else if(lies && !now) WakeAll(HudLook.WakeShort);
                lies=now;
                if(lies) Count();
            }
            lies&=!dead;
            bool dozes=lies && state.Dozing;
            float goal=dozes ? 2 : lies ? 1 : 0;
            if(goal!=shutTo)
            {
                shutFrom=shut;
                shutTo=goal;
                shutAge=0;
                shutTime=goal<=0 ? HudLook.LidRise : goal>1 ? HudLook.LidDoze : HudLook.LidLie;
            }
            // Something got him up, and a message says what: his eyes fly open. Dawn and dusk need not startle him.
            bool hour=state.Clock.CurrentDay!=laidDay || state.Clock.IsNight!=laidNight;
            if(goal<=0 && shut>0 && !hour && Time.time-spoken<.4f) shutTime=HudLook.LidStart;
            shutAge+=dt;
            shut=Mathf.Lerp(shutFrom,shutTo,Ease(shutAge/shutTime));
            lids.Set(shut>0 ? 1 : 0);
            if(shut>0)
            {
                float breath=1+HudLook.LidSway*Mathf.Sin(Time.time*HudLook.LidBreath)*Mathf.Clamp01(shut-1);
                skin.Fit(size,HudShapes.Gap(shut)*breath,state.Clock.IsNight);
            }
            float grown=1+(HudLook.BedClock-1)*Mathf.Clamp01(shut);
            if(sun.block.rect.localScale.x!=grown) sun.block.rect.localScale=new Vector3(grown,grown,1);
            if(lies) sun.block.Wake(.3f);
            othersShown=Mathf.MoveTowards(othersShown,lies && !dozes && crew>1 ? 1 : 0,dt*3);
            Dim(others,othersShown);
            bed.Step(lies ? 1 : 0,dt,.4f,HudLook.LidRise);
        }

        void Count()
        {
            int lying=0,alive=0;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                alive++;
                if(state.Lies(p)) lying++;
            }
            if(lying==down && alive==crew) return;
            down=lying;
            crew=alive;
            others.SetText(CampaignWords.T(HudWords.Others),down,crew);
        }
    }

    // Two soft arcs over everything he sees. Built again only while they move.
    internal sealed class HudLids : Graphic
    {
        static readonly HudMesh mesh=new();
        Vector2 screen;
        float gap=-1;
        bool dark;

        internal void Fit(Vector2 size,float apart,bool night)
        {
            if(size==screen && night==dark && Mathf.Abs(apart-gap)<.0003f) return;
            screen=size;
            gap=apart;
            dark=night;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper to)
        {
            to.Clear();
            if(gap<0) return;
            HudShapes.Lids(mesh,screen.x*.5f,screen.y*.5f,gap);
            Color black=CampaignHud.Of(HudLook.Shadow),day=CampaignHud.Of(HudLook.LidSkin);
            var c=mesh.corners;
            for(int i=0;i<c.Count;i+=4)
            {
                var tone=dark ? black : Color.Lerp(black,day,c[i+2]);
                tone.a=c[i+3];
                to.AddVert(new Vector3(c[i],c[i+1]),tone,Vector4.zero);
            }
            var f=mesh.faces;
            for(int i=0;i<f.Count;i+=3) to.AddTriangle(f[i],f[i+1],f[i+2]);
        }
    }
}
