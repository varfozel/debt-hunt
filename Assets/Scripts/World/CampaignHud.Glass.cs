using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // The binoculars on the tower. While the eyes are at the glass there is nothing but the two openings and the signs in them.
    internal sealed partial class CampaignHud
    {
        Block glass;
        HudGlass tubes;
        bool peers;

        void BuildGlass()
        {
            glass=Make("Binoculars",root);
            tubes=Whole(glass.rect,"Tubes").gameObject.AddComponent<HudGlass>();
            tubes.raycastTarget=false;
            // The black between the two openings is the place for it, on every screen.
            Text(Box(glass.rect,"Words",lowerMiddle,0,HudLook.GlassWords,400,22),HudLook.LineSize,Of(HudLook.Light,.7f),TextAlignmentOptions.Capline,HudWords.Glass);
        }

        void Glass(bool dead,float dt)
        {
            peers=!dead && state.Peering;
            if(peers || glass.Shown>0) tubes.Fit(size,screen.scaleFactor,state.Clock.IsNight);
            glass.Step(peers ? 1 : 0,dt,HudLook.GlassIn,HudLook.GlassOut);
        }
    }

    // The black of the tubes and what lies on their glass. Built again only when the window or the hour is another one.
    internal sealed class HudGlass : Graphic
    {
        static readonly HudMesh mesh=new();
        Vector2 screen;
        float scale;
        bool dark;

        internal float Radius { get; private set; }
        internal float Apart { get; private set; }

        internal void Fit(Vector2 size,float factor,bool night)
        {
            if(size==screen && factor==scale && night==dark) return;
            screen=size;
            scale=factor;
            dark=night;
            // Both openings are seen as a whole, whether the window is wide or narrow.
            Radius=Mathf.Min(size.y,size.x/(1+HudLook.GlassApart))*.5f*HudLook.GlassTall;
            Apart=Radius*HudLook.GlassApart;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper to)
        {
            to.Clear();
            if(Radius<=0 || scale<=0) return;
            float mil=screen.y*.5f*.001f/Mathf.Tan(HudLook.GlassView*.5f*Mathf.Deg2Rad);
            HudShapes.Glass(mesh,screen.x*.5f,screen.y*.5f,Radius,Apart,mil,1/scale,dark);
            var c=mesh.corners;
            for(int i=0;i<c.Count;i+=4)
            {
                float tone=c[i+2];
                to.AddVert(new Vector3(c[i],c[i+1]),new Color(HudLook.Light[0]*tone,HudLook.Light[1]*tone,HudLook.Light[2]*tone,c[i+3]),Vector4.zero);
            }
            var f=mesh.faces;
            for(int i=0;i<f.Count;i+=3) to.AddTriangle(f[i],f[i+1],f[i+2]);
        }
    }
}
