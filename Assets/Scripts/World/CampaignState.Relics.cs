using System;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using UnityEngine;
using UnityEngine.AI;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Why anybody would go out at night: relics come up with the dark and glow between the trees. Whoever carries one has the wolf behind him,
    // and what is not sold by dawn is dust. Relics that somebody found by day are ordinary goods and stay what they are.
    public sealed partial class CampaignState
    {
        internal const string Relics="Loot_SwampArtifact",RelicKey="relic/";
        string IdOf(LootItem item)
        {
            foreach(var pair in spawned) if(pair.Value==item) return pair.Key;
            return null;
        }
        internal bool OfTheNight(LootItem item) => Is(item,Relics) && IdOf(item)?.StartsWith(RelicKey,StringComparison.Ordinal)==true;

        void RelicsAtDusk(int day)
        {
            if(game.CurrentRunState!=GameManager.RunState.Playing || !prefabs.ContainsKey(Relics)) return;
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Relics,day));
            var home=Home.transform.position;
            var den=SiteOf(Kind.Danger);
            var (from,to)=CampaignRules.RelicRing(day);
            int wanted=CampaignRules.Relics(day,Mathf.Max(1,players.Count));
            float edge=Grid.size*.5f-30,turn=rng.Next(360);
            var laid=new List<Vector3>();
            for(int tries=0;laid.Count<wanted && tries<400;tries++)
            {
                // One in every direction, the nearest first.
                float angle=turn+(laid.Count+(float)rng.NextDouble()*.9f)*360/wanted;
                float away=laid.Count==0 ? Mathf.Lerp(from,Mathf.Lerp(from,to,.35f),(float)rng.NextDouble()) : Mathf.Lerp(from,to,(float)rng.NextDouble());
                var p=home+Quaternion.Euler(0,angle,0)*Vector3.forward*away;
                if(Mathf.Abs(p.x)>edge || Mathf.Abs(p.z)>edge || !Ground(p,out var floor) || Steep(floor) || !Clear(floor,.5f)) continue;
                if(den && Vector3.Distance(den.transform.position,floor)<75 || laid.Any(o=>(o-floor).sqrMagnitude<45*45)) continue;
                // Where nobody can walk there is nothing to fetch.
                if(hunt.Ready && !NavMesh.SamplePosition(floor,out _,1.2f,NavMesh.AllAreas)) continue;
                if(Place(RelicKey+day+"/"+laid.Count,Relics,floor)==null && !spawned.ContainsKey(RelicKey+day+"/"+laid.Count) &&
                    !data.collected.Contains(RelicKey+day+"/"+laid.Count)) continue;
                laid.Add(floor);
            }
            pull=20;
        }

        // The dark takes back what it lent.
        void RelicsAtDawn()
        {
            foreach(var pair in spawned.Where(s=>s.Key.StartsWith(RelicKey,StringComparison.Ordinal)).ToArray())
            {
                var item=pair.Value;
                if(!item) { spawned.Remove(pair.Key); continue; }
                if(!item.IsInInventory)
                {
                    Crumble(item.transform.position);
                    data.Take(pair.Key);
                    item.OnSold();
                    continue;
                }
                // Death does not carry it over the dawn either.
                if(item.GetComponentInParent<DeathBackpack>(true) is DeathBackpack pack && pack)
                {
                    Crumble(pack.transform.position+Vector3.up*.3f);
                    data.Take(pair.Key);
                    pack.Discard(item);
                    item.OnSold();
                    continue;
                }
                foreach(var p in players.Values)
                {
                    if(!p || !p.TryGetComponent<PlayerInventory>(out var inv)) continue;
                    for(int i=0;i<PlayerInventory.SlotCount;i++)
                    {
                        if(inv.GetSlot(i)!=item) continue;
                        Crumble(p.transform.position+Vector3.up);
                        inv.ServerConsume(i);
                        Tell(p.gameObject,"The relic is dust. Next time sell it before dawn.",7);
                    }
                }
            }
        }

        void Crumble(Vector3 at)
        {
            if(isServer) RpcDust(at);
            else scenery.Dust(at);
        }
        [Mirror.ClientRpc] void RpcDust(Vector3 at) { if(scenery) scenery.Dust(at); }

        // It calls him, louder when there are more of them.
        float pull,wind,blown=7;
        void Pull(float dt)
        {
            if((pull-=dt)>0) return;
            pull=5;
            // The wind turns slowly and carries the scent to one side.
            if(wind==0) wind=UnityEngine.Random.value*360;
            wind+=UnityEngine.Random.Range(-45f,45f);
            blown=Mathf.Clamp(blown+UnityEngine.Random.Range(-1.5f,1.5f),5,9);
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || hunt.Barred(p.transform.position)) continue;
                int count=0;
                var inv=p.GetComponent<PlayerInventory>();
                for(int i=0;i<PlayerInventory.SlotCount;i++) if(Is(inv.GetSlot(i),Relics)) count++;
                // Whoever ducks without a light keeps the scent close to the ground, and it reaches nobody.
                if(count==0 || p.IsCrouching && !(p.TryGetComponent(out PlayerFlashlight lamp) && lamp.IsOn)) continue;
                // A scent drifts between the trees. The wolf runs a few steps beside his way, and whoever ducks in time is passed by.
                var drift=Quaternion.Euler(0,wind,0)*Vector3.forward*blown;
                float reach=(clock.CurrentDay<=1 ? 90 : clock.CurrentDay<=3 ? 120 : 150)+55*count;
                hunt.Call(p.transform.position+drift,reach);
            }
        }
    }
}
