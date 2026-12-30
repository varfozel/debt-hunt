using System.Collections;
using System.Linq;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using Part=DebtHunt.World.CampaignRules.Spare;

namespace DebtHunt.World
{
    internal sealed partial class CampaignAutotest
    {
        IEnumerator ServiceKey(bool dismantle)
        {
            yield return AtAnvil();
            CampaignKeys.Hold(KeyCode.LeftShift,dismantle);
            CampaignKeys.Strike(KeyCode.X);
            yield return Frames(4);
            CampaignKeys.Rest();
            CampaignKeys.On=false;
        }

        IEnumerator SalvageChecks()
        {
            Outfit();
            EmptyPockets();
            foreach(string name in new[]{Set,"Loot_Pump"})
            {
                var goods=State.TestItems.Values.Where(i=>i && i.Prefab==name).ToArray();
                Check("generated faults for "+name,goods.Length>0 && goods.All(i=>Rules.Fault(i.mended)!=Part.None));
                Check("different faults for "+name,Rules.AsFound(name,0)!=Rules.AsFound(name,1));
            }
            var faults=State.TestItems.Where(p=>p.Value && Rules.Fault(p.Value.mended)!=Part.None)
                .ToDictionary(p=>p.Key,p=>p.Value.mended);
            int broken=Rules.AsFound(Set,0);
            State.TestLay(Set+"|"+broken);
            var radio=Hold(Rules.RadioGoods);
            radio.mended=Rules.AsFound(Rules.RadioGoods,0);
            Check("diagnosis before dismantling",State.Inspect(radio).Contains("Antenna"));
            yield return ServiceKey(true);
            Same("donor consumed",Count(Rules.RadioGoods),0);
            Same("one module",State.StockOf(Part.Supply),1);
            State.TestLevel(CampaignState.Power,0);
            yield return ServiceKey(false);
            Same("no power leaves the component intact",State.StockOf(Part.Supply),1);
            State.TestLay(Set+"|"+Rules.AsFound(Set,1));
            Outfit();
            yield return ServiceKey(false);
            Same("wrong spare stays",State.StockOf(Part.Supply),1);
            State.TestLay(Set+"|"+broken);
            yield return Again("unfitted module and TV");
            Check("same faults after reload",faults.Count>0 && faults.All(p=>State.TestItems.TryGetValue(p.Key,out var item) && item && item.mended==p.Value));
            Outfit();
            State.TestLevel(CampaignState.PartsTin,0);
            yield return ServiceKey(false);
            Same("one module fitted",State.StockOf(Part.Supply),0);
            CampaignState.Loaded(State.Word(CampaignState.OnBench),out int fitted);
            Check("the spare saves whole steps",Lies(out int done,out _,out _) && done==1 && Rules.HasSpare(fitted) && Rules.Recipe(Set,fitted).Length<Rules.Recipe(Set,broken).Length,State.Word(CampaignState.OnBench));
            yield return AtAnvil();
            yield return Mends("careful",100);
            Check("finished without generic parts",Lies(out done,out _,out _) && done==Rules.Whole && State.Parts==0);
            State.TestLay("");
            Hold(Coil);
            yield return ServiceKey(true);
            Same("one wire",State.StockOf(Part.Wire),1);
            radio=Hold(Rules.RadioGoods);
            radio.mended=Rules.AsFound(Rules.RadioGoods,0);
            yield return ServiceKey(false);
            Check("the radio lies open on the bench",State.Word(CampaignState.OnBench).StartsWith(Rules.RadioGoods) && Count(Rules.RadioGoods)==0,State.Word(CampaignState.OnBench));
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Mends("careful",60);
            Check("radio works",Lies(out done,out int tone,out _) && done==Rules.Whole,State.Word(CampaignState.OnBench));
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(6);
            CampaignKeys.On=false;
            int worth=State.Price(Rules.RadioGoods,Rules.Pack(Rules.Whole,tone,0));
            Check("he has it in his pocket again",Count(Rules.RadioGoods)==1 && worth>=Rules.RadioPrice*4/5,worth);
            Same("wire spent",State.StockOf(Part.Wire),0);
            yield return Again("working radio");
            Check("radio still works",Pick(Rules.RadioGoods) && State.Worth(Bag.SelectedItem)==worth);
            int money=Bank.CurrentMoney;
            Use(Anvil.id);
            yield return Frames(3);
            Same("radio sold at the repaired price",Bank.CurrentMoney-money,worth);
            Same("radio gone",Count(Rules.RadioGoods),0);
            Outfit();
            EmptyPockets();
            var donor=Hold("Loot_Pump");
            donor.mended=Rules.AsFound(donor.Prefab,1);
            yield return ServiceKey(true);
            Same("dead TV gives a screen",Rules.Salvage(Set,broken),Part.Screen);
            Same("rattling pump gives oil",Rules.Salvage("Loot_Pump",Rules.AsFound("Loot_Pump",0)),Part.Oil);
            Same("intact impeller salvaged",State.StockOf(Part.Impeller),1);
            State.TestLay("Loot_Pump|"+Rules.AsFound("Loot_Pump",0));
            yield return ServiceKey(false);
            Check("impeller fitted",Lies(out done,out _,out _) && done==1 && State.StockOf(Part.Impeller)==0);
        }

        IEnumerator SharedSalvage(bool host)
        {
            if(host)
            {
                Outfit();
                EmptyPockets();
                Strip(Friend);
                Hold(Rules.RadioGoods);
                yield return ServiceKey(true);
                State.TestLay(Set+"|"+Rules.AsFound(Set,0));
                Yard();
                Flag("supplied");
            }
            else
            {
                yield return Meet("supplied",60);
                yield return Soon("guest sees diagnosis and stock",10,()=>State.StockOf(Part.Supply)==1 && Ask(Anvil).Contains("Power light dead"));
                yield return ServiceKey(false);
            }
            yield return Soon("guest fits host's module exactly once",15,()=>State.StockOf(Part.Supply)==0 &&
                Lies(out int done,out _,out _) && done==1,()=>State.Word(CampaignState.OnBench));
            Same("ordinary parts untouched",State.Parts,30);
            if(host) { yield return Meet("fitted",30); State.TestLay(""); }
            else { Flag("fitted"); Yard(); }
        }
    }
}
