using System;
using Mirror;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // The workbench. The piece lies on it as a word, "prefab|mended", so everybody sees the same one. The one who works has his hands on it
    // on his own machine and tells the others what they do. Which step is done, and how well, is written down by the owner of the campaign.
    public sealed partial class CampaignState
    {
        internal const string OnBench="bench",PartsTin="parts",BenchReady="bench/ready";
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
            var craft=CampaignRules.BenchCraft(prefab);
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
                    $"[E] Bolt the {Name(hand)} to the bench. Takes {Counted(CampaignRules.PartsFor(hand))}";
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
            bool other=worker!=0 && worker!=Number(PlayerHealth.LocalPlayer);
            return $"[E] Hold to {(other ? "steady" : "mend")} the {Name(prefab)}\n";
        }

        bool Workable(string word,PlayerHealth who)
        {
            if(word.Length==0 || !who) return false;
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out _,out _);
            return worker!=0 && worker!=Number(who) || Refusal(prefab,done).Length==0 && done<CampaignRules.Whole && CampaignRules.Recipe(prefab,mended).Length>0;
        }

        // What R does with the piece on the bench. It does so on a wrecked bench as well.
        string SellsFor(string word)
        {
            string prefab=Loaded(word,out int mended),wants=SlipWants(prefab,mended) ? ". The collector wants this one" : "";
            int now=Price(prefab,mended);
            if(!CampaignRules.Heavy(prefab)) return $"\n[R] Sell it: ${now}";
            return !VanFits(prefab) ? "\n"+VanWhy(prefab).TrimEnd('.') : CampaignRules.VanPlaces(prefab) is >1 and var places ? $"\n[R] Sell {Named(prefab)}, ${now}. It fills {Few(places)} places of the van{wants}" :
                ShutsOut(prefab) ? $"\n[R] Sell {Named(prefab)}, ${now}. Then the van has no room for the strongbox today{wants}" :
                $"\n[R] Sell it: ${now}. The van takes {VanRoom} more today{wants}";
        }

        string DescribePiece(string word)
        {
            string prefab=Loaded(word,out int mended);
            CampaignRules.Unpack(mended,out int done,out int quality,out int cracks);
            int now=Price(prefab,mended),then=Price(prefab,CampaignRules.Pack(CampaignRules.Whole,done>=CampaignRules.Whole ? quality : 0,cracks));
            string crack=cracks>0 ? ", cracked" : "",sell=SellsFor(word),why=Refusal(prefab,done);
            bool box=prefab==CampaignRules.Strongbox;
            string whole=box ? "open" : "mended";
            string head=done>=CampaignRules.Whole ? $"{Title(prefab)}{crack}. {CampaignRules.GradeName(quality)} work, ${now}" :
                done>0 ? $"{Title(prefab)}{crack}. {done}% done, now ${now}, {whole} ${then}" : $"{Title(prefab)}{crack}. As found ${now}, {whole} ${then}";
            if(worker!=0 && PlayerHealth.LocalPlayer && worker!=Number(PlayerHealth.LocalPlayer)) return head+"\n[E] Steady it";
            if(done>=CampaignRules.Whole) return head+"\n[E] Take it"+sell;
            if(why.Length>0) return head+"\n"+why+"\n[E] Take it back"+sell;
            return head+$"\n[E] {(box ? "Drill it open" : "Mend it")}{(done==0 ? $". Takes {Counted(CampaignRules.PartsFor(prefab))}" : "")}"+sell;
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
                if(worker!=0) return false;
                CampaignToil.BeginBench(this,hand,at,true);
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
            if(CampaignRules.Heavy(prefab) && !TakeInVan(prefab)) { Tell(actor,VanWhy(prefab)); return; }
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
            Release();
        }

        // E: lays a piece down, takes it, or sells.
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
                if(Parts<CampaignRules.PartsFor(hand)) { Tell(actor,$"Bolting it on takes {Counted(CampaignRules.PartsFor(hand))}. Take something apart first."); return; }
                Tell(actor,"Somebody is working there.");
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

        // --- the work ------------------------------------------------------------------------------------------------

        // Out of these two everybody makes the same work: the dice of the one who has begun, and the machine that he bolts on, if it is one.
        [SyncVar] int challenge;
        [SyncVar] string installs="";
        internal int Challenge => challenge;
        internal string Installs => installs;
        // Nothing is left to do: the piece is whole, or the machine stands.
        internal bool MendOver => installs.Length>0 ? Machine(CampaignRules.MachineFor(installs)) : Mended(Word(OnBench));

        double pushed=-9,steadied=-9,workerAt=-9,stepAt=-9,noisyAt=-9;
        float hushed,rang,beatAt;    // seconds of noise since the last beat

        internal void MendBegin(string machine)
        {
            if(NetworkClient.active) CmdMendBegin(machine);
            else if(PlayerHealth.LocalPlayer) Begins(PlayerHealth.LocalPlayer,machine);
        }
        [Command(requiresAuthority=false)]
        void CmdMendBegin(string machine,NetworkConnectionToClient sender=null) { if(Of(sender) is {} who) Begins(who,machine ?? ""); }
        internal void MendSteady()
        {
            if(NetworkClient.active) CmdMendSteady();
            else if(PlayerHealth.LocalPlayer) Steadies(PlayerHealth.LocalPlayer);
        }
        [Command(requiresAuthority=false)]
        void CmdMendSteady(NetworkConnectionToClient sender=null) { if(Of(sender) is {} who) Steadies(who); }
        internal void MendEnds()
        {
            if(NetworkClient.active) CmdMendEnds();
            else if(PlayerHealth.LocalPlayer) Leaves(PlayerHealth.LocalPlayer);
        }
        [Command(requiresAuthority=false)]
        void CmdMendEnds(NetworkConnectionToClient sender=null) { if(Of(sender) is {} who) Leaves(who); }
        internal void MendTell(int step,short[] v,Vector2 at,byte tool,bool pressed,bool loud,bool acted,bool slipped)
        {
            byte flags=(byte)((pressed ? 1 : 0)|(loud ? 2 : 0)|(acted ? 4 : 0)|(slipped ? 8 : 0));
            if(NetworkClient.active) CmdMendTell((byte)step,v,at,tool,flags);
            else if(PlayerHealth.LocalPlayer) Told(PlayerHealth.LocalPlayer,(byte)step,v,at,tool,flags);
        }
        [Command(requiresAuthority=false)]
        void CmdMendTell(byte step,short[] v,Vector2 at,byte tool,byte flags,NetworkConnectionToClient sender=null) { if(Of(sender) is {} who) Told(who,step,v,at,tool,flags); }
        internal void MendDone(int step,float fault)
        {
            byte bad=(byte)Mathf.RoundToInt(Mathf.Clamp01(fault)*255);
            if(NetworkClient.active) CmdMendDone((byte)step,bad);
            else if(PlayerHealth.LocalPlayer) StepDone(PlayerHealth.LocalPlayer,(byte)step,bad);
        }
        [Command(requiresAuthority=false)]
        void CmdMendDone(byte step,byte fault,NetworkConnectionToClient sender=null) { if(Of(sender) is {} who) StepDone(who,step,fault); }
        static PlayerHealth Of(NetworkConnectionToClient sender) => sender?.identity && sender.identity.TryGetComponent<PlayerHealth>(out var who) ? who : null;

        void Begins(PlayerHealth who,string machine)
        {
            uint me=Number(who);
            if(!Reaches(who.gameObject)) return;
            if(worker!=0 && worker!=me) { Steadies(who); return; }
            if(machine.Length>0)
            {
                var held=who.GetComponent<PlayerInventory>().SelectedItem;
                var craft=CampaignRules.MachineFor(machine);
                if(craft==Craft.None || !held || held.Prefab!=machine || Machine(craft) || On(Wrecked) || Parts<CampaignRules.PartsFor(machine)) return;
            }
            else
            {
                string word=Word(OnBench),prefab=Loaded(word,out int mended);
                CampaignRules.Unpack(mended,out int done,out _,out int cracks);
                if(word.Length==0 || done>=CampaignRules.Whole || cracks>1 || Refusal(prefab,done).Length>0 || CampaignRules.Recipe(prefab,mended).Length==0) return;
            }
            if(helper==me) helper=0;
            worker=me;
            installs=machine;
            challenge=UnityEngine.Random.Range(1,int.MaxValue);
            workerAt=stepAt=Now;
            hushed=rang=0;       // the noise of the one before him is not his
        }

        void Steadies(PlayerHealth who)
        {
            uint me=Number(who);
            if(worker==0 || worker==me || helper!=0 && helper!=me || !Reaches(who.gameObject)) return;
            helper=me;
            steadied=Now;
        }

        void Leaves(PlayerHealth who)
        {
            uint me=Number(who);
            if(worker==me) Release(); else if(helper==me) helper=0;
        }

        // Which step he is at. Below zero: he may not work here now.
        int StepNow(PlayerHealth who,out string prefab,out int mended,out int done,out int steps)
        {
            mended=done=steps=0;
            prefab="";
            if(worker!=Number(who) || worker==0) return -1;
            if(!Reaches(who.gameObject) || On(Wrecked)) { Release(); return -1; }
            if(installs.Length>0)
            {
                prefab=installs;
                steps=CampaignRules.Recipe(prefab,0).Length;
                return Machine(CampaignRules.MachineFor(prefab)) ? steps : 0;
            }
            prefab=Loaded(Word(OnBench),out mended);
            if(prefab.Length==0 || !Machine(CampaignRules.BenchCraft(prefab)) || !Powered) { Release(); return -1; }
            CampaignRules.Unpack(mended,out done,out _,out _);
            steps=CampaignRules.Recipe(prefab,mended).Length;
            return CampaignRules.StepAt(done,steps);
        }

        // Ten times a second: where his hands are, for the eyes of the others, and how loud he is.
        void Told(PlayerHealth who,byte step,short[] v,Vector2 at,byte tool,byte flags)
        {
            int now=StepNow(who,out string prefab,out int mended,out int done,out int steps);
            if(now<0) return;
            float passed=Mathf.Clamp((float)(Now-workerAt),0,.25f);
            workerAt=Now;
            if(v==null || v.Length>64 || !(at.sqrMagnitude<1)) return;
            if(Networked) RpcMend(step,v,at,tool,(flags & 1)!=0);
            if((flags & 4)==0 || now>=steps) return;
            if(installs.Length==0 && done==0)
            {
                // The first grip costs the parts. One percent says that they are in it.
                if(!Spend(CampaignRules.PartsFor(prefab))) { Release(); return; }
                SetWord(OnBench,prefab+"|"+(mended+1));
                dirty=true;
            }
            pushed=Now;
            var spot=scenery.BenchTop;
            bool loud=(flags & 2)!=0;
            if(loud) rang+=passed; else hushed+=passed;
            if(loud && clock.IsNight) Hot(passed);
            // A slip is one hard blow. Not more of them than a hand can do.
            if((flags & 8)!=0 && Now>noisyAt+.3)
            {
                noisyAt=Now;
                NoiseSystem.EmitNoise(spot,CampaignRules.BenchLoud,"Repair");
                if(clock.IsNight) Hot(.7f);
                hushed=rang=0;
            }
            // Heard once in a while, and as far as the loudest of it.
            else if(Time.time>=beatAt && hushed+rang>0)
            {
                beatAt=Time.time+.9f;
                NoiseSystem.EmitNoise(spot,rang>.05f ? CampaignRules.BenchLoud : CampaignRules.BenchQuiet,"Repair");
                hushed=rang=0;
            }
        }
        [ClientRpc(channel=Channels.Unreliable)]
        void RpcMend(byte step,short[] v,Vector2 at,byte tool,bool pressed) { if(scenery && scenery.Mend!=null) scenery.Mend.Told(step,v,at,tool,pressed); }

        void StepDone(PlayerHealth who,byte step,byte fault)
        {
            int now=StepNow(who,out string prefab,out int mended,out int done,out int steps);
            if(now<0 || now!=step || now>=steps) return;
            var recipe=CampaignRules.Recipe(prefab,mended);
            // Nobody is that quick. He asks again, and by then it is true.
            if(Now-stepAt<recipe[now].seconds*CampaignRules.Hasty) return;
            stepAt=workerAt=Now;
            var at=scenery.BenchTop;
            dirty=true;
            if(installs.Length>0)
            {
                var inv=who.GetComponent<PlayerInventory>();
                var held=inv.SelectedItem;
                var craft=CampaignRules.MachineFor(prefab);
                if(!held || held.Prefab!=prefab || !Spend(CampaignRules.PartsFor(prefab))) { Release(); return; }
                inv.ServerConsume(inv.SelectedSlotIndex);
                SetLevel(MachineId(craft),1);
                Sound(Cue("bench_done","repair"),at,.9f,20);
                Say($"The {Name(prefab)} is on the bench. {craft switch {Craft.Metal => "Now you can mend metal.", Craft.Electric => "Now you can mend electric things.", _ => "Now you can mend fine things."}}",6);
                return;
            }
            if(done==0 && !Spend(CampaignRules.PartsFor(prefab))) { Release(); return; }
            CampaignRules.Unpack(mended,out _,out int faults,out int cracks);
            faults=CampaignRules.Faulty(faults,fault/255f,steps);
            int after=CampaignRules.DoneAfter(now+1,steps);
            if(after<CampaignRules.Whole)
            {
                SetWord(OnBench,prefab+"|"+CampaignRules.Kept(CampaignRules.Pack(after,faults,cracks),mended));
                return;
            }
            var grade=CampaignRules.GradeOf(faults);
            int whole=CampaignRules.Pack(CampaignRules.Whole,CampaignRules.Quality(grade.price),cracks);
            SetWord(OnBench,prefab+"|"+whole);
            Sound("bench_done",at,.9f,22);
            Say(prefab==CampaignRules.Strongbox ? $"The {Name(prefab)} is open. ${Price(prefab,whole)}." : $"The {Name(prefab)} is mended. {grade.name} work: ${Price(prefab,whole)}.",5);
        }

        void Release()
        {
            worker=helper=0;
            installs="";
        }

        // Whoever says nothing any more has gone.
        void TickBench()
        {
            if(worker!=0 && Now>workerAt+1.5) Release();
            if(helper!=0 && Now>steadied+1.2) helper=0;
        }
    }
}
