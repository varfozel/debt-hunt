using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The arms of a body as long as they hold nothing, and the one with the lamp. The clips carry them stiffly, far from a thick coat.
    // Here they hang beside it, bend and swing with the steps, and come after the body when that starts, stops or turns.
    // Runs when the back and the head are done and before anything takes a hand away.
    internal sealed class CampaignArms
    {
        // One way of carrying the arms, in degrees. The upper arm: how far ahead, how far to and fro, how far from the coat. The elbow:
        // how much bent, how much more with the arm in front. The forearm: how far towards the middle, and how much more in front.
        struct Carriage
        {
            internal float ahead,swing,wide,bend,more,inward,across;
            internal Carriage(float ahead,float swing,float wide,float bend,float more,float inward,float across)
            {
                this.ahead=ahead;
                this.swing=swing;
                this.wide=wide;
                this.bend=bend;
                this.more=more;
                this.inward=inward;
                this.across=across;
            }
            internal static Carriage Mix(in Carriage a,in Carriage b,float w) => new(a.ahead+(b.ahead-a.ahead)*w,
                a.swing+(b.swing-a.swing)*w,a.wide+(b.wide-a.wide)*w,a.bend+(b.bend-a.bend)*w,a.more+(b.more-a.more)*w,
                a.inward+(b.inward-a.inward)*w,a.across+(b.across-a.across)*w);
        }

        static readonly Carriage Hangs=new(3,0,11,18,0,8,0),Strolls=new(-1,15,11,25,7,8,4),Jogs=new(-9,24,13,84,9,11,17),
            Runs=new(-11,36,14,92,12,10,14),Backs=new(-3,8,12,38,4,10,4);

        // Nobody carries his arms like the next one. The heavy one needs more room beside the coat.
        static readonly float[] wides={4,0,0,.5f},bends={4,0,7,-2},swings={.92f,1,1.08f,1.04f};

        sealed class Arm
        {
            internal readonly Transform shoulder,upper,lower,palm,fist;
            internal readonly int side; // -1 left, 1 right
            // Every bone as it lies on its own direction and on the hinge of the elbow, measured on somebody who stands.
            readonly Quaternion upperIn,lowerIn,palmIn,fistIn;
            readonly float neutral; // so far the forearm rolls until the thumb points where the elbow bends to
            internal float lag,lagging;

            internal bool Whole => upper && lower && palm && fist;

            internal Arm(Dictionary<string,Transform> bones,string name,int side)
            {
                this.side=side;
                shoulder=CampaignBodies.Bone(bones,name+"Shoulder");
                upper=CampaignBodies.Bone(bones,name+"UpperArm");
                lower=CampaignBodies.Bone(bones,name+"LowerArm");
                palm=CampaignBodies.Bone(bones,name+"Hand");
                fist=CampaignBodies.Bone(bones,"Hand_"+name[0]);
                if(!Whole) return;
                Vector3 u=(lower.position-upper.position).normalized,f=(palm.position-lower.position).normalized;
                var h=Vector3.Cross(f,u).normalized;
                upperIn=Quaternion.Inverse(Quaternion.LookRotation(u,h))*upper.rotation;
                lowerIn=Quaternion.Inverse(Quaternion.LookRotation(f,h))*lower.rotation;
                palmIn=Quaternion.Inverse(lower.rotation)*palm.rotation;
                fistIn=Quaternion.Inverse(palm.rotation)*fist.rotation;
                neutral=Roll(fist.forward,f*Vector3.Dot(u,f)-u,f);
            }

            static float Roll(Vector3 from,Vector3 to,Vector3 around) =>
                Vector3.SignedAngle(Vector3.ProjectOnPlane(from,around),Vector3.ProjectOnPlane(to,around),around);

            // Angles to directions, for a chest that looks this way.
            internal void Aim(Quaternion chest,in Carriage how,float ahead,float bend,float inward,out Vector3 u,out Vector3 f)
            {
                var q=chest*Quaternion.AngleAxis(side*how.wide,Vector3.forward)*Quaternion.AngleAxis(-ahead,Vector3.right)*
                    Quaternion.AngleAxis(-side*inward,Vector3.up);
                u=q*Vector3.down;
                f=q*(Quaternion.AngleAxis(-bend,Vector3.right)*Vector3.down);
            }

            // Lays the arm along two directions, the palm turned down by so much.
            internal void Lay(Vector3 u,Vector3 f,float down,float weight)
            {
                var h=Vector3.Cross(f,u).normalized;
                var half=Quaternion.AngleAxis((neutral+side*down)*.5f,f);
                var b=half*Quaternion.LookRotation(f,h)*lowerIn;
                Put(Quaternion.LookRotation(u,h)*upperIn,b,half*b*palmIn,weight);
            }

            // The same with a fist that has to be exactly so. The forearm takes half of the turn it needs.
            internal void Hold(Vector3 u,Vector3 f,Quaternion grip,float weight)
            {
                var h=Vector3.Cross(f,u).normalized;
                var b=Quaternion.LookRotation(f,h)*lowerIn;
                b=Quaternion.AngleAxis(Roll(b*palmIn*fistIn*Vector3.forward,grip*Vector3.forward,f)*.5f,f)*b;
                Put(Quaternion.LookRotation(u,h)*upperIn,b,grip*Quaternion.Inverse(fistIn),weight);
            }

            void Put(Quaternion a,Quaternion b,Quaternion c,float weight)
            {
                var low=Quaternion.Slerp(lower.localRotation,Quaternion.Inverse(a)*b,weight);
                var end=Quaternion.Slerp(palm.localRotation,Quaternion.Inverse(b)*c,weight);
                upper.rotation=Quaternion.Slerp(upper.rotation,a,weight);
                lower.localRotation=low;
                palm.localRotation=end;
            }
        }

        readonly Arm left,right;
        readonly int person;
        Carriage now=Hangs;
        Quaternion chest=Quaternion.identity;
        float yaw,rate,effort,breath,along=1;
        bool live;
        int frame=-9;

        internal bool Whole => left.Whole && right.Whole;

        internal CampaignArms(Dictionary<string,Transform> bones,int person)
        {
            left=new Arm(bones,"Left",-1);
            right=new Arm(bones,"Right",1);
            this.person=Mathf.Clamp(person-1,0,3);
            breath=this.person*.31f;
        }

        static float Fade(float dt,float time) => 1-Mathf.Exp(-dt/time);
        // So far through a step: 1 with the left boot coming down.
        static float Wave(float at) => Mathf.Cos(at*2*Mathf.PI);

        // Quiet when he stands, fast and deep after a run, and that fades slowly. Degrees the chest lifts.
        internal float Breath(float pace,float dt)
        {
            float want=pace>5.5f ? 1 : pace>3 ? .4f : 0;
            effort=Mathf.MoveTowards(effort,want,dt*(want>effort ? .13f : .05f));
            breath=Mathf.Repeat(breath+dt*Mathf.Lerp(.23f,.66f,effort),1);
            return Wave(breath)*Mathf.Lerp(.7f,2,effort);
        }

        // easyLeft, easyRight: how much of an arm has nothing else to do.
        internal void Pose(CampaignSteps steps,float easyLeft,float easyRight,float lift,float dt)
        {
            if(Time.frameCount>frame+1) live=false;
            frame=Time.frameCount;
            var across=right.upper.position-left.upper.position;
            float faces=Mathf.Atan2(-across.z,across.x)*Mathf.Rad2Deg;
            chest=Quaternion.AngleAxis(faces,Vector3.up);
            float v=new Vector2(steps.Pace.x,steps.Pace.z).magnitude;
            var goal=!steps.Walks ? Hangs : steps.Backs ? Backs :
                v>4 ? Carriage.Mix(Jogs,Runs,Mathf.Clamp01((v-4.2f)/2.4f)) : Carriage.Mix(Strolls,Jogs,steps.Jogs);
            now=live ? Carriage.Mix(now,goal,Fade(dt,.11f)) : goal;
            along=Mathf.Lerp(along,steps.Backs ? -1 : 1,live ? Fade(dt,.1f) : 1);

            // What hangs on the body comes after it.
            float turns=live ? Mathf.DeltaAngle(yaw,faces)/dt : 0,before=rate;
            rate=live ? Mathf.Lerp(rate,Mathf.Clamp(turns,-700,700),Fade(dt,.05f)) : 0;
            yaw=faces;
            float push=Vector3.Dot(steps.Push,chest*Vector3.forward)*Mathf.Lerp(31,17,steps.Jogs),jerk=live ? rate-before : 0;
            Trail(left,push,jerk,dt);
            Trail(right,push,jerk,dt);
            live=true;

            for(int i=0;i<2;i++)
            {
                var a=i==0 ? left : right;
                // Breath lifts the shoulders.
                if(a.shoulder) a.shoulder.rotation=Quaternion.AngleAxis(a.side*lift*1.1f,chest*Vector3.forward)*a.shoulder.rotation;
                float easy=i==0 ? easyLeft : easyRight;
                if(easy<=0) continue;
                // The arm goes with the other leg.
                float stride=steps.Stride01,way=a.side*along,front=way*Wave(stride-.02f),late=way*Wave(stride-.08f);
                float slow=Time.time*.17f+person*7+i*3.7f;
                float idle=Mathf.PerlinNoise(slow,person)-.5f,other=Mathf.PerlinNoise(person,slow)-.5f;
                var how=now;
                how.wide+=wides[person]-front*how.across*.08f+30*steps.Sag+Mathf.Min(7,rate*rate*.00006f)+other*1.6f;
                float ahead=how.ahead+how.swing*swings[person]*front+a.lag+idle*3;
                float bend=how.bend+bends[person]*(i==0 ? 1 : .6f)+how.more*late+80*steps.Sag+.35f*a.lag+other*5
                    -3*steps.Jogs*Wave(2*(stride-.2f));
                a.Aim(chest,how,Mathf.Clamp(ahead,-62,70),Mathf.Clamp(bend,8,125),how.inward+how.across*front,out var u,out var f);
                a.Lay(u,f,Mathf.Lerp(14,6,steps.Jogs),easy);
            }
        }

        // What holds something does not swing. It gives with every step and comes after the body like the other one.
        internal void Carry(CampaignSteps steps,float weight)
        {
            if(weight<=0 || !live) return;
            float stride=steps.Stride01,sway=now.swing*.16f*Wave(stride-.02f)+right.lag*.45f;
            float jolt=steps.Walks ? (1+2.5f*steps.Jogs)*Wave(2*(stride-.2f)) : 0;
            var hinge=chest*Vector3.right;
            right.upper.rotation=Quaternion.AngleAxis(-sway*weight,hinge)*right.upper.rotation;
            right.lower.rotation=Quaternion.AngleAxis((sway*.6f+jolt)*weight,hinge)*right.lower.rotation;
        }

        // An arm is a pendulum with a muscle around it: a body that starts leaves it behind, a body that stops throws it forward, and
        // when the chest turns, both stay where they were for a moment.
        static void Trail(Arm a,float push,float jerk,float dt)
        {
            dt=Mathf.Min(dt,.04f);
            const float w=7.2f;
            a.lagging+=(-w*w*a.lag-2*.42f*w*a.lagging-push)*dt+a.side*jerk*.2f;
            a.lag=Mathf.Clamp(a.lag+a.lagging*dt,-32,32);
        }

        // The fist with the lamp. Its tube stands upright in it and the light leaves it away from the forearm. The upper arm stays beside
        // the ribs, elbow and forearm aim, and at a run all of it comes closer and swings less than the free arm.
        internal void Light(CampaignSteps steps,Vector3 beam,float weight)
        {
            if(weight<=0) return;
            float jog=steps.Jogs,stride=steps.Stride01;
            float up=Mathf.Asin(Mathf.Clamp(beam.y,-1,1))*Mathf.Rad2Deg,look=Mathf.Atan2(beam.x,beam.z)*Mathf.Rad2Deg;
            float bob=now.swing*.2f*-Wave(stride-.02f),jolt=jog*Wave(2*(stride-.2f));
            var how=now;
            how.wide=10+wides[person]+20*steps.Sag+jog*2;
            left.Aim(chest,how,Mathf.Lerp(15,4,jog)+up*.12f+bob+left.lag*.35f,90,0,out var u,out _);
            // A hand that closes around an upright tube points higher than the light does.
            float rise=Mathf.Clamp(18+up*.85f-2.5f*jolt+left.lag*.2f,-42,68);
            var f=Quaternion.Euler(-rise,look+Mathf.Lerp(14,19,jog),0)*Vector3.forward;
            var tube=Quaternion.AngleAxis(-8,beam)*Vector3.ProjectOnPlane(Vector3.up+chest*Vector3.back*.2f,beam);
            left.Hold(u,f,Quaternion.LookRotation(tube,-beam),weight);
        }
    }
}
