using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // The errands of the wolf without the director of the night: his bed, a theft that succeeds, one that is stopped, and what he learns.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Errands()
        {
            foreach(int seed in new[]{8651,111})
            {
                yield return Must("raid: start "+seed,900,Enter(seed));
                yield return Do("raid: beds in "+seed,120,Beds());
                if(seed==8651)
                {
                    yield return Do("raid: carries a thing off",240,Theft(false));
                    yield return Do("raid: hurt he drops it",240,Theft(true));
                    yield return Do("raid: he learns about ducking",60,Learns());
                }
                yield return Do("raid: leave "+seed,120,LeaveIfInside());
            }
        }

        IEnumerator Beds()
        {
            var wolf=WerewolfAI.All[0];
            var home=State.Home.transform.position;
            var way=new NavMeshPath();
            for(int site=1;site<=4;site++)
            {
                bool there=wolf.Bed(State.Grid.locations[site].transform.position);
                var bed=WerewolfAI.BedPlace;
                float far=Vector3.ProjectOnPlane(bed-State.Grid.locations[site].transform.position,Vector3.up).magnitude;
                Check("a bed at site "+site,there,$"{bed}, {far:0} m from its middle, {Vector3.Distance(bed,home):0} m from the cabin",false);
                Check("the bed is far from the cabin and on his paths",Vector3.Distance(bed,home)>=80 && NavMesh.SamplePosition(bed,out _,1,NavMesh.AllAreas),bed.ToString());
                yield return null;
            }
        }

        IEnumerator Theft(bool hurt)
        {
            yield return Hour(true,.3f);
            Hunt.Night(2);
            yield return Until("a wolf is out",30,()=>Hunt.Out.Any());
            var wolf=Hunt.Out.First();
            var gate=State.Scenery.Gates[0].position;
            var off=Vector3.ProjectOnPlane(gate-State.Home.transform.position,Vector3.up).normalized;
            // The man is far off behind the cabin, and nothing is shut.
            Warp(State.Home.transform.position-off*120+Vector3.up*3);
            NavMesh.SamplePosition(gate+off*14,out var from,6,NavMesh.AllAreas);
            // The night gives orders of its own; this one asks again until he has come.
            wolf.GetComponent<NavMeshAgent>().Warp(from.position+off*3);
            yield return Frames(3);
            yield return Until("he goes to the gate",30,()=>wolf.Prowl(from.position) && wolf.Reached(from.position,3));
            string word="Loot_Samovar|0";
            Vector3 dropped=default;
            NavMesh.SamplePosition(gate+off*5,out var place,4,NavMesh.AllAreas);
            yield return Until("he goes for the thing",20,()=>wolf.Fetch(place.position,word));
            yield return Until("he is at it",30,()=>wolf.CurrentState==WerewolfState.Seizing);
            // Who says yes here is the campaign; without an act there is none.
            typeof(WerewolfAI).GetField("jaws",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(wolf,word);
            Check("he takes it away",wolf.CarryOff(gate+off*85),wolf.CurrentState.ToString());
            yield return Until("he runs with it",10,()=>wolf.CurrentState==WerewolfState.Carrying);
            if(hurt)
            {
                yield return Wait(.8f);
                dropped=wolf.transform.position;
                wolf.TakeWeaponDamage(5,5,wolf.transform.position+Vector3.up);
                yield return Until("his jaws are empty",3,()=>wolf.InJaws=="");
                Check("it lies where he was hurt",FindObjectsByType<LootItem>(FindObjectsSortMode.None).Any(i=>i.name.StartsWith("Loot_Samovar") && Vector3.Distance(i.transform.position,dropped)<4),dropped.ToString());
            }
            else
            {
                yield return Until("he has got away with it",60,()=>wolf.InJaws=="");
                Check("he is out of sight by then",Vector3.Distance(wolf.transform.position,Feet)>35,$"{Vector3.Distance(wolf.transform.position,Feet):0} m");
            }
            Hunt.Calm();
        }

        IEnumerator Learns()
        {
            float before=State.DuckReach;
            State.CaughtDucking();
            float after=State.DuckReach;
            State.CaughtDucking();
            Check("one who ducks is found from farther away on later nights",after>before,$"{before} to {after} m");
            Same("not twice for one night",State.DuckReach,after);
            yield break;
        }
    }
}
