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

    // The workbench: machines, parts and power, every repair played through by hand, what stays when he stops, and what several kinds of hands earn there.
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
            if(who=="every") { yield return Do("a machine is bolted on",60,Bolted()); yield return Do("every piece by hand",900,Every()); yield return Do("clumsy hands",120,Clumsy()); yield return Do("mouse and keys",90,ByMouse()); yield break; }
            if(who=="ears") { yield return Do("with closed eyes",120,ByEar()); yield break; }
            if(who.Length==0)
            {
                yield return Do("no machine, no parts, no power",60,Refused());
                yield return Do("a machine is bolted on",60,Bolted());
                yield return Do("apart, and sold as it is",60,ApartAndSold());
                yield return Do("short sells, long mends",60,ShortAndLong());
                yield return Do("what stays when he stops",120,Stops());
                yield return Do("he is led to his place",90,Stands());
                yield return Do("every piece by hand",900,Every());
                yield return Do("clumsy hands",120,Clumsy());
                yield return Do("mouse and keys",90,ByMouse());
                yield return Do("with closed eyes",120,ByEar());
                yield return Do("nobody works faster than the clock",30,TooFast());
                yield return Do("left and entered again",900,BenchKept());
                yield break;
            }
            foreach(string hands in who.Split(',')) yield return Do("six of each: "+hands,1500,Earns(hands));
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

        // How sure and how quick the hands are that play for him, see MendJob.Pilot.
        static void Hands(string kind)
        {
            CampaignToil.Pilot=true;
            (CampaignToil.Sure,CampaignToil.Speed)=kind switch {"slow" => (1f,.09f), "careful" => (1f,.50f), "hot" => (.45f,.85f), "clumsy" => (0f,.60f), _ => (.80f,.60f)};
        }
        // He has pressed E and works for so long.
        IEnumerator Push(float seconds,string kind="careful")
        {
            Hands(kind);
            yield return Frames(3);
            for(float t=0;t<seconds && (CampaignToil.Bench || t<.3f);t+=Time.deltaTime) yield return null;
        }
        IEnumerator LetGo()
        {
            CampaignToil.Pilot=false;
            CampaignKeys.Hold(KeyCode.E,false);
            yield return Frames(2);
            // Whoever has finished is let go by himself. An E at that moment would lift the piece off the bench.
            for(float t=0;t<8 && CampaignToil.Job is {Done: true};t+=Time.deltaTime) yield return null;
            if(CampaignToil.On && CampaignToil.Bench) CampaignKeys.Strike(KeyCode.E);
            for(float t=0;t<5 && CampaignToil.On;t+=Time.deltaTime) yield return null;
            yield return Frames(3);
        }

        readonly System.Random nerves=new(11);
        bool sawHelper,timeless;   // timeless: thirty pieces take longer than a day, so no wolf and no collector comes between
        IEnumerator Mends(string hands,float atMost)
        {
            Hands(hands);
            for(float t=0;t<atMost;t+=Time.deltaTime)
            {
                if(timeless) Day.SetPaused(true);
                if(!Lies(out int done,out _,out _) || done>=CampaignRules.Whole) break;
                sawHelper|=State.Helper!=0;
                if(!CampaignToil.On) CampaignKeys.Strike(KeyCode.E);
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
            CampaignKeys.Hold(KeyCode.E);
            yield return Push(2.5f);
            Check("a long press mends the piece",CampaignToil.Bench && Lies(out done,out _,out _) && done>0,State.Word(CampaignState.OnBench));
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
            yield return Push(.8f);
            Check("he bolts it on with a wrench",CampaignToil.Installs && CampaignToil.Job is MendBolts && !State.Machine(Craft.Electric),CampaignToil.Job?.GetType().Name);
            Same("nothing is spent before it stands",State.Parts,30);
            Snap("bolting");
            Hands("careful");
            for(float t=0;t<40 && !State.Machine(Craft.Electric);t+=Time.deltaTime) yield return null;
            Snap("bolted");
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
            // Drilled open: every second of it is heard far away, however calm he is.
            float far=0;
            void Hears(Vector3 at,float radius,string tag) { if(tag=="Repair") far=Mathf.Max(far,radius); }
            NoiseSystem.OnNoiseEmitted+=Hears;
            foreach(string prefab in new[]{Set,CampaignRules.Strongbox})
            {
                State.TestLay(prefab);
                far=0;
                yield return AtAnvil();
                CampaignKeys.Strike(KeyCode.E);
                yield return Push(2.2f);
                yield return LetGo();
                Same($"how far {prefab} is heard in calm hands",far,prefab==Set ? CampaignRules.BenchQuiet : CampaignRules.BenchLoud);
            }
            NoiseSystem.OnNoiseEmitted-=Hears;
            State.TestLay("");
        }

        // --- the work -----------------------------------------------------------------------------------------------

        IEnumerator Stops()
        {
            Outfit();
            foreach(string why in new[]{"presses E again","walks off","opens a page","loses the current"})
            {
                State.TestLay(Set);
                yield return AtAnvil();
                CampaignKeys.Strike(KeyCode.E);
                Hands("careful");
                for(float t=0;t<25 && !(Lies(out int now,out _,out _) && now>=20 && CampaignToil.Job is {Done: false});t+=Time.deltaTime) yield return null;
                yield return Wait(.5f);
                Check("he works",CampaignToil.Bench && State.Working,State.Word(CampaignState.OnBench),false);
                Check("his eyes are over it",CampaignToil.Close && Vector3.Distance(Eye.transform.position,CampaignToil.Stage.Board.position)<.6f,Vector3.Distance(Eye.transform.position,State.Scenery.BenchTop),false);
                Check("and his hands are at the piece",CampaignLabor.Now is Labor.Crank or Labor.Tool,CampaignLabor.Now,false);
                CampaignToil.Pilot=false;
                if(why=="walks off") CampaignKeys.Stick=new Vector2(0,-1);
                if(why=="opens a page") CampaignMenu.Show(CampaignMenu.Page.Board);
                if(why=="loses the current") State.TestLevel(CampaignState.Power,0);
                if(why=="presses E again") CampaignKeys.Strike(KeyCode.E);
                yield return Frames(4);
                CampaignKeys.Stick=default;
                Check($"he {why}: the work stops at once",!CampaignToil.On);
                yield return LetGo();
                if(why=="opens a page") CampaignMenu.Close();
                yield return Wait(.8f);
                Check($"he {why}: the finished step stays",Lies(out int done,out _,out int cracks) && done>=20 && cracks==0,State.Word(CampaignState.OnBench));
                Same($"he {why}: nobody is at work any more",State.Worker,0u);
                Check("the hatch is shut and his eyes are back",State.Scenery.Mend==null && Eye.transform.position.y-Feet.y>1.3f,Eye.transform.position.y-Feet.y,false);
                Outfit();
            }
        }

        // From wherever he begins, he ends before the piece and sees it, he may look around, and he is free at once.
        IEnumerator Stands()
        {
            Outfit();
            var home=State.Home.transform;
            foreach(var from in new[]{new Vector3(1.5f,0,-.55f),new Vector3(1.5f,0,-1.75f),new Vector3(1.15f,0,-1.1f)})
            {
                State.TestLay(Set);
                yield return AtAnvil();
                var foot=State.Scenery.BenchFoot(0,out _);
                Warp(home.TransformPoint(from));
                Look(State.Scenery.BenchTop);
                yield return Frames(4);
                CampaignKeys.Strike(KeyCode.E);
                yield return Wait(.8f);
                Check("he stands before the piece",CampaignToil.Bench && CampaignStance.On && Flat(Feet,foot)<.15f,$"{Flat(Feet,foot):0.00} m off",false);
                var eye=Eye.transform.rotation;
                CampaignKeys.Mouse=new Vector2(3,2);
                yield return Frames(3);
                CampaignKeys.Mouse=default;
                Check("the mouse moves his hand and not his head",Quaternion.Angle(eye,Eye.transform.rotation)<1,Quaternion.Angle(eye,Eye.transform.rotation),false);
                CampaignKeys.Hold(KeyCode.Mouse1);
                yield return Wait(.6f);
                Check("the right button lifts his head",CampaignToil.Bench && !CampaignToil.Close && Vector3.Distance(Eye.transform.position,CampaignToil.Stage.Board.position)>.6f,Vector3.Distance(Eye.transform.position,CampaignToil.Stage.Board.position),false);
                CampaignKeys.Hold(KeyCode.Mouse1,false);
                yield return Wait(.5f);
                Check("and then he goes on",CampaignToil.Close,CampaignToil.On,false);
                if(from.x<1.3f) { PlayerHealth.LocalPlayer.TakeDamage(1); yield return Frames(3); Check("a blow tears him away from it",!CampaignToil.On); PlayerHealth.LocalPlayer.RestoreHearts(PlayerHealth.LocalPlayer.MaxHearts); }
                yield return LetGo();
                yield return Wait(.6f);
                Outfit();
            }
        }

        // All there is to mend, as it is found, with its spare, and the machines: hands that know the way, seconds and grade.
        static readonly (string prefab,int state,string note)[] mendable=
        {
            ("Loot_Generator",0,""),(Set,CampaignRules.AsFound(Set,0),"supply"),("Loot_Clock",0,""),
            (Set,CampaignRules.AsFound(Set,1),"screen"),(Set,CampaignRules.WithSpare(CampaignRules.AsFound(Set,0)+1),"supply spared"),(Set,CampaignRules.WithSpare(CampaignRules.AsFound(Set,1)+1),"screen spared"),
            ("Loot_ToolChest",0,""),("Loot_Pump",CampaignRules.AsFound("Loot_Pump",0),"rattles"),("Loot_Pump",CampaignRules.AsFound("Loot_Pump",1),"seized"),
            ("Loot_Pump",CampaignRules.WithSpare(CampaignRules.AsFound("Loot_Pump",0)+1),"rattles spared"),("Loot_Pump",CampaignRules.WithSpare(CampaignRules.AsFound("Loot_Pump",1)+1),"seized spared"),
            ("Loot_Stove",0,""),("Loot_Projector",0,""),("Loot_Register",0,""),("Loot_Bust",0,""),(CampaignRules.Strongbox,0,""),
            (CampaignRules.RadioGoods,CampaignRules.WithSpare(CampaignRules.AsFound(CampaignRules.RadioGoods,0)+1),"")
        };
        IEnumerator Every()
        {
            string only=Argument("-dhpiece");
            foreach(var (prefab,state,note) in mendable)
            {
                if(only!=null && !prefab.Contains(only)) continue;
                Outfit();
                EmptyPockets();
                State.TestLay(state==0 ? prefab : prefab+"|"+state);
                yield return AtAnvil();
                string name=prefab.Substring(5)+(note=="" ? "" : " "+note);
                English(name,Ask(Anvil));
                CampaignKeys.Strike(KeyCode.E);
                Hands("careful");
                yield return Wait(.6f);
                int steps=CampaignRules.Recipe(prefab,state).Length,at=-1;
                float seconds=0,inStep=0,slips=0;
                string times="";
                bool shot=false;
                while(seconds<90 && Lies(out int done,out _,out _) && done<CampaignRules.Whole)
                {
                    if(!CampaignToil.On) { Check(name+": he stays at it",false,State.Word(CampaignState.OnBench)); CampaignKeys.Strike(KeyCode.E); }
                    var job=CampaignToil.Job;
                    if(job!=null && CampaignToil.Stage.Index!=at) { if(at>=0) times+=FormattableString.Invariant($"{inStep:0.0} "); at=CampaignToil.Stage.Index; inStep=0; shot=false; }
                    if(job!=null) slips=Mathf.Max(slips,job.v[0]);
                    if(inStep>1.6f && !shot && !Blind) { shot=true; Snap($"{name} {at} {job?.step.kind}"); }
                    if(inStep>40) { Check(name+": the step comes to an end",false,$"{job?.step.chore} {job?.step.kind} {string.Join(" ",job?.v ?? new float[0])}"); break; }
                    inStep+=Time.deltaTime;
                    seconds+=Time.deltaTime;
                    yield return null;
                }
                times+=FormattableString.Invariant($"{inStep:0.0}");
                yield return Wait(.5f);
                if(!Blind) Snap(name+" done");
                bool lies=Lies(out int all,out int quality,out int cracks);
                Check(name+" is whole",lies && all==CampaignRules.Whole && cracks==0,State.Word(CampaignState.OnBench));
                Note(FormattableString.Invariant($"{name,-24} {seconds,5:0.0} s in {steps} steps ({times}), {slips:0} slips, {CampaignRules.GradeName(quality)}, ${OnBenchWorth()}, nominal {CampaignRules.Seconds(prefab,state):0}"));
                Check(name+": good hands do good work",CampaignRules.Percent("",quality)>=100,CampaignRules.GradeName(quality),false);
                CampaignToil.Pilot=false;
                for(float t=0;t<4 && CampaignToil.On;t+=Time.deltaTime) yield return null;
                Check(name+": his hands are free again",!CampaignToil.On);
                yield return Wait(.6f);
            }
        }

        // Nothing he does wrong takes the piece from him.
        IEnumerator Clumsy()
        {
            Outfit();
            State.TestLay("Loot_Register");
            yield return AtAnvil();
            int noise=Noise("Repair"),parts=State.Parts;
            CampaignKeys.Strike(KeyCode.E);
            Hands("careful");
            for(float t=0;t<4 && CampaignToil.Job==null;t+=Time.deltaTime) yield return null;
            yield return Wait(.4f);
            // The first spring on every wrong hook there is.
            var job=CampaignToil.Job;
            Need("the springs are before him",job!=null && job.step.kind=="springs",job?.step.kind);
            for(int i=0;i<4;i++) job.GetType().BaseType.GetMethod("Slip",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(job,new object[]{1f});
            yield return Wait(.4f);
            Check("a slip is heard far away",Noise("Repair")>noise);
            yield return Mends("careful",80);
            Check("it is mended, badly",Lies(out int done,out int quality,out int cracks) && done==CampaignRules.Whole && cracks==0 && CampaignRules.Percent("",quality)<110,$"{State.Word(CampaignState.OnBench)} {CampaignRules.GradeName(quality)}");
            Same("the price is that of the grade",OnBenchWorth(),State.Price("Loot_Register",CampaignRules.Pack(CampaignRules.Whole,quality,0)));
            Same("and it cost its parts once",State.Parts,parts-CampaignRules.PartsFor("Loot_Register"));
            foreach(var grade in CampaignRules.Grades)
                Same($"{grade.name} work on a television",CampaignRules.Worth(Set,CampaignRules.Pack(CampaignRules.Whole,CampaignRules.Quality(grade.price),0)),Mathf.RoundToInt(CampaignRules.Full(Set)*grade.price/100f));
            string word=State.Word(CampaignState.OnBench);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(6);
            Check("E gives it to him as it is",Bag.Carried && State.Word(CampaignState.OnBench)=="" && Bag.Carried.mended>0,word);
            CampaignKeys.Strike(KeyCode.E);
            yield return Wait(.6f);
            Same("and E lays it back",State.Word(CampaignState.OnBench),word);
            State.TestLay("");
        }

        // The same way a person goes: the mouse, its button, and R for the wheel.
        IEnumerator ByMouse()
        {
            Outfit();
            State.TestLay("Loot_Generator");
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Wait(.6f);
            for(float t=0;t<60 && Lies(out int done,out _,out _) && done<CampaignRules.Whole;t+=Time.deltaTime)
            {
                if(CampaignToil.Job is {Done: false} job)
                {
                    job.Pilot(out var to,out bool press,out float wheel);
                    CampaignKeys.Mouse=Vector2.ClampMagnitude(to-job.pointer,.6f*Time.deltaTime)/(.0105f*PlayerController.LookScale);
                    CampaignKeys.Hold(KeyCode.Mouse0,press);
                    if(wheel!=0) CampaignKeys.Strike(KeyCode.R);
                }
                else { CampaignKeys.Mouse=default; CampaignKeys.Hold(KeyCode.Mouse0,false); }
                yield return null;
            }
            CampaignKeys.Rest();
            Check("the generator is mended with mouse and keys",Lies(out int all,out int quality,out _) && all==CampaignRules.Whole,$"{State.Word(CampaignState.OnBench)} {CampaignRules.GradeName(quality)}");
            yield return LetGo();
            State.TestLay("");
        }

        IEnumerator TooFast()
        {
            Outfit();
            State.TestLay(Set);
            yield return AtAnvil();
            State.MendDone(0,0);
            Check("nobody is at work, nothing is done",Lies(out int done,out _,out _) && done==0,State.Word(CampaignState.OnBench));
            CampaignKeys.Strike(KeyCode.E);
            yield return Frames(4);
            for(int i=0;i<5;i++) State.MendDone(i,0);
            Check("five steps in one moment count for none",Lies(out done,out _,out _) && done==0,State.Word(CampaignState.OnBench));
            yield return Wait(2);
            State.MendDone(3,0);
            Check("and none is left out",Lies(out done,out _,out _) && done==0,State.Word(CampaignState.OnBench));
            yield return LetGo();
            Same("whoever stops has gone",State.Worker,0u);
            State.TestLay("");
        }

        IEnumerator BenchKept()
        {
            // Half done and cracked, done in an older version with a polish of 12, and fitted in an older version.
            foreach(string word in new[]{Set+"|"+CampaignRules.Pack(43,0,1),Set+"|"+CampaignRules.Pack(100,12,0),Set+"|60"})
            {
                Outfit();
                State.TestLevel(CampaignState.MachineId(Craft.Fine),0);
                State.TestLay(word);
                yield return Leave();
                yield return Enter(report.seed,false);
                Same("the piece lies there as it was",State.Word(CampaignState.OnBench),word);
                Same("the tin",State.Parts,30);
                Check("the machines",State.Machine(Craft.Metal) && State.Machine(Craft.Electric) && !State.Machine(Craft.Fine));
            }
            Same("an old polish keeps its price",CampaignRules.Worth(Set,CampaignRules.Pack(100,12,0)),202);
            yield return AtAnvil();
            CampaignKeys.Strike(KeyCode.E);
            yield return Mends("careful",60);
            Check("what was begun in an older version can be finished",Lies(out int done,out _,out _) && done==CampaignRules.Whole,State.Word(CampaignState.OnBench));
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
                for(int n=0;n<6;n++)
                {
                    Outfit();
                    State.TestLay(prefab);
                    yield return AtAnvil();
                    CampaignKeys.Strike(KeyCode.E);
                    float since=Time.time;
                    yield return Mends(hands,240);
                    seconds+=Time.time-since;
                    bool left=Lies(out int done,out int quality,out int cracks);
                    if(!left) scrap++;
                    if(!left || cracks>0) cracked++;
                    if(left) Check("it is mended",done>=CampaignRules.Whole,done,false);
                    gain+=(left ? CampaignRules.Worth(prefab,CampaignRules.Pack(done,quality,cracks)) : 0)-CampaignRules.Raw(prefab);
                }
                Note(FormattableString.Invariant($"{hands,-8} {craft,-9} {seconds/6,5:0.0} s a piece, {cracked} of 6 cracked, {scrap} scrap, ${gain/(seconds+Handling*6)*60:0} a minute"));
                Measure($"{hands} {craft} dollars a minute",gain/(seconds+Handling*6)*60);
                Measure($"{hands} {craft} seconds",seconds/6,"s");
                Measure($"{hands} {craft} cracked",cracked);
            }
            State.TestLay("");
            CampaignKeys.On=false;
        }
    }
}
