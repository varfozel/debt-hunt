using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // One raven and how it moves. It has weight: a curve needs a lean, a climb needs hard beats, and what wants to stop has to land.
    // The flocks beside the roads, the three over the den and the dead friends over the forest are all moved by this.
    internal sealed class CampaignRaven
    {
        const float G=9.81f,Rad=Mathf.Deg2Rad,Deg=Mathf.Rad2Deg;
        const float Hang=.17f;                              // the body is so high above the pivot, on its legs and in the air
        const float Lift=.2f,Touch=.72f,Folded=1.2f;        // seconds of a take-off until the feet leave, of a landing until they stand and the wings are shut
        const float Cruise=9.4f,Lean=48,Tight=60;           // metres per second, degrees
        const float Unseen=205,Small=130;                   // metres: its last level of detail ends at 200, and sitting it is a few pixels from here on
        const float Dusk=8;                                 // seconds in which the ones over the den go home

        static readonly int Flying=Animator.StringToHash("Fly"),Sailing=Animator.StringToHash("Glide"),Leaning=Animator.StringToHash("Bank"),
            Rhythm=Animator.StringToHash("Beat"),Force=Animator.StringToHash("Power"),Start=Animator.StringToHash("Seed"),Pace=Animator.StringToHash("Pace"),
            Feeding=Animator.StringToHash("Ground"),Beating=Animator.StringToHash("Flap"),Walking=Animator.StringToHash("Walk"),Hopping=Animator.StringToHash("Hop");

        enum Does { Sits, Goes, Leaps, Flies, Lands, Gone }
        enum Aim { Rise, Circle, Leave, Come }
        enum Gait { None, Walk, Hop }

        readonly CampaignState state;
        readonly Transform body;
        readonly Animator anim;
        readonly float own,pace;                            // what makes this one another than the next
        uint dice;

        Does does;
        Aim aim;
        float time,alarm=-1;

        // In the air.
        Vector3 at;                                         // the middle of its body
        float yaw,slope,slopeRate,speed,roll,rollRate;      // degrees and metres per second
        float climbing,gaining;
        float work,power,sail,fresh,held,air;
        bool sails;
        float way,look,course,clear=99;
        bool blocked;
        Vector3 centre;                                     // of the circle it draws, with the height of the circle
        float radius,sense,stay;

        // On the ground.
        internal Vector3 Home { get; private set; }         // where it was told to sit
        Vector3 seat,spot,goal;                             // seat: the free spot beside it, when a boulder or a fallen trunk lies there
        Quaternion slant=Quaternion.identity;
        float tilt=1,rest;
        Gait gait;
        int steps;
        bool hurry;
        float hopTurn,hopLong,hopped;

        // The last metres to the ground.
        Vector3 gate,touch,from,into,flare,over,outof;
        float glide,span,arch;
        bool inward,wide,braked;

        internal CampaignRaven(CampaignState state,Transform body,Animator anim,float own)
        {
            (this.state,this.body,this.anim,this.own)=(state,body,anim,own);
            dice=(uint)(own*65521)*2654435761u+7;
            sky.RemoveAll(r=>!r.body);
            pace=.92f+.16f*Mathf.Repeat(own*10.2f,1);
            if(!anim) return;
            // Each begins at another place of its 22 s on the ground and lives a little faster or slower, or the flock pecks in step.
            anim.SetFloat(Start,own);
            anim.SetFloat(Pace,pace);
        }

        // Its own dice: the ones of the game stay as they are, wherever a bird is looked at.
        float Dice(float low,float high)
        {
            dice^=dice<<13;
            dice^=dice>>17;
            dice^=dice<<5;
            return low+(high-low)*(dice&0xffffff)/0x1000000;
        }

        static float Bearing(Vector3 v) => Mathf.Atan2(v.x,v.z)*Deg;
        static Vector3 Ahead(float bearing) => Quaternion.Euler(0,bearing,0)*Vector3.forward;
        static float Flat(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;

        // --- orders ---------------------------------------------------------------------------------------

        // At once. Whoever calls this knows that nobody is looking.
        internal void Sit(Vector3 where)
        {
            Home=seat=spot=where;
            alarm=-1;
            // Under the world, that is where things wait that are not in the game yet.
            if(where.y<-100) { Leave(); return; }
            seat=spot=Beside(where);
            does=Does.Sits;
            roll=slope=speed=air=0;
            tilt=1;
            rest=Dice(3,14);
            sky.Remove(this);
            yaw=body.eulerAngles.y;
            slant=Slant(spot);
            Stand();
            if(body.gameObject.activeSelf) Feed();
        }

        // The flocks are laid out beside the roads without a look at what lies there. Whoever would sit in a boulder takes the next free spot.
        Vector3 Beside(Vector3 p)
        {
            for(int i=0;i<60;i++)
            {
                var q=p+Ahead(i*137.5f)*(.26f*Mathf.Sqrt(i));
                q.y=Soil(q);
                if(Sweep(q+Vector3.up*3.2f,Vector3.down,.16f,3,true)>2.99f) return q;
            }
            return p;
        }

        // Somebody runs. It understands after a moment, leaps and flies the given way, then it circles over the place for a while and leaves.
        internal void Startle(float after,float bearing,Vector3 place,float seconds)
        {
            if(does==Does.Gone) return;
            alarm=after;
            way=bearing+(own-.5f)*30;
            stay=seconds;
            Ring(place,12+own*9,Tops*.9f+own*6,Mathf.Repeat(own*7,1)<.8f ? 1 : -1);
        }

        // It has been quiet for a while. Whoever is far away sees a flock come in over the trees, one after the other.
        internal void Return(Vector3 eye,float bearing)
        {
            if(does!=Does.Gone || Home.y<-100) return;
            var to=Home-eye;
            to.y=0;
            if(to.magnitude>150) { Sit(Home); return; }
            var start=eye+Ahead(Bearing(to)+(own-.5f)*30)*Unseen;
            start.x=Mathf.Clamp(start.x,-500,500);
            start.z=Mathf.Clamp(start.z,-500,500);
            if(Flat(start,eye)<Unseen-3) { Sit(Home); return; }
            // One after the other, the last one is a hundred metres behind.
            start+=Ahead(Bearing(to))*(own*90);
            start.y=Mathf.Max(Soil(start),Home.y)+Tops+4+own*6;
            Appear(start,Bearing(-to));
            aim=Aim.Come;
            inward=false;
            way=bearing+(own-.5f)*8;
            touch=Beside(seat-Ahead(way+180)*.4f);
            // It stays over the trees until it can glide down along the lane, as steep as that goes without getting too fast.
            float off=30;
            for(int i=0;i<3;i++)
            {
                gate=Home+Ahead(way)*off;
                gate.y=Mathf.Max(Soil(gate)+Tops*.85f,Home.y+9);
                off=Mathf.Clamp(9+(gate.y-Home.y)/.78f,20,46);
            }
            wide=Mathf.Abs(Mathf.DeltaAngle(Bearing(gate-start),way+180))>50;
        }

        // Draws its circles until somebody sends it home. From far away one sees where something has died.
        internal void Watch(Vector3 place,Vector3 eye)
        {
            Ring(place,15+own*11,Tops+2+own*8,own<.7f ? 1 : -1);
            float a=own*360;
            var start=centre+Ahead(a)*radius;
            // He stands too near to see it appear out of nothing, so it comes from afar.
            if(Flat(start,eye)<Unseen) (start,a)=(new Vector3(eye.x,centre.y,eye.z)+Ahead(a)*Unseen,a+90);
            stay=float.MaxValue;
            Appear(start,a+90*sense);
            aim=Aim.Circle;
        }

        // It breaks off its circles. Whoever comes near sees it go up and away from him, at the end of the day they go home one by one.
        internal void Dismiss(Vector3 from,bool fright)
        {
            if(aim!=Aim.Circle || alarm>=0 || !fright && stay<=Dusk) return;
            way=Bearing(at-from)+(own-.5f)*30;
            if(fright) alarm=.1f+own*.9f;
            else stay=own*Dusk;
        }

        // It is in the air from the first moment on.
        internal void Appear(Vector3 where,float bearing)
        {
            does=Does.Flies;
            at=where;
            yaw=bearing;
            slope=slopeRate=roll=rollRate=climbing=gaining=fresh=0;
            speed=Cruise;
            air=1;
            tilt=0;
            time=0;
            look=own*.09f;
            alarm=-1;
            sails=false;
            work=.25f;
            drift=Vector3.zero;
            Wear(0);
            body.gameObject.SetActive(true);
            if(!sky.Contains(this)) sky.Add(this);
            if(!anim) return;
            anim.SetBool(Flying,true);
            anim.Play(Beating,0,own);
        }

        void Ring(Vector3 place,float wide,float high,float side)
        {
            (radius,sense)=(wide,side);
            centre=place+Ahead(own*360)*(own*5);
            // High enough on the side of the hill too.
            float top=Mathf.Max(Soil(centre),place.y);
            for(int i=0;i<8;i++) top=Mathf.Max(top,Soil(centre+Ahead(i*45)*wide));
            centre.y=top+high;
        }

        internal bool Away => does==Does.Gone;
        internal bool Aloft => does is Does.Leaps or Does.Flies or Does.Lands;

        internal void Leave()
        {
            does=Does.Gone;
            sky.Remove(this);
            body.gameObject.SetActive(false);
        }

        // --- every frame ----------------------------------------------------------------------------------

        internal void Step(float dt,Vector3 eye)
        {
            if(dt<=0 || does==Does.Gone) return;
            // Nobody leaps out of the middle of a hop, and once it has pushed off for one it cannot crouch either.
            if(alarm>=0 && (alarm-=dt)<0) { if(does==Does.Goes && gait==Gait.Hop && time is >.04f and <.42f) alarm=0; else Leap(); }
            if(does is Does.Sits or Does.Goes)
            {
                bool seen=(spot-eye).sqrMagnitude<Small*Small;
                if(body.gameObject.activeSelf!=seen)
                {
                    body.gameObject.SetActive(seen);
                    if(seen) Feed();
                }
                if(!seen) return;
            }
            switch(does)
            {
                case Does.Sits:
                    if((rest-=dt)<0) Wander();
                    break;
                case Does.Goes:
                    Go(dt*pace);
                    break;
                case Does.Leaps:
                    time+=dt;
                    // It pushes itself off towards the lane. What it looked at before is often the trunk next to it.
                    float u=Mathf.SmoothStep(0,1,(time-.04f)/(Lift-.04f));
                    yaw+=hopTurn*(u-hopped);
                    hopped=u;
                    Stand();
                    if(time>=Lift) LiftOff();
                    break;
                case Does.Flies:
                    Fly(dt,eye);
                    break;
                case Does.Lands:
                    Land(dt);
                    break;
            }
        }

        // --- on the ground ----------------------------------------------------------------------------------

        void Feed()
        {
            does=Does.Sits;
            gait=Gait.None;
            if(!anim) return;
            anim.SetBool(Flying,false);
            // With a time, or a step that it was about to begin when it was put away goes on without it.
            anim.Play(Feeding,0,0);
        }

        void Stand()
        {
            spot.y=Soil(spot);
            body.SetPositionAndRotation(spot,Quaternion.Slerp(Quaternion.identity,slant,tilt)*Quaternion.Euler(0,yaw,0));
        }

        // Both feet touch the soil on a slope, as far as a bird would lean for it.
        Quaternion Slant(Vector3 p)
        {
            var up=new Vector3(Soil(p+Vector3.left*.15f)-Soil(p+Vector3.right*.15f),.3f,Soil(p+Vector3.back*.15f)-Soil(p+Vector3.forward*.15f));
            return Quaternion.RotateTowards(Quaternion.identity,Quaternion.FromToRotation(Vector3.up,up),17);
        }

        // Another place may have better worms. By night it stays where it is.
        void Wander()
        {
            rest=Dice(7,20);
            if(state.Clock.IsNight) return;
            goal=seat+Ahead(Dice(0,360))*Dice(.3f,1.5f);
            goal.y=Soil(goal);
            float far=Flat(goal,spot);
            if(far<.25f || Sweep(spot+Vector3.up*.35f,(goal-spot).normalized,.2f,far+.2f,false)<far+.1f) return;
            Set(Dice(0,1)<.35f,9);
        }

        void Set(bool quick,int most)
        {
            does=Does.Goes;
            gait=Gait.None;
            (hurry,steps,time)=(quick,most,0);
        }

        // It hops round until the place lies ahead of it, then it walks there, or hops on when it is in a hurry.
        void Go(float dt)
        {
            time+=dt;
            tilt=Mathf.MoveTowards(tilt,1,dt*5);
            slant=Quaternion.RotateTowards(slant,Slant(spot),dt*60);
            var left=goal-spot;
            left.y=0;
            float turn=left.magnitude>.03f ? Mathf.DeltaAngle(yaw,Bearing(left)) : 0;
            bool done=true;
            if(gait==Gait.Hop)
            {
                // Only in the middle of a hop it is in the air, only then it gets on and turns.
                float u=Mathf.SmoothStep(0,1,(time-.18f)/.24f),part=u-hopped;
                hopped=u;
                yaw+=hopTurn*part;
                spot+=Ahead(yaw)*(hopLong*part);
                if(done=time>=.6f) time-=.6f;
            }
            else if(gait==Gait.Walk)
            {
                yaw+=Mathf.Clamp(turn*4,-90,90)*dt;
                spot+=Ahead(yaw)*(.31f*Mathf.Clamp01(time/.15f)*dt);
                done=left.magnitude<.05f || Mathf.Abs(turn)>70;
            }
            Stand();
            if(!done) return;
            if(--steps<0 || left.magnitude<.07f)
            {
                Rest();
                return;
            }
            bool round=Mathf.Abs(turn)>32;
            if(round || hurry)
            {
                if(gait!=Gait.Hop) { time=0; Play(Hopping,.1f); }
                gait=Gait.Hop;
                (hopTurn,hopLong,hopped)=(Mathf.Clamp(turn,-75,75),round ? .06f : Mathf.Min(.2f,left.magnitude),0);
                return;
            }
            if(gait!=Gait.Walk) Play(Walking,.15f);
            gait=Gait.Walk;
            time=0;
        }

        // Where it has gone it finds something, or it looks round first.
        void Rest()
        {
            does=Does.Sits;
            gait=Gait.None;
            rest=Dice(7,20);
            if(!anim) return;
            anim.SetFloat(Start,Dice(0,1)<.6f ? 6/22f : 9/22f);
            Play(Feeding,.2f);
        }

        void Play(int what,float blend) { if(anim && body.gameObject.activeInHierarchy) anim.CrossFadeInFixedTime(what,blend,0,0); }

        // --- up --------------------------------------------------------------------------------------------

        void Leap()
        {
            alarm=-1;
            if(!body.gameObject.activeSelf) body.gameObject.SetActive(true);
            if(anim) anim.SetBool(Flying,true);
            if(does==Does.Flies || does==Does.Lands && time<span)
            {
                // Still in the air, it only has to get up again.
                if(does==Does.Lands && braked) Play(Beating,.12f);
                does=Does.Flies;
                aim=Aim.Rise;
                fresh=.6f;
                time=0;
                // One that has no place on the ground here does not come back to its circle, it only gets out of reach first.
                if(Home.y<-100) (stay,centre.y)=(0,centre.y+8);
                return;
            }
            // What stands so close that a wing would touch it?
            const float Reach=1.3f;
            float best=float.MinValue,common=way,gap=Reach,beside=0;
            for(int i=0;i<24;i++)
            {
                float room=Sweep(spot+Vector3.up*1.2f,Ahead(i*15),.1f,Reach,false);
                if(room<gap) (gap,beside)=(room,i*15);
            }
            // Its own lane between the trunks, near the way of the others and not behind its back.
            for(int i=0;i<24;i++)
            {
                float a=i*15,good=Lane(spot,a,24)/24+.5f*Mathf.Cos(Mathf.DeltaAngle(a,common)*Rad)+.35f*Mathf.Cos(Mathf.DeltaAngle(a,yaw)*Rad)-Uphill(spot,a);
                if(gap<Reach) good-=Mathf.Max(0,.3f+Mathf.Cos(Mathf.DeltaAngle(a,beside)*Rad));
                if(good>best) (best,way)=(good,a);
            }
            way+=(own-.5f)*12;
            (hopTurn,hopped)=(Mathf.Clamp(Mathf.DeltaAngle(yaw,way),-60,60),0);
            does=Does.Leaps;
            time=0;
            gait=Gait.None;
        }

        void LiftOff()
        {
            does=Does.Flies;
            aim=Aim.Rise;
            at=body.position+body.up*Hang;
            speed=.9f;
            slope=58;
            slopeRate=roll=rollRate=air=0;
            fresh=1;
            work=power=1;
            sails=false;
            sail=held=0;
            time=0;
            look=0;
            if(!sky.Contains(this)) sky.Add(this);
        }

        void Fly(float dt,Vector3 eye)
        {
            time+=dt;
            float soil=Soil(at),high=at.y-soil,wish=way,climb=0,goes=Cruise*(.95f+.1f*own)+.5f*Mathf.Sin(time*.7f+own*20),curve=0,most=Lean;
            switch(aim)
            {
                case Aim.Rise:
                    wish=way+9*Mathf.Sin(time*.9f+own*12);
                    climb=time<7 ? 3.7f : 2.8f;
                    goes=8.4f+own*.8f;
                    if(at.y>centre.y-1.5f || time>13) aim=stay>0 ? Aim.Circle : Aim.Leave;
                    break;
                case Aim.Circle:
                {
                    var outward=at-centre;
                    outward.y=0;
                    float wide=radius*(1+.16f*Mathf.Sin(time*.21f+own*9));
                    wish=Bearing(outward)+sense*(90+Mathf.Clamp((outward.magnitude-wide)*4.5f,-55,80));
                    if(outward.magnitude<wide*1.6f) curve=sense*speed/Mathf.Max(7,wide)*Deg;
                    climb=Hold(Mathf.Max(centre.y,soil+Tops*.9f)+1.6f*Mathf.Sin(time*.13f+own*5));
                    if((stay-=dt)<0) aim=Aim.Leave;
                    break;
                }
                case Aim.Leave:
                    wish=way+14*Mathf.Sin(time*.31f+own*8);
                    climb=Hold(Mathf.Max(soil+Tops,centre.y));
                    goes+=.8f;
                    if((at-eye).sqrMagnitude>Unseen*Unseen) { Leave(); return; }
                    break;
                case Aim.Come:
                    if(!Comes(ref wish,ref climb,ref goes,ref most)) { Land(dt); return; }
                    break;
            }
            // Hills are seen before they are met. With the first beats and on its last lane it comes nearer to them.
            float low=aim==Aim.Rise ? Mathf.Min(5,.4f+time*2.3f) : aim==Aim.Come && inward ? 1.4f : 5,under=at.y-Soil(at+Ahead(yaw)*(speed*(low<5 ? .6f : 1.3f)));
            if(under<low) climb=Mathf.Max(climb,(low-under)*(low<5 ? 3 : 1.2f));
            Part(ref wish,ref climb);
            wish=Dodge(wish,high,dt);
            if(blocked)
            {
                most=Tight;
                if(clear<3+speed*.5f) goes=Mathf.Min(goes,5.5f);
            }
            Steer(wish,curve,climb,goes,most,dt);
            air=Mathf.MoveTowards(air,1,dt/.7f);
            Wear(dt);
        }

        // The wings only lean the body. How quickly it comes round follows from the lean and from its speed: tan(lean) = v w / g.
        void Steer(float wish,float curve,float climb,float goes,float most,float dt)
        {
            float flat=Mathf.Max(1.4f,speed*Mathf.Cos(slope*Rad));
            float turn=Mathf.Clamp(curve+Mathf.DeltaAngle(yaw,wish)*(blocked ? 4.5f : 1.8f),-230,230);
            // With the first beats it throws itself round.
            if(fresh>.8f) turn=Mathf.Clamp(Mathf.DeltaAngle(yaw,wish)*5,-320,320);
            roll=Mathf.SmoothDamp(roll,Mathf.Clamp(Mathf.Atan(flat*turn*Rad/G)*Deg,-most,most),ref rollRate,.16f,240,dt);
            yaw+=G*Mathf.Tan(roll*Rad)/flat*Deg*dt;
            float steep=Mathf.Asin(Mathf.Clamp(climb/Mathf.Max(1,speed),-.7f,.88f))*Deg;
            slope=Mathf.SmoothDamp(slope,steep,ref slopeRate,.26f,120,dt);
            gaining=Mathf.Clamp((goes-speed)*1.15f,-4,8.5f);
            speed=Mathf.Max(.6f,speed+gaining*dt);
            climbing=speed*Mathf.Sin(slope*Rad);
            at+=Quaternion.Euler(-slope,yaw,0)*Vector3.forward*(speed*dt);
        }

        // It beats its wings until it is a little too high and sails until it is a little too low.
        bool enough;
        float Hold(float height)
        {
            float over=at.y-height;
            if(over>.8f+own*.7f) enough=true;
            else if(over<-.8f-.6f*(1-own)) enough=false;
            return enough ? -.85f : Mathf.Clamp(.6f-over*.5f,.6f,2.8f);
        }

        // What everybody else sees: where the body points, how it leans and how hard the wings work.
        void Wear(float dt)
        {
            // For the height, for the speed, and for the weight that a curve adds.
            float need=(climbing+.9f)/4.6f+gaining/10+(1/Mathf.Cos(roll*Rad)-1)*.25f;
            work=dt>0 ? Mathf.Lerp(work,Mathf.Clamp01(need),1-Mathf.Exp(-6*dt)) : work;
            held+=dt;
            if(held>.55f && (sails ? work>.16f : work<.075f)) (sails,held)=(!sails,0);
            sail=Mathf.MoveTowards(sail,sails ? 1 : 0,dt/.24f);
            power=Mathf.MoveTowards(power,Mathf.InverseLerp(.24f,.95f,work),dt*2.4f);
            fresh=Mathf.MoveTowards(fresh,0,dt/2.6f);
            tilt=Mathf.MoveTowards(tilt,0,dt*4);
            float lean=Mathf.Clamp(roll/40,-1,1),built=lean*Mathf.Lerp(30*(1-power),36,sail);
            if(anim && body.gameObject.activeInHierarchy)
            {
                // Three and a half beats a second in level flight, four and a half in a climb, more than five with the first ones.
                anim.SetFloat(Rhythm,(3.2f+1.3f*work+.9f*fresh)*(.95f+.1f*own)/3);
                anim.SetFloat(Force,power);
                anim.SetFloat(Leaning,lean*air);
                anim.SetBool(Sailing,sails);
            }
            // Slow flight needs the body steeper against the air.
            float nose=(slope*.78f+Mathf.Lerp(12,3,Mathf.InverseLerp(3.5f,9.5f,speed)))*air;
            var turn=Quaternion.Slerp(Quaternion.identity,slant,tilt)*Quaternion.Euler(-nose,yaw,(built-roll)*air);
            body.SetPositionAndRotation(at-turn*new Vector3(0,Hang,0),turn);
        }

        // --- down --------------------------------------------------------------------------------------------

        // First to the open end of a lane between the trunks, then down along it.
        bool Comes(ref float wish,ref float climb,ref float goes,ref float most)
        {
            var lane=Ahead(way);
            if(!inward)
            {
                // It comes in straight. From another side, or when it did not work the first time, it flies out farther over the trees and turns there.
                var to=wide ? gate+lane*30 : gate+lane*Mathf.Max(0,Vector3.Dot(at-gate,lane)-10);
                float far=Flat(wide ? to : gate,at);
                wish=Bearing(to-at);
                climb=Hold(Mathf.Max(gate.y,Soil(at)+Tops*1.15f));
                if(!wide && far<50) climb=Mathf.Min(climb,Mathf.Max(-3,(gate.y+1-at.y)*speed/Mathf.Max(6,far)));
                goes=8;
                if(far<7) (inward,wide)=!wide && Mathf.Abs(Mathf.DeltaAngle(yaw,way+180))<80 ? (true,false) : (false,!wide);
                return true;
            }
            var down=touch-at;
            float left=Flat(touch,at);
            wish=Bearing(touch+lane*Mathf.Max(0,Vector3.Dot(at-touch,lane)-9)-at);
            goes=7.4f;
            most=Tight;
            climb=Mathf.Clamp((touch.y+1.7f-at.y)/Mathf.Max(.25f,(left-8.5f)/speed),-5.6f,.5f);
            float aside=Mathf.Abs(Mathf.DeltaAngle(yaw,Bearing(down)));
            // Too high or not in line: once more round.
            if(left<3 || left<12 && aside>70 || left<9 && at.y-touch.y>7.5f) { (inward,wide)=(false,true); return true; }
            if(left>9 || aside>30 || Sweep(at,down.normalized,.5f,Mathf.Max(.5f,down.magnitude-1.5f),false)<down.magnitude-1.6f) return true;
            does=Does.Lands;
            time=0;
            braked=false;
            down.y=0;
            var along=down.normalized;
            // It keeps its speed until the last two metres. There the body stands up against the air, so high that the tail has room behind it.
            from=at;
            into=Quaternion.Euler(-slope,yaw,0)*Vector3.forward*speed;
            flare=touch-along*2;
            flare.y=Mathf.Max(touch.y+.6f,Soil(flare)+.5f)+Hang;
            glide=2*Flat(from,flare)/(speed*Mathf.Cos(slope*Rad)+5);
            over=along*5+Vector3.up*(.5f*((flare.y-from.y)/glide+(touch.y+Hang-flare.y)/Touch));
            outof=(along+Vector3.down)*.5f;
            span=glide+Touch;
            // Over a hump it comes in higher, from the first moment on.
            arch=0;
            for(float s=.1f;s<.9f;s+=.1f)
            {
                var p=Down(s*glide);
                arch=Mathf.Clamp((Soil(p)+Hang+.35f-p.y)/Hump(s),arch,1.5f);
            }
            return false;
        }

        // Where it is so many seconds after the beginning of its last glide.
        Vector3 Down(float t) => t<glide ? Bend(from,into,flare,over,glide,t/glide) : Bend(flare,over,touch+Vector3.up*Hang,outof,Touch,(t-glide)/Touch);

        static Vector3 Bend(Vector3 a,Vector3 leaves,Vector3 b,Vector3 comes,float takes,float s)
        {
            float t2=s*s,t3=t2*s;
            return (2*t3-3*t2+1)*a+(t3-2*t2+s)*takes*leaves+(3*t2-2*t3)*b+(t3-t2)*takes*comes;
        }

        static float Hump(float s) => 16*s*s*(1-s)*(1-s);

        // A smooth way that ends on the spot with almost no speed left. For the last part of it the body goes upright and the wings brake.
        void Land(float dt)
        {
            time+=dt;
            if(!braked && time>=glide)
            {
                braked=true;
                if(anim) anim.SetBool(Flying,false);
            }
            if(time<span)
            {
                var old=at;
                at=Down(time);
                if(time<glide) at.y+=arch*Hump(time/glide);
                at.y=Mathf.Max(at.y,Soil(at)+Hang);
                var v=(at-old)/dt;
                float flat=new Vector2(v.x,v.z).magnitude,before=speed;
                speed=v.magnitude;
                gaining=(speed-before)/dt;
                climbing=v.y;
                slope=Mathf.Atan2(v.y,Mathf.Max(.8f,flat))*Deg*Mathf.Clamp01((span-time)/.5f);
                float turn=flat>.5f ? Mathf.DeltaAngle(yaw,Bearing(v)) : 0;
                yaw+=turn;
                roll=Mathf.SmoothDamp(roll,Mathf.Clamp(Mathf.Atan(flat*turn/dt*Rad/G)*Deg,-Lean,Lean)*Mathf.Clamp01((span-time)/.4f),ref rollRate,.12f,240,dt);
                air=Mathf.Clamp01((span-time)/.6f);
                Wear(dt);
                spot=touch;
                slant=Slant(spot);
                return;
            }
            // It stands. What is left of its speed goes into a hop or two.
            tilt=Mathf.MoveTowards(tilt,1,dt*5);
            spot=touch;
            Stand();
            if(time<span+Folded-Touch-.12f) return;
            sky.Remove(this);
            goal=seat;
            slope=roll=speed=air=0;
            Set(true,3);
        }

        // --- what it sees ----------------------------------------------------------------------------------------

        // The tallest trees of this forest. Above them nothing stands in the way.
        static WorldGrid forest;
        static float tops=24;
        float Tops
        {
            get
            {
                if(forest==state.Grid) return tops;
                forest=state.Grid;
                if(!forest.TryGetComponent<WorldStreamingController>(out var trees) || trees.models==null) return tops;
                float most=0;
                for(int i=0;i<trees.models.Length && i<WorldStreamingController.Trees;i++)
                    if(trees.models[i].tiers is {Length:>0} tiers && tiers[0]) most=Mathf.Max(most,tiers[0].bounds.max.y);
                return tops=most>0 ? most*1.15f : tops;
            }
        }

        float soilSeen;
        float Soil(Vector3 p)
        {
            var tile=state.Grid.At(p);
            if(tile) soilSeen=tile.surface.SampleHeight(p)+tile.transform.position.y;
            return soilSeen;
        }

        // The best way out from a place, and the best way in: a long lane between the trunks, rather away from him than over his head and not up the hill.
        internal float Escape(Vector3 place,Vector3 threat,float fright=.45f)
        {
            float best=float.MinValue,found=0,fear=Bearing(place-threat);
            for(int i=0;i<24;i++)
            {
                float a=i*15,good=Lane(place,a,42)/42+fright*Mathf.Cos(Mathf.DeltaAngle(a,fear)*Rad)-Uphill(place,a);
                if(good>best) (best,found)=(good,a);
            }
            return found;
        }

        // It follows the soil, for the trunks are solid only as high as a man can reach.
        float Lane(Vector3 place,float bearing,float far)
        {
            var ahead=Ahead(bearing);
            place.y=Soil(place)+1.85f;
            for(float gone=0;gone<far;gone+=14)
            {
                float bit=Mathf.Min(14,far-gone);
                var next=place+ahead*bit;
                next.y=Soil(next)+1.85f;
                float way=(next-place).magnitude,room=Sweep(place,(next-place)/way,1.1f,way,true);
                if(room<way) return gone+room*bit/way;
                place=next;
            }
            return far;
        }

        // Nobody flies into a hill, and coming down one there is no room behind the bird for its tail.
        float Uphill(Vector3 place,float bearing)
        {
            float foot=Soil(place),most=0;
            for(int i=1;i<4;i++) most=Mathf.Max(most,(Soil(place+Ahead(bearing)*(i*5))-foot)/(i*5));
            return Mathf.Max(0,most-.08f)*2;
        }

        static readonly RaycastHit[] met=new RaycastHit[48];

        // How far it can go this way. Trees are solid only as high as a man can reach, higher up the same trunk is felt at its foot.
        float Room(Vector3 from,float bearing,float high,float far,float wide)
        {
            var ahead=Ahead(bearing);
            float room=far;
            if(high<18) room=Sweep(from,Quaternion.Euler(-Mathf.Clamp(slope,-15,40),bearing,0)*Vector3.forward,.8f,far,false);
            Vector3 foot=Foot(from,wide),there=Foot(from+ahead*Mathf.Min(far,10),wide);
            return Mathf.Min(room,Sweep(foot,(there-foot).normalized,wide,far,true));
        }

        // The solid part is a quarter of a tree: a metre and a half of a young one, five of an old one. Looking so high, it does not see those that end below it.
        Vector3 Foot(Vector3 p,float wide)
        {
            float soil=Soil(p);
            p.y=soil+Mathf.Max(1.6f,wide+.75f,(at.y-soil-1)*5.3f/Tops);
            return p;
        }

        float Sweep(Vector3 start,Vector3 along,float wide,float far,bool trunks)
        {
            int n=Physics.SphereCastNonAlloc(start,wide,along,met,far,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            float room=far;
            bool inside=false;
            for(int i=0;i<n;i++)
            {
                var c=met[i].collider;
                if(c is TerrainCollider) continue;
                if(trunks) { if(c is not MeshCollider || !c.GetComponent<WorldChunk>()) continue; }
                else
                {
                    // People and wolves step aside in time, or it is over their heads.
                    var owner=c.GetComponentInParent<NetworkIdentity>();
                    if(owner && owner.gameObject!=state.gameObject) continue;
                }
                if(met[i].distance<=0) inside=true;
                else room=Mathf.Min(room,met[i].distance);
            }
            if(!inside) return room;
            if(wide<.25f) return .1f;
            // It is already beside something. Then only what stands closer to its way counts, but behind that the whole width again:
            // all the trunks of a tile are one solid, and the nearest one hides the others.
            room=Mathf.Min(room,Sweep(start,along,wide*.5f,far,trunks));
            float past=wide*1.6f;
            if(!trunks || wide<.45f || room<=past) return room;
            n=Physics.SphereCastNonAlloc(start+along*past,wide,along,met,far-past,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
                if(met[i].distance>0 && met[i].collider is MeshCollider c && c.GetComponent<WorldChunk>()) room=Mathf.Min(room,past+met[i].distance);
            return room;
        }

        // Ten times a second it looks round. It takes the way next to the wished one that its own curve reaches without a trunk in between.
        const float Glance=13;
        float Dodge(float wish,float high,float dt)
        {
            if(high+climbing*1.2f>Tops*1.06f) { clear=99; blocked=false; return wish; }
            if((look-=dt)>0) return blocked ? course : wish;
            look=.09f;
            // Higher up there are branches, it takes the wider gap. The lane it comes down along is as wide as it is.
            bool lane=aim==Aim.Come && inward;
            float far=3+speed*1.6f,turn=Mathf.DeltaAngle(yaw,wish),wide=high>4 && !lane ? 1.3f : .8f;
            // What stands behind the place where it comes down does not matter.
            if(lane) far=Mathf.Clamp(Flat(touch,at),2,far);
            float free=far*.98f,was=course,begun=blocked ? Mathf.DeltaAngle(yaw,course) : 0;
            clear=Room(at,yaw,high,far,wide);
            blocked=clear<free;
            for(float a=Glance;!blocked && a<Mathf.Abs(turn)+Glance;a+=Glance)
                blocked=Room(at,yaw+Mathf.Sign(turn)*Mathf.Min(a,Mathf.Abs(turn)),high,far,wide)<free;
            if(!blocked) return wish;
            // Fifty degrees of lean make the curve, so much of it lies between one glance and the next. Going up steeply it hardly gets on over the ground.
            float flat=Mathf.Max(1.4f,speed*Mathf.Cos(slope*Rad)),bit=Mathf.Max(.17f,flat*flat/11.7f*Glance*Rad),enough=Mathf.Min(1.5f+flat*.5f,far*.9f);
            float bent=G*Mathf.Tan(roll*Rad)/flat*Deg;
            while(true)
            {
                float best=float.MinValue,found=0;
                for(int side=-1;side<=1;side+=2)
                {
                    // The lean of this moment carries it on for a while, longest when it has to come round to the other side.
                    float late=.16f+Mathf.Max(0,Mathf.Abs(side*48-roll)-48)/240,lag=flat*late,flown=Room(at,yaw+bent*late*.5f,high,lag,wide);
                    var p=at+Ahead(yaw+bent*late*.5f)*flown;
                    bool open=flown>=lag*.98f;
                    for(int i=0;i<10;i++)
                    {
                        float a=yaw+bent*late+i*Glance*side,room=open ? flown+Room(p,a,high,Mathf.Max(1,far-flown),wide) : flown;
                        float good=room/far-(room<enough ? .8f : 0)-Mathf.Abs(Mathf.DeltaAngle(a,wish))/170-i*.02f;
                        // While it still turns it stays with its side. Whoever changes his mind ten times a second flies into the trunk between the two.
                        if(i>0 && begun*side<-6) good-=.25f;
                        if(good>best) (best,course,found)=(good,a,room);
                        if(!open) continue;
                        float on=Room(p,a+Glance*.5f*side,high,bit,wide);
                        open=on>=bit*.98f;
                        flown+=on;
                        p+=Ahead(a+Glance*.5f*side)*on;
                    }
                }
                // Where no gap is wide enough it takes the best of the narrow ones. And if there is none it goes on with the turn
                // that it has begun, it never flies straight on into the trunk.
                if(found>=enough) return course;
                if((wide*=.6f)>.4f) continue;
                if(Mathf.Abs(begun)>6 && found<flat*.6f) course=was;
                return course;
            }
        }

        // Two of them never want the same air.
        static readonly List<CampaignRaven> sky=new();
        void Part(ref float wish,ref float climb)
        {
            foreach(var other in sky)
            {
                if(other==this || other.does!=Does.Flies) continue;
                var gap=at-other.at;
                float far=gap.magnitude;
                if(far>2.6f || far<.01f) continue;
                float near=1-far/2.6f;
                wish+=Mathf.Clamp(Mathf.DeltaAngle(yaw,Bearing(gap)),-1,1)*32*near;
                climb+=(gap.y==0 ? own-other.own : gap.y)>0 ? 1.6f*near : -1.6f*near;
            }
        }

        // --- a friend who is dead -----------------------------------------------------------------------------------

        Vector3 drift;
        float swing;

        // His place comes over the net five times a second. A body with weight goes after it, so its way has no corners.
        internal void Follow(Vector3 there,Vector3 going,float dt)
        {
            if(dt<=0) return;
            if(drift==Vector3.zero || (there-at).sqrMagnitude>900)
            {
                at=there;
                drift=going.sqrMagnitude>1 ? going : Ahead(yaw)*2;
                yaw=Bearing(drift);
                swing=0;
            }
            if(going==Vector3.zero) going=drift;
            time+=dt;
            const float firm=5;
            float before=drift.magnitude;
            // Never harder than wings can pull, about three times its weight.
            drift+=Vector3.ClampMagnitude((there-at)*(firm*firm)+(going-drift)*(2*firm),32)*dt;
            at+=drift*dt;
            float flat=new Vector2(drift.x,drift.z).magnitude;
            speed=Mathf.Lerp(speed,drift.magnitude,1-Mathf.Exp(-8*dt));
            gaining=Mathf.Lerp(gaining,Mathf.Clamp((drift.magnitude-before)/dt,-4,6),1-Mathf.Exp(-3*dt));
            climbing=Mathf.Lerp(climbing,drift.y,1-Mathf.Exp(-5*dt));
            // In level flight it sails now and then, there is no need to work all the time.
            if(Mathf.Abs(climbing)<.7f && Mathf.Repeat(time*.21f+own,1)>.68f) climbing=Mathf.MoveTowards(climbing,-1,dt*4);
            slope=Mathf.Atan2(drift.y,Mathf.Max(3,flat))*Deg;
            // A bird points where it flies, whatever he looks at.
            float turn=flat>1.5f ? Mathf.DeltaAngle(yaw,Bearing(drift)) : 0;
            yaw+=turn;
            swing=Mathf.Lerp(swing,Mathf.Clamp(turn/dt,-200,200),1-Mathf.Exp(-14*dt));
            roll=Mathf.SmoothDamp(roll,Mathf.Clamp(Mathf.Atan(flat*swing*Rad/G)*Deg,-62,62),ref rollRate,.07f,300,dt);
            Wear(dt);
        }
    }
}
