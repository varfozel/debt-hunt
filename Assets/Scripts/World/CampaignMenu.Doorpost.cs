using DebtHunt.Art;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;

namespace DebtHunt.World
{
    // The board beside the door, large enough to read.
    public sealed partial class CampaignMenu
    {
        internal static Page TestPage => active ? active.page : Page.None;

        void Doorpost()
        {
            Dim(.7f);
            var lines=state.Carved.Split('\n');
            const float wide=900,step=56;
            float tall=150+lines.Length*step;
            var r=new Rect((W-wide)*.5f,(H-tall)*.5f-30,wide,tall);
            Round(r,8,new Color(.23f,.17f,.115f,.98f));
            Outline(r,8,new Color(.1f,.07f,.05f,1),3);
            Write(new Rect(r.x+60,r.y+30,wide-120,50),"Cut into the wood",Face.Strong,28,Pale);
            float y=r.y+100;
            foreach(string line in lines)
            {
                Write(new Rect(r.x+60,y,wide-120,step),line,Face.Hand,Fits(line,25,wide-120),Pale,TextAnchor.MiddleLeft);
                y+=step;
            }
            Hint(r.xMax-Wide("Close",Face.Text,19)-56,Mathf.Min(H-46,r.yMax+48),"E","Close");
        }
    }
}
