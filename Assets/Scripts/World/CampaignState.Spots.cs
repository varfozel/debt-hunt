using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The small places: hold E, and what the people of this forest left behind falls out.
    public sealed partial class CampaignState
    {
        internal const string SpotKey="spot/";
        const string Refilled="/again",SpotPlan="spots/plan";
        string[] spotIds;
        internal IReadOnlyList<Spot> Spots => Grid.Spots;
        internal string SpotId(int i)
        {
            spotIds??=Enumerable.Range(0,Grid.Spots.Length).Select(n=>SpotKey+n).ToArray();
            return spotIds[i];
        }
        internal bool Searched(int spot) => On(SpotId(spot));

        // An older build has put the small places of this world elsewhere. All of them are untouched again. What had fallen out of the old ones
        // keeps lying where it lies, so what falls out of the new ones needs ids of its own.
        void ReplantSpots()
        {
            if(Level(SpotPlan)==WorldSpots.Edition) return;
            foreach(var id in levels.Keys.Where(k=>k.StartsWith(SpotKey,StringComparison.Ordinal) && !k.EndsWith(Refilled,StringComparison.Ordinal)).ToArray())
            {
                levels.Remove(id);
                levels[id+Refilled]=100*WorldSpots.Edition+data.day;
            }
            levels[SpotPlan]=WorldSpots.Edition;
        }

        // What the hands do there: the words at the crosshair, those beside the ring, the sound, the seconds, how far the noise carries,
        // and what the finder is told.
        internal readonly struct Labour
        {
            internal readonly string ask,busy,cue;
            internal readonly float seconds,noise;
            internal readonly string[] tales;
            internal Labour(string ask,string busy,string cue,float seconds,float noise,params string[] tales)
            {
                this.ask=ask; this.busy=busy; this.cue=cue; this.seconds=seconds; this.noise=noise; this.tales=tales;
            }
        }

        static readonly Labour[] labours=
        {
            /* Tent */ new("search the tent","Search the tent","search",2.5f,0,"Two sleeping bags. They left barefoot.",
                "A child's drawing of a big dog. It stands on two legs.","The tent was cut open from the inside."),
            /* Well */ new("wind up the bucket","Wind up the bucket","well_turn",4,20,"The rope is worn where somebody pulled every morning.",
                "Something scratched the stones, from below.","The water tastes of iron. The rest is worth more."),
            /* Grave */ new("dig","Dig","dig",5,22,"No name on the cross. Only a date, and it is next week.",
                "Whoever dug this was in a hurry, too.","Nobody lies in it. Only what he owned."),
            /* Trailer */ new("look under the tarp","Look under the tarp","search",2.5f,8,"A debt slip is stapled to the tarp. Same lender.",
                "Packed for a long journey. It got as far as here.","The wheel came off. The driver went on without it."),
            /* Freight */ new("pry the crate open","Pry the crate open","pry",3,26,"Fell off a truck. The truck never came back for it.",
                "The label says: return to sender. There is no sender.","Claw marks on the lid. Something else was hungry."),
            /* Hollow */ new("reach in","Reach in","search",2,0,"Somebody's savings. A squirrel would have chosen better.",
                "A good place to hide things. Not a good place to hide.","Fur on the bark, long and gray."),
            /* Hide */ new("search the hide","Search the hide","search",2.5f,0,"Seventeen notches in the wood. Then he stopped counting.",
                "A hunter sat here. His rifle is gone, and so is he.","From here you see the whole path. And the path sees you."),
            /* Table */ new("search the table","Search the table","search",2,6,"The soup went cold years ago.",
                "A table for two. Only one of them ate.","They got up in the middle of a meal."),
            /* Woodpile */ new("look behind the logs","Look behind the logs","search",2.5f,10,"Cut for a winter that he didn't stay for.",
                "Wrapped in a newspaper from the week they all left.","Behind the last row, where a wife wouldn't look."),
            /* Pole */ new("cut the cable loose","Cut the cable loose","cable",4,18,"The line has been dead for years. The copper is still good.",
                "It didn't fall. It was pushed.","Somebody tried to mend it. His gloves are still here."),
            /* Shrine */ new("take the offering","Take the offering","search",1.5f,0,"For those who went out and didn't come back.",
                "Nobody sees you take it. Probably.","Somebody lit this candle not long ago."),
            /* Fuel */ new("shake the cans","Shake the cans","cans",2.5f,24,"One can is still full. The rest is rainwater.",
                "The sawmill's spare fuel. The sawmill won't miss it.","The machine is dead. The fuel isn't."),
            /* Cart */ new("search the load","Search the load","search",2,8,"He packed everything he had and got two hundred meters.",
                "A wheel broke. He didn't stop to mend it.","Everything on it was somebody's favorite thing."),
            /* Rock */ new("search the bedding","Search the bedding","search",2.5f,0,"Somebody slept here with his back to the stone. Clever.",
                "Scratched into the rock: don't whistle.","One blanket, and no footprints leading away."),
            /* Cabinet */ new("open the cabinet","Open the cabinet","pry_open",2,14,"They carried it this far. Then they ran.",
                "There's a coat in it, your size.","Grandmother's good cabinet. Nobody came back for it."),
            /* Pack */ new("search the backpack","Search the backpack","search",2,0,"The straps are torn, not opened.",
                "A debt slip with somebody else's name. Same lender.","Sandwiches, a map, no owner.")
        };
        internal static Labour LabourAt(SpotKind kind) => labours[(int)kind];

        string DescribeSpot(WorldDevice device) =>
            On(device.id) ? "" : "[E] Hold to "+LabourAt(Grid.Spots[Number(device.id)].kind).ask;

        // The work is done on the machine of the one who does it. True when it is finished and the owner of the campaign may be told.
        bool Toiled(WorldDevice device,GameObject actor)
        {
            if(CampaignToil.Finished(device.id)) return true;
            if(On(device.id)) return false;
            int i=Number(device.id);
            var work=LabourAt(Grid.Spots[i].kind);
            CampaignToil.Begin(device.id,work.busy,work.cue,scenery.SpotHand(i),work.seconds);
            return false;
        }

        void UseSpot(WorldDevice device,GameObject actor)
        {
            if(On(device.id)) return;
            int i=Number(device.id),again=(int)Level(device.id+Refilled);
            var spot=Grid.Spots[i];
            var work=LabourAt(spot.kind);
            SetLevel(device.id,1);
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Spots,1+i,again));
            float far=Vector3.Distance(spot.at,Home.transform.position);
            var finds=CampaignRules.Finds(spot.kind,rng,(far-60)/440);
            var hand=scenery.SpotHand(i);
            bool precious=false;
            for(int k=0;k<finds.Count;k++)
            {
                string prefab=finds[k];
                precious|=CampaignRules.Precious(prefab);
                if(!prefabs.ContainsKey(prefab)) prefab=CampaignRules.Stand(prefab);
                string id=$"{device.id}/contents/{k}";
                var item=Place(again>0 ? Again(id,again) : id,prefab,scenery.SpotFloor(i,k));
                if(item) item.Fall(hand+Vector3.up*.15f);
            }
            Sound(precious ? "find_rare" : "find",hand,.9f,24);
            if(work.noise>0) NoiseSystem.EmitNoise(hand,work.noise,"Search");
            Tell(actor,work.tales[(i+again)%work.tales.Length],6);
            // Whoever robs the dead or the saints after dark is heard.
            if(clock.IsNight && spot.kind is SpotKind.Shrine or SpotKind.Grave) hunt.Lure(hand,260);
            dirty=true;
        }

        // Somebody was here in the night, or it was the wind: a few of the places near the cabin have something in them again.
        void SpotsAtDawn(int day)
        {
            if(day<2) return;
            var rng=new System.Random(data.recipe.Stream(WorldRecipe.Domain.Spots,777,day));
            var home=Home.transform.position;
            var empty=new List<int>();
            for(int i=0;i<Grid.Spots.Length;i++)
            {
                var at=Grid.Spots[i].at;
                if(!Searched(i) || Vector3.Distance(at,home)>230 || players.Values.Any(p=>p && (p.transform.position-at).sqrMagnitude<40*40)) continue;
                empty.Add(i);
            }
            for(int n=3+Mathf.Clamp(players.Count,1,3)-1;n>0 && empty.Count>0;n--)
            {
                int pick=rng.Next(empty.Count);
                string id=SpotId(empty[pick]);
                empty.RemoveAt(pick);
                SetLevel(id+Refilled,day);
                SetLevel(id,0);
            }
        }

        // --- what lies about ------------------------------------------------------------------------------------

        // Things in the open within `range` that are worth picking up. The list is the caller's, it is cleared first.
        internal void Lying(Vector3 at,float range,List<LootItem> into)
        {
            into.Clear();
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && item.isActiveAndEnabled && (item.transform.position-at).sqrMagnitude<range*range) into.Add(item);
        }
    }
}
