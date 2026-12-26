using System;
using DebtHunt.Art;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;

namespace DebtHunt.World
{
    // The terms of the next campaign: what its owner signs before it begins, and what that has earned him so far.
    // Whoever has never won does not see any of it.
    public sealed partial class CampaignLobby
    {
        const int FirstClause=70;           // ids of the controls, eight of them
        string signTrust;
        int signedFor=-1;

        // How much room it took.
        float Terms(Rect a,Slip saved)
        {
            if(!CampaignProfile.MaySign && (saved==null || saved.clauses==Clause.None)) return 0;
            bool open=saved==null;
            var now=open ? CampaignProfile.Signed : saved.clauses;
            if(signedFor!=CampaignProfile.Trust || signTrust==null)
            {
                signedFor=CampaignProfile.Trust;
                signTrust=$"Trust {signedFor}. {CampaignRules.NextTrust(signedFor)}";
            }
            float y=a.y;
            Write(new Rect(a.x,y,a.width,44),open ? "Harder terms" : "You signed",Face.Strong,26,Pale);
            int points=CampaignRules.Points(now);
            string worth=points==0 ? "None signed" : open ? $"{points} trust if you get out" : $"Worth {points} trust";
            Write(new Rect(a.x,y+4,a.width,36),worth,Face.Text,19,points>0 ? Amber : Muted,TextAnchor.MiddleRight);
            y+=52;
            const float tall=42,step=48,gap=10;
            float wide=(a.width-gap)*.5f,best=0;
            var shown=Clause.None;
            for(int i=0;i<CampaignRules.Clauses.Length;i++)
            {
                var one=CampaignRules.Clauses[i];
                bool mine=now.Has(one);
                var r=new Rect(a.x+(i%2)*(wide+gap),y+i/2*step,wide,tall);
                if(Press(FirstClause+i,r,out float lit,open))
                {
                    CampaignProfile.Signed=now^=one;
                    Cue("ui_click");
                }
                if(lit>best) { best=lit; shown=one; }
                if(Event.current.type!=EventType.Repaint) continue;
                Round(r,10,mine ? Fade(Amber,.16f+.06f*lit) : Color.Lerp(Fade(Slate,open ? .75f : .3f),Fade(Pale,.16f),lit));
                Outline(r,10,mine ? Amber : Fade(Pale,.1f+.2f*lit),mine ? 2 : 1);
                var ink=mine ? Amber : open ? Pale : Fade(Muted,.6f);
                Sign(Of(one),new Rect(r.x+12,r.y+9,24,24),ink);
                string title=CampaignRules.Title(one);
                float room=r.width-46-40;
                Write(new Rect(r.x+46,r.y,room,tall),title,Face.Text,Fits(title,20,room),ink,TextAnchor.MiddleLeft);
                Write(new Rect(r.xMax-44,r.y,30,tall),marks[CampaignRules.Points(one)],Face.Strong,19,mine ? Amber : Muted,TextAnchor.MiddleRight);
                if(Reached(FirstClause+i)) Outline(new Rect(r.x-4,r.y-4,r.width+8,r.height+8),14,Amber,2);
            }
            y+=4*step+4;
            string note=shown!=Clause.None ? CampaignRules.Note(shown) : signTrust;
            Write(new Rect(a.x,y,a.width,28),note,Face.Text,Fits(note,18,a.width),shown!=Clause.None ? Pale : Muted,TextAnchor.MiddleLeft);
            return y+28+26-a.y;
        }
        static readonly string[] marks={"0","1","2","3"};
    }
}
