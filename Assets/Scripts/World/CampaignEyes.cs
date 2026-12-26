using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The eyes of somebody. They jump from one point to the next, hold it while the head moves on, and are there before the head is.
    // The lids close now and then, and stay closed while he sleeps. Runs when the head has its place in this frame.
    internal sealed class CampaignEyes
    {
        const float Wide=25,High=11;    // So far an eye turns in its hole, degrees.
        const float Jump=520;           // Degrees a second.
        const float Close=.07f,Open=.25f;

        readonly Transform head,left,right;
        readonly Quaternion face,leftIn,rightIn;    // the face in the axes of the head, an eye in the axes of the face
        readonly List<(SkinnedMeshRenderer skin,int shape)> lids=new();
        Quaternion before;
        Vector2 off,at,ahead;                       // degrees to the right and up
        float rest,wink=9,next=2,shut;
        int frame=-9;
        uint seed;

        internal bool Whole => head && left && right;

        // Made while he stands and looks straight ahead, and that is there.
        internal CampaignEyes(Transform head,Transform left,Transform right,Quaternion there,Transform figure,int person)
        {
            this.head=head;
            this.left=left;
            this.right=right;
            seed=(uint)(person*7919+17);
            if(!Whole) return;
            face=Quaternion.Inverse(head.rotation)*there;
            leftIn=Quaternion.Inverse(there)*left.rotation;
            rightIn=Quaternion.Inverse(there)*right.rotation;
            foreach(var skin in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int shape=skin.sharedMesh ? skin.sharedMesh.GetBlendShapeIndex("Blink") : -1;
                if(shape>=0) lids.Add((skin,shape));
            }
        }

        float Roll()
        {
            seed=seed*1664525+1013904223;
            return (seed>>9)/8388608f;
        }

        // Straight ahead of the face, for whoever asks what is in front of him.
        internal Vector3 Ahead => head.rotation*face*Vector3.forward;
        internal Vector3 Middle => (left.position+right.position)*.5f;

        // what: the point that he looks at, if there is one. sleeps: from 0 to 1.
        internal void Look(Vector3? what,float sleeps,float dt)
        {
            if(dt<=0) return;
            var now=head.rotation*face;
            if(Time.frameCount>frame+1) { before=now; ahead=Vector2.zero; }
            frame=Time.frameCount;
            // He turns his head because he wants to see something over there. The eyes know that first.
            var way=Quaternion.Inverse(before)*(now*Vector3.forward);
            before=now;
            ahead=Vector2.Lerp(ahead,Vector2.ClampMagnitude(new Vector2(way.x,way.y)*(Mathf.Rad2Deg*.06f/dt),16),1-Mathf.Exp(-dt/.05f));

            Vector2 to=default;
            float cross=0;
            bool sees=false;
            if(what is {} point)
            {
                var d=Quaternion.Inverse(now)*(point-Middle);
                float far=Mathf.Max(.3f,d.magnitude);
                to=new Vector2(Mathf.Atan2(d.x,d.z),Mathf.Asin(Mathf.Clamp(d.y/far,-1,1)))*Mathf.Rad2Deg;
                sees=Mathf.Abs(to.x)<Wide*1.4f && Mathf.Abs(to.y)<High*2.2f;
                cross=sees ? Mathf.Min(6,1.8f/far) : 0;
            }
            if((rest-=dt)<=0)
            {
                // From one eye to the other and to the mouth, and now and then past him.
                bool away=sees && Roll()<.13f;
                rest=!sees ? .4f+2.6f*Roll() : away ? .3f+.5f*Roll() : .25f+1.6f*Roll()*Roll();
                off=!sees ? new Vector2((Roll()-.5f)*26,(Roll()-.62f)*11) : away ? new Vector2((Roll()-.5f)*34,-2-6*Roll()) :
                    new Vector2((Roll()-.5f)*4.4f,(Roll()-.6f)*3.4f);
            }
            var goal=off+ahead;
            if(sees) goal+=to;
            float over=Mathf.Sqrt(goal.x*goal.x/(Wide*Wide)+goal.y*goal.y/(High*High));
            if(over>1) goal/=over;
            bool jumps=(goal-at).sqrMagnitude>15*15;
            at=Vector2.MoveTowards(at,goal,Jump*dt);
            left.rotation=now*Quaternion.Euler(-at.y,at.x+cross,0)*leftIn;
            right.rotation=now*Quaternion.Euler(-at.y,at.x-cross,0)*rightIn;
            Lids(sleeps,jumps,dt);
        }

        void Lids(float sleeps,bool jumps,float dt)
        {
            if(lids.Count==0) return;
            wink+=dt;
            // Many a long jump of the eyes takes a blink along.
            if((next-=dt)<=0 || jumps && wink>.8f && Roll()<.25f)
            {
                wink=0;
                next=Roll()<.12f ? .35f : 1.6f+4.5f*Roll();
            }
            float closed=wink<Close ? wink/Close : wink<.1f ? 1 : wink<Open ? 1-(wink-.1f)/(Open-.1f) : 0;
            // Whoever looks down lowers them a little.
            closed=Mathf.Clamp01(Mathf.Max(closed,Mathf.Max(sleeps,-at.y/High*.3f)));
            if(Mathf.Abs(closed-shut)<.004f) return;
            shut=closed;
            foreach(var (skin,shape) in lids) if(skin) skin.SetBlendShapeWeight(shape,100*closed);
        }
    }
}
