using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    public sealed class WorldDevice : MonoBehaviour,IInteractable
    {
        public enum Action { Door, Chest, Sale, Payment }
        public string id;
        public Action action;
        public WorldPoi site;
        public CampaignState state;
        public bool opened;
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
                transform.SetLocalPositionAndRotation(opened?rest:closed,opened?rotation:shut);
                if(obstacle) obstacle.enabled=used;
                if(pair) pair.Apply(used);
            }
            else opened=used;
        }

        public string GetInteractionPrompt() => action switch
        {
            Action.Door => opened ? "[E] Зачинити" : "[E] Відчинити",
            Action.Sale => "[E] Продати здобич",
            Action.Payment => "[E] Погасити спільний борг",
            _ => opened ? "Порожньо" : "[E] Обшукати ящик"
        };

        public void Interact(GameObject actor) => state.Use(id,actor);
    }
}
