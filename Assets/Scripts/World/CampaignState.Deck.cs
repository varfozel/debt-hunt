using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;
using Rules=DebtHunt.World.CampaignRules;

namespace DebtHunt.World
{
    // From the second campaign on every week asks other questions: the nights are dealt, the wolf sleeps elsewhere, one big site is out of order.
    // All of it comes out of the seed and of one shared level, so a guest and a saved game know the same.
    public sealed partial class CampaignState
    {
        const string DeckKey="deck",Rust="trap/rust",Knocking="knock",BellNight="bell/night";

        // --- which deck ------------------------------------------------------------------------------------------

        // Asked once, by the one whose campaign it is, before the first level is shared.
        void ChooseDeck()
        {
            if(levels.ContainsKey(DeckKey)) return;
            bool knows=Seasoned && (!CampaignAutotest.Wanted || CampaignAutotest.Cards);
            levels[DeckKey]=(int)(!knows ? Rules.Deck.Taught : Networked ? Rules.Deck.Friends : Rules.Deck.Alone);
        }

        int[] beds;
        int strange,stranger;   // the second one only for whoever is trusted
        void BindDeck()
        {
            Rules.DealNights((Rules.Deck)(int)Level(DeckKey),Dealing(0),Trust>=Rules.TrustNight);
            beds=null;
            strange=stranger=0;
            if(!Rules.Dealt) return;
            beds=Rules.Beds(Dealing(1),SiteOfRank(1));
            strange=Rules.Strange(Dealing(2),beds);
            if(Trust>=Rules.TrustSites) stranger=Rules.Stranger(Dealing(12),beds,strange);
        }
        int Dealing(int what,int day=0) => Grid.recipe.Stream(WorldRecipe.Domain.Nights,what,day);

        // Number of the big site that is out of order, 0: none.
        internal int Strange => strange;
        internal bool IsStrange(int site) => site>0 && (site==strange || site==stranger);
        internal bool IsStrange(Kind kind) => strange>0 && Grid.locations[strange].kind==kind || stranger>0 && Grid.locations[stranger].kind==kind;
        static bool Tonight(NightRule rule) => Active && Active.clock && Active.clock.IsNight && !Active.clock.IsPermanentNight && Rules.Ruled(Active.clock.CurrentDay,rule);
        internal static bool Silent => Tonight(NightRule.Silence);

        // --- what the radio knows in the morning -------------------------------------------------------------------

        bool MastRuns => clock && (IsStrange(Kind.Radio) || Level(Key(Kind.Radio,"mast"))>=clock.CurrentDay);
        // The truth about tonight is out.
        internal bool TonightKnown => !Rules.Dealt || clock.IsNight || clock.CurrentDay>=Rules.Nights || MastRuns;
        internal string TonightLine => Rules.Dealt && Foretold && !clock.IsNight && clock.CurrentDay<=Rules.Nights && game.CurrentRunState==GameManager.RunState.Playing ?
            Rules.Forecast(clock.CurrentDay,TonightKnown) : "";

        // The first morning has no card yet.
        void DeckAtFirst()
        {
            if(!Rules.Dealt || clock.CurrentDay!=1 || clock.IsNight) return;
            if(TonightLine.Length>0) Soon(5,"The radio crackles. "+TonightLine,9);
            Soon(15,"Ravens circle where it sleeps. It is not always the den.",8);
        }

        void DeckAtDawn(int day)
        {
            SetLevel(Knocking,0);
            if(!Rules.Dealt) return;
            RustAroundDen();
            if(MastRuns && day<=Rules.Nights) Forecast();
        }

        // Something electric that works keeps the mast on the air for good. True: this press is taken care of.
        bool AtMast(WorldDevice device,GameObject actor,PlayerInventory inv,LootItem held)
        {
            if(!Rules.Dealt) return false;
            bool runs=IsStrange(Kind.Radio) || Level(device.id)>=Rules.MastForGood;
            if(runs)
            {
                if(clock.IsNight) return false; // then one listens in
                Tell(actor,"The radio is already tuned: "+Forecast(),9);
                return true;
            }
            if(!Electric(held)) return false;
            inv.ServerConsume(inv.SelectedSlotIndex);
            SetLevel(device.id,Rules.MastForGood);
            Sound("radio",device.transform.position,1,40);
            NoiseSystem.EmitNoise(device.transform.position,26,"Radio");
            Say("The mast runs for good now. "+Forecast(),14);
            Worked(CampaignRules.Job.Mast);
            return true;
        }
        static bool Electric(LootItem held) => held && Rules.CraftOf(held.Prefab)==Rules.Craft.Electric && Mended(Written(held.Prefab,held.mended));

        string DescribeMast(LootItem held)
        {
            if(!Rules.Dealt) return null;
            string id=Key(Kind.Radio,"mast");
            if(IsStrange(Kind.Radio) || Level(id)>=Rules.MastForGood)
                return clock.IsNight ? null : IsStrange(Kind.Radio) ? "[E] Listen. The mast is running, and nobody switched it on" : "[E] Listen. The mast is running";
            if(Electric(held)) return $"[E] Wire up {Named(Clean(held))}. The mast runs for good then";
            return clock.IsNight || Is(held,"Loot_CopperCoil") || Level(id)>clock.CurrentDay ? null :
                "The winding is burned out. A copper coil lasts until tomorrow, a mended electric piece for good";
        }

        // --- the bed ------------------------------------------------------------------------------------------------

        // The first two days come out of the seed. Below zero: the campaign decides it as always.
        int DealtBed(int day) => beds!=null && day<=beds.Length ? beds[Mathf.Max(1,day)-1] : -1;
        // There was no ground for it at that site.
        internal void StaysInDen() => SetLevel(BedChoice,0);

        // Its den stands open and nobody lies in it. Somebody has thought of that.
        void RustAroundDen()
        {
            if(clock.IsNight || DealtBed(clock.CurrentDay)<1 || On(Rust)) return;
            SetLevel(Rust,1);
            Scatter(new System.Random(Dealing(3)),SiteOf(Kind.Danger),Rules.Traps,Rules.RustTraps,7);
        }

        // --- lamps, relics, line ----------------------------------------------------------------------------------------

        internal static float LampFear => Silent ? Rules.LampFearSilent : Rules.LampFear;
        internal static float ScentReach => Tonight(NightRule.Hunger) ? Rules.HungerScent : 1;
        internal int LineParts => Mathf.Max(1,Mathf.RoundToInt(Level(Line)));
        static Rules.Repair LineJob => new() {seconds=Rules.MendLine.seconds,parts=Active ? Active.LineParts : Rules.MendLine.parts};

        // It comes for the fuel line, and before it stands an open trap.
        bool TrapAtLine(WerewolfAI wolf,Vector3 spot)
        {
            for(int i=0;i<TrapIds.Length;i++)
            {
                if((int)Level(TrapIds[i])!=Armed || Vector3.ProjectOnPlane(TrapAt(i)-spot,Vector3.up).sqrMagnitude>2.6f*2.6f) continue;
                Catches(i,wolf);
                return true;
            }
            return false;
        }

        // --- it asks to be let in ----------------------------------------------------------------------------------------

        float[] knocks;
        int spoken;
        float NightGone => clock.PhaseProgress*clock.CurrentPhaseDuration;

        // Seconds until it knocks for the first time tonight, or once more. After loading what is over is over.
        float FirstKnock()
        {
            knocks=Rules.Knocks(Dealing(4,clock.CurrentDay));
            askedBefore=-1;
            for(spoken=0;spoken<knocks.Length && knocks[spoken]*clock.CurrentPhaseDuration<NightGone;) spoken++;
            return NextKnock(0);
        }
        float NextKnock(float least) => spoken<knocks.Length ? Mathf.Max(least,knocks[spoken]*clock.CurrentPhaseDuration-NightGone) : float.PositiveInfinity;
        static bool Hungers => Tonight(NightRule.Hunger) && Active.Outdoors;
        static bool Bites => Tonight(NightRule.Wire);
        static bool Voiced => Tonight(NightRule.Voices);
        bool AnyRaid => raids[0].phase!=Idle || raids[1].phase!=Idle;

        // Somebody is outside the fence.
        bool Outdoors
        {
            get
            {
                foreach(var p in players.Values)
                    if(p && !p.GetComponent<PlayerHealth>().IsDead && Vector3.ProjectOnPlane(p.transform.position-Home.transform.position,Vector3.up).magnitude>=scenery.Ring+4) return true;
                return false;
            }
        }

        // It is still in the yard. The next visit waits a moment for the knock, and the knock does not wait for ever.
        int lingers;
        bool Lingers(WerewolfAI wolf)
        {
            if(!Fenced(wolf.transform.position) && (wolf.Idles || wolf.Directed) || ++lingers>12) return false;
            rest=Mathf.Max(rest,3);
            return true;
        }

        // A visit lasts longer than a knock can wait: what would fall into it comes before it. False: it may come.
        int askedBefore=-1;
        bool KnocksFirst()
        {
            if(!Voiced || askedBefore==begun || knock>Rules.KnockAhead || !devices.TryGetValue(Home.Socket("door"),out var door) || door.opened) return false;
            foreach(var p in players.Values)
                if(p && !p.GetComponent<PlayerHealth>().IsDead && Vector3.Distance(p.transform.position,door.transform.position)<14)
                {
                    knock=Mathf.Min(knock,2);
                    return true;
                }
            return false;
        }

        void AskedIn(List<GameObject> inside,string friend,Vector3 door)
        {
            spoken++;
            lingers=0;
            askedBefore=begun;
            knock=NextKnock(25);
            atDoor=Rules.KnockWaits;
            rest=Mathf.Max(rest,atDoor+3); // One thing after the other.
            answers=0;
            SetLevel(Knocking,1);
            string text=friend!=null ? $"A knock at the door. “It's {friend}. Open up. It is behind me.”" :
                $"A knock at the door. The voice of {(Dealing(5,clock.CurrentDay*10+spoken)%2==0 ? "the ranger" : "the collector")}: “Open up. It is behind me.”";
            var to=Vector3.ProjectOnPlane(door-Home.transform.position,Vector3.up).normalized;
            foreach(var actor in inside)
            {
                Tell(actor,text,9);
                // His own words, if this machine remembers any.
                if(isServer && friend!=null)
                    foreach(var p in players.Values)
                        if(p && NameOf(p.gameObject)==friend) CampaignVoice.Haunt(actor.GetComponent<Mirror.NetworkIdentity>().netId,p.netId,door+to*1.5f+Vector3.up*1.6f);
            }
        }

        // The door stands open, and it was at the door. No sign, no wire: this visit begins in the yard.
        void LetIn(WorldDevice door)
        {
            SetLevel(Knocking,0);
            var wolf=hunt.Upright(null);
            if(!wolf || AnyRaid) return;
            var raid=raids[0];
            Reset(raid,wolf);
            int gate=0;
            var gates=scenery.Gates;
            for(int i=1;i<gates.Count;i++)
                if((gates[i].position-door.transform.position).sqrMagnitude<(gates[gate].position-door.transform.position).sqrMagnitude) gate=i;
            raid.gate=lastGate=gate;
            stolen=false;
            visits++;
            Tear(gate);
            // Where nobody sees it, it is simply nearer.
            var front=hunt.Front(gate,30);
            bool seen=false;
            foreach(var p in players.Values) seen|=p && (p.transform.position-wolf.transform.position).sqrMagnitude<50*50;
            if(!seen) wolf.Appear(front);
            Enter(raid);
            raid.line=false;
            Near(door.transform.position,14,$"There was no friend at the door. The {GateName(gate)} is open, and it is coming in.",7);
        }

        // Whoever whistles gets an answer from a friend. It cannot whistle.
        float answers;
        void Answers(float dt)
        {
            if(answers<=0 || (answers-=dt)>0 || atDoor<=0) return;
            Near(knocked ? knocked.transform.position : Home.transform.position,14,"Nobody whistles back.",5);
        }
        void WhistledAt(Vector3 at)
        {
            if(atDoor>0 && Voiced && Indoors(at)) answers=2.2f;
        }

        // --- the sites that are out of order ----------------------------------------------------------------------------------

        internal int SawWage => Rules.SawPart*(IsStrange(Kind.Sawmill) ? Rules.LoosePay : 1);
        internal int SawJams => IsStrange(Kind.Sawmill) ? Rules.LooseJams : 1;
        float NextJam(float left)
        {
            int n=(int)Level(SawStuck);
            return SawJams==1 ? left*Random.Range(.2f,.7f) : Mathf.Min(left-1,Rules.LooseJam(Dealing(6,clock.CurrentDay),n));
        }

        int treasure=-1,nest=-1;
        void PickTwo(int containers)
        {
            treasure=nest=-1;
            if(!IsStrange(Kind.Storage) || containers<2) return;
            treasure=Dealing(7)%containers;
            nest=(treasure+1+Dealing(8)%(containers-1))%containers;
            Scratching=-1;
        }
        bool Occupied(string id) => treasure>=0 && !On(id) && (id.EndsWith("freight/"+treasure) || id.EndsWith("freight/"+nest));

        // True: what was in it is out.
        bool OpensStrange(WorldDevice device,GameObject actor,Vector3 front)
        {
            int n=Number(device.id);
            if(treasure<0 || n!=treasure && n!=nest) return false;
            if(n==treasure)
            {
                Put(PieceOf(Rules.Craft.Fine,(int)WorldGrid.Site.Storage,9),actor.transform.position);
                Tell(actor,"Rats. They have nested behind something fine and heavy. It is yours now.",8);
                return true;
            }
            Sound("scratch",front,1,Rules.NestNoise);
            NoiseSystem.EmitNoise(front,Rules.NestNoise,"Container");
            Tell(actor,"Hornets. The whole container hums, and there is nothing else in it. Get away from here.",8);
            return true;
        }

        float humming;
        void TickDeck(float dt)
        {
            if(!Rules.Dealt || !IsStrange(Kind.Radio) || (humming-=dt)>0) return;
            humming=Rules.MastHumEvery;
            var at=SiteOf(Kind.Radio).transform.position;
            Sound("radio",at+Vector3.up*3,.5f,Rules.MastHum);
            NoiseSystem.EmitNoise(at,Rules.MastHum,"MastHum");
        }

        // Once in a night the bell takes one of its visits. Not in the first one, that has no other.
        bool RingsByItself()
        {
            int day=clock.CurrentDay,acts=Rules.Acts(day);
            if(!IsStrange(Kind.Settlement) || acts<2 || (int)Level(BellNight)==day || !scenery.Bell || begun-1<Mathf.Min(Dealing(9,day)%acts,planned-1)) return false;
            SetLevel(BellNight,day);
            string id=Key(Kind.Settlement,"bell");
            Run(id,BellRest);
            var at=scenery.Bell.position;
            Sound("bell",at+Vector3.up*2.2f,1,900);
            var wolf=hunt.Upright(null);
            if(wolf)
            {
                Reset(raids[0],wolf);
                Phase(raids[0],Hunting);
                raids[0].clock=Rules.HuntsFor-15;
                hunt.Bring(wolf,at,60,95);
                hunt.Lure(at,1500,Rules.BellStays);
            }
            Say("The bell in the Village rings, and nobody is there to ring it. The wolf goes to look. The cabin has some peace.",9);
            return true;
        }
    }
}
