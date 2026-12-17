using System;
using DebtHunt.Art;
using Mirror;
using UnityEngine;

namespace DebtHunt.World
{
    // Solo preview only. Network sessions own their player and spawn lifecycle.
    [DefaultExecutionOrder(-500), DisallowMultipleComponent, RequireComponent(typeof(WorldGrid))]
    public sealed class WorldExplorer : MonoBehaviour
    {
        public PlayerController player;
        public Material sleeve, leather, trim;
        public LootItem sample;
        LootItem pickup;
        bool started;

        void Awake() => player.gameObject.SetActive(false);

        void Start()
        {
            if(NetworkServer.active || NetworkClient.active) return;
            started=true;
            Relocate();
            var view=player.GetComponentInChildren<Camera>();
            view.gameObject.AddComponent<PrototypeHands>().Setup(player,sleeve,leather,trim);
            PrototypeExpedition.BuildHud(transform,player);
            player.SetCursorLocked(true);
        }

        void Update()
        {
            if(started && Cursor.lockState!=CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                player.SetCursorLocked(true);
        }

        public void Relocate()
        {
            if(!started) return;
            var controller=player.GetComponent<CharacterController>();
            controller.enabled=false;
            var pose=Spawn();
            player.transform.SetPositionAndRotation(pose.position,pose.rotation);
            controller.enabled=true;
            player.gameObject.SetActive(true);
            controller.Move(Vector3.down*.2f);

            // One offline pickup to exercise the existing interaction and inventory path.
            if(!pickup)
            {
                var point=pose.position+pose.forward*1.35f;
                var terrain=GetComponent<WorldGrid>().At(point).surface;
                point.y=terrain.SampleHeight(point)+terrain.transform.position.y;
                pickup=Instantiate(sample,point,pose.rotation);
                pickup.transform.position+=Vector3.up*(point.y-pickup.GetComponent<Collider>().bounds.min.y+.01f);
            }
        }

        public Pose Spawn()
        {
            Physics.SyncTransforms();
            var grid=GetComponent<WorldGrid>();
            var home=grid.locations[(int)WorldGrid.Site.Base];
            var entry=home.transform.TransformPoint(home.entrances[0]);
            var road=home.roadLinks.Length>0 ? home.transform.TransformPoint(home.roadLinks[0]) :
                entry-home.transform.forward*12;
            var controller=player.GetComponent<CharacterController>();
            float radius=controller.radius+.12f;
            var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.SoloSpawn));
            var axis=Vector3.ProjectOnPlane(road-entry,Vector3.up).normalized;
            for(int i=0;i<32;i++)
            {
                var p=entry+axis*(4.5f+(float)rng.NextDouble()*5)+home.transform.right*((float)rng.NextDouble()-.5f)*i*.32f;
                var tile=grid.At(p);
                if(!tile) continue;
                var ground=tile.GetComponent<TerrainCollider>();
                if(!ground.Raycast(new Ray(p+Vector3.up*4,Vector3.down),out var hit,8) ||
                    Vector3.Angle(hit.normal,Vector3.up)>Mathf.Min(18,controller.slopeLimit)) continue;
                var foot=hit.point+Vector3.up*.08f;
                var lower=foot+Vector3.up*radius;
                var upper=foot+Vector3.up*(controller.height-radius+.25f);
                bool Blocked(Vector3 target)
                {
                    var delta=Vector3.ProjectOnPlane(target-foot,Vector3.up);
                    return Physics.CapsuleCast(lower,upper,radius,delta.normalized,delta.magnitude,
                        Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                }
                if(Physics.CheckCapsule(lower,upper,radius,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)
                    || Blocked(entry) || Blocked(road)) continue;
                var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(entry-foot,Vector3.up));
                return new Pose(foot+Vector3.up*(controller.height*.5f-controller.center.y),facing);
            }
            throw new InvalidOperationException("No safe walking route between the cabin entrance and road.");
        }
    }
}
