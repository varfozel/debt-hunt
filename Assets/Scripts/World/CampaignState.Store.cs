using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Where heavy things stand at home: a row of places along the walls and a few on the porch, so that the floor stays free.
    // The cabin is the same in every forest, so the places are written down once, in meters of the house.
    public sealed partial class CampaignState
    {
        readonly struct Shelf
        {
            internal readonly Vector3 back,face;    // the middle of its back edge at the wall, and the way into the room
            internal readonly float wide,deep;      // the room there
            internal readonly bool porch;
            internal Shelf(float x,float z,float faceX,float faceZ,float wide=.69f,bool porch=false,float deep=.54f)
            {
                back=new(x,0,z);
                face=new(faceX,0,faceZ);
                this.wide=wide;
                this.deep=deep;
                this.porch=porch;
            }
        }
        static readonly Shelf[] shelves=
        {
            // The front wall on the left, from the door to the corner.
            new(-1.29f,-2.38f,0,1,.8f), new(-2.02f,-2.38f,0,1), new(-2.69f,-2.38f,0,1),
            // The left wall, behind the end of the table.
            new(-3.02f,-1.50f,1,0), new(-3.02f,-.82f,1,0,deep: .48f), new(-3.02f,-.13f,1,0),
            // Between the bench and the bunk, one behind the other.
            new(3.02f,-.03f,-1,0), new(2.49f,-.03f,-1,0),
            // Before the shelves.
            new(-.27f,2.00f,0,-1,.8f),
            // Under the roof of the porch. Out there it is taken at once.
            new(1.29f,-3.07f,-1,0,.69f,true), new(-1.29f,-3.07f,1,0,.69f,true), new(1.29f,-3.76f,-1,0,.69f,true), new(-1.29f,-3.76f,1,0,.69f,true)
        };
        internal const float PlaceReach=2.5f;   // from where he looks
        const float PlaceArm=3.4f;              // from where he stands
        internal static int Shelves => shelves.Length;
        internal static bool PorchShelf(int k) => shelves[k].porch;

        // How it would stand there: its back at the wall, its face to the room. What is deeper than wide turns its side to the wall. False: it is too wide.
        bool Pose_(int k,LootItem item,out Vector3 floor,out Quaternion turn,out Vector3 half)
        {
            var s=shelves[k];
            var box=item.GetComponent<BoxCollider>();
            half=(box ? box.size : Vector3.one*.5f)*.5f;
            bool sideways=half.z*2>s.deep && half.x<half.z;
            float deep=sideways ? half.x : half.z,wide=sideways ? half.z : half.x;
            var home=Home.transform;
            floor=home.TransformPoint(s.back+s.face*(deep+.015f)+Vector3.up*(s.porch ? PorchHigh : FloorHigh));
            turn=home.rotation*Quaternion.LookRotation(-s.face)*Quaternion.Euler(0,sideways ? 90 : 0,0);
            return wide*2<=s.wide && deep*2<=s.deep;
        }
        const float FloorHigh=.018f,PorchHigh=.1f;
        internal bool Pose_(int k,LootItem item,out Vector3 at,out Quaternion turn)
        {
            bool fits=Pose_(k,item,out at,out turn,out _);
            at+=Vector3.up*Rest(item);
            return fits;
        }

        // It turns its side to the room.
        internal bool Sideways(LootItem item)
        {
            int k=ShelfOf(item);
            return k>=0 && item.TryGetComponent<BoxCollider>(out var box) && box.size.z>shelves[k].deep && box.size.x<box.size.z;
        }

        // Nothing and nobody stands there. The thing itself does not count.
        bool Open_(int k,LootItem item) => Pose_(k,item,out var floor,out var turn,out var half) && Vacant(floor,turn,half,null,item.transform);

        // Does this thing stand in one of the places? -1: no.
        internal int ShelfOf(LootItem item)
        {
            var room=Home.transform.InverseTransformPoint(item.transform.position);
            if(Mathf.Abs(room.x)>3.4f || Mathf.Abs(room.z)>4.6f || Mathf.Abs(room.y)>1.6f) return -1;
            for(int k=0;k<shelves.Length;k++)
            {
                if(!Pose_(k,item,out var at,out Quaternion turn)) continue;
                var off=item.transform.position-at;
                if(off.x*off.x+off.z*off.z<.08f*.08f && Mathf.Abs(off.y)<.15f && Quaternion.Angle(turn,item.transform.rotation)<12) return k;
            }
            return -1;
        }

        static bool OnPorch(Vector3 room) => Mathf.Abs(room.x)<2.2f && room.z<-2.6f && room.z>-5.6f;

        // The free place nearest to this point. indoors: those of the room or those of the porch. -1: there is none.
        int Nearest_(LootItem item,Vector3 to,bool porch,float reach,Vector3? from=null,List<int> taken=null)
        {
            int best=-1;
            for(uint tried=0;;)
            {
                best=-1;
                float least=reach;
                for(int k=0;k<shelves.Length;k++)
                {
                    if((tried&1u<<k)!=0 || shelves[k].porch!=porch || taken!=null && taken.Contains(k) || !Pose_(k,item,out var at,out Quaternion _)) continue;
                    float far=Level_(at,to);
                    if(far>=least || from is Vector3 feet && Level_(at,feet)>PlaceArm) continue;
                    least=far;
                    best=k;
                }
                if(best<0 || Open_(best,item)) return best;
                tried|=1u<<best;
            }
        }
        static float Level_(Vector3 a,Vector3 b) => new Vector2(a.x-b.x,a.z-b.z).magnitude;

        /// <summary>The free place for this thing that is nearest to a point, in the cabin first and then on the porch. False: all are taken.</summary>
        internal bool FreePlace(LootItem item,Vector3 near,out Vector3 at,bool porch=true)
        {
            at=near;
            if(!item) return false;
            int k=Nearest_(item,near,false,99);
            if(k<0 && porch) k=Nearest_(item,near,true,99);
            if(k<0) return false;
            Pose_(k,item,out at,out Quaternion _);
            return true;
        }

        // --- putting down ---------------------------------------------------------------------------------

        // The place he would use now, seen from this pair of eyes. Every machine asks for its own player.
        internal int Aimed(PlayerInventory inv,Transform eye,int now=-1)
        {
            var item=inv.Carried;
            if(!item || !eye) return -1;
            var room=Home.transform.InverseTransformPoint(inv.transform.position);
            bool inside=Indoors(inv.transform.position);
            if(!inside && !OnPorch(room)) return -1;
            var way=eye.forward;
            // Down to the floor, not through it, and no farther than one steps while he sets it down.
            float far=way.y<-.05f ? Mathf.Min(PlaceReach,(eye.position.y-Home.transform.position.y)/-way.y) : PlaceReach;
            if(Physics.Raycast(eye.position,way,out var hit,far,~0,QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(inv.transform)) far=hit.distance;
            var to=eye.position+way*far;
            int best=Nearest_(item,to,!inside,PlaceReach,inv.transform.position);
            // It does not jump to and fro between two that are as near as each other.
            if(now>=0 && now!=best && best>=0 && shelves[now].porch==!inside && Open_(now,item) && Pose_(now,item,out var old,out Quaternion _) && Pose_(best,item,out var next,out Quaternion _) &&
                Level_(old,to)<Level_(next,to)+.2f && Level_(old,inv.transform.position)<PlaceArm) return now;
            return best;
        }

        // Server or solo. place: what he was shown, or what is nearest to it if somebody was quicker. Without one it stands where he stands,
        // but never in a doorway, before the bench or where it shuts somebody up.
        internal bool SetDown(Transform who,Vector3 ahead,int place,LootItem item,out Vector3 at,out Quaternion turn)
        {
            if(place>=0 && place<shelves.Length && Pose_(place,item,out at,out turn) && Level_(at,who.position)<PlaceArm+.6f)
            {
                if(Open_(place,item)) return true;
                int other=Nearest_(item,at,shelves[place].porch,PlaceReach,who.position);
                if(other>=0) return Pose_(other,item,out at,out turn);
            }
            return !Indoors(who.position) ? Room(who,ahead,item,out at,out turn) : Loose_(who,ahead,item,out at,out turn);
        }

        // For the file: what somebody carries at home stands in the row when the game goes on.
        void Laid_(PlayerController actor,LootItem item,out Vector3 at,out Quaternion turn)
        {
            if(Indoors(actor.transform.position))
            {
                int k=Nearest_(item,actor.transform.position+actor.transform.forward,false,99,null,laidOn);
                if(k>=0) { laidOn.Add(k); Pose_(k,item,out at,out turn); return; }
            }
            Room(actor.transform,actor.transform.forward,item,out at,out turn);
        }
        readonly List<int> laidOn=new();

        // --- ways ------------------------------------------------------------------------------------------

        // Before the door inside and out, where its leaf swings, and where one or two stand to work at the bench.
        bool InWay(Vector3 at,Quaternion turn,LootItem item)
        {
            var box=item.GetComponent<BoxCollider>();
            var half=(box ? box.size : Vector3.one*.5f)*.5f;
            var side=Home.transform.InverseTransformDirection(turn*Vector3.right*half.x);
            var deep=Home.transform.InverseTransformDirection(turn*Vector3.forward*half.z);
            float x=Mathf.Abs(side.x)+Mathf.Abs(deep.x),z=Mathf.Abs(side.z)+Mathf.Abs(deep.z);
            var p=Home.transform.InverseTransformPoint(at);
            bool Meets(float left,float right,float front,float back) => p.x+x>left && p.x-x<right && p.z+z>front && p.z-z<back;
            return Meets(-.9f,.9f,-4.6f,-.95f) || Meets(1,2.2f,-2.01f,-.21f) || Meets(.8f,2.4f,-2.5f,-2);
        }

        const float Step_=.12f;
        const int Wide_=50,Long_=40;           // cells of the room, from its corner at (-3, -2.35)
        static readonly bool[] walks=new bool[Wide_*Long_],seen_=new bool[Wide_*Long_];
        static readonly Queue<int> front_=new();
        static readonly Collider[] nudges=new Collider[16];
        // Where one stands to use what is in the room: bench, bunk, radio, table, safe, stove.
        static readonly Vector2[] posts_={new(1.5f,-1.1f),new(1.55f,-.71f),new(1.55f,-1.51f),new(1.6f,.75f),new(.75f,1.3f),new(-.65f,-.75f),new(-1.15f,1.35f),new(-1.6f,.75f)};
        static Vector3 CellAt(int i) => new(-3+i%Wide_*Step_,0,-2.35f+i/Wide_*Step_);

        // Where the body of a player finds room. Doors, people and what is moving do not count.
        void Walkable()
        {
            var home=Home.transform;
            const float r=.4f;
            for(int i=0;i<walks.Length;i++)
            {
                var p=CellAt(i);
                // The leaf counts as it stands when the door is open.
                float dx=Mathf.Max(0,Mathf.Abs(p.x-1.59f)-.77f),dz=Mathf.Max(0,Mathf.Abs(p.z+2.3f)-.08f);
                if(dx*dx+dz*dz<r*r) { walks[i]=false; continue; }
                int n=Physics.OverlapCapsuleNonAlloc(home.TransformPoint(p+Vector3.up*(r+.12f)),home.TransformPoint(p+Vector3.up*(1.8f-r)),r,nudges,~(1<<LootItem.Underfoot),QueryTriggerInteraction.Ignore);
                bool free=true;
                for(int k=0;k<n && free;k++)
                    free=nudges[k] is CharacterController or TerrainCollider || nudges[k].GetComponentInParent<PlayerHealth>() || nudges[k].GetComponentInParent<WerewolfAI>() ||
                        nudges[k].GetComponentInParent<WorldDevice>() is {action: WorldDevice.Action.Door};
                walks[i]=free;
            }
        }

        // How far a spot of the floor is from the nearest set place of the room, whether something stands there or not. In meters of the house.
        static float FromShelves(Vector3 p)
        {
            float least=99;
            foreach(var s in shelves)
            {
                if(s.porch) continue;
                float dx=p.x-s.back.x,dz=p.z-s.back.z,ahead=dx*s.face.x+dz*s.face.z,aside=Mathf.Abs(dx*s.face.z-dz*s.face.x);
                float a=Mathf.Max(0,Mathf.Max(-ahead,ahead-.54f)),b=Mathf.Max(0,aside-.34f);
                least=Mathf.Min(least,Mathf.Sqrt(a*a+b*b));
            }
            return least;
        }

        // From the door to everything that is used, with one more thing in the room. Bit k: posts_[k] is reached.
        int Reached_(Vector3 at,Quaternion turn,Vector3 half)
        {
            var home=Home.transform;
            var back=Quaternion.Inverse(turn);
            bool Free(int i)
            {
                if(!walks[i]) return false;
                if(half==Vector3.zero) return true;
                var off=back*(home.TransformPoint(CellAt(i))-at);
                float x=Mathf.Max(0,Mathf.Abs(off.x)-half.x),z=Mathf.Max(0,Mathf.Abs(off.z)-half.z);
                return x*x+z*z>.42f*.42f;
            }
            System.Array.Clear(seen_,0,seen_.Length);
            front_.Clear();
            for(int i=0;i<Wide_*8;i++) if(Mathf.Abs(CellAt(i).x)<.45f && Free(i)) { seen_[i]=true; front_.Enqueue(i); }
            int got=0;
            while(front_.Count>0)
            {
                int i=front_.Dequeue();
                var p=CellAt(i);
                for(int k=0;k<posts_.Length;k++) if((posts_[k]-new Vector2(p.x,p.z)).sqrMagnitude<.3f*.3f) got|=1<<k;
                int x=i%Wide_;
                void Go(int j) { if(!seen_[j] && Free(j)) { seen_[j]=true; front_.Enqueue(j); } }
                if(x>0) Go(i-1);
                if(x<Wide_-1) Go(i+1);
                if(i>=Wide_) Go(i-Wide_);
                if(i<walks.Length-Wide_) Go(i+Wide_);
            }
            return got;
        }
        // Everything in the cabin can be reached from its door.
        internal bool WaysOpen(out int reached)
        {
            Walkable();
            reached=Reached_(default,Quaternion.identity,Vector3.zero);
            return reached==(1<<posts_.Length)-1;
        }

        // The way of a body through the cabin, from cell to cell. For the self-test.
        internal bool TestWay(Vector3 from,Vector3 to,List<Vector3> way)
        {
            way.Clear();
            Walkable();
            var home=Home.transform;
            Vector3 a=home.InverseTransformPoint(from),b=home.InverseTransformPoint(to);
            int Near(Vector3 p)
            {
                int best=-1;
                float least=.7f;
                for(int i=0;i<walks.Length;i++)
                    if(walks[i] && Level_(CellAt(i),p) is var far && far<least) { least=far; best=i; }
                return best;
            }
            int first=Near(b),last=Near(a);
            if(first<0 || last<0) return false;
            var before=new int[walks.Length];
            System.Array.Fill(before,-1);
            before[first]=first;
            front_.Clear();
            front_.Enqueue(first);
            while(front_.Count>0 && before[last]<0)
            {
                int i=front_.Dequeue(),x=i%Wide_;
                void Go(int j) { if(before[j]<0 && walks[j]) { before[j]=i; front_.Enqueue(j); } }
                if(x>0) Go(i-1);
                if(x<Wide_-1) Go(i+1);
                if(i>=Wide_) Go(i-Wide_);
                if(i<walks.Length-Wide_) Go(i+Wide_);
            }
            if(before[last]<0) return false;
            for(int i=last;;i=before[i]) { way.Add(home.TransformPoint(CellAt(i))); if(i==first) return true; }
        }
        internal bool TestInWay(LootItem item) => InWay(item.transform.position,item.transform.rotation,item);
        internal Vector3 TestShelf(int k) => Home.transform.TransformPoint(shelves[k].back+shelves[k].face*.25f+Vector3.up*(shelves[k].porch ? PorchHigh : FloorHigh));

        // No place is free: on the floor beside him, where it is in nobody's way.
        bool Loose_(Transform who,Vector3 ahead,LootItem item,out Vector3 at,out Quaternion turn)
        {
            var box=item.GetComponent<BoxCollider>();
            var half=(box ? box.size : Vector3.one*.5f)*.5f;
            ahead=Vector3.ProjectOnPlane(ahead,Vector3.up).normalized;
            if(ahead==Vector3.zero) ahead=Vector3.forward;
            var feet=who.position;
            at=feet;
            turn=who.rotation;
            // Where it takes the least room away from those who walk: at a wall, beside other things. As if every set place were full already:
            // what stands loose now must not close a way later. Only when there is no such spot, one that is good today.
            int least=int.MaxValue;
            for(int strict=1;strict>=0 && least==int.MaxValue;strict--)
            {
            Walkable();
            if(strict==1) for(int i=0;i<walks.Length;i++) walks[i]&=FromShelves(CellAt(i))>.4f;
            int before=Reached_(default,Quaternion.identity,Vector3.zero);
            for(float reach=.45f+half.z;reach<PlaceReach;reach+=.3f)
                foreach(float angle in around)
                {
                    var way=Quaternion.AngleAxis(angle,Vector3.up)*ahead;
                    var p=feet+way*reach;
                    p.y=Home.transform.position.y+FloorHigh;
                    var facing=Quaternion.LookRotation(way);
                    if(!Indoors(p) || Physics.Linecast(feet+Vector3.up,p+Vector3.up,out var wall,~0,QueryTriggerInteraction.Ignore) && !wall.collider.transform.IsChildOf(who)) continue;
                    if(strict==1 && FromShelves(Home.transform.InverseTransformPoint(p))<Mathf.Min(half.x,half.z)) continue;
                    if(InWay(p,facing,item) || !Vacant(p,facing,half,null,item.transform)) continue;
                    int takes=0;
                    var back=Quaternion.Inverse(facing);
                    for(int i=0;i<walks.Length;i++)
                    {
                        if(!walks[i]) continue;
                        var off=back*(Home.transform.TransformPoint(CellAt(i))-p);
                        float x=Mathf.Max(0,Mathf.Abs(off.x)-half.x),z=Mathf.Max(0,Mathf.Abs(off.z)-half.z);
                        if(x*x+z*z<.42f*.42f) takes++;
                    }
                    if(takes>=least || (Reached_(p,facing,half)&before)!=before) continue;
                    least=takes;
                    at=p+Vector3.up*Rest(item);
                    turn=facing;
                }
            }
            return least<int.MaxValue;
        }

        // --- it tidies itself up ----------------------------------------------------------------------------

        float nextTidy=2;
        bool atOnce;
        // What fell out of somebody's arms or was left in the way goes to its place when nobody looks, at the latest at dawn.
        void TidyUp(bool now=false)
        {
            if(now) atOnce=true;
            else if(Time.time<nextTidy && !atOnce) return;
            nextTidy=Time.time+2.5f;
            // While the wolf is about, everything stays where it has seen it.
            if(!atOnce && (Level(Act)>0 || Level(Act2)>0)) return;
            bool dawn=atOnce;
            atOnce=false;
            for(int i=0;i<LootItem.All.Count;i++)
            {
                var item=LootItem.All[i];
                if(!item || item.IsInInventory || !item.Heavy || item.transform.parent) continue;
                var room=Home.transform.InverseTransformPoint(item.transform.position);
                bool inside=Indoors(item.transform.position);
                if(!inside && !(OnPorch(room) && InWay(item.transform.position,item.transform.rotation,item)) || ShelfOf(item)>=0) continue;
                if(!dawn && Watched(item.transform.position)) continue;
                int k=Nearest_(item,item.transform.position,!inside,99);
                if(k<0) k=Nearest_(item,item.transform.position,inside,99);
                if(k<0) continue;
                Pose_(k,item,out var at,out Quaternion turn);
                if(!dawn && Watched(at)) continue;
                item.DropToWorldAuthoritative(at,turn);
                Physics.SyncTransforms();
                dirty=true;
            }
        }

        internal void TestTidy() => TidyUp(true);

        // Would somebody see it go?
        static bool Watched(Vector3 at)
        {
            at+=Vector3.up*.2f;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                var eye=p.transform.position+Vector3.up*1.6f;
                var way=at-eye;
                float far=way.magnitude;
                if(far<1.5f) return true;
                if(far>45 || Vector3.Dot(way/far,p.transform.forward)<.25f) continue;
                if(!Physics.Raycast(eye+way/far*.5f,way,out var wall,far-.5f,~0,QueryTriggerInteraction.Ignore) || (wall.point-at).sqrMagnitude<1) return true;
            }
            return false;
        }
    }
}
