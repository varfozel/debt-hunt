using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // Boots: mine by the noise they make in the game's rules, those of the others by the way they walked.
    public sealed partial class CampaignSound
    {
        AudioSource feet;
        sealed class Floor { public byte[] best; public int wide,deep; public Vector3 from,size; public string[] cue; }
        readonly Dictionary<WorldChunk,Floor> floors=new();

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

        // A tile is read when somebody first walks on it. Friends are on other tiles than I am, so all of them are remembered.
        string Ground(Vector3 foot)
        {
            var tile=state.Grid.At(foot);
            if(!tile) return "step_dirt";
            if(!floors.TryGetValue(tile,out var f))
            {
                var data=tile.surface.terrainData;
                var weights=data.GetAlphamaps(0,0,data.alphamapWidth,data.alphamapHeight);
                var layers=data.terrainLayers;
                f=floors[tile]=new Floor {wide=weights.GetLength(1),deep=weights.GetLength(0),from=tile.surface.transform.position,size=data.size,cue=new string[layers.Length]};
                for(int i=0;i<layers.Length;i++) f.cue[i]=Named(layers[i] ? layers[i].name.ToLowerInvariant() : "");
                f.best=new byte[f.wide*f.deep];
                for(int j=0;j<f.best.Length;j++)
                {
                    int best=0;
                    for(int i=1;i<layers.Length;i++) if(weights[j/f.wide,j%f.wide,i]>weights[j/f.wide,j%f.wide,best]) best=i;
                    f.best[j]=(byte)best;
                }
            }
            if(f.cue.Length==0) return "step_dirt";
            var local=foot-f.from;
            int x=Mathf.Clamp((int)(local.x/f.size.x*f.wide),0,f.wide-1),z=Mathf.Clamp((int)(local.z/f.size.z*f.deep),0,f.deep-1);
            return f.cue[f.best[z*f.wide+x]];
        }

        static string Named(string layer) =>
            layer.Contains("mud") || layer.Contains("swamp") || layer.Contains("marsh") ? "step_mud" :
            layer.Contains("trail") || layer.Contains("road") || layer.Contains("track") || layer.Contains("gravel") ? "step_gravel" :
            layer.Contains("rock") || layer.Contains("stone") ? "step_stone" :
            layer.Contains("grass") || layer.Contains("meadow") || layer.Contains("moss") ? "step_grass" : "step_dirt";
    }
}
