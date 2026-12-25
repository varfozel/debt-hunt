using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What the cabin can be given for money that the collector would have liked, too.
    public sealed partial class CampaignState
    {
        internal const int FirstFitting=100;
        internal bool Flooded => On(Power) && On(CampaignRules.Flood);

        void Fit(int i,GameObject actor)
        {
            if(!ownsCampaign || !Live || i<0 || i>=CampaignRules.Fittings.Length || !actor || actor.GetComponent<PlayerHealth>().IsDead ||
                !devices.TryGetValue(Home.Socket("radio"),out var radio) || !Near(actor,radio,4.5f)) return;
            var f=CampaignRules.Fittings[i];
            if(On(f.id)) return;
            if(game.CurrentMoney<f.price) { Tell(actor,$"You are ${f.price-game.CurrentMoney} short."); return; }
            game.SpendMoney(f.price);
            SetLevel(f.id,1);
            Sound("repair",Home.transform.position+Vector3.up*1.5f,.9f,30);
            Say(f.name+": in place.");
            if(f.id==CampaignRules.Atlas) Stock();
            dirty=true;
        }

        internal float Hold(WorldDevice door) =>
            CampaignRules.DoorHold*(On(CampaignRules.Braces) && door && door.site && door.site.kind==Kind.Base ? 2 : 1);

        // Cans on a wire. They need no current, and they do not care who touches them.
        float tins,tinsRest;
        void Tins(float dt)
        {
            tinsRest-=dt;
            if((tins-=dt)>0 || !On(CampaignRules.Tins)) return;
            tins=.4f;
            if(tinsRest>0) return;
            foreach(var wolf in hunt.Out)
            {
                float away=Vector3.ProjectOnPlane(wolf.transform.position-Home.transform.position,Vector3.up).magnitude;
                if(away>scenery.Ring+9 || away<scenery.Ring-3) continue;
                tinsRest=13;
                Sound("tins",wolf.transform.position+Vector3.up,1,70);
                return;
            }
        }

        // What lies in the open, counted for every place: "1:3;4:2".
        void Stock()
        {
            string text="";
            for(int i=1;i<Grid.locations.Length;i++)
            {
                int n=Lying(Grid.locations[i]);
                if(n>0) text+=(text.Length>0 ? ";" : "")+(int)Grid.locations[i].kind+":"+n;
            }
            SetWord("stock",text);
        }

        int Lying(WorldPoi site) => !site ? 0 : spawned.Values.Count(x=>x && !x.IsInInventory && Worth(x)>0 && !Is(x,"ForestMushroom") &&
            Vector3.ProjectOnPlane(x.transform.position-site.transform.position,Vector3.up).sqrMagnitude<(site.radius+7)*(site.radius+7));
    }
}
