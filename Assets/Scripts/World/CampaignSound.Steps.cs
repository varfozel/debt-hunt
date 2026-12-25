using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Boots: mine by the noise they make in the game's rules, those of the others by the way they walked.
    public sealed partial class CampaignSound
    {
        AudioSource feet;
        float[,,] weights;
        string[] ground;
        WorldChunk mapped;

        void Step(Vector3 position,float radius,string tag)
        {
            float level=tag switch
            {
                "PlayerWalk" => .52f, "PlayerCrouch" => .24f, "PlayerSprint" => .8f, "PlayerJump" => .45f, "PlayerLand" => .95f, _ => 0
            };
            if(level==0) return;
            var me=PlayerHealth.LocalPlayer;
            if(!me || (position-me.transform.position).sqrMagnitude>.05f) return;
            var clip=Surface(position,out _);
            if(!clip) return;
            if(!feet)
            {
                feet=Flat("Feet");
                feet.bypassReverbZones=false;
                feet.reverbZoneMix=.45f;
            }
            feet.pitch=Random.Range(.96f,1.04f);
            feet.PlayOneShot(clip,level*Random.Range(.85f,1f));
        }

        sealed class Walker
        {
            internal PlayerController legs;
            internal Vector3 at;
            internal float way;
        }
        readonly Dictionary<PlayerHealth,Walker> remote=new();

        void Remote(float dt)
        {
            if(dt<=0) return;
            foreach(var p in PlayerHealth.AllPlayers)
            {
                if(!p || p==PlayerHealth.LocalPlayer || p.IsDead) continue;
                var now=p.transform.position;
                if(!remote.TryGetValue(p,out var w))
                {
                    remote[p]=new Walker {legs=p.GetComponent<PlayerController>(),at=now};
                    continue;
                }
                float step=Vector3.ProjectOnPlane(now-w.at,Vector3.up).magnitude,speed=step/dt;
                w.at=now;
                if(step>2) continue;
                bool runs=speed>5.4f;
                if((w.way+=step)<(runs ? 2.1f : 1.75f)) continue;
                w.way=0;
                var clip=Surface(now,out string cue);
                if(clip) Play(cue,clip,now,w.legs && w.legs.IsCrouching ? .25f : runs ? .95f : .6f,runs ? 34 : 20);
            }
        }

        AudioClip Surface(Vector3 foot,out string cue)
        {
            cue="step_dirt";
            if(Physics.Raycast(foot+Vector3.up*.35f,Vector3.down,out var hit,2.2f,~0,QueryTriggerInteraction.Ignore))
            {
                if(hit.collider is TerrainCollider) cue=Ground(foot);
                else
                {
                    string n=hit.collider.name;
                    cue=n.Contains("Rock") || n.Contains("Outcrop") || n.Contains("OUTCROP") || n.Contains("Boulder") || n.Contains("Concrete") ||
                        n.Contains("Freight") || n.Contains("Truck") ? "step_stone" : "step_wood";
                }
            }
            // A downpour turns every path into mud.
            if(Storm>.55f && indoors<.5f && cue=="step_dirt") cue="step_mud";
            return Take(cue);
        }

        // Mud holds the boots. The wolf's paws are wider.
        internal bool Mud(Vector3 foot) => Physics.Raycast(foot+Vector3.up*.35f,Vector3.down,out var hit,1.2f,~0,QueryTriggerInteraction.Ignore) &&
            hit.collider is TerrainCollider && Ground(foot)=="step_mud";

        // Only the tile underfoot is read, and only when it changes.
        string Ground(Vector3 foot)
        {
            var tile=state.Grid.At(foot);
            if(!tile) return "step_dirt";
            var data=tile.surface.terrainData;
            if(mapped!=tile)
            {
                mapped=tile;
                weights=data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
                var layers=data.terrainLayers;
                ground=new string[layers.Length];
                for(int i=0;i<layers.Length;i++) ground[i]=Named(layers[i] ? layers[i].name.ToLowerInvariant() : "");
            }
            if(ground.Length==0) return "step_dirt";
            var local=foot-tile.surface.transform.position;
            int x=Mathf.Clamp((int)(local.x/data.size.x*weights.GetLength(1)),0,weights.GetLength(1)-1);
            int z=Mathf.Clamp((int)(local.z/data.size.z*weights.GetLength(0)),0,weights.GetLength(0)-1);
            int best=0;
            for(int i=1;i<ground.Length;i++) if(weights[z,x,i]>weights[z,x,best]) best=i;
            return ground[best];
        }

        static string Named(string layer) =>
            layer.Contains("mud") || layer.Contains("swamp") || layer.Contains("marsh") ? "step_mud" :
            layer.Contains("trail") || layer.Contains("road") || layer.Contains("track") || layer.Contains("gravel") ? "step_gravel" :
            layer.Contains("rock") || layer.Contains("stone") ? "step_stone" :
            layer.Contains("grass") || layer.Contains("meadow") || layer.Contains("moss") ? "step_grass" : "step_dirt";
    }
}
