using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The last word on a joint. Where the pose would jump, it goes on as it was moving, and the difference fades out. Faster than a
    // sprinter's knee it never turns.
    internal sealed class Keeper
    {
        const float Top=1380; // degrees a second
        readonly Transform at;
        Quaternion goal,shown,before;
        Vector3 speed,off,back; // degrees and degrees a second
        int seen;
        bool known;
        internal Keeper(Transform at) { this.at=at; }
        internal void Fresh() { seen=0; known=false; }
        internal void Keep(float dt,float loose=1)
        {
            var now=at.localRotation;
            before=known ? shown : now;
            if(seen==0) off=back=Vector3.zero;
            else
            {
                var on=CampaignSteps.Turn(speed*dt)*goal;
                float most=(6+7*Mathf.Clamp(dt*60,.5f,2.5f))*loose;
                // Right after a jump its speed is not known yet.
                if(seen>1 && Quaternion.Angle(on,now)>most)
                {
                    off=CampaignSteps.Angles(CampaignSteps.Turn(off)*on*Quaternion.Inverse(now));
                    back=Vector3.zero;
                    seen=0;
                }
                else speed=CampaignSteps.Angles(now*Quaternion.Inverse(goal))/dt;
            }
            goal=now;
            if(seen<2) seen++;
            if(off.sqrMagnitude<.01f) off=back=Vector3.zero;
            else
            {
                CampaignSteps.Calm(ref off,ref back,30,dt);
                now=CampaignSteps.Turn(off)*now;
            }
            float far=Top*loose*Mathf.Clamp(dt,.004f,.05f);
            if(known && Quaternion.Angle(shown,now)>far)
            {
                now=Quaternion.RotateTowards(shown,now,far);
                off=CampaignSteps.Angles(now*Quaternion.Inverse(goal));
            }
            shown=now;
            known=true;
            at.localRotation=now;
        }
        // It was moved a little after all, but not further than a joint goes in this time.
        internal void Again(float dt) =>
            at.localRotation=shown=Quaternion.RotateTowards(before,at.localRotation,Top*Mathf.Clamp(dt,.004f,.05f));
    }

    // The boots of a body and the weight above them. The clips know a flat floor and a few steady speeds, and what they move weighs
    // nothing. Here every boot gets a place in the world and keeps it while it carries, who turns or stops takes real steps, and
    // the body lags behind, leans and gives in the knees.
    // Takes the pose of the animator, writes hips, legs and the skirts of the coat. Where the player is does not change.
    internal sealed class CampaignSteps
    {
        internal delegate bool Feel(Vector3 from,float reach,out RaycastHit floor);

        enum Way { Ahead, Back }

        // How a boot stands when nobody moves, seen from the root of the figure.
        struct Rest
        {
            internal bool known;
            internal Vector3 ball;
            internal float aim;
            internal Quaternion foot,toes; // without that aim
        }

        // A skirt of the coat. It hangs from the hips, a thigh pushes it and it falls back.
        sealed class Flap
        {
            const float Room=.14f; // from the joint of the hip to the cloth
            readonly Transform at;
            readonly Quaternion rest;
            readonly Vector3 home;
            float up,speed;
            internal Flap(Transform at,Transform hips)
            {
                this.at=at;
                if(!at) return;
                rest=Quaternion.Inverse(hips.rotation)*at.rotation;
                home=at.localPosition;
            }
            // push: so many degrees the leg lifts it. way: -1 to the front, 1 to the back. aside: with a leg that goes to the side.
            // wide: metres to the side.
            internal void Hang(Quaternion hips,Quaternion body,float push,float way,float aside,float wide,float weight,float dt)
            {
                if(!at) return;
                float over=up-push;
                if(over<0) { speed=Mathf.Min(300,-over/dt); over=0; }
                else Calm(ref over,ref speed,17,dt);
                up=push+Mathf.Max(0,over);
                var turn=body*Quaternion.AngleAxis(up*way,Vector3.right)*Quaternion.AngleAxis(aside,Vector3.forward)*
                    Quaternion.Inverse(body);
                at.rotation=Quaternion.Slerp(at.rotation,turn*(hips*rest),weight);
                // The thigh turns in the middle of the leg, the cloth at its surface. It has to give way, or the trousers come through.
                float a=up*Mathf.Deg2Rad,s=aside*Mathf.Deg2Rad,room=up>0 ? Room*(1-Mathf.Cos(a))+.012f*Mathf.Clamp01(up/15) : 0;
                at.localPosition=home;
                at.position+=body*new Vector3(Mathf.Sin(s)*Room*(1-Mathf.Cos(s))+wide,Mathf.Sin(a)*room,-way*Mathf.Cos(a)*room)*weight;
            }
        }

        sealed class Boot
        {
            internal readonly Transform thigh,shin,foot,toes;
            internal readonly int side; // -1 left, 1 right
            internal readonly float upper,lower;
            internal readonly Vector3 heel,ball,tip,across; // the sole in the axes of the foot, the tip in those of the toes
            internal readonly float sole; // from the ball to the tip
            internal readonly Rest[] rests=new Rest[3];
            internal readonly Keeper[] keepers;
            internal readonly Flap front,behind;

            // The clip in this frame.
            internal Vector3 ankle,atHeel,atBall,atTip;
            internal Quaternion turn,curl;
            internal float aim,low;
            internal int touch;

            // What is added to it while he walks, and how fast that changes: a boot leaves the ground without a jerk.
            internal Vector3 slip,slips;
            internal float spin,spins,lift,lifts;
            internal Quaternion tilt=Quaternion.identity;

            // Where it stands: this point of the sole stays there. own: it is moved from here, not by the clip.
            internal bool down,own;
            internal int held;
            internal Vector3 mark;
            internal float markAim;

            // The step of somebody who turns or stops.
            internal bool steps;
            internal float t,time,rise,fromAim,toAim,fromHigh,toe;
            internal Vector3 from,rush,to;
            internal Quaternion fromTurn;

            // At rest it stands a little off the clip, never twice the same.
            internal Vector3 stray;
            internal float strayAim;

            // The ground: under it, where it stood last, where it will come down, right ahead of its toes, and what of that sticks out.
            internal float floor,floors,below,there,coming,under,over,overs,air;
            internal Vector3 took,aims,felt; // from here to there it goes, and that is where the ground ahead was asked for
            internal Vector3 normal=Vector3.up,slope=Vector3.up;
            internal bool asks=true,guess,flat; // flat: it left level ground
            internal float guard;               // so much it was lifted out of the ground
            internal float bare;                // the ground right under it on this way
            internal float stairs;              // from there up or down to other level ground: that is a step
            internal float lack;                // so much is missing between the hip and the place where it stands
            internal bool gone;                 // it had to let go before the clip does
            internal int asked;
            internal Vector3 lands=new(0,0,.35f); // here it came down last time, seen from the root
            internal float shy,shyTo,shies;       // so much further back it comes down, or its toes would stick in the next step
            internal float leaves;                // it goes first: so long it does not touch down again

            // What comes out.
            internal Vector3 at,ballNow; // the ankle and the ball
            internal Quaternion now,nowToes;
            internal float nowAim,high,raised;
            internal int pose;

            internal Vector3 Point(int i) => i==0 ? atHeel : i==1 ? atBall : atTip;

            internal Boot(Transform figure,Transform hips,float facing,Dictionary<string,Transform> bones,string name,int side)
            {
                this.side=side;
                thigh=CampaignBodies.Bone(bones,name+"UpperLeg");
                shin=CampaignBodies.Bone(bones,name+"LowerLeg");
                foot=CampaignBodies.Bone(bones,name+"Foot");
                toes=CampaignBodies.Bone(bones,name+"Toes");
                if(!Whole || !hips) return;
                keepers=new[]{new Keeper(thigh),new Keeper(shin),new Keeper(foot),new Keeper(toes)};
                front=new Flap(CampaignBodies.Bone(bones,"SkirtFront_"+name[0]),hips);
                behind=new Flap(CampaignBodies.Bone(bones,"SkirtBack_"+name[0]),hips);
                upper=(shin.position-thigh.position).magnitude;
                lower=(foot.position-shin.position).magnitude;
                // He stands: the ball is under the joint of the toes, the heel a little behind the ankle.
                Vector3 a=foot.position,j=toes.position,ahead=new Vector3(j.x-a.x,0,j.z-a.z);
                float length=ahead.magnitude;
                ahead/=length;
                sole=length*.54f;
                float y=figure.position.y;
                Vector3 b=new(j.x,y,j.z),h=new Vector3(a.x,y,a.z)-ahead*.066f,e=b+ahead*sole;
                var inside=Quaternion.Inverse(foot.rotation);
                heel=inside*(h-a);
                ball=inside*(b-a);
                across=inside*Vector3.Cross(Vector3.up,ahead);
                tip=Quaternion.Inverse(toes.rotation)*(e-j);
                Learn(0,figure.position,facing,b,Bearing(ahead),foot.rotation,toes.rotation);
            }

            internal bool Whole => thigh && shin && foot && toes;

            internal void Learn(int pose,Vector3 root,float facing,Vector3 ball,float aim,Quaternion foot,Quaternion toes)
            {
                var back=Quaternion.Inverse(Yaw(aim));
                rests[pose]=new Rest { known=true,ball=Quaternion.Inverse(Yaw(facing))*(ball-root),aim=Mathf.DeltaAngle(facing,aim),
                    foot=back*foot,toes=back*toes };
            }
        }

        static readonly int CrouchId=Animator.StringToHash("Crouch"),SneakId=Animator.StringToHash("Sneak"),
            CartId=Animator.StringToHash("Cart");
        readonly int standId,moveId;

        // Four people do not march in step. How quickly each of them steps, how far the free boot stands ahead at rest and turns out,
        // how long he stands on one leg. The fifth is the collector, who is never in a hurry.
        static readonly float[] beats={.99f,1,1.03f,1.015f,1},aheads={.09f,.14f,.1f,.12f,.07f},outs={8,17,10,13,14},
            rests={9,7,8,6.5f,15};
        internal const int Collector=5;

        const float Lands=.014f,Leaves=.021f; // so far over the floor the sole of a clip still carries
        const float Flat=16,Climb=11;         // how fast the root follows, in the plane and in height
        const float Turned=36;                // a look so far aside is followed by the hips
        const float Straight=.985f;           // so far a leg stretches

        readonly Transform figure,hips;
        readonly Quaternion body; // from the hips to somebody who stands straight
        readonly Animator animator;
        readonly Boot left,right;
        readonly Feel feel;
        readonly int person;
        readonly bool boss;
        readonly float tall; // of the hips

        // The way of the root.
        Vector3 last,way,fast,slow;
        float rate,idle,shift,speeds;
        bool walks,crouched,cart,grounded=true,free=true,falls,turns;
        Way sector;
        float quick,aside,jogs,share=.4f,bears;
        float halted=9,landed=9;
        int state,next;
        float phase,length=1;

        // The weight.
        Vector3 tipping,tipSpeed,sway;
        float hit,sag,sagSpeed,give,giving,load,loadTo,shiftAt;
        // How far the steps of the clip differ from his: their length, their direction, and the way of the clip seen from the hips.
        float wide=1,bent;
        Vector3 heading;
        float based;      // how much of all this is there
        float reach;      // the legs stretch out for the ground that comes
        float raised;     // some clips are made too low
        bool on;          // his own legs carry him
        int random;
        bool live;
        int frame=-9,pose;
        float ground; // the height of the root

        internal Vector3 At { get; private set; }
        internal float Facing { get; private set; }
        internal float Speed { get; private set; }
        internal float Beat { get; private set; }=1;
        internal bool Near { get; set; }=true;          // worth a ray
        internal float Squat { get; set; }               // so far his hips go down, the boots stay: for what lies on the ground
        internal bool Laden { get; set; }                // a heavy thing in his arms
        internal float Brace { get; set; }               // so much he stems himself against something in front of him
        internal bool Walks => walks;
        internal bool Grounded => grounded && !free;
        internal Vector3 Pace => way;
        internal Vector3 Push { get; private set; }     // what changes his way, metres per second squared
        internal Vector3 Lean => tipping;               // degrees, towards where
        internal float Roll { get; private set; }       // of the hips, for the back to make up for
        internal float Sag => sag;
        internal float Jogs => jogs;
        internal float Rate => rate;
        internal bool Backs => sector==Way.Back;
        internal float Stride01 => Mathf.Repeat(phase*4,1); // the left boot comes down at 0, the right one at a half

        internal CampaignSteps(Transform figure,Quaternion upright,Dictionary<string,Transform> bones,Animator animator,int person,Feel feel)
        {
            this.figure=figure;
            this.animator=animator;
            this.feel=feel;
            this.person=Mathf.Clamp(person-1,0,4);
            boss=person==Collector;
            standId=Animator.StringToHash(boss ? "Idle" : "Stand");
            moveId=Animator.StringToHash(boss ? "Walk" : "Move");
            hips=CampaignBodies.Bone(bones,"Hips");
            Facing=(figure.rotation*Quaternion.Inverse(upright)).eulerAngles.y;
            left=new Boot(figure,hips,Facing,bones,"Left",-1);
            right=new Boot(figure,hips,Facing,bones,"Right",1);
            if(hips)
            {
                tall=hips.position.y-figure.position.y;
                body=Quaternion.Inverse(hips.rotation)*Yaw(Facing);
            }
            loadTo=load=this.person%2==0 ? 1 : -1;
            random=this.person*7+3;
            Relax(loadTo>0 ? left : right);
            shiftAt=rests[this.person]*.6f;
        }

        internal bool Whole => hips && animator && left.Whole && right.Whole;

        static Quaternion Yaw(float a) => Quaternion.AngleAxis(a,Vector3.up);
        static float Bearing(Vector3 v) => Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
        static float Fade(float dt,float time) => 1-Mathf.Exp(-dt/time);
        static float Ease(float u) => u*u*(3-2*u);
        static float Hump(float u) => 16*u*u*(1-u)*(1-u);
        internal static Quaternion Turn(Vector3 v) => Quaternion.AngleAxis(v.magnitude,v);
        internal static Vector3 Angles(Quaternion q)
        {
            float s=Mathf.Sqrt(q.x*q.x+q.y*q.y+q.z*q.z);
            if(s<1e-6f) return Vector3.zero;
            float a=2*Mathf.Atan2(s,Mathf.Abs(q.w))*Mathf.Rad2Deg/s*(q.w<0 ? -1 : 1);
            return new Vector3(q.x*a,q.y*a,q.z*a);
        }
        // Back to nothing without a swing over it, however long the frame is.
        static void Calm(ref float x,ref float v,float w,float dt)
        {
            float j=v+w*x,e=Mathf.Exp(-w*dt);
            x=(x+j*dt)*e;
            v=(v-w*j*dt)*e;
        }
        internal static void Calm(ref Vector3 x,ref Vector3 v,float w,float dt)
        {
            var j=v+w*x;
            float e=Mathf.Exp(-w*dt);
            x=(x+j*dt)*e;
            v=(v-w*dt*j)*e;
        }
        float Chance()
        {
            random++;
            float v=Mathf.Sin(random*12.9898f+person*78.233f)*43758.547f;
            return v-Mathf.Floor(v);
        }

        // --- the way of the root -----------------------------------------------------------------------

        // Positions come over the network in little jerks, rounded to centimetres. This follows them like a weight: at a steady pace it
        // is where they are, a sudden stop carries it a hand's breadth too far and back.
        // level: the height of what he stands on, or of his boots in the air. own: something else moves him, a ladder, a rail, a bunk.
        internal void Follow(Vector3 now,float level,float yaw,bool stands,bool own,bool low,bool pulls,float dt,bool fresh)
        {
            var to=new Vector3(now.x,level,now.z);
            if(fresh)
            {
                At=last=to;
                way=fast=slow=Push=Vector3.zero;
                Facing=yaw;
                rate=hit=0;
                walks=false;
                live=false;
            }
            var pace=(to-last)/dt;
            bool lands=stands && !grounded;
            if(lands) { falls=way.y<-1; landed=0; }
            landed+=dt;
            grounded=stands;
            free=own;
            slow.y=Mathf.Lerp(slow.y,stands ? Mathf.Clamp(pace.y,-4,4) : 0,Fade(dt,.12f));
            int n=Mathf.Clamp(Mathf.CeilToInt(dt*110),1,12);
            float h=dt/n;
            var at=At;
            var before=way;
            for(int i=1;i<=n;i++)
            {
                var goal=Vector3.Lerp(last,to,(float)i/n);
                way.x+=(Flat*Flat*(goal.x-at.x)+2*Flat*(pace.x-way.x))*h;
                way.z+=(Flat*Flat*(goal.z-at.z)+2*Flat*(pace.z-way.z))*h;
                at.x+=way.x*h;
                at.z+=way.z*h;
                if(falls)
                {
                    // The last bit of a fall. He arrives, and the knees take it.
                    way.y-=20*h;
                    at.y+=way.y*h;
                    if(at.y>goal.y) continue;
                    hit=Mathf.Min(3.4f,-way.y*.42f);
                    at.y=goal.y;
                    way.y=0;
                    falls=false;
                }
                else
                {
                    float w=stands ? Climb : 30;
                    way.y+=(w*w*(goal.y-at.y)+2*w*((stands ? slow.y : pace.y)-way.y))*h;
                    at.y+=way.y*h;
                }
            }
            At=at;
            last=to;
            var push=(way-before)/dt;
            push.y=0;
            Push=Vector3.Lerp(Push,push,Fade(dt,.025f));

            fast=Vector3.Lerp(fast,new Vector3(pace.x,0,pace.z),Fade(dt,.035f));
            var flat=new Vector3(way.x,0,way.z);
            quick=fast.magnitude;
            float v=flat.magnitude;
            var lag=Vector3.Lerp(new Vector3(slow.x,0,slow.z),flat,Fade(dt,.3f));
            slow.x=lag.x;
            slow.z=lag.z;

            Watch();
            halted+=dt;
            bool changes=low!=crouched || pulls!=cart;
            crouched=low;
            cart=pulls;
            if(stands && !own)
            {
                if(lands && quick>1.6f)
                {
                    // Out of a run he runs on. The foot that is in front takes him.
                    var ahead=Yaw(Facing)*Vector3.forward;
                    walks=true;
                    Go(crouched ? SneakId : moveId,.12f,Vector3.Dot(left.atBall-right.atBall,ahead)>0 ? 0 : .125f);
                }
                else if(!walks) { if(quick>.5f) SetOff(yaw); }
                else if(quick<.4f || quick<Mathf.Min(1.4f,.5f*lag.magnitude+.2f) && quick<v-.3f) Halt(v);
                else if(changes) Go(crouched ? SneakId : moveId,.2f,phase);
            }
            Head(yaw,v,dt);
            Drive(v,dt);
        }

        // A blow. He rocks this way and goes into the knees, and the boot that is further over there steps out and catches him.
        internal void Shove(Vector3 to)
        {
            tipSpeed+=to*95;
            hit+=.8f;
            if(!live || !on || walks || pose!=0 || to==Vector3.zero) return;
            var b=Vector3.Dot(left.ballNow-right.ballNow,to)>0 ? left : right;
            b.stray=Quaternion.Inverse(Yaw(Facing))*to*.2f;
            b.strayAim=b.side*12;
            // The weight goes over it, and when it goes back the boot comes home.
            loadTo=b.side;
            shiftAt=.75f;
            if(b.own && !left.steps && !right.steps) Start(b,.2f,.05f);
        }

        internal Vector3 Stem { get; set; }

        // Something else moves him now, and what is here fades out.
        internal void Let() { free=true; walks=false; hit=0; }

        void Watch()
        {
            var info=animator.GetCurrentAnimatorStateInfo(0);
            state=next=info.shortNameHash;
            if(animator.IsInTransition(0))
            {
                info=animator.GetNextAnimatorStateInfo(0);
                next=info.shortNameHash;
            }
            phase=Mathf.Repeat(info.normalizedTime,1);
            length=Mathf.Max(.1f,info.length);
        }

        void Go(int what,float time,float from)
        {
            if(cart || !animator.HasState(0,what)) return;
            animator.CrossFade(what,time/Mathf.Max(.1f,animator.GetCurrentAnimatorStateInfo(0).length),0,from);
        }

        // Standing, one leg carries already. The other one goes first, or the one on the side of the way. The clip begins where that
        // one swings past, so nothing has to slide.
        void SetOff(float yaw)
        {
            walks=true;
            turns=true;
            hit+=.35f;
            float off=Mathf.DeltaAngle(yaw,Bearing(fast));
            var goes=load>0 ? left : right;
            if(Mathf.Abs(off)>40 && Mathf.Abs(off)<140) goes=off>0 ? right : left;
            if(left.steps!=right.steps) goes=left.steps ? left : right;
            goes.leaves=.12f;
            sector=Mathf.Abs(off)<100 ? Way.Ahead : Way.Back;
            // The clip for crouching is played backwards then, and so are its feet.
            bool backwards=crouched && Mathf.Abs(off)>90;
            Drive(quick,1);
            int what=crouched ? SneakId : moveId;
            if(next!=what) Go(what,.15f,goes==right==!backwards ? .055f : .18f);
        }

        void Halt(float v)
        {
            walks=false;
            halted=0;
            hit+=.3f*Mathf.Min(6,v);
            var brace=way;
            brace.y=0;
            // One boot comes down further ahead and catches him.
            brace=Vector3.ClampMagnitude(brace*.045f,.17f);
            left.stray=right.stray=Quaternion.Inverse(Yaw(Facing))*brace;
            left.strayAim=left.side*4;
            right.strayAim=right.side*4;
            shiftAt=.55f;
            if(state==moveId || state==SneakId || next==moveId || next==SneakId)
                Go(crouched ? CrouchId : standId,.24f,boss ? 0 : Chance());
        }

        // Which clip carries him: ahead, backwards or sideways. What is left over is made up by turning hips and legs under the
        // shoulders, as people do who look elsewhere than they go.
        void Head(float yaw,float v,float dt)
        {
            float off=Mathf.DeltaAngle(Facing,yaw);
            float pull=0,top=520;
            if(walks)
            {
                if(quick>.8f)
                {
                    float go=Mathf.DeltaAngle(yaw,Bearing(fast)),a=Mathf.Abs(go);
                    if(crouched || cart || boss) sector=a<(sector==Way.Back ? 78 : 102) ? Way.Ahead : Way.Back;
                    else sector=a<(sector==Way.Ahead ? 108 : 95) ? Way.Ahead : Way.Back;
                    aside=cart ? 0 : Mathf.Clamp(Mathf.DeltaAngle(Along(sector),go),-56,56);
                }
                pull=Mathf.DeltaAngle(Facing,yaw+aside)*11;
            }
            else
            {
                // A look around does not turn the boots. They follow when he turns far, or when he keeps looking there.
                idle=Mathf.Abs(off-shift)<12*dt+.01f ? idle+dt : 0;
                shift=off;
                if(!turns && (Mathf.Abs(off)>Turned || (Mathf.Abs(off)>11 && idle>.8f))) turns=true;
                if(turns && Mathf.Abs(off)<1.5f && Mathf.Abs(rate)<25) turns=false;
                // The hips go as fast as the boots can follow. Only somebody who spins like a top is dragged along.
                top=Mathf.Lerp(215,620,(Mathf.Abs(off)-75)/60);
                if(turns) pull=off*6.5f;
            }
            rate=Mathf.Lerp(rate,Mathf.Clamp(pull,-top,top),Fade(dt,walks ? .025f : .07f));
            Facing=Mathf.Repeat(Facing+rate*dt,360);
        }

        static float Along(Way w) => w==Way.Ahead ? 0 : 180;

        // The speed for the tree, and how fast it runs. Up to a brisk walk he walks. Above that he jogs: the clip for 4 m/s with
        // shorter or longer steps, about 165 of them in a minute, and 188 at a run. Between the two there is only the change itself.
        void Drive(float v,float dt)
        {
            bears=Mathf.MoveTowards(bears,Laden && !boss ? 1 : 0,dt*3);
            float ahead=0,beat=1,jog=0;
            if(walks)
            {
                float over=Mathf.Max(v,quick*.6f);
                if(boss) { ahead=1.3f; beat=Mathf.Sqrt(over/1.3f); share=.635f; }
                else if(cart)
                {
                    ahead=Mathf.Clamp(over,.3f,2.6f)*(sector==Way.Back ? -1 : 1);
                    if(over>2.6f) beat=Mathf.Pow(over/2.6f,.6f);
                    share=.525f;
                }
                else if(crouched) { ahead=sector==Way.Back ? -2 : 2; beat=Mathf.Pow(over/2,.6f); share=.57f; }
                else if(sector==Way.Ahead)
                {
                    jog=Mathf.Clamp01((over-1.9f)/.5f);
                    ahead=Mathf.Lerp(1.8f,Mathf.Clamp(over,4,7),jog);
                    beat=over<4 ? Mathf.Lerp(.9f,.955f,(over-2.4f)/1.6f) : Mathf.Lerp(.955f,.885f,(over-4)/3);
                    beat=Mathf.Lerp(Mathf.Sqrt(over/1.8f),beat,jog);
                    if(bears>0)
                    {
                        // Nobody jogs with a stove before his belly. He takes more steps instead, and shorter ones.
                        float heavy=Mathf.Clamp01((over-3.1f)/1.2f)*.3f;
                        ahead=Mathf.Lerp(ahead,Mathf.Lerp(1.8f,4,heavy),bears);
                        jog=Mathf.Lerp(jog,heavy*.5f,bears);
                        beat=Mathf.Lerp(beat,1.18f*over/1.8f,bears);
                    }
                    share=ahead<4 ? Mathf.Lerp(.6f,.35f,(ahead-1.8f)/2.2f) : Mathf.Lerp(.35f,.245f,(ahead-4)/3);
                }
                else
                {
                    ahead=-4;
                    beat=Mathf.Pow(over/4,.7f);
                    share=.4f;
                }
                beat=Mathf.Clamp(beat,.55f,Mathf.Lerp(1.2f,1.95f,bears))*beats[person];
            }
            // From ahead to backwards is a long way for the legs.
            float w=!walks ? 32 : Mathf.Abs(Speed-ahead)>4.5f ? 15 : 24,miss=Speed-ahead;
            Calm(ref miss,ref speeds,w,dt);
            Speed=ahead+miss;
            Beat=Mathf.Lerp(Beat,beat,Fade(dt,.06f));
            jogs=Mathf.Lerp(jogs,jog,Fade(dt,.09f));
            if(!walks && Mathf.Abs(Speed)<.2f) Speed=0;
        }

        // --- the pose ----------------------------------------------------------------------------------

        // After the animator, before anything else is bent. root and facing: where the figure stands now.
        internal void Pose(Vector3 root,float dt)
        {
            if(Time.frameCount>frame+1) live=false;
            frame=Time.frameCount;
            Read(left,root);
            Read(right,root);
            bool was=on;
            on=grounded && !free && !falls;
            bool stance=on && !walks;
            Learn(root);
            var ahead=root-At;
            if(!live)
            {
                Begin(left,root,ahead,stance);
                Begin(right,root,ahead,stance);
                based=on ? 1 : 0;
            }
            else if(on && !was)
            {
                Touch(left,root,stance);
                Touch(right,root,stance);
            }
            live=true;
            based=Mathf.MoveTowards(based,on ? 1 : 0,dt/.13f);
            Gauge(dt);
            Sense(root,dt);
            Weight(dt);
            if(stance)
            {
                Settle(left,root,ahead,dt);
                Settle(right,root,ahead,dt);
                Choose(ahead);
            }
            else
            {
                Stride(left,root,on,dt);
                Stride(right,root,on,dt);
                if(reach>0 && !on && !free)
                {
                    Meet(left,root);
                    Meet(right,root);
                }
            }
            Hips(root,on,stance,dt);
            Leg(left,dt);
            Leg(right,dt);
        }

        // The coat comes last, when nothing bends the legs any more. weight: so much of it, the rest is as the clip has it.
        internal void Cloth(float weight,float dt)
        {
            Coat(left,weight,dt);
            Coat(right,weight,dt);
        }

        void Read(Boot b,Vector3 root)
        {
            b.ankle=b.foot.position;
            b.turn=b.foot.rotation;
            b.curl=b.toes.rotation;
            var toe=b.toes.position;
            b.atHeel=b.ankle+b.turn*b.heel;
            b.atBall=b.ankle+b.turn*b.ball;
            if(jogs>.01f && grounded)
            {
                // Who jogs in rubber boots comes down on the whole sole, not on the heel.
                var sole=b.atBall-b.atHeel;
                float up=Mathf.Asin(Mathf.Clamp(sole.y/sole.magnitude,-1,1))*Mathf.Rad2Deg-3;
                if(up>0)
                {
                    var flat=Quaternion.AngleAxis(up*.75f*jogs,b.turn*b.across);
                    b.ankle=b.atHeel+flat*(b.ankle-b.atHeel);
                    b.atBall=b.atHeel+flat*(b.atBall-b.atHeel);
                    toe=b.atHeel+flat*(toe-b.atHeel);
                    b.turn=flat*b.turn;
                    b.curl=flat*b.curl;
                }
            }
            b.atTip=toe+b.curl*b.tip;
            // By its hinge, which is level even when the sole stands upright.
            b.aim=Bearing(Vector3.Cross(b.turn*b.across,Vector3.up));
            b.touch=b.atHeel.y<b.atBall.y-.004f ? 0 : 1;
            b.low=b.touch==0 ? b.atHeel.y : b.atBall.y;
            if(b.atTip.y<b.low-.004f) { b.touch=2; b.low=b.atTip.y; }
            b.low-=root.y;
        }

        // Crouching and between the shafts the boots stand elsewhere. Seen once, known from then on.
        void Learn(Vector3 root)
        {
            pose=cart ? 2 : crouched ? 1 : 0;
            if(pose==0 || state!=next || walks) return;
            if(state!=(pose==1 ? CrouchId : CartId) || Mathf.Abs(Speed)>.05f) return;
            for(int i=0;i<2;i++)
            {
                var b=i==0 ? left : right;
                if(!b.rests[pose].known) b.Learn(pose,root,Facing,b.atBall,b.aim,b.turn,b.curl);
            }
        }

        Rest Home(Boot b) => b.rests[pose].known ? b.rests[pose] : b.rests[0];

        void Begin(Boot b,Vector3 root,Vector3 ahead,bool stance)
        {
            b.slip=b.slips=Vector3.zero;
            b.spin=b.spins=b.lift=b.lifts=b.raised=b.floors=b.shy=b.shyTo=b.shies=b.guard=0;
            b.tilt=Quaternion.identity;
            b.steps=b.down=b.own=false;
            b.floor=ground=root.y;
            Off(b,b.atBall);
            b.normal=b.slope=Vector3.up;
            b.asks=true;
            b.pose=pose;
            b.high=0;
            b.now=b.turn;
            b.nowToes=b.curl;
            b.at=b.ankle;
            b.ballNow=b.atBall;
            b.nowAim=b.aim;
            foreach(var k in b.keepers) k.Fresh();
            tipping=tipSpeed=sway=Vector3.zero;
            sag=sagSpeed=give=giving=0;
            if(!stance) return;
            Wanted(b,Facing,ahead,out b.mark,out b.markAim);
            b.down=b.own=true;
            b.held=1;
            b.ballNow=b.mark;
            b.nowAim=b.markAim;
        }

        // From the air, a rail or a ladder back on his own legs: from the pose they have now.
        void Touch(Boot b,Vector3 root,bool stance)
        {
            b.floor=root.y;
            b.floors=0;
            b.high=b.ballNow.y-root.y;
            Off(b,b.ballNow);
            b.asks=b.own=true;
            b.steps=b.down=false;
            if(!stance) return;
            b.pose=pose;
            b.down=b.high<.25f;
            if(b.down) Keep(b,Home(b));
            else Start(b,Mathf.Clamp(.12f+b.high*.45f,.15f,.26f),0);
        }

        // Falling he stretches the legs, the toes a little down, and is ready for the ground. Out of a run one leg does that.
        void Meet(Boot b,Vector3 root)
        {
            var ahead=Yaw(Facing)*Vector3.forward;
            float w=Ease(reach);
            if(quick>1.6f && Vector3.Dot(b.ballNow-(b.side<0 ? right : left).ballNow,ahead)<0) w*=.3f;
            if(w<=0) return;
            var rest=Home(b);
            float aim=Facing+rest.aim;
            var toes=Yaw(aim)*Quaternion.AngleAxis(14,Vector3.right);
            var ball=root+Yaw(Facing)*rest.ball+new Vector3(way.x,0,way.z)*.05f;
            ball.y=root.y+rest.ball.y+.02f;
            b.now=Quaternion.Slerp(b.now,toes*rest.foot,w);
            b.nowToes=Quaternion.Slerp(b.nowToes,toes*rest.toes,w);
            b.nowAim+=Mathf.DeltaAngle(b.nowAim,aim)*w;
            b.ballNow=Vector3.Lerp(b.ballNow,ball,w);
            b.at=b.ballNow-b.now*b.ball;
            b.high=b.ballNow.y-b.floor;
        }

        // Where a boot belongs when he stands and looks this way.
        void Wanted(Boot b,float facing,Vector3 ahead,out Vector3 ball,out float aim)
        {
            var rest=Home(b);
            float w=pose==0 ? 1 : .35f;
            var stop=last+fast*(fast.magnitude/44)+ahead;
            aim=facing+rest.aim+b.strayAim*w;
            ball=stop+Yaw(facing)*(rest.ball+b.stray*w)-Yaw(aim)*Vector3.forward*b.shyTo;
            // The boot behind stems him.
            if(Brace>0) ball+=Yaw(facing)*(Stem*(b.side<0 ? Brace : -.25f*Brace));
        }

        // --- standing, turning, stopping -----------------------------------------------------------------

        // It stands. However it stands now, from here it finds into the pose of somebody who stands.
        static void Keep(Boot b,Rest rest)
        {
            b.held=1;
            b.mark=b.ballNow;
            b.markAim=b.nowAim;
            b.tilt=b.now*Quaternion.Inverse(Yaw(b.markAim)*rest.foot);
        }

        void Settle(Boot b,Vector3 root,Vector3 ahead,float dt)
        {
            var rest=Home(b);
            if(!b.own)
            {
                // It went with a clip. From now on the ball holds it.
                Stride(b,root,true,dt);
                b.own=true;
                b.pose=pose;
                // After a jump both come down at once, whatever the clip does with them.
                if(!b.down && b.high<(landed<.2f ? .25f : .03f)) b.down=b.asks=true;
                if(b.down) Keep(b,rest);
                else
                {
                    // It was in the air when he stopped: it comes down where it belongs.
                    Start(b,Mathf.Clamp(.12f+b.high*.45f,.15f,.26f),0);
                    return;
                }
            }
            if(b.steps) { Step(b,ahead,dt); return; }
            if(b.pose!=pose) { b.pose=pose; Keep(b,rest); }
            // The hips turn on: before the knee is wrung the boot turns on its ball.
            float wrung=Mathf.DeltaAngle(Facing+rest.aim,b.markAim);
            if(Mathf.Abs(wrung)>48) b.markAim-=Mathf.Sign(wrung)*(Mathf.Abs(wrung)-48);
            var flat=Yaw(b.markAim);
            b.tilt=Quaternion.Slerp(b.tilt,Quaternion.identity,Fade(dt,.06f));
            b.high=Mathf.Lerp(b.high,rest.ball.y,Fade(dt,.035f));
            b.now=b.tilt*flat*rest.foot;
            b.nowToes=Quaternion.Slerp(b.nowToes,flat*rest.toes,Fade(dt,.05f));
            b.nowAim=b.markAim;
            Put(b,b.mark,b.high);
        }

        // The ankle that belongs to a ball at this place, so far over the ground.
        static void Put(Boot b,Vector3 ball,float high)
        {
            b.ballNow=new Vector3(ball.x,b.floor+high,ball.z);
            b.at=b.ballNow-b.now*b.ball;
        }

        void Start(Boot b,float time,float rise)
        {
            if(b.down) b.rush=Vector3.zero;
            b.from=b.ballNow;
            b.fromTurn=b.now;
            b.fromAim=b.nowAim;
            b.fromHigh=b.high;
            b.t=0;
            b.time=time;
            b.rise=rise;
            b.steps=true;
            b.down=false;
            b.asks=false;
            b.to=b.from;
            Off(b,b.from);
            b.toe=rise>.05f ? 1 : 0;
        }

        void Step(Boot b,Vector3 ahead,float dt)
        {
            b.t+=dt/b.time;
            float u=Mathf.Min(1,b.t);
            var rest=Home(b);
            // Where he will look when it comes down, and a little further: the next step starts from there.
            if(u<.75f)
            {
                float to=turns ? Mathf.DeltaAngle(Facing,Facing+Coming(b.time*(1-u)+.13f)) : 0;
                Wanted(b,Facing+to,ahead,out b.to,out b.toAim);
            }
            float s=Ease(u);
            var gap=b.to-b.from;
            gap.y=0;
            // It keeps its swing, but not so much that it would shoot past the place.
            var rush=b.rush*b.time;
            float along=gap.sqrMagnitude>1e-6f ? Vector3.Dot(rush,gap)/gap.sqrMagnitude : 0;
            rush=gap*Mathf.Clamp(along,0,2.4f);
            var ball=b.from+gap*s+rush*(u*(1-u)*(1-u));
            b.nowAim=b.fromAim+Mathf.DeltaAngle(b.fromAim,b.toAim)*Ease(Mathf.Min(1,u*1.12f));
            // The heel leaves first, the toes come down last.
            float peel=b.rise*180*Hump(Mathf.Pow(u,.62f))-b.toe*7*Hump(Mathf.Pow(u,4));
            var goes=Yaw(b.nowAim)*Quaternion.AngleAxis(peel,Vector3.right);
            float mix=Ease(Mathf.Min(1,u*1.9f));
            b.now=Quaternion.Slerp(b.fromTurn,goes*rest.foot,mix);
            b.nowToes=Quaternion.Slerp(b.nowToes,Yaw(b.nowAim)*Quaternion.AngleAxis(peel*.35f,Vector3.right)*rest.toes,mix);
            b.high=Mathf.Lerp(b.fromHigh,rest.ball.y,s)+b.rise*Hump(Mathf.Pow(u,.85f));
            Put(b,ball,b.high);
            if(u<1) return;
            b.steps=false;
            b.down=true;
            b.held=1;
            b.mark=b.ballNow;
            b.markAim=b.nowAim;
            b.tilt=Quaternion.identity;
            b.rush=Vector3.zero;
            b.asks=true;
        }

        // So many degrees the hips will have turned after this time.
        float Coming(float time)
        {
            float go=rate*time,all=Mathf.Abs(shift);
            return Mathf.Abs(go)>all || go*shift<0 ? shift : Mathf.Sign(shift)*Mathf.Max(Mathf.Abs(go),Mathf.Min(all,70));
        }

        // One boot at a time, first the one on the side he turns to.
        void Choose(Vector3 ahead)
        {
            if(left.steps && left.t<.86f || right.steps && right.t<.86f) return;
            bool calm=!turns && halted>.45f;
            float a=Want(left,ahead,calm),b=Want(right,ahead,calm);
            if(turns) { if(shift>0) b*=1.35f; else a*=1.35f; }
            var one=a>b ? left : right;
            float most=Mathf.Max(a,b);
            if(most<1 || one.steps) return;
            Wanted(one,Facing+(turns ? Coming(.35f) : 0),ahead,out var to,out float aim);
            float gap=new Vector2(to.x-one.mark.x,to.z-one.mark.z).magnitude,bend=Mathf.Abs(Mathf.DeltaAngle(one.markAim,aim));
            float time=(.25f+.2f*Mathf.Min(.5f,gap)+bend*.0005f)*(calm ? 1.18f : Mathf.Abs(shift)>80 || quick>.6f ? .74f : 1)/beats[person];
            // On the spot a boot hardly leaves the ground.
            Start(one,time,Mathf.Min(.045f,.024f+.05f*gap));
        }

        float Want(Boot b,Vector3 ahead,bool calm)
        {
            if(!b.down) return 0;
            Wanted(b,Facing+(turns ? Coming(.3f) : 0),ahead,out var to,out float aim);
            float x=to.x-b.mark.x,z=to.z-b.mark.z,gap=Mathf.Sqrt(x*x+z*z),bend=Mathf.Abs(Mathf.DeltaAngle(b.markAim,aim));
            // Who stands still does not lift a boot for a hand's breadth.
            return calm ? Mathf.Max(gap/.08f,bend/17) : Mathf.Max(gap/.12f,bend/27);
        }

        // The free leg gets another place, half a boot ahead and turned out, or a little behind.
        void Relax(Boot b)
        {
            float far=aheads[person];
            bool behind=Chance()<.3f;
            b.stray=new Vector3(b.side*(.01f+.03f*Chance()),0,behind ? -far*(.3f+.4f*Chance()) : far*(.75f+.5f*Chance()));
            b.strayAim=b.side*outs[person]*(.7f+.6f*Chance());
        }

        // --- walking -------------------------------------------------------------------------------------

        // The loops for somebody upright share one clock: the left boot comes down at every quarter, the right one half a stride later,
        // and it carries for this share of the stride. That holds while two of them are mixed, too, when no sole reaches the floor.
        bool Carries(Boot b)
        {
            bool touches=b.low<(b.down ? Leaves : Lands);
            if(next==moveId || sector==Way.Ahead && (next==SneakId || next==CartId))
            {
                float since=Mathf.Repeat(phase*4-(b.side<0 ? 0 : .5f),1);
                touches=since<share-.02f ? b.low<.09f : touches && (since<share+.06f || since>.94f);
            }
            // Up a flight of steps the body is soon too high for the boot behind it. That one goes before the leg is torn off.
            if(!touches) b.gone=false;
            else if(b.down && b.lack>.09f && (b.side<0 ? right : left).down) b.gone=true;
            return touches && !b.gone;
        }

        // The clip moves the boot. While it carries it stays where it came down, in the air it finds back to the clip.
        void Stride(Boot b,Vector3 root,bool on,float dt)
        {
            if(!b.down)
            {
                float over=b.shy-b.shyTo;
                Calm(ref over,ref b.shies,16,dt);
                b.shy=b.shyTo+over;
            }
            var warp=Warp(b,root);
            if(b.own) Hand(b,root,warp);
            bool carries=on && b.leaves<=0 && Carries(b);
            b.leaves-=dt;
            b.tilt=Quaternion.Slerp(b.tilt,Quaternion.identity,Fade(dt,.06f));
            if(!carries || !b.down)
            {
                float w=on ? 19 : 24;
                Calm(ref b.slip,ref b.slips,w,dt);
                Calm(ref b.spin,ref b.spins,w,dt);
            }
            if(carries && !b.down)
            {
                b.down=true;
                b.held=b.touch;
                b.markAim=b.aim+b.spin;
                b.mark=Spot(b,b.held,warp);
                b.asks=true;
                if(b.stairs<=0) b.there=b.floor;
                b.lands=Vector3.Lerp(b.lands,Quaternion.Inverse(Yaw(Facing))*(Spot(b,1,warp)+Yaw(b.nowAim)*Vector3.forward*b.shy-root),.6f);
            }
            if(!carries && b.down)
            {
                b.down=false;
                Off(b,b.ballNow);
            }
            if(b.down)
            {
                float wrung=Mathf.DeltaAngle(b.aim,b.markAim);
                if(Mathf.Abs(wrung)>40) b.markAim-=Mathf.Sign(wrung)*(Mathf.Abs(wrung)-40);
                float turned=b.spin;
                b.spin=Mathf.DeltaAngle(b.aim,b.markAim);
                b.spins=Mathf.Lerp(b.spins,Mathf.Clamp(Mathf.DeltaAngle(turned,b.spin)/dt,-400,400),.4f);
                var before=b.slip;
                b.slip=Vector3.zero;
                var off=b.mark-Spot(b,b.held,warp);
                off.y=0;
                b.slip=off;
                b.slips=Vector3.Lerp(b.slips,Vector3.ClampMagnitude((off-before)/dt,7),.4f);
                // The sole rolls from the heel to the toes, and what is held goes with it.
                if(b.touch!=b.held) { b.held=b.touch; b.mark=Spot(b,b.held,warp); }
            }
            // The first step out of standing leaves the ground at once, the clip only slides in.
            // Later the toes do not drag either.
            float clear=b.leaves>0 ? .05f : b.down ? 0 : .022f*Mathf.Clamp01(b.air/.05f)*(1-Mathf.Clamp01((b.air-.15f)/.15f));
            float to=b.down ? -b.low : on ? Mathf.Max(clear,-b.low) : 0,miss=b.lift-to;
            Calm(ref miss,ref b.lifts,b.down ? 55 : 30,dt);
            b.lift=to+miss;
            var spin=Yaw(b.spin);
            b.now=b.tilt*spin*b.turn;
            b.nowToes=b.tilt*spin*b.curl;
            b.nowAim=b.aim+b.spin;
            var at=b.ankle+warp+b.slip;
            at.y+=b.floor-root.y+b.lift;
            if(!b.down && on)
            {
                // Downhill the ground behind him is high enough, he does not kick his heels up as well.
                at.y-=Mathf.Max(0,b.atBall.y-root.y)*.8f*Mathf.Clamp01((b.floor-root.y-.03f)*2.6f);
                if(b.stairs<=0) at.y+=Mathf.Max(0,b.bare-(root.y+b.low+at.y-b.ankle.y));
                // Up a step the boot goes up before it goes ahead.
                if(b.stairs>0 && b.coming>b.below+.04f)
                {
                    float late=b.stairs*(1-Ease(Mathf.Min(1,b.air/(b.air+Left(b)+.01f)*2.1f)));
                    var back=b.took-at-b.now*b.ball;
                    back.y=0;
                    at+=back*(.8f*late)-Yaw(b.nowAim)*Vector3.forward*(.05f*late*Mathf.Clamp01(b.air/.05f));
                }
            }
            var was=b.ballNow;
            b.at=at;
            b.ballNow=at+b.now*b.ball;
            b.high=b.ballNow.y-b.floor;
            if(!b.down) b.rush=Vector3.Lerp(b.rush,(b.ballNow-was)/dt,.5f);
        }

        // A point of the sole, with everything that is added to the clip.
        static Vector3 Spot(Boot b,int point,Vector3 warp) => b.ankle+warp+b.slip+Yaw(b.spin)*(b.Point(point)-b.ankle);

        // From steps of his own back to the clip, without a jump.
        static void Hand(Boot b,Vector3 root,Vector3 warp)
        {
            b.spin=Mathf.DeltaAngle(b.aim,b.nowAim);
            b.tilt=b.now*Quaternion.Inverse(Yaw(b.spin)*b.turn);
            var off=b.at-b.ankle-warp;
            b.lift=off.y-(b.floor-root.y);
            off.y=0;
            b.slip=off;
            b.slips=Vector3.zero;
            b.spins=b.lifts=0;
            b.own=b.steps=false;
            if(!b.down) return;
            b.held=b.touch;
            b.mark=Spot(b,b.held,warp);
            b.markAim=b.nowAim;
        }

        // The steps of the clip have the length and the direction it was made for. Between those and what he really does lies this.
        // A jogger comes down nearly under himself.
        Vector3 Warp(Boot b,Vector3 root)
        {
            var add=Yaw(b.nowAim)*Vector3.back*b.shy;
            if(heading==Vector3.zero || based<=0) return add;
            var inside=Quaternion.Inverse(Yaw(Facing))*(b.atBall-root);
            var home=b.rests[0].ball;
            Vector3 d=new(inside.x-home.x,0,inside.z-home.z),along=heading*(Vector3.Dot(heading,d)*(wide-1)-.045f*jogs);
            return add+Yaw(Facing)*(Yaw(bent)*(d+along)-d)*Ease(based);
        }

        // How far the steps of the clip differ from his real ones: in length and in direction.
        void Gauge(float dt)
        {
            float v=new Vector2(way.x,way.z).magnitude;
            var clip=new Vector3(0,0,Speed);
            float c=clip.magnitude;
            if(c<.3f || v<.2f) return;
            clip/=c;
            float bend=Mathf.Clamp(Mathf.DeltaAngle(Facing+Bearing(clip),Bearing(way)),-50,50);
            float w=heading==Vector3.zero ? 1 : Fade(dt,.05f);
            heading=clip;
            bent=Mathf.Lerp(bent,bend,w);
            wide=Mathf.Lerp(wide,Mathf.Clamp(v/(c*Mathf.Max(.3f,Beat)),.3f,1.35f),w);
        }

        // --- the ground -----------------------------------------------------------------------------------

        // One ray a frame, for the boot that needs it most.
        void Sense(Vector3 root,float dt)
        {
            float before=ground,comes=falls && grounded ? 1 : 0;
            ground=root.y;
            if(Near && !grounded && !free && way.y<-1 && feel(root+Vector3.up*.3f,.45f-way.y*.16f,out var below))
                comes=1-Mathf.Clamp01(((root.y-below.point.y)/-way.y-.03f)/.12f);
            reach=Mathf.MoveTowards(reach,comes,dt/(comes>0 ? .07f : .12f));
            if(!grounded || free || !Near)
            {
                Plane(left,before,dt);
                Plane(right,before,dt);
                return;
            }
            Aims(left,root);
            Aims(right,root);
            var b=left.asks ? left : right.asks ? right : !left.down && (right.down || (frame&1)==0) ? left : !right.down ? right : null;
            if(b!=null)
            {
                // It stands there now. Or: where it will come down, its toes there, and now and then what is right ahead of them: it must
                // not hit the next step.
                int k=b.asks ? 4 : b.asked++&3;
                Vector3 spot=b.ballNow,toes=Yaw(b.nowAim)*Vector3.forward;
                if(k==0) spot=b.aims;
                else if(k==2) spot=b.aims+toes*(b.shyTo+b.sole+.02f);
                else if(k!=4) b.felt=spot+=(b.steps ? (b.to-b.ballNow)*.2f : b.rush*.05f)+toes*b.sole;
                // On a steep slope he is much lower or higher by the time it comes down.
                float level=root.y+(k!=0 && k!=2 || b.steps ? 0 : Mathf.Clamp(way.y*Left(b),-1.6f,1.6f));
                var up=Vector3.up;
                if(feel(new Vector3(spot.x,level+.85f,spot.z),1.75f,out var hit) && hit.normal.y>.5f)
                {
                    level=Mathf.Clamp(hit.point.y,level-.6f,level+.5f);
                    up=hit.normal;
                }
                switch(k)
                {
                    case 0: b.there=level; b.slope=up; break;
                    case 2: b.shyTo=level-b.there>.07f+(1-b.slope.y) && b.slope.y>.98f ? Mathf.Max(.03f,b.sole) : 0; break;
                    case 4: b.there=level; b.slope=up; if(landed<.1f) b.floor=level; b.asks=false; break;
                    default: b.under=level; break;
                }
            }
            Level(left,dt);
            Level(right,dt);
        }

        void Plane(Boot b,float before,float dt)
        {
            // What was between the ground and the root goes with him into the air and fades there.
            b.floor=ground+(b.floor-before)*Mathf.Exp(-dt/.05f);
            Off(b,b.ballNow);
            b.below=b.there=b.coming=b.under=ground;
            b.floors=0;
            b.shyTo=0;
            b.normal=Vector3.Slerp(b.normal,Vector3.up,Fade(dt,.05f));
            b.slope=Vector3.up;
            b.asks=true;
        }

        // Seconds until it comes down: the clips all land at the same quarters.
        float Left(Boot b) => Mathf.Min(.45f,Mathf.Repeat((b.side<0 ? 0 : .125f)-phase,.25f)*length/Mathf.Max(.3f,Beat));

        // It leaves the ground here.
        static void Off(Boot b,Vector3 ball)
        {
            b.took=b.aims=b.felt=ball;
            b.below=b.there=b.coming=b.under=b.bare=b.floor;
            b.over=b.overs=b.air=0;
            b.asked=0;
            b.stairs=0;
            b.guess=true;
            b.flat=b.slope.y>.985f;
        }

        void Aims(Boot b,Vector3 root)
        {
            if(b.down) return;
            var toes=Yaw(b.nowAim)*Vector3.forward;
            b.aims=b.steps ? b.to : root+new Vector3(way.x,0,way.z)*Left(b)+Yaw(Facing)*b.lands-toes*b.shyTo;
            if(!b.guess) return;
            // Until the ground over there is known, it goes on as it is here.
            b.guess=false;
            var way0=b.aims-b.took;
            b.coming=b.there=b.below+Mathf.Clamp(-(b.slope.x*way0.x+b.slope.z*way0.z)/b.slope.y,-.6f,.6f);
        }

        // So much of its way lies behind a point.
        static float Gone(Boot b,Vector3 p)
        {
            float x=b.aims.x-b.took.x,z=b.aims.z-b.took.z,all=x*x+z*z;
            return all<.0036f ? Mathf.Clamp01(b.steps ? b.t : b.air*3) : ((p.x-b.took.x)*x+(p.z-b.took.z)*z)/all;
        }

        // From the ground it left to the ground it comes to, as far as it has come: on a slope that is the slope. Up a step it goes first
        // up and then ahead, down a step first ahead and then down. What still sticks out ahead of the toes lifts it over itself.
        void Level(Boot b,float dt)
        {
            if(b.down)
            {
                float miss=b.floor-b.there;
                Calm(ref miss,ref b.floors,60,dt);
                b.floor=b.there+miss;
            }
            else
            {
                b.air+=dt;
                b.coming=Mathf.Lerp(b.coming,b.there,Fade(dt,.03f));
                float rise=b.coming-b.below;
                b.stairs=Mathf.MoveTowards(b.stairs,b.flat && b.slope.y>.985f && Mathf.Abs(rise)>.05f ? 1 : 0,dt/.05f);
                float part=b.steps ? Mathf.Clamp01(b.t) : b.air/(b.air+Left(b)+.01f);
                float time=rise>0 ? Ease(Mathf.Min(1,part*2.1f)) : 1-Ease(Mathf.Min(1,(1-part)*1.8f));
                float line=b.below+rise*Mathf.Lerp(Mathf.Clamp(Gone(b,b.felt),0,1.25f),time,b.stairs);
                float over=Mathf.Clamp(b.under-line-.015f,0,.4f),miss=b.over-over;
                Calm(ref miss,ref b.overs,over>b.over ? 48 : 22,dt);
                b.over=over+miss;
                // Where it will be in this frame: it is fast.
                float gone=Mathf.Clamp01(Gone(b,b.steps ? b.ballNow : b.ballNow+b.rush*dt));
                b.bare=b.below+rise*gone+b.over;
                // Downhill the free leg hangs after him, it does not stay up where it was.
                if(rise<0) gone=Mathf.Max(gone,part*.9f);
                b.floor=b.below+rise*Mathf.Lerp(gone,time,b.stairs)+b.over;
                b.floors=0;
            }
            b.normal=Vector3.Slerp(b.normal,b.slope,Fade(dt,.05f));
        }

        // --- the weight ------------------------------------------------------------------------------------

        void Weight(float dt)
        {
            dt=Mathf.Min(dt,.05f);
            // He leans into what changes his speed: forwards when he sets off, back when he stops, inwards in a curve. About a degree for
            // every metre per second squared.
            var goal=new Vector3(way.x-slow.x,0,way.z-slow.z)*(cart ? 1.2f : crouched ? 2 : 3.6f);
            if(!grounded || free) goal=Vector3.zero;
            goal=Vector3.ClampMagnitude(goal,10);
            const float w=13;
            tipSpeed+=((goal-tipping)*(w*w)-tipSpeed*(2*.72f*w))*dt;
            tipping+=tipSpeed*dt;

            // The knees: a landing, a stop and the push of a start go into them, spread over some frames as in a real leg.
            int n=Mathf.Clamp(Mathf.CeilToInt(dt*100),1,8);
            float h=dt/n;
            for(int i=0;i<n;i++)
            {
                float part=hit*Fade(h,.03f);
                hit-=part;
                sagSpeed+=part+(-11*11*sag-2*.85f*11*sagSpeed)*h;
                sag+=sagSpeed*h;
            }
            sag=Mathf.Clamp(sag,-.03f,.26f);

            // Now one leg carries, now the other.
            bool rests0=!walks && pose==0 && grounded && !free && !turns;
            shiftAt-=dt;
            if(!rests0) shiftAt=Mathf.Max(shiftAt,.5f);
            else if(shiftAt<=0)
            {
                shiftAt=rests[person]*(.75f+.6f*Chance());
                loadTo=-loadTo;
                Relax(loadTo>0 ? left : right);
            }
            load=Mathf.MoveTowards(load,walks || pose!=0 ? 0 : loadTo,dt*(walks ? 5 : 1.5f));
        }

        void Hips(Vector3 root,bool on,bool stance,float dt)
        {
            var at=hips.position;
            var turn=hips.rotation;
            var forward=Yaw(Facing)*Vector3.forward;
            var want=Vector3.zero;
            float roll=0;
            if(stance)
            {
                // Over the boots that carry, wherever they stand.
                float w=Ease(Mathf.Abs(load))*Mathf.Sign(load)*.18f;
                float l=left.steps ? -.16f : 0,r=right.steps ? -.16f : 0;
                float wr=Mathf.Clamp(.5f+w+(r-l),.2f,.8f);
                Vector3 hl=Yaw(Facing)*Home(left).ball,hr=Yaw(Facing)*Home(right).ball;
                want=Vector3.Lerp(left.ballNow-hl,right.ballNow-hr,.5f)-root;
                want+=(right.ballNow-left.ballNow)*(wr-.5f);
                want.y=0;
                want=Vector3.ClampMagnitude(want,.13f);
                roll=Ease(Mathf.Abs(load))*Mathf.Sign(load)*3.2f;
            }
            sway=Vector3.Lerp(sway,want,Fade(dt,stance ? .085f : .06f));
            Roll=Mathf.Lerp(Roll,roll,Fade(dt,.2f));
            float lean=tipping.magnitude;
            var over=lean>.01f ? tipping/lean : forward;
            float s=Mathf.Sin(lean*Mathf.Deg2Rad)*tall;
            // Who bends the knees sits back a little and brings the chest forward.
            at+=sway+over*(s*.5f)-forward*(sag*.22f);
            raised=Mathf.Lerp(raised,on && walks && !crouched && !cart ? sector==Way.Back ? .06f : .02f*jogs : 0,Fade(dt,.1f));
            at.y+=raised-sag-s*s*.12f;
            // Under a load the knees never quite straighten, and each boot that comes down gives a little more.
            if(bears>0 && !crouched) at.y-=bears*(.03f+(walks ? .014f*(1+Mathf.Cos(Stride01*4*Mathf.PI-1.1f)) : 0));
            if(Brace>0 && stance) at.y-=.07f*Brace;
            if(Squat>0) at+=Vector3.down*Squat-forward*(.3f*Squat);
            turn=Quaternion.AngleAxis(lean*.55f,Vector3.Cross(Vector3.up,over))*Quaternion.AngleAxis(Roll,forward)*
                Quaternion.AngleAxis(sag*60,Yaw(Facing)*Vector3.right)*turn;
            hips.SetPositionAndRotation(at,turn);
            // Legs that do not reach the ground: the hips go down to them.
            left.lack=Short(left);
            right.lack=Short(right);
            float need=Mathf.Max(left.lack,right.lack);
            if(walks) need=Mathf.Max(need,Mathf.Max(Soon(left),Soon(right)));
            // On a slope or on steps they go far down, and in the curve of a run. Nobody does that who jogs on flat ground.
            float uneven=Mathf.Max(Mathf.Abs(left.floor-right.floor),
                Mathf.Max(Mathf.Abs(left.there-left.floor),Mathf.Abs(right.there-right.floor)));
            need=on ? Mathf.Clamp(need,0,walks ? Mathf.Lerp(.075f,.2f,Mathf.Max(uneven/.08f,(quick-4.5f)/2)) : .2f) : 0;
            float more=give-need;
            Calm(ref more,ref giving,more<0 ? 26 : 9,dt);
            give=Mathf.Max(0,need+more);
            if(give>.0005f) hips.position=at-Vector3.up*give;
        }

        // The heel of a boot behind him may rise before the hips have to come down, the one in front of him stays on the ground.
        float Raise(Boot b,Vector3 hip)
        {
            if(b.steps) return 0;
            // For somebody who stands, in front is where he looks.
            var goes=Vector3.ClampMagnitude(new Vector3(way.x,0,way.z)*2,1);
            float goes01=goes.magnitude,ahead=Vector3.Dot(b.ballNow-hip,goes+Yaw(Facing)*Vector3.forward*(1-goes01));
            return 42*Mathf.Clamp01((Mathf.Lerp(.02f,.22f,goes01)-ahead)/.3f);
        }

        // So much is missing between hip and ankle, measured downwards.
        float Short(Boot b)
        {
            var hip=b.thigh.position;
            float most=(b.upper+b.lower)*Straight;
            var ankle=Heel(b,hip,most,Raise(b,hip),out _);
            float x=ankle.x-hip.x,z=ankle.z-hip.z,flat=x*x+z*z,y=hip.y-ankle.y;
            if(flat+y*y<=most*most) return 0;
            // A leg in the air may hang. It counts from the moment it is about to come down.
            return (flat>=most*most*.95f ? .26f : y-Mathf.Sqrt(most*most-flat))*(1-Mathf.Clamp01((b.high-.03f)/.12f));
        }

        // The same for a boot that is about to come down, at the place where it will. Downhill he is in the knees before it lands.
        float Soon(Boot b)
        {
            if(b.down || b.steps) return 0;
            float time=Left(b),w=1-Mathf.Clamp01((time-.05f)/.12f);
            if(w<=0) return 0;
            var tilt=Quaternion.FromToRotation(Vector3.up,b.slope);
            Vector3 hip=b.thigh.position+way*time,ankle=b.aims-tilt*(Yaw(b.nowAim)*(b.rests[0].foot*b.ball));
            ankle.y+=b.there-b.aims.y;
            float most=(b.upper+b.lower)*Straight,x=ankle.x-hip.x,z=ankle.z-hip.z,flat=x*x+z*z,y=hip.y-ankle.y;
            return flat>=most*most*.9f ? 0 : Mathf.Max(0,y-Mathf.Sqrt(most*most-flat))*w;
        }

        // Turns the boot on its ball until the leg reaches it. Gives the ankle and the degrees.
        static Vector3 Heel(Boot b,Vector3 hip,float most,float limit,out float angle)
        {
            angle=0;
            var to=hip-b.at;
            if(limit<=0 || to.sqrMagnitude<=most*most) return b.at;
            var right=Yaw(b.nowAim)*Vector3.right;
            Vector3 r=b.at-b.ballNow,h=hip-b.ballNow;
            float rs=Vector3.Dot(r,right),hs=Vector3.Dot(h,right);
            r-=right*rs;
            h-=right*hs;
            float rl=r.magnitude,hl=h.magnitude;
            if(rl<.02f || hl<.02f) return b.at;
            float c=(rl*rl+hl*hl+(rs-hs)*(rs-hs)-most*most)/(2*rl*hl);
            float now=Vector3.SignedAngle(r,h,right),end=c>=1 ? 0 : Mathf.Acos(Mathf.Max(-1,c))*Mathf.Rad2Deg;
            angle=Mathf.Clamp(now-end,0,limit);
            return b.ballNow+right*rs+Quaternion.AngleAxis(angle,right)*r;
        }

        void Leg(Boot b,float dt)
        {
            var hip=b.thigh.position;
            float full=b.upper+b.lower;
            Heel(b,hip,full*Straight,Raise(b,hip),out float up);
            b.raised=Mathf.Lerp(b.raised,up,Fade(dt,.03f));
            var turn=b.now;
            var toes=b.nowToes;
            var ankle=b.at;
            if(b.raised>.05f)
            {
                var peel=Quaternion.AngleAxis(b.raised,Yaw(b.nowAim)*Vector3.right);
                turn=peel*turn;
                ankle=b.ballNow+peel*(ankle-b.ballNow);
            }
            // On a slope the sole lies on it, and swings along it. High up it does not matter.
            if(b.normal.y<.9995f)
            {
                float near=1-.6f*Mathf.Clamp01((b.high-.1f)/.25f);
                var tilt=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,b.normal),near);
                ankle=b.ballNow+tilt*(ankle-b.ballNow);
                turn=tilt*turn;
                toes=tilt*toes;
            }
            var to=ankle-hip;
            float d=to.magnitude;
            if(d<.05f) return;
            to/=d;
            // The last bit before a leg is straight comes slowly, or the knee would snap.
            float soft=full*.975f,rest=full*.02f;
            if(d>soft) d=soft+rest*(1-Mathf.Exp(-(d-soft)/rest));
            d=Mathf.Max(d,full*.44f);
            Reach(b,hip,to,d,dt);
            b.foot.rotation=turn;
            b.keepers[2].Keep(dt);
            b.toes.rotation=toes;
            b.keepers[3].Keep(dt);
            if(based<1) return;
            // Joints that were held back may have left a sole in the ground, or let the toes drag over it.
            float under=Under(b);
            b.guard=under>b.guard ? Mathf.Min(under,b.guard+2.6f*dt) : Mathf.Lerp(b.guard,under,Fade(dt,.04f));
            under=b.guard;
            if(under<.002f) return;
            turn=b.foot.rotation;
            toes=b.toes.rotation;
            to=b.foot.position+Vector3.up*under-hip;
            d=Mathf.Clamp(to.magnitude,full*.4f,full*.995f);
            Reach(b,hip,to.normalized,d,0);
            b.foot.rotation=turn;
            b.toes.rotation=toes;
            foreach(var k in b.keepers) k.Again(dt);
        }

        // Thigh and shin bring the ankle this way and so far from the hip.
        void Reach(Boot b,Vector3 hip,Vector3 to,float d,float dt)
        {
            // The knee stays on the side where the clip has it. A straight leg bends to where the boot points.
            Vector3 knee=b.shin.position,clip=(b.foot.position-hip).normalized;
            var bend=Quaternion.FromToRotation(clip,to)*Vector3.ProjectOnPlane(knee-hip,clip)+
                Vector3.ProjectOnPlane(Yaw(b.nowAim)*Vector3.forward,to)*.05f;
            float along=(b.upper*b.upper+d*d-b.lower*b.lower)/(2*d);
            var joint=hip+to*along+bend.normalized*Mathf.Sqrt(Mathf.Max(0,b.upper*b.upper-along*along));
            b.thigh.rotation=Quaternion.FromToRotation(knee-hip,joint-hip)*b.thigh.rotation;
            if(dt>0) b.keepers[0].Keep(dt);
            var at=b.shin.position;
            b.shin.rotation=Quaternion.FromToRotation(b.foot.position-at,hip+to*d-at)*b.shin.rotation;
            if(dt>0) b.keepers[1].Keep(dt);
        }

        // So deep is a part of the sole below the ground.
        static float Under(Boot b)
        {
            Vector3 a=b.foot.position,n=b.slope;
            var turn=b.foot.rotation;
            float most=0,level=b.down ? b.floor-.004f : b.bare-.004f+.022f*Mathf.Clamp01(b.air/.06f)*Mathf.Clamp01(b.high/.05f);
            for(int i=0;i<3;i++)
            {
                var p=i==0 ? a+turn*b.heel : i==1 ? a+turn*b.ball : b.toes.position+b.toes.rotation*b.tip;
                most=Mathf.Max(most,level-(n.x*(p.x-b.ballNow.x)+n.z*(p.z-b.ballNow.z))/n.y-p.y);
            }
            return Mathf.Min(most,.35f);
        }

        // The skirts of a long coat lie on the thighs. The clips know only their own thighs.
        void Coat(Boot b,float weight,float dt)
        {
            var pelvis=hips.rotation;
            var straight=pelvis*body;
            var leg=Quaternion.Inverse(straight)*(b.shin.position-b.thigh.position).normalized;
            float lift=Mathf.Atan2(leg.z,-leg.y)*Mathf.Rad2Deg,out0=Mathf.Asin(Mathf.Clamp(leg.x,-1,1))*Mathf.Rad2Deg;
            // Who strafes throws the thigh outward by up to 53 degrees. Inward the other leg is in the way.
            out0=b.side*Mathf.Clamp(b.side*out0,-28,45);
            // The cloth on the other side of the leg is drawn along a little, or one would look into the coat.
            // On a thigh that is almost level, of somebody who sits, it lies and does not stand off.
            // As soon as the leg lifts or goes outward the cloth gives way to the side, and the back half goes outward with the leg.
            float over=Mathf.Max(0,lift-50),most=lift-over,away=b.side*out0,
                wide=b.side*(.04f*Mathf.Clamp01(lift/50)+.03f*Mathf.Clamp01(away/25));
            b.front.Hang(pelvis,straight,lift>0 ? 2+most*(.78f+.0024f*most)+over*.75f : lift*.55f,-1,out0,wide,weight,dt);
            b.behind.Hang(pelvis,straight,lift<0 ? 1-lift*.8f : -lift*.2f,1,away>0 ? out0 : out0*.5f,wide,weight,dt);
        }
    }
}
