using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using UseType=DebtHunt.World.WorldDevice.Action;
using Want=DebtHunt.World.CampaignRules.Want;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // The slips on the table. From the second campaign on the collector leaves two of them: a thing he wants by his next visit. Whoever takes
    // one has promised it. Kept: a part of the debt is struck off before he counts. Broken: five percent more. Nobody has to take one.
    public sealed partial class CampaignState
    {
        // Table: the stage of what lies there, 0 nothing. Then the two things, the one that was promised, and the day he wants it.
        internal const string SlipTable="slip/table",SlipA="slip/a",SlipB="slip/b",SlipTaken="slip/taken",SlipDay="slip/day",
            SlipGot="slip/got",SlipFilm="slip/film",SlipBed="slip/bed",SlipKey="slip/";
        const int InPlace=0,OnCart=1,Standing=2,Gone=3,InJaws=4;       // where blade, stove and bell are. The place of a standing one is a pose of the same name
        const int OnTheWay=1,InCabin=2;                                    // SlipGot: what fits a pocket and is no thing of the world

        // Beside the list in WorldRecipe, away from the numbers that others take there.
        const WorldRecipe.Domain SlipDomain=(WorldRecipe.Domain)30;

        internal Want Promised => (Want)(int)Level(SlipTaken);
        internal int SlipBy => (int)Level(SlipDay);
        static readonly Want[] specials={Want.Blade,Want.Stove,Want.Bell};
        internal static string SpecialId(Want want) => want switch {Want.Blade => "slip/blade", Want.Stove => "slip/stove", _ => "slip/bell"};
        int Where(Want want) => (int)Level(SpecialId(want));
        // Blade, stove or bell is not where it used to be.
        internal bool Missing(Want want) => Where(want)!=InPlace;
        internal bool NoFenceTonight => Promised==Want.Generator && clock.CurrentDay>=Rules.Nights;

        // What the whole debt is without the fines of the rangers.
        int WholeDebt => game.TargetDebt-Fines;
        internal int SlipWorth(Want want) => Rules.Struck(WholeDebt,want);

        // --- laying them down ---------------------------------------------------------------------------------

        readonly List<(Want want,float road)> open_slips=new();

        void LaySlips(int visit)
        {
            if(!ownsCampaign || !Seasoned || game.IsDebtPaid || Promised!=Want.None || game.CurrentRunState!=GameManager.RunState.Playing) return;
            int stage=Rules.StageFor(visit);
            open_slips.Clear();
            foreach(var want in Rules.Wants(stage)) if(Findable(want,out float road)) open_slips.Add((want,road));
            open_slips.Sort((a,b)=>a.road!=b.road ? a.road.CompareTo(b.road) : a.want.CompareTo(b.want));
            var there=new List<Want>();
            foreach(var one in open_slips) there.Add(one.want);
            var (near,far)=Rules.DealSlips(data.recipe.Stream(SlipDomain,stage),there);
            if(near==Want.None) return;
            SetLevel(SlipA,(int)near);
            SetLevel(SlipB,(int)far);
            SetLevel(SlipDay,visit);
            SetLevel(SlipTable,stage);
            Sound(Cue("paper","crate"),scenery.SlipSpot,.8f,10);
            int least=SlipWorth(near),most=far==Want.None ? least : SlipWorth(far);
            if(least>most) (least,most)=(most,least);
            string text=$"{(far==Want.None ? "A slip lies" : "Two slips lie")} on the table in the cabin. Bring what it says by his next visit and he takes {(least==most ? $"${least}" : $"${least} or ${most}")} off the debt.";
            if(passing || clock.CurrentDay==1) Soon(6,text,10); else Then(text);
        }

        // Whether this forest still has it, and how far it is by road.
        bool Findable(Want want,out float road)
        {
            var slip=Rules.Slip(want);
            road=0;
            switch(want)
            {
                case Want.Blade: road=Road(SiteNumber(Kind.Sawmill)); return devices.ContainsKey(Key(Kind.Sawmill,"saw"));
                case Want.Stove: road=Road(SiteNumber(Kind.Settlement)); return devices.ContainsKey(Key(Kind.Settlement,"kitchen"));
                case Want.Bell: road=Road(SiteNumber(Kind.Settlement)); return scenery.Bell;
                case Want.Proof: case Want.Bedding: road=Vector3.Distance(hunt.Lair,Home.transform.position)*1.2f; return hunt.Ready;
                case Want.Gold: road=1; if(!SafeOpen) return prefabs.ContainsKey(Gold); break;
                case Want.Generator: return true;
            }
            float best=float.MaxValue;
            foreach(var item in LootItem.All)
                if(item && item.Prefab==slip.word && Usable(item.Prefab,item.mended)) best=Mathf.Min(best,Fenced(item.transform.position) ? 0 : SiteAt(item.transform.position) is var s and >0 ? Road(s) : 500);
            foreach(string load in cargo) if(Loaded(load,out int mended)==slip.word && Usable(slip.word,mended)) best=0;
            if(Loaded(Word(OnBench),out int done)==slip.word && Usable(slip.word,done)) best=0;
            if(best==float.MaxValue) return false;
            if(want!=Want.Gold) road=best;
            return true;
        }
        // Cracked twice nobody takes it, and a strongbox that was opened is an empty one.
        static bool Usable(string prefab,int mended) { Rules.Unpack(mended,out int done,out _,out int cracks); return cracks<2 && (prefab!=Rules.Strongbox || done==0); }
        int SiteNumber(Kind kind) => Array.FindIndex(Grid.locations,l=>l && l.kind==kind);

        // --- a promise ------------------------------------------------------------------------------------------

        void TakeSlip(WorldDevice device,GameObject actor)
        {
            int stage=(int)Level(SlipTable);
            var want=(Want)(int)Level(device.id);
            if(stage==0 || Promised!=Want.None || want==Want.None) return;
            SetLevel(SlipGot,0);
            SetLevel(SlipFilm,0);
            SetLevel(SlipTaken,(int)want);
            SetLevel(SlipTable,0);
            Sound(Cue("paper","crate"),scenery.SlipSpot,.8f,10);
            Say($"{(Networked ? NameOf(actor) : "You")} took the slip. He wants {Rules.Slip(want).wants} {ByWhen}.",9);
            if(want is Want.Proof or Want.Bedding) MarkBed();
            if(want==Want.Proof && prefabs.ContainsKey("Loot_Camera"))
            {
                var inv=actor.GetComponent<PlayerInventory>();
                var p=actor.transform.position+actor.transform.right*.4f;
                var camera=Give("Loot_Camera",Physics.Raycast(p+Vector3.up,Vector3.down,out var under,2,~0,QueryTriggerInteraction.Ignore) ? under.point : p);
                if(camera && inv.CanAcceptItem(camera)) inv.ServerTryAddItem(camera,inv.Pocket,out _);
            }
            dirty=true;
        }
        string ByWhen => SlipBy>=Rules.LastMorning ? "by the last morning" : $"by dawn of day {SlipBy}";

        // The last one of all is fetched when it gets dark.
        void SlipsAtDusk(int day)
        {
            if(Promised!=Want.Generator || day<Rules.Nights || game.IsDebtPaid || On(SlipGot)) return;
            if(!On(Hostage)) TakeGenerator();
            SetLevel(SlipGot,InCabin);
            Soon(2,"His men have fetched the generator, as you promised. No fence and no bench tonight.",9);
        }

        void SlipsAtDawn()
        {
            if(Promised==Want.Generator && Level(SlipGot)==InCabin) SetLevel(Hostage,0);
            if(Promised is Want.Proof or Want.Bedding) MarkBed();
        }

        // The debt is paid, and paper is only paper.
        void SlipsVoid()
        {
            SetLevel(SlipTable,0);
            SetLevel(SlipTaken,0);
        }

        // --- his visit --------------------------------------------------------------------------------------------

        // He looks round the yard. What was promised goes with him, and then he counts.
        internal bool SlipKept()
        {
            var want=Promised;
            if(!ownsCampaign || want==Want.None || SlipBy!=clock.CurrentDay || game.IsDebtPaid || !HandOver(want)) return false;
            int off=Mathf.Min(SlipWorth(want),WholeDebt);
            SetLevel(SlipTaken,0);
            SetLevel(SlipGot,0);
            Alter(-off);
            Happens(Tale.Kept,null,Rules.Slip(want).the);
            // What was paid too much comes back.
            int back=paidIn-game.TargetDebt;
            if(back>0) { game.AddMoney(back); paidIn=game.TargetDebt; }
            Sound(Cue("paper","crate"),Home.transform.position+Vector3.up,.9f,25);
            string text=want==Want.Generator ? $"The generator is back in its place. ${off} off the debt." : $"He takes {Rules.Slip(want).the}. ${off} off the debt.";
            if(Collector!=Call.None && !Meeting) Then(text); else Say(text,9);
            dirty=true;
            if(paidIn>=game.TargetDebt && CollectorHere) Clear();
            return true;
        }

        // At once, but nothing else: what a friend adds who came today is still due from dawn.
        void Alter(int sum)
        {
            data.extra+=sum;
            game.SetDebt(game.TargetDebt+sum);
        }

        // After he has counted, so a promise never makes anybody lose. Once the debt is settled only what is left in the box can still pay for it.
        // What he says to it comes back.
        string SlipBroken(bool lost,bool settled)
        {
            var want=Promised;
            if(want==Want.None || SlipBy!=clock.CurrentDay) return "";
            SetLevel(SlipTaken,0);
            SetLevel(SlipGot,0);
            Happens(Tale.Broken,null,Rules.Slip(want).the);
            if(lost) return "";
            int more=Rules.SlipPenalty(WholeDebt);
            string text=$"He wanted {Rules.Slip(want).the}. A promise is a promise.";
            if(settled)
            {
                more=Mathf.Min(more,game.CurrentMoney);
                if(more>0) game.SpendMoney(more);
                if(more>0) text+=$" ${more} from the cash box.";
            }
            else
            {
                // It is spread over the payments that are left, like the debt itself.
                int before=DueNow;
                Alter(more);
                int soon=DueNow-before;
                text+=$" ${more} more{(soon<=0 ? "" : soon>=more ? " "+ByVisit : soon*2==more ? ", half of it "+ByVisit : $", ${soon} of it "+ByVisit)}.";
            }
            dirty=true;
            return text;
        }

        // Is it here, inside the fence? Then it is his.
        bool HandOver(Want want)
        {
            var slip=Rules.Slip(want);
            if(slip.special)
            {
                if(!SpecialHere(want,out _)) return false;
                if(Where(want)==OnCart && cargo.IndexOf(slip.word) is var on and >=0) { Unstow(on); PublishCargo(); }
                SetLevel(SpecialId(want),Gone);
                return true;
            }
            if(slip.word==null) return Level(SlipGot)==InCabin;
            // The plainest one that will do: nobody loses a polished one while another stands beside it.
            LootItem body=null;
            PlayerInventory from=null;
            string load=null;
            bool bench=false;
            int least=int.MaxValue,slot=0;
            bool Cheaper(string prefab,int mended)
            {
                if(!SlipWants(prefab,mended) || Rules.Worth(prefab,mended)>=least) return false;
                least=Rules.Worth(prefab,mended);
                body=null; from=null; load=null; bench=false;
                return true;
            }
            foreach(var item in LootItem.All)
                if(item && !item.IsInInventory && Fenced(item.transform.position) && Cheaper(item.Prefab,item.mended)) body=item;
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || !Fenced(p.transform.position)) continue;
                var inv=p.GetComponent<PlayerInventory>();
                for(int i=0;i<=PlayerInventory.Arms;i++)
                    if(inv.GetSlot(i) is LootItem held && held && Cheaper(held.Prefab,held.mended)) { from=inv; slot=i; }
            }
            if(CartHome) foreach(string word in cargo) if(Cheaper(Loaded(word,out int mended),mended)) load=word;
            if(Word(OnBench).Length>0 && Cheaper(Loaded(Word(OnBench),out int done),done)) bench=true;
            if(least==int.MaxValue) return false;
            if(bench) Lay("");
            else if(load!=null) { Unstow(cargo.IndexOf(load)); PublishCargo(); }
            else if(from) from.ServerConsume(slot);
            else if(body) body.OnSold();
            return true;
        }
        // This very thing would do. It is not for sale before he has seen it.
        internal bool SlipWants(string prefab,int mended)
        {
            var slip=Rules.Slip(Promised);
            if(slip.word==null || slip.word!=prefab) return false;
            Rules.Unpack(mended,out int done,out _,out int cracks);
            return cracks<2 && (prefab==Rules.Strongbox ? done==0 : !slip.mended || done>=Rules.Whole);
        }

        // --- blade, stove, bell ------------------------------------------------------------------------------------

        bool SpecialHere(Want want,out Vector3 at)
        {
            int where=Where(want);
            at=where==OnCart && scenery.Cart ? scenery.Cart.position+scenery.Cart.forward*.5f : PoseOf(SpecialId(want)).position;
            return where==OnCart ? CartHome : where==Standing && Fenced(at);
        }

        // To the wolf they are heavy pieces like all the others, as long as somebody has promised them.
        void SpecialBest(ref int best,ref string word,ref Vector3 at)
        {
            var want=Promised;
            var slip=Rules.Slip(want);
            if(!slip.special || !SpecialHere(want,out var there) || Rules.SlipLure*1000<=best) return;
            best=Rules.SlipLure*1000;
            word=slip.word;
            at=there;
        }

        bool SpecialRemoved(string word,Vector3 near,out bool gone)
        {
            var want=Rules.SpecialOf(word);
            gone=false;
            if(want==Want.None) return false;
            if(!SpecialHere(want,out var at) || (at-near).sqrMagnitude>6*6) return true;
            if(Where(want)==OnCart) { Unstow(cargo.IndexOf(word)); PublishCargo(); }
            SetLevel(SpecialId(want),InJaws);
            dirty=gone=true;
            return true;
        }

        // It stands there now: in the yard, beside the bed of the wolf, or where the wolf has dropped it.
        bool SpecialPut(string word,Vector3 at)
        {
            var want=Rules.SpecialOf(word);
            if(want==Want.None) return false;
            // Not under the sleeper: whoever comes for it has to get at it.
            var way=Vector3.ProjectOnPlane(Home.transform.position-at,Vector3.up).normalized;
            if(hunt.Ready && (at-hunt.Lair).sqrMagnitude<9)
                for(int i=0;i<12;i++)
                    if(Ground(hunt.Lair+Quaternion.Euler(0,(i+1)/2*30*(i%2==0 ? 1 : -1),0)*way*3.4f,out var beside) && Mathf.Abs(beside.y-at.y)<1.5f && Clear(beside,.42f)) { at=beside; break; }
            if(Ground(at,out var floor)) at=floor;
            PutAt(SpecialId(want),at,Mathf.Repeat(at.x*37+at.z*11,360));
            SetLevel(SpecialId(want),Standing);
            dirty=true;
            return true;
        }

        // Off the boards only in the yard: nobody lifts it a second time out in the forest.
        bool SpecialUnloaded(string word,int index,GameObject actor)
        {
            var want=Rules.SpecialOf(word);
            if(want==Want.None) return false;
            if(!CartHome) { Tell(actor,"Too heavy to lift down out here. It comes off in the yard."); return true; }
            var t=scenery.Cart;
            foreach(var side in new[]{new Vector3(1.7f,0,.4f),new Vector3(-1.7f,0,.4f),new Vector3(0,0,2.6f),new Vector3(2.4f,0,.4f),new Vector3(-2.4f,0,.4f)})
                if(Ground(t.TransformPoint(side),out var floor) && Fenced(floor) && Clear(floor,.42f))
                {
                    Unstow(index);
                    PublishCargo();
                    SpecialPut(word,floor);
                    Sound("crate",floor+Vector3.up*.4f,.8f,20);
                    return true;
                }
            Tell(actor,"There is no room beside the cart.");
            return true;
        }

        // --- work with the hands -------------------------------------------------------------------------------------

        void BindSlips()
        {
            void Loose(Transform target,string id,UseType action)
            {
                if(!target) return;
                var d=Offer(target.gameObject,Home,id,action);
                devices.Remove(d.id);
                devices[d.id=id]=d;
            }
            Loose(scenery.SlipPaper(0),SlipA,UseType.Slip);
            Loose(scenery.SlipPaper(1),SlipB,UseType.Slip);
            Loose(scenery.SlipBedding,SlipBed,UseType.Haul);
            foreach(var want in specials) Loose(scenery.SlipBody(want),SpecialId(want),UseType.Haul);
        }

        // What this thing would be on the slip, or None. In its old place it is the saw, the stove of the village or the bell.
        Want WantAt(WorldDevice device)
        {
            var want=Promised;
            if(want==Want.None) return Want.None;
            if(want==Want.Bedding) return device.id==SlipBed && !On(SlipGot) ? want : Want.None;
            if(!Rules.Slip(want).special) return Want.None;
            int where=Where(want);
            if(where==Standing) return device.id==SpecialId(want) ? want : Want.None;
            if(where!=InPlace) return Want.None;
            return want switch
            {
                Want.Blade => device.action==UseType.Saw && !On(device.id), Want.Bell => device.action==UseType.Bell,
                _ => device.action==UseType.Kitchen && devices.TryGetValue(device.id,out var first) && first==device
            } ? want : Want.None;
        }
        bool CartBeside(Vector3 at) => scenery.Cart is Transform t && t && Far(t.position,at)<Rules.CartNear;
        static Vector3 Middle(WorldDevice device) => device.TryGetComponent<Collider>(out var box) && box.enabled ? box.bounds.center : device.transform.position;
        bool Loosens(WorldDevice device,Want want) => want==Want.Bedding || !(Where(want)==Standing && Fenced(device.transform.position)) &&
            CartBeside(Middle(device)) && Rules.Boards(Rules.Slip(want).word)<=CartBoards-CargoBoards;

        bool hauling;
        float haulBeat;
        // On the machine of the one who presses. True: this press is taken care of.
        bool SlipHands(WorldDevice device,GameObject actor)
        {
            var want=WantAt(device);
            if(want==Want.None || !Loosens(device,want)) return device.action==UseType.Haul;
            var slip=Rules.Slip(want);
            string id=device.id;
            CampaignToil.Begin("slip:"+id,want==Want.Bedding ? "Pull it out, a little at a time" : "Work it loose",want==Want.Bedding ? Cue("paper","repair") : "repair",
                Middle(device),slip.work,()=>
                {
                    hauling=false;
                    if(NetworkClient.active) CmdLoosened(id);
                    else Loosened(id,actor);
                });
            hauling=CampaignToil.On;
            haulBeat=Time.time+Rules.SlipBeat;
            return true;
        }

        // Every frame: whoever works is heard while he works, not only at the end.
        void TickHauling()
        {
            if(!hauling) return;
            if(!CampaignToil.On) { hauling=false; return; }
            if(Time.time<haulBeat) return;
            haulBeat=Time.time+Rules.SlipBeat;
            if(NetworkClient.active) CmdHaulNoise();
            else if(PlayerHealth.LocalPlayer) HaulNoise(PlayerHealth.LocalPlayer.gameObject);
        }
        [Command(requiresAuthority=false)]
        void CmdHaulNoise(NetworkConnectionToClient sender=null) { if(sender?.identity) HaulNoise(sender.identity.gameObject); }
        void HaulNoise(GameObject actor)
        {
            var slip=Rules.Slip(Promised);
            if(!ownsCampaign || !Live || slip.work<=0) return;
            if(Promised!=Want.Bedding) NoiseSystem.EmitNoise(actor.transform.position,slip.noise,"Repair");
            else if(UnityEngine.Random.value<Rules.BeddingWakes) NoiseSystem.EmitNoise(actor.transform.position,slip.noise,"Repair");
        }

        [Command(requiresAuthority=false)]
        void CmdLoosened(string id,NetworkConnectionToClient sender=null) { if(sender?.identity) Loosened(id,sender.identity.gameObject); }

        void Loosened(string id,GameObject actor)
        {
            if(!ownsCampaign || !Live || id==null || !actor || !actor.TryGetComponent<PlayerHealth>(out var health) || health.IsDead ||
                !devices.TryGetValue(id,out var device) || !device || !Near(actor,device,4.5f)) return;
            // A friend may have been quicker, or somebody has pulled the cart away.
            var want=WantAt(device);
            if(want==Want.None) return;
            if(!Loosens(device,want)) { Tell(actor,"It is loose, but the cart is not beside it."); return; }
            var slip=Rules.Slip(want);
            if(want==Want.Bedding)
            {
                Carries(actor.GetComponent<PlayerController>());
                Tell(actor,"Hair, bones and somebody's coat. Now get it home.",6);
            }
            else
            {
                cargo.Add(slip.word);
                PublishCargo();
                SetLevel(SpecialId(want),OnCart);
                Sound("crate",cart.position+Vector3.up*.6f,1,30);
                Say(want==Want.Bell ? "The bell is on the cart. It will ring all the way." : $"{char.ToUpperInvariant(slip.the[0])+slip.the.Substring(1)} is on the cart.",6);
            }
            dirty=true;
        }

        // --- what fits a pocket ----------------------------------------------------------------------------------------

        PlayerController slipCarrier;
        float slipBeat,ringing,filmTold;

        void Carries(PlayerController who)
        {
            slipCarrier=who;
            SetLevel(SlipGot,OnTheWay);
        }

        // Before the wolf's bed something lies that can be pulled out, from the side of the cabin and out of the reach of the sleeper.
        void MarkBed()
        {
            var bed=hunt.Lair;
            var way=Vector3.ProjectOnPlane(Home.transform.position-bed,Vector3.up).normalized;
            for(int i=0;i<8;i++)
            {
                var p=bed+Quaternion.Euler(0,(i+1)/2*45*(i%2==0 ? 1 : -1),0)*way*2.3f;
                if(!Ground(p,out var floor) || Mathf.Abs(floor.y-bed.y)>1.2f || i<7 && !Clear(floor,.25f)) continue;
                if((PoseOf(SlipBed).position-floor).sqrMagnitude>.01f) PutAt(SlipBed,floor,i*45);
                return;
            }
            PutAt(SlipBed,bed+way*2.3f,0);
        }

        void TickSlips(float dt)
        {
            if(Promised==Want.None) return;
            if(Promised==Want.Bell && Where(Want.Bell)==OnCart && pulled && porter && (ringing-=dt)<=0 && Moving(porter))
            {
                ringing=Rules.BellEvery;
                // With the strap around its clapper it only knocks.
                bool tied=BellTied;
                Sound("bell",scenery.Cart.position+Vector3.up,tied ? .16f : .55f,tied ? 40 : 140);
                NoiseSystem.EmitNoise(scenery.Cart.position,tied ? Rules.BellTied : Rules.BellReach,"Bell");
            }
            if((slipBeat-=dt)>0) return;
            slipBeat=.5f;
            if(Collector==Call.Waiting && !Meeting && SlipBy==clock.CurrentDay) SlipKept();
            if(Promised==Want.Proof && !On(SlipGot)) Film(.5f);
            if(Level(SlipGot)!=OnTheWay) return;
            if(!slipCarrier) foreach(var p in players.Values) if(p) { slipCarrier=p; break; } // after loading, or he has left the game
            if(!slipCarrier) return;
            if(slipCarrier.GetComponent<PlayerHealth>().IsDead)
            {
                SetLevel(SlipGot,0);
                SetLevel(SlipFilm,0);
                Say($"{char.ToUpperInvariant(Rules.Slip(Promised).the[0])+Rules.Slip(Promised).the.Substring(1)} is lost. It has to be fetched again.",7);
            }
            else if(Fenced(slipCarrier.transform.position))
            {
                SetLevel(SlipGot,InCabin);
                Say($"That is what he wants. It stays in the cabin until he comes {(SlipBy>=Rules.LastMorning ? "on the last morning" : $"at dawn of day {SlipBy}")}.",7);
            }
        }

        // Somebody outside the fence holds the camera on it. Together they need twenty seconds, not all at once.
        void Film(float dt)
        {
            foreach(var p in players.Values)
            {
                if(!p || p.GetComponent<PlayerHealth>().IsDead || Fenced(p.transform.position) || !Is(p.GetComponent<PlayerInventory>().SelectedItem,"Loot_Camera")) continue;
                foreach(var wolf in WerewolfAI.All)
                {
                    if(!wolf || !wolf.IsActiveInWorld || !Sees(p,wolf)) continue;
                    float film=Level(SlipFilm)+dt;
                    SetLevel(SlipFilm,film);
                    if(film>=Rules.ProofTime)
                    {
                        Carries(p);
                        Sound(Cue("shutter","ui_click"),p.transform.position+Vector3.up*1.5f,.6f,6);
                        Tell(p.gameObject,"That will do. Now get the pictures home.",6);
                    }
                    else if(Time.time>filmTold)
                    {
                        filmTold=Time.time+40;
                        Tell(p.gameObject,"Hold the camera on it.",4);
                    }
                    return;
                }
            }
        }
        static bool Sees(PlayerController who,WerewolfAI wolf)
        {
            var eye=who.transform.position+Vector3.up*(who.IsCrouching ? .95f : 1.6f);
            var way=wolf.transform.position+Vector3.up*(wolf.IsAsleep ? .5f : 1.3f)-eye;
            float far=way.magnitude;
            if(far>Rules.ProofRange || Vector3.Angle(Vector3.ProjectOnPlane(who.transform.forward,Vector3.up),Vector3.ProjectOnPlane(way,Vector3.up))>Rules.ProofAim) return false;
            int n=Physics.RaycastNonAlloc(eye,way/far,between,Mathf.Max(.1f,far-1.2f),~0,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)
            {
                var t=between[i].transform;
                if(!t.IsChildOf(wolf.transform) && !t.GetComponentInParent<PlayerHealth>() && !t.GetComponentInParent<LootItem>()) return false;
            }
            return true;
        }

        // --- the words at the crosshair --------------------------------------------------------------------------------------

        // Null: the thing speaks for itself.
        string DescribeSlip(WorldDevice device)
        {
            if(device.action==UseType.Slip)
            {
                int stage=(int)Level(SlipTable);
                if(stage==0) return "";
                var asks=(Want)(int)Level(device.id);
                var one=Rules.Slip(asks);
                return $"He wants {one.wants} {ByWhen}. ${SlipWorth(asks)} off the debt\n{one.cost}\n[E] Promise it. The other slip is gone then, and a broken promise costs {Rules.SlipFine}%";
            }
            if(SlipGone(device) is string gone) return gone;
            var want=WantAt(device);
            if(want==Want.None) return device.action==UseType.Haul ? "" : null;
            var slip=Rules.Slip(want);
            if(want==Want.Bedding) return "[E] Hold: pull out what it sleeps on. It may wake up";
            if(Where(want)==Standing && Fenced(device.transform.position)) return $"He takes it when he comes. Until then the wolf wants it too";
            int need=Rules.Boards(slip.word);
            if(Loosens(device,want)) return $"[E] Hold: work {slip.the} loose. Takes {need} boards";
            return CartBeside(Middle(device)) ? $"He wants {slip.the}. The cart needs {need} free boards" : $"He wants {slip.the}. Too heavy to carry: bring the cart";
        }

        // The place whose thing is on its way to him, or gone with him. Null: nothing is missing.
        string SlipGone(WorldDevice device) => device.action switch
        {
            UseType.Saw when Missing(Want.Blade) => "The blade is gone. This saw pays nobody any more",
            UseType.Kitchen when Missing(Want.Stove) => "The stove is gone, and the rations with it",
            UseType.Bell when Missing(Want.Bell) => "Only the post is left",
            _ => null
        };

        // --- what to do about it --------------------------------------------------------------------------------------------------

        // The big place where the cart has to go for it, 0: none, or not today.
        int SlipTrip(Vector3 here,float light,int room)
        {
            slipSite=0;
            var want=Promised;
            var slip=Rules.Slip(want);
            if(slip.word==null || want==Want.Gold || Rules.Boards(slip.word)>room) return 0;
            int site=0;
            if(slip.special)
            {
                int where=Where(want);
                if(where==InPlace) site=SiteNumber(want==Want.Blade ? Kind.Sawmill : Kind.Settlement);
                else if(where==Standing && !Fenced(PoseOf(SpecialId(want)).position)) site=SiteAt(PoseOf(SpecialId(want)).position);
            }
            else if(SlipPiece(out bool home) is LootItem piece && !home) site=SiteAt(piece.transform.position);
            if(site<1 || light<Takes(here,site,1)+35) return 0;
            return slipSite=site;
        }
        int slipSite;
        // How far a promise has come. A goal of it is done when this changes.
        int SlipStep => (int)Promised*1000+(int)Level(SlipGot)*100+(Rules.Slip(Promised).special ? Where(Promised)*10 : 0)+(SafeOpen ? 5 : 0)+(CodeKnown ? 1 : 0);
        int slipShown;

        // The nearest thing of this kind, and whether one is at home already, mended or not.
        LootItem SlipPiece(out bool home)
        {
            string word=Rules.Slip(Promised).word;
            home=Loaded(Word(OnBench),out int lies)==word && Usable(word,lies);
            foreach(string load in Word("cart").Split(';')) home|=Loaded(load,out int mended)==word && Usable(word,mended);
            LootItem best=null;
            float near=float.MaxValue;
            foreach(var item in LootItem.All)
            {
                if(!item || item.Prefab!=word || !Usable(word,item.mended)) continue;
                if(item.IsInInventory || Fenced(item.transform.position)) { home=true; continue; }
                int site=SiteAt(item.transform.position);
                float d=site>0 ? Road(site) : 900;
                if(d<near) { near=d; best=item; }
            }
            return best;
        }

        // The cart is at the place: what he wants comes first.
        Goal? SlipHere(Vector3 here)
        {
            var want=Promised;
            var slip=Rules.Slip(want);
            if(slip.word==null || want==Want.Gold) return null;
            int need=Rules.Boards(slip.word),room=CartBoards-CargoBoards;
            if(need>room) return null;
            if(slip.special)
            {
                int where=Where(want);
                if(where!=InPlace && where!=Standing || !SpecialDevice(want,out var device)) return null;
                var at=Middle(device);
                if(where==Standing && Fenced(at) || Far(cartAt,at)>70) return null;
                return CartBeside(at) ? new("slip/work",$"Work {slip.the} loose",HudIcon.Hammer,at+Vector3.up*.3f,"Hold E. The cart takes it",CargoBoards,CartBoards) :
                    new("slip/cart",$"Bring the cart right up to {slip.the}",HudIcon.Pack,at+Vector3.up*.3f,$"Within {(int)Rules.CartNear} meters. It takes {need} boards",CargoBoards,CartBoards);
            }
            if(SlipPiece(out bool home) is LootItem piece && !home && Far(cartAt,piece.transform.position)<50)
                return new("load",$"Load the cart with {slip.the}",HudIcon.Pack,piece.transform.position+Vector3.up*.5f,$"He wants {slip.wants}",CargoBoards,CartBoards);
            return null;
        }
        bool SpecialDevice(Want want,out WorldDevice device) => devices.TryGetValue(Where(want)==Standing ? SpecialId(want) :
            want==Want.Blade ? Key(Kind.Sawmill,"saw") : Key(Kind.Settlement,want==Want.Bell ? "bell" : "kitchen"),out device) && device;

        bool SlipOnBench { get { string lies=Loaded(Word(OnBench),out int mended); return SlipWants(lies,mended); } }
        string SlipWhy => $"He wants {Rules.Slip(Promised).wants}";

        // On foot: its bed, its picture, the safe.
        Goal? SlipErrand(Vector3 here,float left)
        {
            var want=Promised;
            var home=Home.transform.position;
            bool Time_(Vector3 at,float work) => left>Vector3.Distance(here,at)/Trot+work+Vector3.Distance(at,home)/Trot+30;
            switch(want)
            {
                case Want.Proof: case Want.Bedding:
                {
                    if(Level(SlipGot)==OnTheWay) return Fenced(here) ? null : new("slip/home","Bring it home",HudIcon.House,Device("door",1.1f),SlipWhy);
                    if(On(SlipGot)) return null;
                    var bed=PoseOf(SlipBed).position;
                    if(!Time_(bed,want==Want.Proof ? 25 : 12)) return null;
                    return want==Want.Bedding ? new("slip/bed","Fetch what it sleeps on",HudIcon.Wolf,bed+Vector3.up*.5f,"Hold E beside its bed. Crouch, and stay out of its reach") :
                        new("slip/proof","Hold the camera on the wolf from within 25 m",HudIcon.Camera,bed+Vector3.up,"It sleeps by day. Crouch, and don't go nearer than you must",(int)Level(SlipFilm),(int)Rules.ProofTime);
                }
                case Want.Gold:
                {
                    if(SafeOpen) return null;
                    if(CodeKnown) return new("slip/safe","Open Stepan's safe",HudIcon.Gold,scenery.Safe.position+Vector3.up*.5f,SlipWhy);
                    float near=float.MaxValue;
                    WorldPoi best=null;
                    for(int k=0;k<4;k++)
                        if(!DigitKnown(k) && SiteOf(DigitAt(k)) is WorldPoi site && site && Vector3.Distance(here,site.transform.position) is var d && d<near) { near=d; best=site; }
                    if(!best || !Time_(best.transform.position,15)) return null;
                    return new("slip/code",$"Read the note {At(best.kind)}",HudIcon.Search,best.transform.position+Vector3.up*1.4f,"It holds a number for the safe. He wants the gold bar in it");
                }
                default: return null;
            }
        }

        // One line on the card of the morning.
        string SlipMorning()
        {
            var want=Promised;
            if(want==Want.None) return "";
            return want==Want.Generator ? "\nPromised: the generator. His men fetch it at dusk of day 6." :
                $"\nPromised: {Rules.Slip(want).wants}, {ByWhen}. {(Rules.Slip(want).word==null ? "" : "It has to be inside the fence when he comes.")}".TrimEnd();
        }
    }
}
