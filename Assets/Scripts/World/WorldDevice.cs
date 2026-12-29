using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    public sealed class WorldDevice : MonoBehaviour,IInteractable
    {
        public enum Action { Door, Chest, Sale, Payment, Generator, Shop, Stove, Map, Note, Collector, Saw, Fire, Kitchen,
            Cart, Truck, Axe, Freight, Mast, Buyer, LadderUp, LadderDown, Lamp, Safe, Find, Trap, Bell, Glass, Bunk, Spot, Gate, Slip, Haul, Doorpost, GateLamp, Fallen }
        public string id;
        public Action action;
        public WorldPoi site;
        public CampaignState state;
        public bool opened;
        internal float ready; // One press, one action.
        Vector3 rest,closed;
        Quaternion rotation,shut;
        WorldDevice pair;
        NavMeshObstacle obstacle;

        // flat: how it stands open, if not as it was built. Then its pins run along with it, out of the depth of the wall to the inner side.
        public void Door(Vector3 position,Quaternion facing,WorldDevice other=null,Pose? flat=null)
        {
            pair=other;
            rest=transform.localPosition;
            rotation=transform.localRotation;
            closed=position;
            shut=facing;
            settled=Time.time+6;
            Hang(flat==null);
            if(flat is Pose wall)
            {
                rest=wall.position;
                rotation=wall.rotation;
                far=true;
                Swing(1);
            }
            // The pins belong to the frame, so one leaf of a pair is the other one in the mirror.
            if(name=="KitLeaf" && TryGetComponent<MeshFilter>(out var shape) &&
                (hinge.x>0 ? CampaignKit.Find("DH_KIT_LEAF_V02") : CampaignKit.Find("DH_KIT_LEAF_V01")) is {} twin)
                shape.sharedMesh=twin.GetComponentInChildren<MeshFilter>().sharedMesh;
            if(!Mirror.NetworkClient.active || Mirror.NetworkServer.active)
            {
                var box=GetComponent<BoxCollider>();
                obstacle=gameObject.AddComponent<NavMeshObstacle>();
                obstacle.shape=NavMeshObstacleShape.Box;
                obstacle.center=box.center;
                // Thin planks can fall between adjacent carving samples.
                obstacle.size=new Vector3(box.size.x+.08f,box.size.y,Mathf.Max(.48f,box.size.z));
                obstacle.carveOnlyStationary=false;
                obstacle.carving=true;
                obstacle.enabled=false;
            }
        }

        // The six seconds count from the moment the game begins, however long it took to set it up. Until then a leaf stands as it was hung.
        internal void Begin()
        {
            if(action!=Action.Door) return;
            settled=Time.time+6;
            enabled=true;
            if(pair) pair.Begin();
        }

        public void Apply(bool used)
        {
            if(action==Action.Door)
            {
                // Doors are authored open. The replicated bit means closed.
                opened=!used;
                if(Time.time<settled) { swing=opened ? 1 : 0; speed=0; }
                if(!down) Swing(swing);
                enabled=true;
                if(obstacle) obstacle.enabled=used && swing==0; // otherwise the paths are cut when the leaf has come to rest
                if(pair) pair.Apply(used);
            }
            else opened=used;
        }

        bool down,far;                          // far: it has half a turn to go and takes longer
        Vector3 hinge;                          // in the space of the leaf
        float swing=1,speed,topple,settled,shake; // 0 shut, 1 open
        const float Widest=95;                  // a door that opens further shuts somebody up in the corner behind it

        // The place that stays where it is while the leaf goes from shut to open.
        void Hang(bool built=true)
        {
            var turn=Quaternion.Inverse(shut)*rotation;
            float angle=Mathf.DeltaAngle(0,turn.eulerAngles.y)*Mathf.Deg2Rad;
            var way=Quaternion.Inverse(shut)*(rest-closed);
            if(Mathf.Abs(angle)<.05f) { hinge=Vector3.zero; return; }
            // p = R p + way, on the ground plane
            float c=1-Mathf.Cos(angle),n=Mathf.Sin(angle),d=c*c+n*n;
            hinge=new Vector3((c*way.x+n*way.z)/d,0,(c*way.z-n*way.x)/d);
            float wide=Mathf.Abs(angle)*Mathf.Rad2Deg;
            if(wide<=Widest || !built) return;
            var open=At(Widest/wide);
            rest=open.position;
            rotation=open.rotation;
        }

        Pose At(float open)
        {
            var way=Quaternion.SlerpUnclamped(shut,rotation,open);
            return new Pose(Vector3.LerpUnclamped(closed,rest,open)+Vector3.LerpUnclamped(shut*hinge,rotation*hinge,open)-way*hinge,way);
        }

        void Swing(float open)
        {
            var pose=At(open);
            transform.SetLocalPositionAndRotation(pose.position,pose.rotation);
        }

        // Only a door that moves has something to do in every frame. It gains speed, hits its stop or its frame and springs back a little.
        void Update()
        {
            float dt=Mathf.Min(Time.deltaTime,.05f);
            if(action!=Action.Door || !state.Begun) { enabled=false; return; }
            if(down)
            {
                topple=Time.time<settled ? 1 : Mathf.Min(1,topple+Mathf.Max(.25f,topple*5.2f)*dt);
                var from=At(0);
                transform.SetLocalPositionAndRotation(Vector3.Lerp(from.position,Lying.position,topple),Quaternion.Slerp(from.rotation,Lying.rotation,topple));
                if(topple>=1)
                {
                    enabled=false;
                    if(TryGetComponent<Collider>(out var board)) board.enabled=true; // The boards on the floor carry feet and paws.
                }
                return;
            }
            float goal=opened ? 1 : 0,way=opened ? 1 : -1;
            speed+=way*(far ? 9 : 16)*dt;
            swing+=speed*dt;
            shake=Mathf.Max(0,shake-2.2f*dt);
            if((swing-goal)*way>=0)
            {
                swing=goal;
                speed=Mathf.Abs(speed)>1.2f ? -speed*.2f : 0;
                if(obstacle) obstacle.enabled=!opened;
                if(speed==0 && shake==0 && Yields()) enabled=false;
            }
            else Yields();
            Swing(swing+Mathf.Abs(Mathf.Sin(Time.time*47))*.035f*shake*shake);
        }

        // Only a shut door stops a person. An open leaf made a corner with the wall and whatever stood on the floor, and nobody came out of it.
        // The eyes still find it. False: it cannot be done yet.
        bool Yields()
        {
            if(!TryGetComponent<BoxCollider>(out var box)) return true;
            bool lets=opened || swing!=0;
            if(box.isTrigger==lets) return true;
            if(Time.time<settled || !lets && Within(box)) return false; // The paths of the wolf are made with the leaf as it stands. And nobody is shut into the wood.
            box.isTrigger=lets;
            return true;
        }
        bool Within(BoxCollider box)
        {
            const float Wide=.36f;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p.IsDead) continue;
                var at=transform.InverseTransformPoint(p.transform.position+Vector3.up)-box.center;
                if(Mathf.Abs(at.x)<box.size.x*.5f+Wide && Mathf.Abs(at.z)<box.size.z*.5f+Wide && Mathf.Abs(at.y)<box.size.y*.5f+1) return true;
            }
            return false;
        }

        // Claws hit the wood: the leaf jumps in its lock.
        internal void Shudder(float hard)
        {
            if(opened || down) return;
            shake=Mathf.Max(shake,hard);
            enabled=true;
            if(pair) pair.Shudder(hard);
        }

        Pose Lying => new(closed+shut*new Vector3(0,.07f,.25f*Inner),shut*Quaternion.Euler(86*Inner,0,4));
        Matrix4x4 Frame => transform.parent ? transform.parent.localToWorldMatrix : Matrix4x4.identity;
        internal Vector3 TestMiddle(float open)
        {
            var pose=At(open);
            return Frame.MultiplyPoint3x4(pose.position);
        }
        // The foot of the shut door and the way into the house, also while the leaf stands open.
        internal Vector3 ClosedAt => Frame.MultiplyPoint3x4(closed);
        internal Vector3 Inward => Frame.MultiplyVector(shut*Vector3.forward).normalized*Inner;
        // The portals of the village look into the house along +Z, the door of the cabin looks out.
        float Inner => site.kind==WorldPoi.Kind.Base ? -1 : 1;

        // A door that was beaten in lies on the floor behind its frame until somebody mends it.
        internal void Fallen(bool broken)
        {
            down=broken;
            topple=0;
            if(!broken) { swing=opened ? 1 : 0; speed=0; Swing(swing); }
            enabled=true;
            if(broken && TryGetComponent<Collider>(out var box)) box.isTrigger=true; // Nobody stumbles over it, but it can be hung again. Hung, it goes by Yields.
            if(pair) pair.Fallen(broken);
        }

        public string GetInteractionPrompt() => state.Prompt(this);

        public void Interact(GameObject actor) => state.Use(id,actor);
    }
}
