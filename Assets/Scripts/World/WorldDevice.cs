using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    public sealed class WorldDevice : MonoBehaviour,IInteractable
    {
        public enum Action { Door, Chest, Sale, Payment, Generator, Shop, Stove, Map, Note, Collector, Saw, Fire, Kitchen,
            Cart, Truck, Axe, Freight, Mast, Buyer, LadderUp, LadderDown, Lamp, Safe, Find, Trap, Bell, Glass, Bunk }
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
                goal=opened ? rest : closed;
                target=opened ? rotation : shut;
                if(!down) transform.SetLocalPositionAndRotation(goal,target);
                if(obstacle) obstacle.enabled=used;
                if(pair) pair.Apply(used);
            }
            else opened=used;
        }

        Quaternion target;
        Vector3 goal;
        bool down;
        Matrix4x4 Frame => transform.parent ? transform.parent.localToWorldMatrix : Matrix4x4.identity;
        // The foot of the shut door and the way into the house, also while the leaf stands open.
        internal Vector3 ClosedAt => Frame.MultiplyPoint3x4(closed);
        internal Vector3 Inward => Frame.MultiplyVector(shut*Vector3.forward).normalized*Inner;
        // The portals of the village look into the house along +Z, the door of the cabin looks out.
        float Inner => site.kind==WorldPoi.Kind.Base ? -1 : 1;

        // A door that was beaten in lies on the floor behind its frame until dawn.
        internal void Fallen(bool broken)
        {
            down=broken;
            if(broken)
                transform.SetLocalPositionAndRotation(closed+shut*new Vector3(0,.07f,.25f*Inner),shut*Quaternion.Euler(86*Inner,0,4));
            else transform.SetLocalPositionAndRotation(goal,target);
            if(TryGetComponent<Collider>(out var box)) box.enabled=!broken;
            if(pair) pair.Fallen(broken);
        }

        public string GetInteractionPrompt() => state.Prompt(this);

        public void Interact(GameObject actor) => state.Use(id,actor);
    }
}
