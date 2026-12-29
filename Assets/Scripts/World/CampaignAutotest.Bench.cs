using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    public sealed partial class CampaignState
    {
        internal void TestLay(string word) => Lay(word);
    }

    // The workbench: machines, parts and power, the tension that cracks, what stays when he stops, and what three kinds of hands earn there.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Benches()
        {
            Quick();
            OpenTrack();
            // "-dhwho mixed": only the ledger of this one, so that several of them can play side by side.
            string who=Argument("-dhwho","");
            if(who=="swap") { foreach(var s in Swaps()) yield return s; yield break; }
            yield return Must("the keys are ours",5,Fingers());
            yield return Must("start",900,Enter(report.seed));
            yield return Do("the clock waits",5,Still());
            if(who=="salvage") { yield return Do("diagnose, salvage and fit",400,SalvageChecks()); yield break; }
            if(who=="ears") { yield return Do("with closed eyes",120,ByEar()); yield break; }
            if(who.Length==0)
            {
                yield return Do("no machine, no parts, no power",60,Refused());
                yield return Do("a machine is bolted on",60,Bolted());
                yield return Do("apart, and sold as it is",60,ApartAndSold());
                yield return Do("short sells, long mends",60,ShortAndLong());
                yield return Do("what stays when he stops",120,Stops());
                yield return Do("he is led to his place",90,Stands());
                yield return Do("one crack, two cracks",60,Cracks());
                yield return Do("mended and polished",240,Polishes());
                yield return Do("with closed eyes",120,ByEar());
                yield return Do("nobody works faster than the clock",30,TooFast());
                yield return Do("left and entered again",900,BenchKept());
                yield break;
            }
            foreach(string hands in who.Split(',')) yield return Do("ten of each: "+hands,1500,Earns(hands));
        }

        const string Coil="Loot_CopperCoil",Set="Loot_Television";
        WorldDevice Anvil => Device(State.Home.Socket("sale"));

        IEnumerator AtAnvil()
        {
            Need("the bench can be used",Reach(Anvil,out var spot,3)>0,Why(Anvil));
            Warp(spot.foot);
            Look(spot.aim);
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            yield return Frames(4);
            // The prompt is asked again only eight times in a real second.
            yield return Rest(.15f);
            Look(spot.aim);
            yield return Frames(2);
        }

        IEnumerator PressR()
        {
            CampaignKeys.Strike(KeyCode.R);
            yield return Frames(3);
        }

        // Three machines, a full tin, the engine runs.
        void Outfit()
        {
            for(int i=1;i<=3;i++) State.TestLevel(CampaignState.MachineId((Craft)i),1);
            State.TestLevel(CampaignState.PartsTin,30);
            State.TestTank(CampaignRules.TankSize);
            State.TestLevel(CampaignState.Power,1);
        }

        bool Lies(out int done,out int polish,out int cracks)
        {
            CampaignState.Loaded(State.Word(CampaignState.OnBench),out int mended);
            CampaignRules.Unpack(mended,out done,out polish,out cracks);
            return State.Word(CampaignState.OnBench).Length>0;
        }
        int OnBenchWorth() => State.Word(CampaignState.OnBench) is {Length:>0} word ? State.Price(CampaignState.Loaded(word,out int mended),mended) : 0;

        // Holds E for so long, or until the tension stands there.
        IEnumerator Push(float seconds,float upTo=1000)
        {
            CampaignKeys.Hold(KeyCode.E);
            yield return Frames(2);
            for(float t=0;t<seconds && CampaignToil.Tension<upTo && (CampaignToil.Bench || t<.2f);t+=Time.deltaTime) yield return null;
        }
        IEnumerator LetGo()
        {
            CampaignKeys.Hold(KeyCode.E,false);
            for(float t=0;t<5 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            yield return Frames(3);
        }

        // Hands with a will of their own. They see late, and sometimes they look away. The one who mixes pushes on while it climbs slowly.
        readonly System.Random nerves=new(11);
        bool sawHelper,timeless;   // timeless: thirty pieces take longer than a day, so no wolf and no collector comes between
        float Reacts()
        {
            double normal=Math.Sqrt(-2*Math.Log(1-nerves.NextDouble()))*Math.Cos(2*Math.PI*nerves.NextDouble());
            return (float)(.24*Math.Exp(.25*normal))+(nerves.NextDouble()<.04 ? .25f+(float)nerves.NextDouble()*.45f : 0);
        }
        IEnumerator Mends(string hands,float atMost)
        {
            bool push=true;
            float acts=-1,was=0,slope=1;
            for(float t=0;t<atMost;t+=Time.deltaTime)
            {
                if(timeless) Day.SetPaused(true);
                if(!Lies(out int done,out _,out _) || done>=CampaignRules.Whole) break;
                sawHelper|=State.Helper!=0;
                float now=CampaignToil.Tension;
                if(push && now>was && Time.deltaTime>0) slope=Mathf.Lerp(slope,(now-was)/Time.deltaTime*CampaignRules.ClimbTime/100,.4f);
                was=now;
                var (up,low)=hands switch
                {
                    "slow" => (30f,8f), "careful" => (68f,45f), "hot" => (88f,78f), _ => slope>1.15f ? (68f,48f) : (85f,66f)
                };
                if(CampaignToil.Numb>0) { push=true; acts=-1; }
                else if(acts<0 && (push ? now>=up : now<=low)) acts=t+Reacts();
                else if(acts>=0 && t>=acts) { push=!push; acts=-1; }
                CampaignKeys.Hold(KeyCode.E,push);
                // The first press has to be seen as one that goes down.
                if(push && !CampaignToil.On) CampaignKeys.Strike(KeyCode.E);
                yield return null;
            }
            yield return LetGo();
        }

        // --- what the bench asks for -----------------------------------------------------------------------------

        IEnumerator Refused()
        {
            EmptyPockets();
            Same("the tin at the start",State.Parts,CampaignRules.StartParts);
            State.TestLay(Set);
            State.TestLevel(CampaignState.Power,0);
            foreach(string lacks in new[]{"machine","parts","power"})
            {
                Outfit();
                if(lacks=="machine") State.TestLevel(CampaignState.MachineId(Craft.Electric),0);
                if(lacks=="parts") State.TestLevel(CampaignState.PartsTin,0);
                if(lacks=="power") State.TestLevel(CampaignState.Power,0);
                yield return AtAnvil();
                English("without "+lacks,Ask(Anvil));
                CampaignKeys.Strike(KeyCode.E);
                yield return Push(.6f);
                Check($"without {lacks} nothing is done",(!Lies(out int done,out _,out _) || done==0) && !CampaignToil.Bench,State.Word(CampaignState.OnBench));
                yield return LetGo();
                // Where nothing can be done to it, E gives it back to him.
                if(State.TestPrefabs.ContainsKey(Set)) Check("he has it in his arms again",Bag.Carried && Bag.Carried.Prefab==Set && State.Word(CampaignState.OnBench)=="");
                if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
                State.TestLay(Set);
            }
            Outfit();
            State.TestLay("");
        }

        // Something from the pocket is in his hand, and a piece lies there. After a heavy thing the hand is empty.
        IEnumerator ShortAndLong()
        {
            const string small="Loot_Kettle";
            Outfit();
            EmptyPockets();
            State.TestLay(Set);
            int worth=State.Worth(Hold(small)),had=Bank.CurrentMoney;
            yield return AtAnvil();
            English("a small thing, and a piece on the bench",Ask(Anvil));
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(6);
            Check("a short press sells the small thing",!Bag.SelectedItem && Count(small)==0 && Bank.CurrentMoney==had+worth && !CampaignToil.On,$"${Bank.CurrentMoney-had} of ${worth}");
            Check("and leaves the piece alone",Lies(out int done,out _,out _) && done==0,State.Word(CampaignState.OnBench));
            Hold(small);
            yield return AtAnvil();
            had=Bank.CurrentMoney;
            CampaignKeys.Strike(KeyCode.E);
            yield return Push(1.5f,60);
            Check("a long press mends the piece",CampaignToil.Bench && CampaignToil.Done>0,CampaignToil.Done);
            yield return LetGo();
            Check("the small thing went back into the pocket",!Bag.SelectedItem && Count(small)==1 && Bank.CurrentMoney==had);
            State.TestLay("");
            Pick(small);
            Hold(Set);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(6);
            Check("nothing jumps into his hand",State.Word(CampaignState.OnBench).Length>0 && !Bag.Carried && !Bag.SelectedItem && Bag.Stowed);
            State.TestLay("");
            EmptyPockets();
        }

        IEnumerator Bolted()
        {
            if(!State.TestPrefabs.ContainsKey("Loot_SolderSet")) { Note("this build has no soldering set to hold"); yield break; }
            Outfit();
            State.TestLevel(CampaignState.MachineId(Craft.Electric),0);
            EmptyPockets();
            Hold("Loot_SolderSet");
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Push(CampaignRules.WorkFor("Loot_SolderSet")+1);
            for(float t=0;t<CampaignRules.WorkFor("Loot_SolderSet")+1 && !State.Machine(Craft.Electric);t+=Time.deltaTime) yield return null;
            yield return LetGo();
            Check("it is on the bench",State.Machine(Craft.Electric));
            Same("its parts are gone",State.Parts,30-CampaignRules.MachineParts);
            Same("and it is out of his pocket",Count("Loot_SolderSet"),0);
        }

        IEnumerator ApartAndSold()
        {
            Outfit();
            State.TestLay("");
            EmptyPockets();
            Hold(Coil);
            yield return AtAnvil();
            English("with a coil in the hand",Ask(Anvil));
            yield return PressR();
            Same("a coil taken apart",State.Parts,30+CampaignRules.PartsIn(Coil));
            Same("is out of his pocket",Count(Coil),0);
            State.TestLay(Set);
            yield return AtAnvil();
            English("a piece on the bench",Ask(Anvil));
            int money=Bank.CurrentMoney;
            yield return PressR();
            Same("sold as it was found",Bank.CurrentMoney-money,State.Price(Set,0));
            Same("and gone from the bench",State.Word(CampaignState.OnBench),"");
            while(State.VanRoom>0) State.TakeInVan();
            State.TestLay(Set);
            money=Bank.CurrentMoney;
            yield return AtAnvil();
            English("the van is full",Ask(Anvil));
            yield return PressR();
            Check("a full van takes nothing more",Bank.CurrentMoney==money && State.Word(CampaignState.OnBench)==Set,State.Word(CampaignState.OnBench));
            // Drilled open: every second of it is heard far away, however softly he works.
            float far=0;
            void Hears(Vector3 at,float radius,string tag) { if(tag=="Repair") far=Mathf.Max(far,radius); }
            NoiseSystem.OnNoiseEmitted+=Hears;
            foreach(string prefab in new[]{Set,CampaignRules.Strongbox})
            {
                State.TestLay(prefab);
                far=0;
                yield return AtAnvil();
                CampaignKeys.Strike(KeyCode.E);
                yield return Push(3,55);
                yield return LetGo();
                Same($"how far {prefab} is heard at low tension",far,prefab==Set ? CampaignRules.BenchQuiet : CampaignRules.BenchLoud);
            }
            NoiseSystem.OnNoiseEmitted-=Hears;
            State.TestLay("");
        }

        // --- the work -----------------------------------------------------------------------------------------------

        IEnumerator Stops()
        {
            Outfit();
            foreach(string why in new[]{"lets go","walks off","opens a page","loses the current"})
            {
                State.TestLay(Set);
                yield return AtAnvil();
                CampaignKeys.Strike(KeyCode.E);
                yield return Push(3,60);
                Check("he works",CampaignToil.Bench && State.Working,State.Word(CampaignState.OnBench),false);
                Check("and his hands are at the piece",CampaignLabor.Now is Labor.Crank or Labor.Tool,CampaignLabor.Now,false);
                if(why=="walks off") Warp(Feet-Me.transform.forward*2);
                if(why=="opens a page") CampaignMenu.Show(CampaignMenu.Page.Board);
                if(why=="loses the current") State.TestLevel(CampaignState.Power,0);
                if(why!="lets go") { yield return Frames(4); Check($"he {why}: the work stops at once",!CampaignToil.On); }
                yield return LetGo();
                if(why=="opens a page") CampaignMenu.Close();
                yield return Frames(3);
                Check($"he {why}: what is done stays done",Lies(out int done,out _,out int cracks) && done>1 && cracks==0,State.Word(CampaignState.OnBench));
                Same($"he {why}: nobody is at work any more",State.Worker,0u);
                Outfit();
            }
        }

        // From wherever he begins, he ends before the piece and sees it, he may look around, and he is free at once.
        IEnumerator Stands()
        {
            Outfit();
            var home=State.Home.transform;
            var foot=State.Scenery.BenchFoot(0,out _);
            float Yaw() => Mathf.DeltaAngle(home.eulerAngles.y+90,Me.transform.eulerAngles.y);
            var legs=Me.GetComponent<PlayerController>();
            foreach(string why in new[]{"looks around","lets go","walks","opens a page","is hit"})
            {
                State.TestLay(Set);
                yield return AtAnvil();
                foot=State.Scenery.BenchFoot(0,out _);
                Warp(home.TransformPoint(1.5f,0,-.55f));
                Look(State.Scenery.BenchTop);
                yield return Frames(4);
                var began=Feet;
                CampaignKeys.Strike(KeyCode.E);
                CampaignKeys.Hold(KeyCode.E);
                yield return Wait(.6f);
                float off=Flat(Feet,foot);
                Check("he stands before the piece",CampaignStance.On && off<.12f && Mathf.Abs(Yaw())<8,$"{off:0.00} m off, {Yaw():0} degrees, led {Flat(Feet,began):0.00} m",false);
                if(why=="looks around")
                {
                    // Without a window the mouse is not his, so the body is turned as the mouse would.
                    for(float t=0;t<.8f;t+=Time.deltaTime) { Me.transform.Rotate(0,120*Time.deltaTime,0); yield return null; }
                    yield return Frames(2);
                    Check("he may look around while he works, but not away",Yaw() is >25 and <39 && CampaignToil.Bench,Yaw());
                }
                if(why=="lets go") { CampaignKeys.Hold(KeyCode.E,false); yield return Wait(.7f); }
                if(why=="walks") { CampaignKeys.Stick=new Vector2(0,-1); yield return Frames(3); }
                if(why=="opens a page") { CampaignMenu.Show(CampaignMenu.Page.Board); yield return Frames(3); }
                if(why=="is hit") { PlayerHealth.LocalPlayer.TakeDamage(1); yield return Frames(3); }
                if(why!="looks around")
                {
                    float then=Yaw();
                    Check($"he {why}: he is free",!CampaignStance.On);
                    yield return Frames(6);
                    Check("and his view stays where it was",Mathf.Abs(Mathf.DeltaAngle(Yaw(),then))<.5f,Yaw()-then,false);
                    if(why=="lets go")
                    {
                        // The same key again, and he has not moved the mouse.
                        yield return LetGo();
                        yield return Rest(.3f);
                        bool idle=!CampaignToil.On;
                        CampaignKeys.Strike(KeyCode.E);
                        CampaignKeys.Hold(KeyCode.E);
                        float late=0;
                        while(late<1 && !CampaignToil.Bench) { late+=Time.deltaTime; yield return null; }
                        Check("and the next E goes on with it",idle && late<=.2f && CampaignToil.Bench,$"after {late:0.00} s",false);
                    }
                }
                CampaignKeys.Stick=default;
                if(why=="opens a page") CampaignMenu.Close();
                if(why=="is hit") PlayerHealth.LocalPlayer.RestoreHearts(PlayerHealth.LocalPlayer.MaxHearts);
                yield return LetGo();
                Outfit();
            }
            // Where something or somebody is in the way he works from where he stands.
            foreach(var (what,places) in new[]{("something on his place",new[]{0f}),("things all around",new[]{0f,-.75f,.75f}),("nothing in the way",new float[0])})
                foreach(var from in new[]{new Vector3(1.5f,0,-.5f),new Vector3(1.5f,0,-1.75f),new Vector3(1.15f,0,-1.1f)})
                {
                    State.TestLay(Set);
                    yield return AtAnvil();
                    var began=home.TransformPoint(from);
                    Warp(began);
                    Look(State.Scenery.BenchTop);
                    yield return Frames(4);
                    var stuff=new List<GameObject>();
                    foreach(float z in places)
                    {
                        var at=foot+home.right*-.05f+home.forward*z;
                        if(Flat(at,Feet)<.6f) continue;
                        var box=GameObject.CreatePrimitive(PrimitiveType.Cube);
                        box.transform.SetPositionAndRotation(at+Vector3.up*.35f,home.rotation);
                        box.transform.localScale=new Vector3(.5f,.7f,.5f);
                        stuff.Add(box);
                    }
                    Physics.SyncTransforms();
                    CampaignKeys.Strike(KeyCode.E);
                    CampaignKeys.Hold(KeyCode.E);
                    float late=0;
                    while(late<1 && !CampaignToil.Bench) { late+=Time.deltaTime; yield return null; }
                    yield return Wait(.9f);
                    bool works=CampaignToil.Bench && CampaignToil.Pushes;
                    Check($"{what}: work begins at once and goes on",late<=.2f && works,$"after {late:0.00} s, {stuff.Count} boxes, {Flat(Feet,began):0.00} m led, stance {CampaignStance.On}",false);
                    foreach(var box in stuff) Destroy(box);
                    yield return LetGo();
                    Outfit();
                }
            // The last percent falls in the first moment of a press: that is no short press on a whole piece.
            State.TestLay(Set+"|"+CampaignRules.Pack(99,0,0));
            yield return AtAnvil();
            int sessions=0;
            for(int i=0;i<40 && Lies(out int done,out _,out _) && done<CampaignRules.Whole;i++)
            {
                CampaignKeys.Strike(KeyCode.E);
                CampaignKeys.Hold(KeyCode.E);
                for(float t=0;t<.1f+.02f*i && Lies(out done,out _,out _) && done<CampaignRules.Whole;t+=Time.deltaTime) yield return null;
                if(CampaignToil.Bench) sessions++;
                CampaignKeys.Hold(KeyCode.E,false);
                yield return Frames(3);
            }
            yield return LetGo();
            Check("what is finished under his hand stays on the bench",!Bag.Carried && Lies(out int all,out _,out _) && all==CampaignRules.Whole,$"{State.Word(CampaignState.OnBench)}, begun {sessions} times");
        }

        IEnumerator Cracks()
        {
            Outfit();
            State.TestLay(Set);
            yield return AtAnvil();
            int noise=Noise("Repair");
            CampaignKeys.Strike(KeyCode.E);
            yield return Push(12,CampaignRules.Taut);
            Check("the tension climbs while he holds",CampaignToil.Tension>=CampaignRules.Taut,CampaignToil.Tension);
            for(float t=0;t<6 && !(Lies(out _,out _,out int c) && c>0);t+=Time.deltaTime) yield return null;
            Check("whoever does not let go hears it crack",Lies(out int done,out _,out int cracks) && cracks==1,State.Word(CampaignState.OnBench));
            Check("his hands are numb",CampaignToil.Numb>1,CampaignToil.Numb);
            Check("the forest hears it",Noise("Repair")>noise);
            Same("mended it is worth so much less",CampaignRules.Worth(Set,CampaignRules.Pack(100,0,1)),Mathf.RoundToInt(CampaignRules.Full(Set)*.7f));
            int parts=State.Parts;
            for(float t=0;t<14 && State.Word(CampaignState.OnBench).Length>0;t+=Time.deltaTime) yield return null;
            Same("the second crack leaves nothing on the bench",State.Word(CampaignState.OnBench),"");
            Same("but parts",State.Parts,parts+CampaignRules.ScrapParts);
            yield return LetGo();
        }

        IEnumerator Polishes()
        {
            Outfit();
            State.TestLay(Set);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Mends("careful",200);
            if(!Check("it is mended",Lies(out int done,out int polish,out int cracks) && done==CampaignRules.Whole && polish==0,State.Word(CampaignState.OnBench))) yield break;
            int worth=OnBenchWorth();
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            for(int i=0;i<8;i++)
            {
                yield return Push(8,88);
                CampaignKeys.Hold(KeyCode.E,false);
                for(float t=0;t<2 && CampaignToil.Tension>70;t+=Time.deltaTime) yield return null;
            }
            yield return LetGo();
            Lies(out _,out polish,out int more);
            Check("polishing brings more",polish>0 && (more>cracks || OnBenchWorth()>worth),State.Word(CampaignState.OnBench));
            if(!State.TestPrefabs.ContainsKey(Set) || more>1) yield break;
            string word=State.Word(CampaignState.OnBench);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(6);
            Check("a short press gives it to him as it is",Bag.Carried && State.Word(CampaignState.OnBench)=="" && Bag.Carried.mended>0,word);
            CampaignKeys.Strike(KeyCode.E);
            yield return Wait(.6f);
            Same("and E lays it back",State.Word(CampaignState.OnBench),word);
        }

        IEnumerator TooFast()
        {
            Outfit();
            State.TestLay(Set);
            yield return AtAnvil();
            yield return Wait(1);
            for(int i=0;i<20;i++) State.Toil(0,0,4,80,false,false);
            Lies(out int done,out _,out _);
            Check("eighty seconds in one moment count for hardly one",done<8,done);
            State.Toil(0,0,float.NaN,80,false,false);
            State.Toil(-3,0,1,80,false,false);
            Check("and nonsense for nothing",Lies(out int then,out _,out _) && then==done,then);
            yield return Wait(2);
            Same("whoever says nothing more has gone",State.Worker,0u);
            State.TestLay("");
        }

        IEnumerator BenchKept()
        {
            Outfit();
            State.TestLevel(CampaignState.MachineId(Craft.Fine),0);
            string word=Set+"|"+CampaignRules.Pack(43,0,1);
            State.TestLay(word);
            yield return Leave();
            yield return Enter(report.seed,false);
            Same("the piece lies there as it was",State.Word(CampaignState.OnBench),word);
            Same("the tin",State.Parts,30);
            Check("the machines",State.Machine(Craft.Metal) && State.Machine(Craft.Electric) && !State.Machine(Craft.Fine));
        }

        // --- what it brings ----------------------------------------------------------------------------------------------

        // The seconds between two pieces: lay it down, sell it, fetch the next one.
        const float Handling=12;

        IEnumerator Earns(string hands)
        {
            timeless=true;
            foreach(var craft in new[]{Craft.Metal,Craft.Electric,Craft.Fine})
            {
                string prefab=CampaignRules.Made(craft)[0];
                float seconds=0;
                int cracked=0,scrap=0,gain=0;
                for(int n=0;n<10;n++)
                {
                    Outfit();
                    State.TestLay(prefab);
                    yield return AtAnvil();
                    CampaignKeys.Strike(KeyCode.E);
                    float since=Time.time;
                    yield return Mends(hands,240);
                    seconds+=Time.time-since;
                    bool left=Lies(out int done,out _,out int cracks);
                    if(!left) scrap++;
                    if(!left || cracks>0) cracked++;
                    if(left) Check("it is mended",done>=CampaignRules.Whole,done,false);
                    gain+=(left ? CampaignRules.Worth(prefab,CampaignRules.Pack(done,0,cracks)) : 0)-CampaignRules.Raw(prefab);
                }
                Note(FormattableString.Invariant($"{hands,-8} {craft,-9} {seconds/10,5:0.0} s a piece, {cracked} of 10 cracked, {scrap} scrap, ${gain/(seconds+Handling*10)*60:0} a minute"));
                Measure($"{hands} {craft} dollars a minute",gain/(seconds+Handling*10)*60);
                Measure($"{hands} {craft} seconds",seconds/10,"s");
                Measure($"{hands} {craft} cracked",cracked);
            }
            State.TestLay("");
            CampaignKeys.On=false;
        }
    }
}
