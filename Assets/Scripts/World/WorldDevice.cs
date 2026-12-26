using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    public sealed class WorldDevice : MonoBehaviour,IInteractable
    {
        public enum Action { Door, Chest, Sale, Payment, Generator, Shop, Stove, Map, Note, Collector, Saw, Fire, Kitchen,
            Cart, Truck, Axe, Freight, Mast, Buyer, LadderUp, LadderDown, Lamp, Safe, Find, Trap, Bell, Glass, Bunk, Spot, Gate, Slip, Haul, Doorpost }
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

        public void Door(Vector3 position,Quaternion facing,WorldDevice other=null)
        {
            pair=other;
            rest=transform.localPosition;
            rotation=transform.localRotation;
            closed=position;
            shut=facing;
            settled=Time.time+6;
            Hang();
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

        bool down;
        Vector3 hinge;                          // in the space of the leaf
        float swing=1,speed,topple,settled,shake; // 0 shut, 1 open
        const float Widest=95;                  // a door that opens further shuts somebody up in the corner behind it

        // The place that stays where it is while the leaf goes from shut to open.
        void Hang()
        {
            var turn=Quaternion.Inverse(shut)*rotation;
            float angle=Mathf.DeltaAngle(0,turn.eulerAngles.y)*Mathf.Deg2Rad;
            var way=Quaternion.Inverse(shut)*(rest-closed);
            if(Mathf.Abs(angle)<.05f) { hinge=Vector3.zero; return; }
            // p = R p + way, on the ground plane
            float c=1-Mathf.Cos(angle),n=Mathf.Sin(angle),d=c*c+n*n;
            hinge=new Vector3((c*way.x+n*way.z)/d,0,(c*way.z-n*way.x)/d);
            float wide=Mathf.Abs(angle)*Mathf.Rad2Deg;
            if(wide<=Widest) return;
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
            if(action!=Action.Door) { enabled=false; return; }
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
            speed+=way*16*dt;
            swing+=speed*dt;
            shake=Mathf.Max(0,shake-2.2f*dt);
            if((swing-goal)*way>=0)
            {
                swing=goal;
                speed=Mathf.Abs(speed)>1.2f ? -speed*.2f : 0;
                if(obstacle) obstacle.enabled=!opened;
                if(speed==0 && shake==0) enabled=false;
            }
            Swing(swing+Mathf.Abs(Mathf.Sin(Time.time*47))*.035f*shake*shake);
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
            if(TryGetComponent<Collider>(out var box)) box.isTrigger=broken; // Nobody stumbles over it, but it can be hung again.
            if(pair) pair.Fallen(broken);
        }

        public string GetInteractionPrompt() => state.Prompt(this);

        public void Interact(GameObject actor) => state.Use(id,actor);
    }
}
