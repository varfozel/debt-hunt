using System;
using Mirror;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // The workbench. The piece lies on it as a word, "prefab|mended", so everybody sees the same one. The one who works feels the tension
    // on his own machine and reports his seconds in small pieces. What comes of them is up to the owner of the campaign.
    public sealed partial class CampaignState
    {
        internal const string OnBench="bench",PartsTin="parts",BenchReady="bench/ready",Heat="bench/heat";
        static readonly string[] machineIds={"","machine/1","machine/2","machine/3"};
        internal static string MachineId(Craft craft) => machineIds[(int)craft];
        internal int Parts => Mathf.RoundToInt(Level(PartsTin));
        internal bool Machine(Craft craft) => craft!=Craft.None && On(MachineId(craft));

        // Server or solo. True when there were enough of them.
        internal bool Spend(int parts)
        {
            if(parts>Parts) return false;
            SetLevel(PartsTin,Parts-parts);
            return true;
        }
        internal void AddParts(int parts) => SetLevel(PartsTin,Parts+parts);

        void RestoreBench()
        {
            if(data.bench?.Length>0) SetWord(OnBench,data.bench);
            SetLevel(Heat,0);
            // Once in a campaign, or the tin would fill up again whenever it is empty and the game is loaded.
            if(On(BenchReady)) return;
            SetLevel(BenchReady,1);
            SetLevel(PartsTin,CampaignRules.StartParts);
        }

        // --- what everybody knows ------------------------------------------------------------------------

        // Who works, and who holds the piece for him. 0: nobody. Without a network everybody is number 1.
        [SyncVar] uint worker,helper;
        internal static uint Number(PlayerHealth who) => Networked ? who.netId : 1;
        internal uint Worker => worker;
        internal uint Helper => helper;
        // Somebody pushes at this moment: the engine burns more. Server or solo.
        internal bool Working => worker!=0 && Now<pushed+.7;

        internal WorldDevice Bench => devices.TryGetValue(Home.Socket("sale"),out var bench) ? bench : null;
        // R means the bench and not the cart beside it.
        internal bool AtBench => CampaignToil.Bench || asked && asked.action==WorldDevice.Action.Sale && Time.unscaledTime<askedAt+.25f;

        // Why the piece on the bench cannot be worked on now. Empty: it can.
        string Refusal(string prefab,int done)
        {
            if(On(Wrecked)) return "The bench is wrecked";
            var craft=CampaignRules.CraftOf(prefab);
            if(!Machine(craft)) return $"Mending it takes the {Name(MachineOf(craft))}";
            if(done==0 && Parts<CampaignRules.PartsFor(prefab)) return $"Mending it takes {Counted(CampaignRules.PartsFor(prefab))}. The tin holds {Parts}";
            return Powered ? "" : "The bench has no power. Start the generator";
        }
        static string MachineOf(Craft craft) => craft switch {Craft.Metal => "Loot_DrillPress", Craft.Electric => "Loot_SolderSet", _ => "Loot_JewelCase"};
        static string Counted(int parts) => parts==1 ? "1 part" : parts+" parts";
        static string Title(string prefab) { string name=Name(prefab); return char.ToUpperInvariant(name[0])+name.Substring(1); }
        static bool Pocketed(string prefab) => prefab!=null && !CampaignRules.Heavy(prefab) && CampaignRules.MachineFor(prefab)==Craft.None && CampaignRules.Raw(prefab)>0;

        // --- the words at the crosshair --------------------------------------------------------------------

        // Whoever carries something for the bench need not hit the wood with his eyes: the floor in front of it will do.
        internal WorldDevice BenchFor(PlayerInventory inv,Ray look)
        {
            const float Reach=2.5f,Wide=35;
            if(!inv || Bench is not {} bench || !bench || !Indoors(inv.transform.position)) return null;
            // From a pocket only if the goal sends him here with it. Otherwise the bench would speak whenever he has scrap about him.
            if(!Belongs(inv.SelectedItem) && !(aim.id is "bolt" or "parts" or "sell" or "sell/now" && !inv.Carried && Brings(inv))) return null;
            if(!bench.TryGetComponent<BoxCollider>(out var wood)) return null;
            // Where his eyes meet the floor, and the wood next to that.
            float down=look.origin.y-Home.transform.position.y,far=look.direction.y<-.05f ? Mathf.Min(4,down/-look.direction.y) : 4;
            var near=wood.ClosestPoint(look.origin);
            if(new Vector2(near.x-look.origin.x,near.z-look.origin.z).sqrMagnitude>Reach*Reach) return null;
            var at=wood.ClosestPoint(look.GetPoint(far));
            return Vector3.Angle(at-look.origin,look.direction)<=Wide || Vector3.Angle(near-look.origin,look.direction)<=Wide ? bench : null;
        }

        bool Belongs(LootItem held)
        {
            if(!held) return false;
            var craft=CampaignRules.MachineFor(held.Prefab);
            return craft!=Craft.None ? !Machine(craft) : CampaignRules.CraftOf(held.Prefab)!=Craft.None || Pocketed(held.Prefab);
        }
        bool Brings(PlayerInventory inv)
        {
            for(int i=0;i<PlayerInventory.SlotCount;i++) if(Belongs(inv.GetSlot(i))) return true;
            return false;
        }

        // The goal sends him here with something that is still in his pocket: the key that takes it in his hand.
        string FromPocket(PlayerInventory inv)
        {
            if(aim.id is not ("bolt" or "parts") || inv!=PlayerInventory.LocalInventory || inv.Carried) return "";
            var junk=aim.id=="parts" ? ForParts(false) : null;
            for(int i=0;i<PlayerInventory.SlotCount;i++)
            {
                var item=inv.GetSlot(i);
                if(!item || item==inv.SelectedItem || !(aim.id=="bolt" ? CampaignRules.MachineFor(item.Prefab)!=Craft.None && Belongs(item) : item==junk)) continue;
                return $"[{i+1}] Take {Named(item.Prefab)} in your hand\n";
            }
            return "";
        }

        string DescribeBench(PlayerInventory inv) 
        {
            if(ServicePrompt(inv.SelectedItem) is string offer) return offer;
            string pocket=FromPocket(inv),hand=DescribeHand(inv);
            return pocket.Length==0 ? hand : hand.Contains('[') ? pocket+hand : pocket.TrimEnd();
        }
        string DescribeHand(PlayerInventory inv)
        {
            var held=inv.SelectedItem;
            string hand=held ? held.Prefab : null,word=Word(OnBench),lies=word.Length>0 ? Loaded(word,out _) : null;
            if(CampaignRules.MachineFor(hand)!=Craft.None)
                return Machine(CampaignRules.MachineFor(hand)) ? $"The bench has a {Name(hand)} already" :
                    Parts<CampaignRules.PartsFor(hand) ? $"Bolting it on takes {Counted(CampaignRules.PartsFor(hand))}. The tin holds {Parts}" :
                    $"[E] Hold to bolt the {Name(hand)} to the bench. Takes {Counted(CampaignRules.PartsFor(hand))}";
            if(CampaignRules.CraftOf(hand)!=Craft.None)
                return lies!=null ? $"[E] Put the {Name(hand)} on the bench. The {Name(lies)} makes room" : $"[E] Put the {Name(hand)} on the bench";
            if(Pocketed(hand))
            {
                int parts=CampaignRules.PartsIn(hand)*held.StackCount;
                return Both(word)+$"[E] Sell {Named(hand)}: ${Worth(held)}"+(parts>0 ? $"\n[R] Take it apart: {Counted(parts)}" : "");
            }
            if(held && Worth(held)>0) return (held.Heavy ? "" : Both(word))+$"[E] Sell {Named(hand)}: ${Worth(held)}";
            if(lies!=null) return DescribePiece(word);
            int sum=Offered(inv,false,out bool all)+(all ? CartWorth(inv.transform.position) : 0);
            return sum>0 ? $"[E] Sell everything in your pockets: ${sum}" : $"Workbench. {Counted(Parts)} in the tin. Bring something heavy";
        }

        // He holds something from a pocket, and a piece lies here: the long press is for the piece.
        string Both(string word)
        {
            if(!Workable(word,PlayerHealth.LocalPlayer)) return "";
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out _,out _);
            bool other=worker!=0 && worker!=Number(PlayerHealth.LocalPlayer);
            return $"[E] Hold to {(other ? "steady" : done>=CampaignRules.Whole ? "polish" : "mend")} the {Name(prefab)}\n";
        }

        bool Workable(string word,PlayerHealth who)
        {
            if(word.Length==0 || !who) return false;
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out _);
            return worker!=0 && worker!=Number(who) || Refusal(prefab,done).Length==0 && (done<CampaignRules.Whole || polish<CampaignRules.PolishFor(prefab));
        }

        // What R does with the piece on the bench. It does so on a wrecked bench as well.
        string SellsFor(string word)
        {
            string prefab=Loaded(word,out int mended),wants=SlipWants(prefab,mended) ? ". The collector wants this one" : "";
            int now=Price(prefab,mended);
            return !VanFits(prefab) ? "\n"+VanWhy(prefab).TrimEnd('.') : CampaignRules.VanPlaces(prefab) is >1 and var places ? $"\n[R] Sell {Named(prefab)}, ${now}. It fills {Few(places)} places of the van{wants}" :
                ShutsOut(prefab) ? $"\n[R] Sell {Named(prefab)}, ${now}. Then the van has no room for the strongbox today{wants}" :
                $"\n[R] Sell it: ${now}. The van takes {VanRoom} more today{wants}";
        }

        string DescribePiece(string word)
        {
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out int cracks);
            int now=Price(prefab,mended),then=Price(prefab,CampaignRules.Pack(CampaignRules.Whole,polish,cracks));
            string crack=cracks>0 ? ", cracked" : "",sell=SellsFor(word),why=Refusal(prefab,done);
            bool box=prefab==CampaignRules.Strongbox;
            string whole=box ? "open" : "mended";
            string head=done>=CampaignRules.Whole ? $"{Title(prefab)}{crack}. {(box ? "Open" : "Mended")}, ${now}" :
                done>0 ? $"{Title(prefab)}{crack}. {done}% done, now ${now}, {whole} ${then}" : $"{Title(prefab)}{crack}. As found ${now}, {whole} ${then}";
            if(worker!=0 && PlayerHealth.LocalPlayer && worker!=Number(PlayerHealth.LocalPlayer)) return head+"\n[E] Hold to steady it";
            if(done>=CampaignRules.Whole) return head+(polish<CampaignRules.PolishFor(prefab) && Powered ? "\n[E] Take it. Hold to polish it" : "\n[E] Take it")+sell;
            if(why.Length>0) return head+"\n"+why+"\n[E] Take it back"+sell;
            return head+$"\n[E] Hold to {(box ? "drill it open" : "mend it")}{(done==0 ? $". Takes {Counted(CampaignRules.PartsFor(prefab))}" : "")}"+sell;
        }

        // --- the keys ------------------------------------------------------------------------------------------

        // E at the bench. True: this machine has dealt with it, false: the owner of the campaign has to hear of it.
        bool HandAtBench(WorldDevice bench,GameObject actor)
        {
            if(CampaignToil.Finished(bench.id)) return false;
            var held=actor.GetComponent<PlayerInventory>().SelectedItem;
            string hand=held ? held.Prefab : null,word=Word(OnBench);
            var at=scenery.BenchTop;
            if(CampaignRules.MachineFor(hand)!=Craft.None)
            {
                if(Machine(CampaignRules.MachineFor(hand)) || Parts<CampaignRules.PartsFor(hand)) return false; // He is told why.
                CampaignToil.Begin(bench.id,"Bolt it to the bench",Cue("bench_bolt","repair"),at,CampaignRules.WorkFor(hand));
                return true;
            }
            if(hand!=null && CampaignRules.Heavy(hand) || !Workable(word,actor.GetComponent<PlayerHealth>())) return false;
            string prefab=Loaded(word,out _);
            if(Worth(held)>0) CampaignToil.Weigh(bench.id,prefab,at);
            else CampaignToil.BeginBench(this,prefab,at);
            return true;
        }

        // R: apart with what he holds, or sold what lies there.
        void SecondAtBench()
        {
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead || !Live || CampaignToil.On) return;
            var held=me.GetComponent<PlayerInventory>().SelectedItem;
            if(NetworkClient.active) CmdSecond(held ? held.netId : 0,Word(OnBench));
            else Second(me.gameObject,Word(OnBench));
        }
        // What he saw is what he meant, as with CmdUse. Of the piece only the name: a friend may be at work on it.
        [Command(requiresAuthority=false)]
        void CmdSecond(uint hand,string seen,NetworkConnectionToClient sender=null)
        {
            if(!sender?.identity || !sender.identity.TryGetComponent<PlayerInventory>(out var inv)) return;
            if((inv.SelectedItem ? inv.SelectedItem.netId : 0)==hand) Second(inv.gameObject,seen ?? "");
        }

        void Second(GameObject actor,string seen)
        {
            if(!Reaches(actor)) return;
            var inv=actor.GetComponent<PlayerInventory>();
            var held=inv.SelectedItem;
            var at=scenery.BenchTop;
            if(held && Pocketed(held.Prefab))
            {
                int parts=CampaignRules.PartsIn(held.Prefab)*held.StackCount;
                if(parts==0) return;
                inv.ServerConsume(inv.SelectedSlotIndex);
                AddParts(parts);
                Sound(Cue("parts_take","repair"),at,.7f,16);
                NoiseSystem.EmitNoise(at,CampaignRules.BenchQuiet,"Repair");
                Tell(actor,$"{Counted(parts)} for the tin. It holds {Parts}.",4);
                dirty=true;
                return;
            }
            string word=Word(OnBench);
            if(held && (CampaignRules.Heavy(held.Prefab) || Worth(held)>0) || word.Length==0 || Loaded(word,out int mended)!=Loaded(seen,out _)) return;
            if(Working) { Tell(actor,"Somebody is working on it."); return; }
            string prefab=Loaded(word,out _);
            int sum=Price(prefab,mended);
            if(!TakeInVan(prefab)) { Tell(actor,VanWhy(prefab)); return; }
            Lay("");
            Earn(sum);
            Track(actor,gold:sum);
            Happens(Tale.Sold,actor,Named(prefab),sum);
            Sound("coins",at,.9f,24);
            Say($"+${sum} for the {Name(prefab)}. ${game.CurrentMoney} in the cash box.",4);
            SoldSomething();
            Worked(CampaignRules.Job.Sell,1,prefab);
            dirty=true;
        }

        // --- the owner of the campaign -------------------------------------------------------------------------

        bool Reaches(GameObject actor) => ownsCampaign && Live && actor && !actor.GetComponent<PlayerHealth>().IsDead && Bench is {} bench && Near(actor,bench,4.2f);

        void Lay(string word)
        {
            SetWord(OnBench,word);
            written=null;
            worker=helper=0;
            SetLevel(Heat,0);
        }

        // E: bolts a machine on, lays a piece down, or sells.
        void UseBench(GameObject actor)
        {
            var inv=actor.GetComponent<PlayerInventory>();
            var held=inv.SelectedItem;
            string hand=held ? held.Prefab : null,word=Word(OnBench);
            var at=scenery.BenchTop;
            var craft=CampaignRules.MachineFor(hand);
            if(craft!=Craft.None)
            {
                if(Machine(craft)) { Tell(actor,$"The bench has a {Name(hand)} already."); return; }
                if(!Spend(CampaignRules.PartsFor(hand))) { Tell(actor,$"Bolting it on takes {Counted(CampaignRules.PartsFor(hand))}. Take something apart first."); return; }
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(MachineId(craft),1);
                Sound(Cue("bench_done","repair"),at,.9f,20);
                NoiseSystem.EmitNoise(at,CampaignRules.BenchQuiet,"Repair");
                Say($"The {Name(hand)} is on the bench. {craft switch {Craft.Metal => "Now you can mend metal.", Craft.Electric => "Now you can mend electric things.", _ => "Now you can mend fine things."}}",6);
                return;
            }
            if(CampaignRules.CraftOf(hand)!=Craft.None)
            {
                if(Working) { Tell(actor,"Somebody is working there."); return; }
                string piece=Written(hand,held.mended);
                inv.ServerConsume(inv.SelectedSlotIndex);
                Lay(piece);
                Sound(Cue("carry_set","crate"),at,.7f,14);
                if(word.Length>0) Aside(inv,word);
                return;
            }
            if(word.Length>0 && !(held && Worth(held)>0))
            {
                string prefab=Loaded(word,out int mended);
                CampaignRules.Unpack(mended,out int done,out _,out _);
                // Mended, or nothing can be done to it now: off the bench with it, so that the next one has room.
                if(done>=CampaignRules.Whole || Refusal(prefab,done).Length>0) TakeOff(actor);
                return;
            }
            Sell(actor);
        }

        // Into his arms, without selling it.
        internal void TakeOff()
        {
            if(NetworkClient.active) CmdTakeOff();
            else if(PlayerHealth.LocalPlayer) TakeOff(PlayerHealth.LocalPlayer.gameObject);
        }
        [Command(requiresAuthority=false)]
        void CmdTakeOff(NetworkConnectionToClient sender=null) { if(sender?.identity) TakeOff(sender.identity.gameObject); }

        void TakeOff(GameObject actor)
        {
            string word=Word(OnBench);
            if(!Reaches(actor) || word.Length==0 || !prefabs.ContainsKey(Loaded(word,out _))) return;
            var inv=actor.GetComponent<PlayerInventory>();
            if(inv.Carried) return;
            if(worker!=0 && worker!=Number(actor.GetComponent<PlayerHealth>())) { Tell(actor,"Somebody is working on it."); return; }
            Lay("");
            IntoArms(inv,word);
            dirty=true;
        }

        // What lay there goes to the wall. Only when no place is free he has it in his arms.
        void Aside(PlayerInventory inv,string word)
        {
            string prefab=Loaded(word,out int mended);
            var at=scenery.BenchTop;
            if(!prefabs.TryGetValue(prefab,out var model) || Nearest_(model,at,false,99) is var k && k<0) { IntoArms(inv,word); return; }
            Pose_(k,model,out var stands,out Quaternion turn);
            var thing=Give(prefab,stands-Vector3.up*Rest(model),1,mended);
            if(!thing) return;
            thing.DropToWorldAuthoritative(stands,turn);
            thing.Fall(at);
        }

        void IntoArms(PlayerInventory inv,string word)
        {
            string prefab=Loaded(word,out int mended);
            if(!prefabs.ContainsKey(prefab)) { Debug.LogWarning("Nothing to hand out as "+prefab); return; }
            var at=inv.transform.position+inv.transform.forward*-.5f;
            var thing=Give(prefab,Ground(at,out var floor) && Mathf.Abs(floor.y-at.y)<.3f ? floor : at,1,mended);
            if(thing) inv.ServerTryAddItem(thing,inv.SelectedSlotIndex,out _);
        }

        double pushed=-9,steadied=-9,workerAt=-9;
        float labour,shine,credit,hushed,rang,beatAt;    // percent done, percent of polish, seconds he may still claim, noise since the last beat
        string written;                                 // the word these were read from

        // His seconds since the last time: slow, normal, singing. Ends: he has let go for good.
        internal void Toil(float slow,float normal,float hot,float tension,bool crack,bool ends)
        {
            if(NetworkClient.active) CmdToil(slow,normal,hot,tension,crack,ends);
            else if(PlayerHealth.LocalPlayer) Toiled(PlayerHealth.LocalPlayer,slow,normal,hot,tension,crack,ends);
        }
        [Command(requiresAuthority=false)]
        void CmdToil(float slow,float normal,float hot,float tension,bool crack,bool ends,NetworkConnectionToClient sender=null)
        {
            if(sender?.identity && sender.identity.TryGetComponent<PlayerHealth>(out var who)) Toiled(who,slow,normal,hot,tension,crack,ends);
        }

        static bool Sane(float seconds) => seconds>=0 && seconds<5; // Not a number is not sane either.

        void Toiled(PlayerHealth who,float slow,float normal,float hot,float tension,bool crack,bool ends)
        {
            uint me=Number(who);
            bool first=worker==0 || worker==me;
            if(ends && !(slow+normal+hot>0)) { if(worker==me) Release(); else if(helper==me) helper=0; return; }
            string word=Word(OnBench);
            if(!Reaches(who.gameObject) || word.Length==0 || !Sane(slow) || !Sane(normal) || !Sane(hot)) return;
            if(!first)
            {
                if(ends) { if(helper==me) helper=0; return; }
                if(helper!=0 && helper!=me) return;
                helper=me;
                steadied=Now;
                return;
            }
            if(helper==me) helper=0;
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int polish,out int cracks);
            if(!Machine(CampaignRules.CraftOf(prefab)) || !Powered || On(Wrecked)) { Release(); return; }
            if(worker==0) { worker=me; workerAt=Now-.45; credit=.25f; }
            // Nobody has worked longer than the clock has run. A little is left over for a slow line.
            credit=Mathf.Min(2,credit+(float)(Now-workerAt));
            workerAt=Now;
            float all=slow+normal+hot;
            if(all>credit) { float share=credit/all; slow*=share; normal*=share; hot*=share; all=credit; }
            credit-=all;
            // A strongbox is drilled open. There is no quiet way to do that.
            bool drills=prefab==CampaignRules.Strongbox;
            if(word!=written) { labour=done; shine=polish; written=word; }
            if(all>0)
            {
                if(done==0)
                {
                    if(!Spend(CampaignRules.PartsFor(prefab))) { Release(); return; }
                    // One percent says that the parts are in it.
                    labour=1;
                }
                pushed=Now;
                if(done<CampaignRules.Whole)
                    labour=Mathf.Min(CampaignRules.Whole,labour+(slow*CampaignRules.Pace(0)+normal+hot*CampaignRules.Pace(CampaignRules.Taut))/CampaignRules.WorkFor(prefab)*100);
                else shine=Mathf.Min(CampaignRules.PolishFor(prefab),shine+hot);
                float noisy=drills ? all : hot;
                hushed+=all-noisy;
                rang+=noisy;
                if(noisy>0 && clock.IsNight) Hot(noisy);
            }
            var at=scenery.BenchTop;
            if(crack)
            {
                cracks++;
                Sound(Cue("bench_crack","bench_miss"),at,1,70);
                NoiseSystem.EmitNoise(at,CampaignRules.BenchCrack,"Repair");
                hushed=rang=0;
                if(cracks>1)
                {
                    Lay("");
                    AddParts(CampaignRules.ScrapParts);
                    Happens(Tale.Scrapped,who.gameObject,Named(prefab),CampaignRules.Full(prefab));
                    Say($"The {Name(prefab)} broke for good. {Counted(CampaignRules.ScrapParts)} for the tin, no money.",6);
                    dirty=true;
                    return;
                }
            }
            // Heard once in a while, and as far as the loudest of it.
            else if(Time.time>=beatAt && hushed+rang>0)
            {
                beatAt=Time.time+.9f;
                NoiseSystem.EmitNoise(at,rang>.05f ? CampaignRules.BenchLoud : CampaignRules.BenchQuiet,"Repair");
                hushed=rang=0;
            }
            bool finished=done<CampaignRules.Whole && labour>=CampaignRules.Whole;
            int work=CampaignRules.Pack(Mathf.FloorToInt(labour+.001f),Mathf.FloorToInt(shine+.001f),cracks);
            if(labour<CampaignRules.Whole) work=CampaignRules.WithFault(work,CampaignRules.Fault(mended));
            SetWord(OnBench,written=prefab+"|"+work);
            SetLevel(Heat,ends ? 0 : Mathf.Round(Mathf.Clamp(tension,0,100)/5)*5);
            if(finished)
            {
                Sound("bench_done",at,.9f,22);
                Say($"The {Name(prefab)} is {(drills ? "open" : "mended")}. ${Price(prefab,CampaignRules.Pack(CampaignRules.Whole,0,cracks))}.",5);
            }
            dirty=true;
            if(ends) Release();
        }

        void Release()
        {
            worker=helper=0;
            SetLevel(Heat,0);
        }

        // Whoever says nothing any more has gone.
        void TickBench()
        {
            if(worker!=0 && Now>workerAt+1.5) Release();
            if(helper!=0 && Now>steadied+1.2) helper=0;
        }
    }
}
