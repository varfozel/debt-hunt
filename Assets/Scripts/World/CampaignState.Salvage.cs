using Mirror;
using UnityEngine;
using Rules=DebtHunt.World.CampaignRules;
using ComponentType=DebtHunt.World.CampaignRules.Spare;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        // Only newly placed world goods roll a fault. Transfers and saves carry the packed value verbatim.
        int InitialFault(string prefab,string id)
        {
            int key=0;
            foreach(char c in id) key=unchecked(key*31+c);
            return Rules.AsFound(prefab,data.recipe.Stream(WorldRecipe.Domain.Faults,key));
        }

        static readonly string[] bins={"","spare/supply","spare/screen","spare/impeller","spare/oil","spare/wire"};
        internal int StockOf(ComponentType spare) => Mathf.RoundToInt(Level(bins[(int)spare]));
        string Supply(ComponentType spare) => StockOf(spare)>0 ? $"{Rules.PartName(spare)} x{StockOf(spare)}" :
            $"{Rules.PartName(spare)} from a {Rules.SourceOf(spare)}";

        string Diagnosis(string id,int state)
        {
            var fault=Rules.Fault(state);
            Rules.Unpack(state,out int done,out _,out int cracks);
            if(fault==ComponentType.None || done>0 || cracks>1) return null;
            bool radio=id==Rules.RadioGoods;
            int price=Price(id,Rules.Pack(Rules.Whole,0,cracks));
            string use=radio ? "Soldering set" : Title(MachineOf(Rules.CraftOf(id)));
            string space=radio ? "" : Rules.Fragile(id) ? "  /  1 cart space, fragile" : "  /  1 cart space";
            string donor=Rules.PartName(Rules.Salvage(id,state));
            return $"{Title(id)}  /  {Rules.Symptom(fault)}{space}\n${Price(id,state)} to ${price}  /  {use} + power  /  Yields {donor}\n{Supply(fault)}"+(radio ? "" : $" or {Counted(Rules.PartsFor(id))}");
        }

        // Three rows in the centre of the HUD. A held donor always takes priority over the table.
        string ServicePrompt(LootItem held)
        {
            string word=Word(OnBench);
            if(!held && word.Length==0 || worker!=0 || On(Wrecked)) return null;
            string id=Loaded(word,out int state);
            if(held) { id=held.Prefab; state=held.mended; }
            var donor=Rules.Salvage(id,state);
            if(donor==ComponentType.None) return null;
            string scrap=$"[Shift + X] Dismantle {Name(id)} for {Rules.PartName(donor)} ({StockOf(donor)} stored)";
            if(held && held.Heavy) return $"[E] Lay {Name(id)} on the bench\n"+scrap;
            var fault=Rules.Fault(state);
            Rules.Unpack(state,out int done,out _,out _);
            if(held)
            {
                string fix=fault==ComponentType.Wire ? $"\n[X] Mend it on the bench to sell for ${Price(id,Rules.Whole)}. Needs {Supply(fault)}" : "";
                return $"[E] Sell {Name(id)} ${Price(id,state)}  /  R for {Counted(Rules.PartsIn(id))}"+fix+"\n"+scrap;
            }
            if(done>0 || fault==ComponentType.None || Rules.HasSpare(state)) return null;
            string why=Refusal(id,done);
            string work=why.Length==0 ? $"E mends it with {Counted(Rules.PartsFor(id))}" : $"{why}. E takes it back";
            return $"{Rules.Symptom(fault)}. {work}\n[X] Fit {Supply(fault)}. Saves {Rules.Recipe(id,state).Length-Rules.Recipe(id,Rules.WithSpare(state)).Length} of {Rules.Recipe(id,state).Length} steps"+SellsFor(word);
        }

        void TryService(bool salvage)
        {
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || !Live) return;
            var held=me.GetComponent<PlayerInventory>().SelectedItem;
            string seen=Word(OnBench);
            if(NetworkClient.active) CmdService(held ? held.netId : 0,seen,salvage);
            else Service(me.gameObject,seen,salvage);
        }

        [Command(requiresAuthority=false)]
        void CmdService(uint hand,string seen,bool salvage,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerInventory>(out var inv)) return;
            var held=inv.SelectedItem;
            if((held ? held.netId : 0)==hand) Service(inv.gameObject,seen,salvage);
        }

        void Service(GameObject actor,string seen,bool salvage)
        {
            if(!Reaches(actor) || On(Wrecked) || worker!=0 || seen!=Word(OnBench) || Lies(actor.transform)) return;
            var inv=actor.GetComponent<PlayerInventory>();
            var held=inv.SelectedItem;
            if(salvage)
            {
                if(!held || held.StackCount!=1) { Tell(actor,"Hold the donor in your hands first."); return; }
                var part=Rules.Salvage(held.Prefab,held.mended);
                if(part==ComponentType.None) { Tell(actor,"No matching component to recover."); return; }
                string donor=held.Prefab;
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(bins[(int)part],StockOf(part)+1);
                Say($"Dismantled {Name(donor)}. Workshop: {Supply(part)}.",5);
            }
            else
            {
                if(held && held.Prefab!=Rules.RadioGoods) { Tell(actor,"Empty your hands to fit a part on the bench."); return; }
                if(!held && seen.Length==0) return;
                string id=Loaded(seen,out int state);
                if(held) { id=held.Prefab; state=held.mended; }
                var part=Rules.Fault(state);
                Rules.Unpack(state,out int done,out _,out int cracks);
                if(part==ComponentType.None || done!=0 || cracks>1 || Rules.HasSpare(state)) return;
                var machine=Rules.BenchCraft(id);
                if(!Machine(machine)) { Tell(actor,$"Install the {Name(MachineOf(machine))} first."); return; }
                if(!Powered) { Tell(actor,"Start the generator first."); return; }
                if(StockOf(part)==0) { Tell(actor,$"Dismantle a {Rules.SourceOf(part)} with Shift + X."); return; }
                SetLevel(bins[(int)part],StockOf(part)-1);
                if(held)
                {
                    // It has to lie on the bench for that. What lay there makes room.
                    string lay=Word(OnBench);
                    inv.ServerConsume(inv.SelectedSlotIndex);
                    Lay(Written(id,Rules.WithSpare(Rules.WithFault(1,part))));
                    if(lay.Length>0) Aside(inv,lay);
                    Say("The radio is open on the bench. E: solder the wire on.",5);
                }
                else
                {
                    Lay(Written(id,Rules.WithSpare(Rules.WithFault(Rules.Pack(1,0,cracks),part))));
                    Say($"The {Rules.PartName(part)} is at hand. E: finish the {Name(id)}.",5);
                }
            }
            Sound(Cue("parts_take","repair"),scenery.BenchTop,.7f,16);
            NoiseSystem.EmitNoise(scenery.BenchTop,Rules.BenchQuiet,"Repair");
        }
    }
}
