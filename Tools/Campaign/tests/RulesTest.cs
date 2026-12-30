// Console check of Assets/Scripts/World/CampaignRules.cs. Run through rules.py.
using System;
using System.Linq;
using System.Collections.Generic;
using DebtHunt.World;
using K=DebtHunt.World.WorldPoiKind;

static class RulesTest
{
    static int failed;
    static void Is(string what,object got,object want)
    {
        bool ok=Equals(got,want);
        if(!ok) { failed++; Console.WriteLine($"FAIL {what}: {got}, expected {want}"); }
    }

    // The dealt nights: every order is allowed, the same numbers give the same one, and the radio never says something impossible.
    static void Nights()
    {
        var seen=new HashSet<string>(); int first=0,all=0;
        for(int n=0;n<40000;n++)
        {
            bool alone=n%2==0;
            int stream=n*104729+17;
            CampaignRules.DealNights(alone ? CampaignRules.Deck.Alone : CampaignRules.Deck.Friends,stream);
            var o=Enumerable.Range(1,6).Select(CampaignRules.Rule).ToArray();
            bool ok=o[0] is NightRule.First or NightRule.Light or NightRule.Hearing && o[5]==NightRule.Siege && o.Distinct().Count()==6 &&
                !o.Skip(1).Contains(NightRule.First) && o[1]!=NightRule.Pair && !(alone && o.Contains(NightRule.Loner));
            for(int d=1;d<6 && ok;d++)
            {
                var (a,b)=CampaignRules.Named(d);
                var lie=a==o[d-1] ? b : a;
                ok=a!=b && (a==o[d-1] || b==o[d-1]) && !o.Take(d).Contains(lie) && lie!=NightRule.Siege && !(d==2 && lie==NightRule.Pair) && !(alone && lie==NightRule.Loner) &&
                    (d==1 ? lie is NightRule.First or NightRule.Light or NightRule.Hearing : lie!=NightRule.First);
                all++;
                if(a==o[d-1]) first++;
            }
            if(!ok) { Is("order "+stream,string.Join(",",o),"allowed"); break; }
            seen.Add((alone ? "a" : "f")+string.Join(",",o));
            CampaignRules.DealNights(alone ? CampaignRules.Deck.Alone : CampaignRules.Deck.Friends,stream);
            if(!o.SequenceEqual(Enumerable.Range(1,6).Select(CampaignRules.Rule))) { Is("the same again "+stream,"no","yes"); break; }
            var beds=CampaignRules.Beds(stream,1+n%4); int odd=CampaignRules.Strange(stream+1,beds);
            if(beds[0]==1+n%4 || beds[0]==beds[1] || beds.Contains(odd) || odd is <1 or >4) { Is("beds "+stream,string.Join(",",beds)+" "+odd,"allowed"); break; }
            var knocks=CampaignRules.Knocks(stream);
            if(knocks.Length is <2 or >3 || knocks[0]<.03f || knocks.Last()>.93f || knocks.Zip(knocks.Skip(1),(a,b)=>b-a).Any(x=>x<.1f)) { Is("knocks "+stream,string.Join(",",knocks),"apart"); break; }
        }
        // 7*6*5*4 less those with the pair on night 2, and so on: nearly all of them turn up.
        Is("many orders",seen.Count>2800,true); Is("the truth stands first half the time",Math.Abs(first-all*.5)<all*.02,true);
        CampaignRules.DealNights(CampaignRules.Deck.Taught,5);
        Is("the first campaign teaches",string.Join(",",Enumerable.Range(1,6).Select(CampaignRules.Rule))+CampaignRules.Dealt,"First,Light,Pair,Hearing,Loner,SiegeFalse");
    }

    static int Main()
    {
        Is("debt 1",CampaignRules.Debt(1),3200); Is("debt 4",CampaignRules.Debt(4),7040);
        Is("debt 0",CampaignRules.Debt(0),3200); Is("debt 9",CampaignRules.Debt(9),7040);
        Is("tiers",string.Join(",",CampaignRules.Debt(1,0),CampaignRules.Debt(4,0),CampaignRules.Debt(1,2),CampaignRules.Debt(2,3),CampaignRules.Debt(1,5),CampaignRules.Debt(1,9)),"2400,5280,3200,5120,3200,3200");
        Is("first campaign",string.Join(",",new[]{3,5,7}.Select(d=>CampaignRules.Due(CampaignRules.Debt(1,0),d))),"360,1200,2400");
        Is("tank and tin at the start",$"{CampaignRules.StartFuel},{CampaignRules.StartParts}","50,7");
        Is("due 3",CampaignRules.Due(2300,3),350); Is("due 5",CampaignRules.Due(2300,5),1150); Is("due 7",CampaignRules.Due(2300,7),2300);
        Is("due 3 of 4",CampaignRules.Due(4400,3),660); Is("due 5 of 4",CampaignRules.Due(4400,5),2200);
        Is("greedy",CampaignRules.Due(2300,3,Clause.Greedy),460); Is("greedy 5",CampaignRules.Due(2300,5,Clause.Greedy),1380);
        Is("joined",string.Join(",",CampaignRules.Joined(1,2,1,false),CampaignRules.Joined(1,2,4,false),CampaignRules.Joined(3,4,2,true),
            CampaignRules.Joined(1,2,6,false),CampaignRules.Joined(1,2,6,true),CampaignRules.Joined(1,4,1,false)),"1920,960,430,320,0,3840");
        Is("a day",string.Join(",",Enumerable.Range(1,6).Select(CampaignRules.DayLength)),"480,480,480,480,450,420");
        Is("a night",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.NightLength(d))),"150,210,210,240,240,300");
        Is("a long night",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.NightLength(d,Clause.LongNights))),"210,270,270,300,300,360");
        Is("relics alone",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.Relics(d,1))),"1,1,2,2,2,2"); Is("relics of four",CampaignRules.Relics(1,4),4);
        Is("the buyer",string.Join(",",CampaignRules.Paid(180,CampaignRules.Rate(0)),CampaignRules.Paid(180,CampaignRules.Rate(1)),CampaignRules.Paid(180,CampaignRules.Rate(2))),"180,207,234");
        Is("a can",string.Join(",",CampaignRules.CanPrice(70,Clause.None),CampaignRules.CanPrice(70,Clause.ShortFuel)),"70,90");
        Is("the van",string.Join(",",new[]{1,2,3,4}.Select(p=>CampaignRules.VanHolds(2,p)+"/"+CampaignRules.VanHolds(3,p))),"2/3,3/4,4/6,5/7");
        Is("a strongbox is worth no more for fine work",CampaignRules.Worth(CampaignRules.Strongbox,CampaignRules.Pack(100,20,0)),CampaignRules.Worth(CampaignRules.Strongbox,CampaignRules.Pack(100,0,0)));
        Is("grades of a television",string.Join(",",CampaignRules.Grades.Select(g=>CampaignRules.Worth("Loot_Television",CampaignRules.Pack(100,CampaignRules.Quality(g.price),0)))),"144,162,180,198,225");
        Is("the grade is read back",string.Join(",",CampaignRules.Grades.Select(g=>CampaignRules.GradeName(CampaignRules.Quality(g.price)))),string.Join(",",CampaignRules.Grades.Select(g=>g.name)));
        Is("nothing wrong, all wrong",CampaignRules.GradeOf(0).price+","+CampaignRules.GradeOf(CampaignRules.MostFaults).price,"125,80");
        // What an older version has saved keeps its price: polish 0 to 25, half done, a radio that works.
        for(int old=0;old<=25;old++) Is("old polish "+old,CampaignRules.Worth("Loot_Clock",CampaignRules.Pack(100,old,0)),(int)Math.Round(240*(1+old/100.0),MidpointRounding.AwayFromZero));
        Is("an old radio",CampaignRules.Worth(CampaignRules.RadioGoods,100),55); Is("old and half done",CampaignRules.Worth("Loot_Stove",CampaignRules.Pack(60,0,0)),25);
        foreach(string piece in CampaignRules.Metals.Concat(CampaignRules.Electrics).Concat(CampaignRules.Fines).Append(CampaignRules.Strongbox).Append(CampaignRules.RadioGoods).Append("Loot_DrillPress"))
            for(int roll=0;roll<2;roll++)
            {
                int found=CampaignRules.AsFound(piece,roll); var all=CampaignRules.Recipe(piece,found); int spared=CampaignRules.WithSpare(found+1); var less=CampaignRules.Recipe(piece,spared);
                Is("there is something to do at "+piece,all.Length>0 && all.All(s=>s.words.Length>0 && s.how.Length>0 && s.least>0 && s.most>=s.least && s.seconds>0),true);
                Is("the spare stays known "+piece,(CampaignRules.HasSpare(spared),CampaignRules.Fault(spared),CampaignRules.WorkState(spared)),(true,CampaignRules.Fault(found),1));
                if(CampaignRules.Fault(found)!=CampaignRules.Spare.None && piece!=CampaignRules.RadioGoods) Is("a spare saves steps "+piece,less.Length<all.Length && less.Length>0,true);
                foreach(var steps in new[]{all,less}) for(int i=0;i<=steps.Length;i++) Is($"step {i} of {piece}",CampaignRules.StepAt(CampaignRules.DoneAfter(i,steps.Length),steps.Length),i);
                int half=CampaignRules.Kept(CampaignRules.Pack(CampaignRules.DoneAfter(1,all.Length),63,1),spared); CampaignRules.Unpack(half,out int done,out int faults,out int cracks);
                Is("half done and saved "+piece,(done==CampaignRules.DoneAfter(1,all.Length),faults,cracks,CampaignRules.HasSpare(half)),(true,63,1,true));
            }
        Is("the strongbox fills a van of three",$"{CampaignRules.VanPlaces(CampaignRules.Strongbox)},{CampaignRules.VanPlaces("Loot_Clock")},{CampaignRules.VanHolds(2,1)<3},{CampaignRules.VanHolds(3,1)>=3}","3,1,True,True");
        var dice=new Random(3);
        for(int t=0;t<400;t++)
        {
            var prices=Enumerable.Range(0,dice.Next(9)).Select(_=>90+dice.Next(260)).ToArray(); int sum=1+dice.Next(1500),best=0;
            for(int m=1;m<1<<prices.Length;m++) { int s=0; for(int i=0;i<prices.Length;i++) if((m>>i&1)!=0) s+=prices[i]; if(s>=sum && (best==0 || s<best)) best=s; }
            var set=CampaignRules.Cover(prices,sum);
            if(set.Distinct().Count()!=set.Count || set.Sum(i=>prices[i])!=best) Is("cover "+sum,string.Join(",",set),best);
        }
        Is("next",string.Join(",",Enumerable.Range(1,7).Select(CampaignRules.NextVisit)),"3,3,5,5,7,7,7");
        Is("visits",string.Join(",",Enumerable.Range(1,8).Where(CampaignRules.IsVisit)),"3,5,7");

        var v=CampaignRules.Collect(2300,0,500,3,0);
        Is("pays",(v.taken,v.missing,v.strike,v.lost,v.cleared),(350,0,false,false,false));
        v=CampaignRules.Collect(2300,0,100,3,0);
        Is("first miss",(v.taken,v.missing,v.strike,v.lost,v.cleared),(100,250,true,false,false));
        v=CampaignRules.Collect(2300,100,100,5,1);
        Is("second miss",(v.taken,v.missing,v.strike,v.lost,v.cleared),(100,950,false,true,false));
        v=CampaignRules.Collect(2300,100,1100,5,1);
        Is("caught up",(v.taken,v.missing,v.strike,v.lost,v.cleared),(1050,0,false,false,false));
        v=CampaignRules.Collect(2300,1000,1299,7,0);
        Is("last miss",(v.taken,v.missing,v.strike,v.lost,v.cleared),(1299,1,false,true,false));
        v=CampaignRules.Collect(2300,1000,1300,7,1);
        Is("last paid",(v.taken,v.missing,v.strike,v.lost,v.cleared),(1300,0,false,false,true));
        v=CampaignRules.Collect(2300,2300,50,5,0);
        Is("paid ahead",(v.taken,v.missing,v.strike,v.lost,v.cleared),(0,0,false,false,true));

        Is("rules",string.Join(",",Enumerable.Range(1,7).Select(CampaignRules.Rule)),"First,Light,Pair,Hearing,Loner,Siege,Siege");
        Is("wolves",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.Wolves(d))),"1,1,2,1,1,2");
        Is("pack",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.Wolves(d,Clause.Pack))),"2,2,2,2,2,2");
        Is("blind",CampaignRules.Wolf(NightRule.Hearing,WorldCondition.FullMoon).sight,0f);

        // The weather and the moon all turn up.
        Is("conditions",Enumerable.Range(0,500).Select(i=>CampaignRules.Condition(i*7919)).Distinct().Count(),4);
        Clauses();
        Nights();
        Work();
        Places();
        Riches();
        Woods();
        Console.WriteLine(failed==0 ? "rules: all checks passed" : $"rules: {failed} FAILED");
        return failed;
    }

    // Each clause moves its own number and no other one.
    static void Clauses()
    {
        string All(Clause c) => string.Join(" ",
            "wolves",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.Wolves(d,c))),
            "tank",CampaignRules.FuelAtStart(c),"can",CampaignRules.CanPrice(70,c),
            "due",string.Join(",",new[]{3,5,7}.Select(d=>CampaignRules.Due(3200,d,c))),
            "night",string.Join(",",Enumerable.Range(1,6).Select(d=>CampaignRules.NightLength(d,c))),
            "missed",CampaignRules.Collect(3200,0,0,3,0,c).lost,"rescues",CampaignRules.RescuesFor(1,false,c));
        var plain=All(Clause.None).Split(' ');
        string Moved(Clause c) { var now=All(c).Split(' '); return string.Join(",",Enumerable.Range(0,now.Length/2).Where(i=>now[i*2+1]!=plain[i*2+1]).Select(i=>now[i*2])); }
        Is("each moves its own",string.Join(";",CampaignRules.Clauses.Select(Moved)),"wolves;tank,can;due;;;night;missed;rescues");
        Is("greedy sums",string.Join(",",CampaignRules.Due(3200,3,Clause.Greedy),CampaignRules.Due(3200,5,Clause.Greedy),CampaignRules.Due(3200,7,Clause.Greedy)),"640,1920,3200");
        for(int i=0;i<3000;i++)
        {
            CampaignRules.DealNights(CampaignRules.Deck.Alone,i*7919); var once=string.Join(",",Enumerable.Range(1,6).Select(CampaignRules.Rule));
            if(CampaignRules.Second(6)!=null) Is("a second card without trust "+i,CampaignRules.Second(6),null);
            CampaignRules.DealNights(CampaignRules.Deck.Alone,i*7919,true);
            Is("trust changes no other night "+i,string.Join(",",Enumerable.Range(1,6).Select(CampaignRules.Rule)),once);
            if(CampaignRules.Second(6)==null || CampaignRules.Second(5)!=null) Is("the second card "+i,CampaignRules.Second(6),"one, on night 6 only");
            var beds=CampaignRules.Beds(i*31,1+i%4); int strange=CampaignRules.Strange(i*17,beds),other=CampaignRules.Stranger(i*13,beds,strange);
            if(other==strange || other==beds[0] || other is <1 or >4) Is("the other strange site "+i,other,"another one, not its bed of day 1");
        }
        CampaignRules.DealNights(CampaignRules.Deck.Taught,0,true); Is("a first campaign is taught, trusted or not",CampaignRules.Second(6),null);
        Is("points",string.Join(",",CampaignRules.Clauses.Select(c=>CampaignRules.Points(c))),"2,1,1,1,1,2,2,3"); Is("all points",CampaignRules.Points(CampaignRules.AllClauses),13);
        Is("numbers of the saves",string.Join(",",CampaignRules.Clauses.Select(c=>(int)c)),"1,2,4,8,16,32,64,128");
        foreach(Tale t in Enum.GetValues(typeof(Tale)))
            if(t!=Tale.None) for(int i=0;i<2;i++)
            {
                string s=CampaignRules.Tell(t,i,"Anna","the saw motor","Ben"); if(s.Length==0 || s[^1]!='.' || !char.IsUpper(s[0])) Is("tale "+t+i,s,"a sentence");
                if(CampaignRules.Tell(t,i,"Anna","$40","Ben")==CampaignRules.Tell(t,1-i,"Anna","$40","Ben")) Is("tale "+t,s,"two wordings");
            }
        var told=CampaignRules.Heaviest(new[]{(Tale.Quiet,20),(Tale.Died,70),(Tale.Dry,50),(Tale.Died,72),(Tale.LetIn,90)});
        Is("the heaviest in their order",string.Join(",",told),"2,3,4");
    }

    // What the radio offers: something every day, nothing twice, and pay that nobody can put into the cash box.
    static void Work()
    {
        var seen=new HashSet<CampaignRules.Job>(); int cans=0,parts=0,n=0;
        for(int s=0;s<4000;s++)
        {
            int stream=s*7919-9000000; string at=$" of {stream}";
            var days=Enumerable.Range(0,9).Select(d=>CampaignRules.ByDay(stream,d)).ToArray();
            foreach(int d in new[]{0,7,8}) Is("work on day "+d+at,days[d].job,CampaignRules.Job.None);
            Is("first day"+at,days[1].job,CampaignRules.Job.Read);
            if(days.Skip(1).Take(6).Select(w=>(w.job,w.prefab,w.place)).Distinct().Count()!=6) Is("days"+at,string.Join(",",days.Select(w=>w.job)),"six different ones");
            foreach(var w in days.Skip(1).Take(6))
            {
                seen.Add(w.job); if(w.can) cans++; parts+=w.parts;
                if(w.need<1 || w.can==w.parts>0) Is("pay of "+w.job+at,(w.need,w.parts,w.can),"a can or parts");
                if(w.job==CampaignRules.Job.Read && !CampaignRules.Quiet.Contains(w.place)) Is("note"+at,w.place,"a quiet place");
            }
            n++;
            var code=CampaignRules.Code(stream);
            if(code.Length!=4 || code.Any(x=>x<0 || x>9) || code.Distinct().Count()==1) Is("code"+at,string.Join("",code),"four digits");
            Is("code twice"+at,string.Join("",CampaignRules.Code(stream)),string.Join("",code));
        }
        Is("every kind of work turns up",seen.Count,Enum.GetValues(typeof(CampaignRules.Job)).Length-1);
        Console.WriteLine($"work: {cans/(double)n:0.0} cans and {parts/(double)n:0.0} parts for everything the radio offers in a campaign");
        Is("fittings",CampaignRules.Fittings.Select(f=>f.id).Distinct().Count(),CampaignRules.Fittings.Length);
        foreach(var f in CampaignRules.Fittings.Where(f=>f.prefab!=null)) if(CampaignRules.MachineFor(f.prefab)==CampaignRules.Craft.None) Is(f.name,"no machine","a machine");
        // The road adds the first crack to what is fragile and loose, never a second one, and the fault of the piece stays known.
        foreach(string piece in CampaignRules.Metals.Concat(CampaignRules.Electrics).Concat(CampaignRules.Fines))
            foreach(int state in new[]{CampaignRules.AsFound(piece,0),CampaignRules.Pack(40,0,0),CampaignRules.Pack(100,25,0),CampaignRules.Pack(100,0,1)})
            {
                int loose=CampaignRules.Jolted(piece,state,false); CampaignRules.Unpack(state,out int done,out int polish,out int cracks); CampaignRules.Unpack(loose,out int done2,out int polish2,out int cracks2);
                Is("strapped "+piece,CampaignRules.Jolted(piece,state,true),state); Is("twice "+piece,CampaignRules.Jolted(piece,loose,false),loose);
                Is("cracks of "+piece,cracks2,cracks>0 || CampaignRules.Fragile(piece) ? 1 : 0); Is("work on "+piece,(done2,polish2,CampaignRules.Fault(loose)),(done,polish,CampaignRules.Fault(state)));
            }
        Is("wheels beside the road",CampaignRules.CartPace(6,false,false,true)>CampaignRules.CartPace(6,false),true); Is("wheels on the road",CampaignRules.CartPace(6,true,false,true),CampaignRules.CartPace(6,true));
        Is("a quiet axle",CampaignRules.CartHeard(true)<CampaignRules.CartHeard(false),true); Is("a strapped bell",CampaignRules.BellTied<CampaignRules.BellReach,true);
        Is("a saw pays in parts",CampaignRules.SawPart*CampaignRules.SawParts,CampaignRules.SawPay);
    }

    // The deck of the small places: always the same for one number, only known things, no gold, no case, no relic, a can in every fuel drum.
    static void Places()
    {
        var kinds=(SpotKind[])Enum.GetValues(typeof(SpotKind)); var other=new HashSet<string> {"Canister","Medkit","Flare","Trap","Axe","HuntingWeapon"};
        for(int s=0;s<500;s++)
        {
            var rng=new Random(s); int n=1+rng.Next(80); var what=Enumerable.Range(0,n).Select(_=>kinds[rng.Next(kinds.Length)]).ToArray(); var far=what.Select(_=>50f+rng.Next(600)).ToArray();
            var all=CampaignRules.Hoards(s*104729,what,far);
            Is("the same twice "+s,string.Join(";",CampaignRules.Hoards(s*104729,what,far).Select(l=>string.Join(",",l))),string.Join(";",all.Select(l=>string.Join(",",l))));
            for(int i=0;i<n;i++)
            {
                if(all[i].Count<1 || all[i].Count>CampaignRules.SpotFinds) Is($"things in {what[i]} of {s}",all[i].Count,"one or two");
                if(what[i]==SpotKind.Fuel && all[i][0]!="Canister") Is("fuel drums "+s,all[i][0],"Canister");
                foreach(string one in all[i]) if(!other.Contains(one) && (CampaignRules.Raw(one) is 0 or >80 || CampaignRules.Heavy(one))) Is($"{one} in {what[i]}",CampaignRules.Raw(one),"a pocket thing");
            }
        }
    }

    // --- how rich a forest is ------------------------------------------------------------------------------------------

    static float Dist(string x,string z,(float x,float z) from) { float a=F(x)-from.x,b=F(z)-from.z; return (float)Math.Sqrt(a*a+b*b); }
    static float F(string s) => float.Parse(s,System.Globalization.CultureInfo.InvariantCulture);

    // tests/forests.txt: the small places of many real forests, written by the self-test "chart". Everything else comes from the rules.
    static void Riches()
    {
        string file=System.IO.Path.Combine(Environment.GetEnvironmentVariable("TESTS") ?? ".","forests.txt");
        if(!System.IO.File.Exists(file)) { Console.WriteLine("riches: no "+file); return; }
        var near=new List<int>(); var small=new List<int>(); var cans=new List<int>(); var parts=new List<int>(); var count=new List<int>(); var close=new List<int>(); int drums=0,forests=0;
        int Money(IEnumerable<string> l) => l.Sum(CampaignRules.Raw);
        foreach(string line in System.IO.File.ReadLines(file))
        {
            // stream;Kind far;Kind far... The stream is WorldRecipe.Stream(Domain.Spots,1) of that forest, tools/forests.py works it out.
            var bits=line.Split(';'); if(bits.Length<2) continue;
            var kinds=bits.Skip(1).Select(b=>(SpotKind)Enum.Parse(typeof(SpotKind),b.Split(' ')[0])).ToArray(); var far=bits.Skip(1).Select(b=>F(b.Split(' ')[1])).ToArray();
            var all=CampaignRules.Hoards(int.Parse(bits[0]),kinds,far); forests++;
            var here=Enumerable.Range(0,all.Length).Where(i=>far[i]<CampaignRules.NearWoods).ToArray();
            // The tools on the porch count as near.
            near.Add(Money(here.SelectMany(i=>all[i]))+CampaignRules.Raw("Loot_OldTools")); small.Add(Money(all.SelectMany(l=>l)));
            cans.Add(all.SelectMany(l=>l).Count(p=>p=="Canister")); parts.Add(all.SelectMany(l=>l).Sum(CampaignRules.PartsIn)); count.Add(all.Length); close.Add(here.Length);
            if(here.Any(i=>kinds[i]==SpotKind.Fuel)) drums++;
        }
        void Row(string what,List<int> l) { l.Sort(); Console.WriteLine($"  {what,-34} mean {l.Average():0}, lowest {l[0]}, half {l[l.Count/2]}, nine of ten {l[l.Count*9/10]}, highest {l[^1]}"); }
        Console.WriteLine($"riches of {forests} forests:");
        Row("small places",count); Row("of them within 180 m",close); Row("$ within 180 m",near); Row("$ in all small places",small); Row("fuel cans in small places",cans); Row("parts in small places",parts);
        foreach(int players in new[]{1,2,3,4})
        {
            int raw=0,full=0,need=0,pieces=0;
            void Add(string prefab,int n) { raw+=n*CampaignRules.Raw(prefab); full+=n*CampaignRules.Full(prefab); need+=n*CampaignRules.PartsFor(prefab); pieces+=n; }
            Add(CampaignRules.Metals[0],1);                                       // the one beside the road
            for(int rank=1;rank<=4;rank++)
            {
                foreach(var craft in new[]{CampaignRules.Craft.Metal,CampaignRules.Craft.Electric,CampaignRules.Craft.Fine}) Add(CampaignRules.Made(craft)[0],CampaignRules.Pieces(rank,craft,players));
                if(CampaignRules.MachineAt(rank) is string machine) need+=CampaignRules.PartsFor(machine);
            }
            Console.WriteLine($"  {players} at the big sites: {pieces} pieces, ${raw} as found, ${full} mended, {need} parts for all of it and the machines, 3 cans; debt {CampaignRules.Debt(players,0)}, {CampaignRules.Debt(players,1)} after a win");
            if(players==1) Is("mended alone, about 4900",Math.Abs(full-4900)<150,true);
        }
        Is("forests",forests>=60,true); Is("a fuel drum near every cabin",drums,forests);
        Is("within 180 m less than $300",near[^1]<300,true); Is("all small places less than $1300",small[^1]<1300,true);
        Is("enough parts even in the poorest forest",parts[0]>=60,true); Is("cans in the poorest forest",cans[0]>=2,true);
    }

    // --- which forest a new campaign grows -----------------------------------------------------------------------------

    // tests/near.txt: code and meters by road to the sites of rank 1 to 4, written by the self-test "forests" with the game's own roads.
    static void Woods()
    {
        string file=System.IO.Path.Combine(Environment.GetEnvironmentVariable("TESTS") ?? ".","near.txt");
        if(!System.IO.File.Exists(file)) { Is("tests/near.txt is there",false,true); return; }
        var marks=CampaignRules.FirstWoods;
        var ways=System.IO.File.ReadLines(file).Select(l=>l.Split(' ')).Where(b=>b.Length==5).ToDictionary(b=>int.Parse(b[0]),b=>b.Skip(1).Select(F).ToArray());
        Is("at least 40 near forests",marks.Length>=40,true);
        Is("no forest twice",marks.Distinct().Count(),marks.Length);
        Is("marked and not measured",string.Join(",",marks.Where(m=>!ways.ContainsKey(m))),"");
        Is("marked and too far",string.Join(",",marks.Where(m=>ways.TryGetValue(m,out var w) && (w[1]>CampaignRules.FirstWay2 || w[2]>CampaignRules.FirstWay3))),"");
        var rng=new Random(5); var none=new Predicate<int>(_=>false);
        int last=0,twice=0,strange=0; var seen=new HashSet<int>();
        for(int i=0;i<20000;i++) { int code=CampaignRules.Wood(0,last,rng.Next,none); if(code==last) twice++; if(!marks.Contains(code)) strange++; seen.Add(code); last=code; }
        Is("first campaigns: the same twice running",twice,0); Is("first campaigns: not a near one",strange,0); Is("first campaigns: all of them turn up",seen.Count,marks.Length);
        Is("the only one without a save",CampaignRules.Wood(0,0,rng.Next,c=>c!=marks[7]),marks[7]);
        Is("all near ones played, none won",marks.Contains(CampaignRules.Wood(0,0,rng.Next,marks.Contains)),false);
        int others=0; for(int i=0;i<1000;i++) if(!marks.Contains(CampaignRules.Wood(1,0,rng.Next,none))) others++;
        Is("after a win any forest",others>950,true);
        Console.WriteLine($"near forests: {marks.Length}");
    }
}
