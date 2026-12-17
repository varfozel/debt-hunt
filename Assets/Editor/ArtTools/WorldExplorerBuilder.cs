using System;
using System.Linq;
using DebtHunt.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.Art
{
    public sealed partial class WorldBuilder
    {
        static void SetupExplorer(WorldGrid grid)
        {
            var roots=grid.gameObject.scene.GetRootGameObjects();
            var explorer=grid.GetComponent<WorldExplorer>();
            if(!explorer) explorer=grid.gameObject.AddComponent<WorldExplorer>();
            var prefab=Need<GameObject>("Assets/Prefabs/PlayerNetworked.prefab");
            var player=roots.SelectMany(r=>r.GetComponentsInChildren<PlayerController>(true)).SingleOrDefault();
            if(player && PrefabUtility.GetCorrespondingObjectFromSource(player.gameObject)!=prefab)
                throw new InvalidOperationException("Another player already exists in DebtHuntWorld.");
            if(!player) player=((GameObject)PrefabUtility.InstantiatePrefab(prefab)).GetComponent<PlayerController>();
            explorer.player=player;
            explorer.sleeve=Need<Material>(Props+"Canvas.mat");
            explorer.leather=Need<Material>(Props+"ShadowWood.mat");
            explorer.trim=Need<Material>(Props+"Brass.mat");
            explorer.sample=Need<GameObject>("Assets/Prefabs/Loot/Loot_OldTools.prefab").GetComponent<LootItem>();

            // Migrate the original generated overview without touching hand-built scene roots.
            var overview=roots.SingleOrDefault(o=>o.name=="World overview" && o.GetComponent<Camera>());
            if(overview)
            {
                DestroyImmediate(overview.GetComponent<AudioListener>());
                DestroyImmediate(overview.GetComponent<UniversalAdditionalCameraData>());
                DestroyImmediate(overview.GetComponent<Camera>());
                if(overview.transform.childCount==0 && overview.GetComponents<Component>().Length==1)
                    DestroyImmediate(overview);
            }

            var view=player.GetComponentInChildren<Camera>(true);
            var listener=view.GetComponent<AudioListener>();
            var body=player.transform.Find("Visual").gameObject;
            player.gameObject.SetActive(false);
            try
            {
                var pose=explorer.Spawn();
                player.transform.SetPositionAndRotation(pose.position,pose.rotation);
                body.SetActive(false);
                view.enabled=listener.enabled=true;
                view.nearClipPlane=.03f;
                view.farClipPlane=Mathf.Max(500,grid.recipe.streaming+100);
                view.fieldOfView=72;
            }
            finally { player.gameObject.SetActive(true); }

            var urp=view.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing=true;
            foreach(var part in new UnityEngine.Object[]{player.gameObject,player.transform,body,view,listener,urp})
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            EditorUtility.SetDirty(explorer);
            var scene=grid.gameObject.scene.GetRootGameObjects();
            if(scene.SelectMany(o=>o.GetComponentsInChildren<Camera>()).Count(c=>c.enabled)!=1 ||
               scene.SelectMany(o=>o.GetComponentsInChildren<AudioListener>()).Count(l=>l.enabled)!=1 ||
               !player.GetComponent<CharacterController>().enabled || !view.GetComponent<PlayerCamera>().enabled ||
               !player.GetComponent<PlayerInteraction>().enabled || !player.GetComponent<PlayerInventory>().enabled)
                throw new InvalidOperationException("Expected one active FPS rig with interaction and inventory.");
            Debug.Log($"Solo FPS ready for seed {grid.seed} at {player.transform.position}");
        }
    }
}
