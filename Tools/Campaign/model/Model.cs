// A whole campaign on paper: one player, the real numbers of CampaignRules, the real roads and places (chart.txt, written by the scenario "chart").
// Run through model.py. What it cannot see stands in Tools/Campaign/README.md.
using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Reflection; using System.Text;
using DebtHunt.World;
using R=DebtHunt.World.CampaignRules; using Craft=DebtHunt.World.CampaignRules.Craft;

// Everything that can be tuned with --set name=value. Rules first, then what only the model assumes.
static class N
{
    public static double debt=R.Debt(1,0), due3=.15, due5=.5, rate1=1.15, rate2=1.3, deathCost=R.ReviveCost, can=70, medkit=100, flare=70, machine=350;
    public static double day1=R.DayLength(1),day2=R.DayLength(2),day3=R.DayLength(3),day4=R.DayLength(4),day5=R.DayLength(5),day6=R.DayLength(6), grace=R.Grace;
    public static double night1=R.NightLength(1),night2=R.NightLength(2),night3=R.NightLength(3),night4=R.NightLength(4),night5=R.NightLength(5),night6=R.NightLength(6);
    public static double raw1=R.Raw("Loot_Pump"),raw2=R.Raw("Loot_Stove"),raw3=R.Raw("Loot_Clock"),full1=R.Full("Loot_Pump"),full2=R.Full("Loot_Stove"),full3=R.Full("Loot_Clock");
    public static double work1=R.WorkFor("Loot_Pump"),work2=R.WorkFor("Loot_Stove"),work3=R.WorkFor("Loot_Clock"),need1=R.PartsFor("Loot_Pump"),need2=R.PartsFor("Loot_Stove"),need3=R.PartsFor("Loot_Clock");
    public static double bolt=R.PartsFor("Loot_DrillPress"), startParts=R.StartParts, strongbox=R.Full(R.Strongbox), gold=0;
    public static double cart=5, cartPerBoard=.25, cartRoom=R.CartRoom(1), cartOff=2;
    public static double startFuel=R.StartFuel, tank=R.TankSize, canFuel=R.CanisterFuel, burn=R.FuelPerSecond, burnWork=.2, touch=R.TouchFuel, surge=R.SurgeFuel;
    public static double act=R.ActLength, door=20, lean=12, inside=10, quiet=30, quiet6=20, lampTurn=10, relic=R.Raw("Loot_SwampArtifact");
    public static double acts1=R.Acts(1),acts2=R.Acts(2),acts3=R.Acts(3),acts4=R.Acts(4),acts5=R.Acts(5),acts6=R.Acts(6), sign1=R.FirstSign(1),sign2=R.FirstSign(2),sign3=R.FirstSign(3),sign4=R.FirstSign(4),sign5=R.FirstSign(5),sign6=R.FirstSign(6);
    public static double slow=.5,sing=2,climb=100/3.8,fall=62.5,crackLoss=.3,polish=25, rescues=R.RescuesFor(1,true);
    public static double nearStuff=.5,nearJunk=.4,nearHelp=.05,farStuff=.4,farJunk=.38,farHelp=.12,two=.3, nearTo=180;
    public static double sale=1,buys=R.VanHolds(1,1);     // heavy goods are sold: 0 at any hour, 1 by daylight only, 2 fetched at dawn, so many a day (0: all)
    public static double boxRaw=R.Raw(R.Strongbox),boxWork=40;  // 0 and more: the strongbox has to be drilled open at the bench, closed it sells for this
    public static double lampEnds=3,follows=.7,lampHold=1.5,shy=3,tearAfter=R.TearAfter;
    public static double touch1=R.TouchFirst,touchEvery=R.TouchEvery,fewRelics=1,little=R.PoorHome,much=R.RichHome;   // much, little: value at home at dusk that brings an act more or less, 0: off
    public static double players=1;  // simple: one hauls, one is at the bench or searches on foot, one holds the lamp; the others search
    public static int P=>(int)players; public static double F=>R.Factor(P); public static double Whole=>debt*R.Debt(P,0)/R.Debt(1,0);
    public static double sureLamp=0,sureIdle=0,sureHands=0;   // how far the guess about the average player may be wrong: + is better
    public static double trust=R.VanGrows,asItIs=1,bold=R.ExtraVisits,boldQuiet=12,arms=2,atBench=.5;  // so many more visits a night, each after one that brought it something; walking with a piece in the arms; bite when nobody defends
    public static double spread=1,mateCracks=1,thief=1,mateTakes=1,boxPlaces=R.VanPlaces(R.Strongbox); // acts over the whole night; an unanswered act cracks so many mended pieces per friend; the second wolf takes goods and bites nobody
    public static double siteThings=1; // times the assumed number of small things in crates and on shelves of a big site
    public static bool Set(string name,double v)
    {
        var f=typeof(N).GetField(name,BindingFlags.Public|BindingFlags.Static); if(f==null) return false; f.SetValue(null,v); return true;
    }
    static double Get(string name) => (double)typeof(N).GetField(name).GetValue(null);
    static readonly Dictionary<string,double[]> rows=new();
    static double Row(string s,int i) { if(!rows.TryGetValue(s,out var a)) rows[s]=a=Enumerable.Range(1,6).Select(k=>s is "raw" or "full" or "work" or "need" ? k<4 ? Get(s+k) : 0 : Get(s+k)).ToArray(); return a[Math.Clamp(i,1,6)-1]; }
    public static double Day(int d)=>Row("day",d); public static double Night(int d)=>Row("night",d); public static double Acts(int d)=>Row("acts",d); public static double Sign(int d)=>Row("sign",d);
    public static double Raw(Craft c)=>Row("raw",(int)c); public static double Full(Craft c)=>Row("full",(int)c); public static double Work(Craft c)=>Row("work",(int)c); public static int Need(Craft c)=>(int)Row("need",(int)c);
}

// How somebody plays. Speeds in m/s, times in seconds, chances 0 to 1.
sealed class Skill
{
    public string name; public double foot,load,cart,idle,plan,react,reach,lamp,surge,release,resume,delay,jitter,biteRelic,deadRelic,wake,forget,find; public double aim,notice,huntBite,huntDead,noise,dark; public bool relics,flare,bestTrip,thrifty,polishes;
    public static readonly Skill Strong=new() {name="strong",foot=6.3,load=7,cart=.97,idle=0,plan=1.05,react=2,reach=8,lamp=.9,surge=.95,release=86,resume=74,delay=.18,jitter=.05,biteRelic=.12,deadRelic=.03,wake=.08,forget=0,find=.9,relics=true,flare=true,bestTrip=true,aim=1.5,notice=.6,huntBite=.2,huntDead=.03,dark=60,thrifty=true,polishes=true};
    // As good as hands and legs allow, and it tries many plans: the upper limit, not a player.
    public static readonly Skill Best=new() {name="upper limit",foot=6.6,load=5,cart=1,idle=0,plan=1,react=1,reach=6,lamp=1,surge=1,release=88,resume=76,delay=.15,jitter=.03,biteRelic=.06,deadRelic=.01,wake=.04,forget=0,find=1,relics=true,flare=true,bestTrip=true,aim=1,notice=.85,huntBite=.1,huntDead=.01,dark=90,noise=.35,thrifty=true,polishes=true};
    public static readonly Skill Average=new() {name="average",foot=5.2,load=12,cart=.88,idle=45,plan=1.2,react=5,reach=15,lamp=.6,surge=.75,release=68,resume=48,delay=.32,jitter=.12,biteRelic=.28,deadRelic=.1,wake=.2,forget=.1,find=.6,relics=true,flare=false,bestTrip=true,aim=3,notice=.3,huntBite=.4,huntDead=.08,dark=40};
    public static readonly Skill Careless=new() {name="careless",foot=4.7,load=18,cart=.8,idle=90,plan=1.4,react=9,reach=24,lamp=.3,surge=.4,release=74,resume=35,delay=.45,jitter=.2,biteRelic=.42,deadRelic=.17,wake=.4,forget=.35,find=.35,relics=true,flare=false,bestTrip=false,aim=5,notice=.1,huntBite=.55,huntDead=.15,dark=45};
}
enum Refusal { None, NoFuel, NoCart, NoDefence, NoMending, NearOnly }

sealed class Place { public string kind; public double x,z,radius,road; public int rank; public Dictionary<Craft,int> pieces=new() {{Craft.Metal,0},{Craft.Electric,0},{Craft.Fine,0}}; public List<Piece> taken=new(); public bool machine,can,med,box; public int things; public int Heavy=>pieces.Values.Sum()+taken.Count; }
sealed class Spot { public string kind; public double x,z,far,offRoad,along; public List<string> things=new(); public bool done; public int beside; }

sealed class Forest
{
    public int code; public string world; public List<Place> sites=new(); public List<Spot> spots=new(); public Place den; public double hx,hz;
    readonly List<(double x,double z)> nodes=new(); readonly List<List<(int to,double d)>> ways=new(); double[] from; int[] before;
    static double D(double a,double b,double c,double d)=>Math.Sqrt((a-c)*(a-c)+(b-d)*(b-d));
    public static List<Forest> Read(string file)
    {
        var all=new List<Forest>(); Forest f=null; double P(string s)=>double.Parse(s,CultureInfo.InvariantCulture);
        foreach(var line in File.ReadAllLines(file))
        {
            var w=line.Split(' ',StringSplitOptions.RemoveEmptyEntries); if(w.Length==0) continue;
            if(w[0]=="forest") f=new Forest {code=int.Parse(w[1]),world=w[2]};
            else if(w[0]=="site") { var p=new Place {kind=w[1],x=P(w[2]),z=P(w[3]),radius=P(w[4])}; if(p.kind=="Base") { f.hx=p.x; f.hz=p.z; } if(p.kind is "Sawmill" or "Radio" or "Settlement" or "Storage") f.sites.Add(p); if(p.kind=="Danger") f.den=p; }
            else if(w[0]=="spot") f.spots.Add(new Spot {kind=w[1],x=P(w[2]),z=P(w[3])});
            else if(w[0]=="route")
            {
                int last=-1;
                for(int i=4;i+1<w.Length;i+=2) { f.nodes.Add((P(w[i]),P(w[i+1]))); f.ways.Add(new()); int me=f.nodes.Count-1; if(last>=0) f.Link(last,me); last=me; }
            }
            else if(w[0]=="end") { f.Finish(); all.Add(f); }
        }
        return all;
    }
    void Link(int a,int b) { double d=D(nodes[a].x,nodes[a].z,nodes[b].x,nodes[b].z); ways[a].Add((b,d)); ways[b].Add((a,d)); }
    int Join(double x,double z,double reach)
    {
        nodes.Add((x,z)); ways.Add(new()); int me=nodes.Count-1,best=-1; double near=1e9;
        for(int i=0;i<me;i++) { double d=D(x,z,nodes[i].x,nodes[i].z); if(d<reach) Link(i,me); if(d<near) { near=d; best=i; } }
        if(ways[me].Count==0 && best>=0) Link(best,me);
        return me;
    }
    void Finish()
    {
        int n=nodes.Count;   // roads that cross or end at each other
        for(int i=0;i<n;i++) for(int j=i+2;j<n;j++) if(D(nodes[i].x,nodes[i].z,nodes[j].x,nodes[j].z)<7) Link(i,j);
        // Separate pieces of the net: the shortest way through the wood joins them.
        while(true)
        {
            var seen=new bool[nodes.Count]; var q=new Queue<int>(); q.Enqueue(0); seen[0]=true; while(q.Count>0) foreach(var (to,_) in ways[q.Dequeue()]) if(!seen[to]) { seen[to]=true; q.Enqueue(to); }
            double near=1e9; int u=-1,v=-1; for(int i=0;i<nodes.Count;i++) if(seen[i]) for(int j=0;j<nodes.Count;j++) if(!seen[j]) { double d=D(nodes[i].x,nodes[i].z,nodes[j].x,nodes[j].z); if(d<near) { near=d; u=i; v=j; } }
            if(u<0) break; if(near>70) Console.WriteLine($"forest {code}: a gap of {near:0} m in the roads, taken as road"); Link(u,v);
        }
        int home=Join(hx,hz,30); var at=sites.Append(den).Select(s=>(s,Join(s.x,s.z,s.radius+9))).ToList();
        from=Enumerable.Repeat(1e9,nodes.Count).ToArray(); before=Enumerable.Repeat(-1,nodes.Count).ToArray(); from[home]=0; var open=new SortedSet<(double,int)> {(0,home)};
        while(open.Count>0) { var (d,i)=open.Min; open.Remove((d,i)); foreach(var (to,l) in ways[i]) if(d+l<from[to]) { open.Remove((from[to],to)); from[to]=d+l; before[to]=i; open.Add((d+l,to)); } }
        foreach(var (s,i) in at) { s.road=from[i]; if(from[i]>1e8) Console.WriteLine($"forest {code}: {s.kind} is not joined to the roads"); }
        int r=0; foreach(var s in sites.OrderBy(s=>s.road)) s.rank=++r;
        foreach(var s in spots)
        {
            s.far=D(s.x,s.z,hx,hz); s.offRoad=1e9;
            foreach(var (p,i) in at.Where(a=>a.s!=den)) for(int k=i;k>=0;k=before[k]) { double d=D(s.x,s.z,nodes[k].x,nodes[k].z); if(d<s.offRoad) { s.offRoad=d; s.along=from[k]; s.beside=0; } if(d<18) s.beside|=1<<p.rank; }
        }
    }
    // A fresh forest for every campaign.
    public Forest Deal(Random rng)
    {
        var f=new Forest {code=code,world=world,hx=hx,hz=hz};
        foreach(var s in sites)
        {
            var p=new Place {kind=s.kind,x=s.x,z=s.z,radius=s.radius,road=s.road,rank=s.rank};
            foreach(var c in new[]{Craft.Metal,Craft.Electric,Craft.Fine}) p.pieces[c]=R.Pieces(p.rank,c,N.P)+(p.rank==1 && c==Craft.Metal ? 1 : 0);
            p.machine=p.rank<4; p.can=p.rank<4; p.med=p.rank==4; p.things=(int)Math.Round(N.siteThings*(s.kind switch {"Sawmill"=>3,"Radio"=>1,"Settlement"=>5,_=>7}));
            f.sites.Add(p);
        }
        f.den=new Place {kind="Danger",x=den.x,z=den.z,road=den.road,box=true};
        bool certain=false;
        foreach(var s in spots.OrderBy(s=>s.far))
        {
            var q=new Spot {kind=s.kind,x=s.x,z=s.z,far=s.far,offRoad=s.offRoad,along=s.along,beside=s.beside};
            bool near=s.far<N.nearTo; int n=rng.NextDouble()<N.two ? 2 : 1;
            if(s.kind=="Fuel") { q.things.Add("Canister"); n--; if(near) certain=true; }
            for(int i=0;i<n;i++)
            {
                double x=rng.NextDouble(),a=near ? N.nearStuff : N.farStuff,b=a+(near ? N.nearJunk : N.farJunk),c=b+(near ? N.nearHelp : N.farHelp);
                q.things.Add(x<a ? Pick(rng,"Loot_ScrapMetal Loot_OldTools Loot_CopperCoil") : x<b ? Pick(rng,"Loot_Boots Loot_Kettle Loot_Brandy Loot_Antlers Loot_Lamp Loot_Radio") :
                    x<c ? Pick(rng,"Medkit Flare Canister Flare") : Pick(rng,"Loot_Coins Loot_Glasses Loot_Candlestick Loot_Watch Loot_Samovar Loot_Camera Loot_Violin"));
            }
            f.spots.Add(q);
        }
        if(!certain && f.spots.Count>0) f.spots[0].things[0]="Canister";
        return f;
    }
    public static string Pick(Random rng,string words) { var w=words.Split(' '); return w[rng.Next(w.Length)]; }
}

// The hands at the bench, twenty looks a second. The same rhythm for day and night.
sealed class Hands
{
    readonly Skill who; readonly Random rng; readonly double high,low; double tension,pace=1,paceLeft,stop=-1; bool holding=true; double numb;
    public double hot;      // seconds above 75 since somebody asked
    public Hands(Skill w,Random r,double release=0,double resume=0) { who=w; rng=r; high=release>0 ? release : w.release; low=release>0 ? resume : w.resume; }
    // How much work was done, and whether it cracked.
    public double Step(double dt,out bool crack)
    {
        crack=false;
        if(numb>0) { numb-=dt; return 0; }
        if((paceLeft-=dt)<=0) { paceLeft=1+rng.NextDouble(); pace=.6+rng.NextDouble(); }
        if(holding)
        {
            tension+=N.climb*pace*dt;
            if(stop<0 && tension>=high) stop=Math.Max(.05,who.delay+(rng.NextDouble()*2-1)*who.jitter);
            if(stop>=0 && (stop-=dt)<0) { holding=false; stop=-1; }
        }
        else { tension-=N.fall*dt; if(tension<=low) holding=true; }
        if(tension>=100) { crack=true; tension=0; numb=2; holding=true; stop=-1; return 0; }
        if(tension>75) hot+=dt;
        return holding ? dt*(tension<40 ? N.slow : tension<75 ? 1 : N.sing) : 0;     // the work goes on only while the key is held
    }
    public bool Hot=>tension>75;
}

sealed class Piece { public Craft craft; public bool box; public double done,polish; public int cracks; public bool Mended=>done>=1;
    public double Worth=>cracks>1 ? 0 : (box ? Mended ? N.strongbox : N.boxRaw : Mended ? N.Full(craft)*(1+polish/100) : N.Raw(craft))*(cracks==1 ? 1-N.crackLoss : 1); }

sealed class DayBook { public int day; public double cash,paid,fuelBurnt,parts,partsUsed,cans; public Dictionary<string,double> dollars=new(),seconds=new(); public double cashAtDusk; public double atDusk; public int pieces,wounds,deaths,cracks,mended,acts,actsWon; public List<string> took=new(),trips=new(); }

sealed class Run
{
    public readonly Skill who; public readonly Refusal no; public readonly Forest f; readonly Random rng; readonly Hands hands; readonly WorldCondition world;
    public double cash,paid,fuel,parts=N.startParts,extra; public int cans,hearts=3*N.P,rescues=(int)N.rescues+N.P-1,strikes,flares,meds; public bool bleeding,gate=true,line=true,door=true,wrecked,surged,strike;
    readonly bool[] machine=new bool[4]; public readonly List<Piece> home=new(); public string end="",why=""; public int lastDay; public double clearAt=-1,earned; public List<DayBook> book=new(); DayBook b; int day,actNo; double rate=1; Place bed; double t,left;
    public double[] dawnCash=new double[8],dawnPaid=new double[8]; public double mendingSeconds;
    public Run(Forest forest,Skill s,Refusal r,int seed) { rng=new Random(seed); f=forest.Deal(rng); who=s; no=r; hands=new Hands(s,rng); if(!Program.conditions || !Enum.TryParse(forest.world,out world)) world=WorldCondition.Calm; fuel=N.startFuel; }

    double DebtLeft=>N.Whole+extra-paid;
    double Due(int d) { double p=d>5 ? 1 : d<=3 ? N.due3 : N.due5; return Math.Max(0,Math.Round(N.debt*R.Debt(N.P,0)/R.Debt(1,0)*p/10)*10+extra-paid); }
    double CanPrice=>N.can;
    void Add(Dictionary<string,double> d,string k,double v) { d.TryGetValue(k,out var o); d[k]=o+v; }
    void Earn(string from,double v) { v=Math.Round(v); cash+=v; earned+=v; Add(b.dollars,from,v); Clear(); }
    void Clear() { if(clearAt<0 && cash>=DebtLeft) clearAt=day+(night ? .5+.5*t/N.Night(day) : .5*(1-left/N.Day(day))); }
    bool night;
    void Spend(string on,double v) { cash-=v; Add(b.dollars,on,-v); }
    void Burn(double v) { v=Math.Min(v,fuel); fuel-=v; b.fuelBurnt+=v; }
    bool Use(int n) { if(parts<n) return false; parts-=n; b.partsUsed+=n; return true; }
    bool Can(Craft c)=>machine[(int)c] && !wrecked && no!=Refusal.NoMending;
    void Pass(string on,double s) { Add(b.seconds,on,s); left-=s; }

    public void Play()
    {
        for(day=1;day<=7;day++)
        {
            b=new DayBook {day=day}; book.Add(b); lastDay=day;
            if(N.sale==2) Truck();
            if(day is 3 or 5 or 7 && !Visit()) break;
            dawnCash[day]=cash; dawnPaid[day]=paid;
            if(day==7) break;
            Day(); if(end!="") break; b.cashAtDusk=cash;
            Night(); if(end!="") break;
            b.cash=cash; b.paid=paid; b.parts=parts; b.cans=cans;
        }
        b.cash=cash; b.paid=paid;
        for(int d=lastDay+1;d<8;d++) dawnCash[d]=dawnPaid[d]=double.NaN;
        if(lastDay==7 || end!="") { if(end=="") end="won"; }
    }

    // The collector. Before he takes his money the goods at home may still be sold.
    bool Visit()
    {
        double due=Due(day);
        if(N.sale<2) foreach(var p in home.Where(p=>p.Mended || N.sale<1 || day==7).OrderByDescending(p=>p.Mended).ThenBy(p=>p.Worth).ToList()) { if(cash>=due) break; Sell(p,"sold for the collector"); }
        dawnCash[day]=cash; dawnPaid[day]=paid;
        double take=Math.Min(cash,due); cash-=take; paid+=take;
        if(take<due)
        {
            if(strikes>0 || day==7) { end="lost"; why=day==7 ? "short on day 7" : $"second missed payment on day {day}"; return false; }
            strikes++; strike=true;
        }
        else rate=rate==1 ? N.rate1 : N.rate2;
        if(day>=5 && cash>0 && DebtLeft>0 && cash>=DebtLeft) { cash-=DebtLeft; paid+=DebtLeft; }
        if(DebtLeft<=0) { end="won"; why=$"paid on day {day}"; return false; }
        return true;
    }
    // The buyer's truck at dawn takes the best of what is mended; raw pieces only when nobody will mend them or the money is short.
    void Truck()
    {
        int room=N.buys>0 ? (int)N.buys : 999; bool pay=day is 3 or 5 or 7;
        foreach(var p in home.Where(p=>p.Mended).OrderByDescending(p=>p.Worth).ToList()) if(room-->0) Sell(p);
        foreach(var p in home.Where(p=>!p.Mended).OrderBy(p=>p.Worth).ToList()) if(room>0 && (day==7 || no==Refusal.NoMending || pay && cash<Due(day))) { room--; Sell(p); }
    }
    int sold; static int Places(Piece p)=>p!=null && p.box && N.boxPlaces>0 ? (int)N.boxPlaces : 1; bool Room(Piece p=null)=>N.buys<=0 || sold+Places(p)<=Math.Round((N.buys+(N.trust>0 && day>=(int)N.trust ? 1 : 0))*N.F,MidpointRounding.AwayFromZero);
    void Sell(Piece p,string how="") { home.Remove(p); Earn(how!="" ? how : p.box ? p.Mended ? "strongbox" : "closed box" : p.Mended ? "mended "+p.craft : "raw "+p.craft,p.Worth*rate); }

    // --- the day ----------------------------------------------------------------------------------------------
    void Day()
    {
        night=false; left=N.Day(day)*(lateWake ? .5 : 1); lateWake=false; t=0;
        Bed();
        sold=0; if(N.sale==1) foreach(var p in home.Where(p=>p.Mended || no==Refusal.NoMending).OrderByDescending(p=>p.Worth/Places(p)).ToList()) if(Room(p)) { sold+=Places(p); Sell(p); }
        Pass("looking around",who.idle*(day==1 ? 1.5 : 1));
        Repairs(ref left);
        if(bleeding || hearts<2) Heal();
        Array.Clear(spare,0,spare.Length);
        for(int guard=0;guard<40 && left>15 && end=="";guard++) { double was=left; bool any=Best(); if(N.P>1) { if(!any) left=0; Help(was-Math.Max(0,left)); } if(!any) break; }
        if(left>0 && end=="") Add(b.seconds,"nothing to do",left);
        if(end!="") return;
        Supplies();
    }
    // What friends do meanwhile: the first one stands at the bench as long as something waits there, everybody else searches small places on foot.
    readonly double[] spare=new double[4]; bool helping;
    void Help(double seconds)
    {
        double keep=left; helping=true;
        for(int h=1;h<N.P && end=="";h++)
        {
            left=spare[h]+seconds;
            for(int g=0;g<20 && left>10 && end=="";g++)
            {
                var p=h==1 ? Next() : null; if(p!=null && fuel+cans*N.canFuel>FuelNeed(day)*.6+8) { MendByDay(p); continue; }
                double all=left; left=Math.Min(left+200,keep+seconds*.0+left); var x=Stroll(); left=all; if(x==null || x.seconds>left) break; Go(x);
            }
            spare[h]=Math.Max(0,Math.Min(left,250));
        }
        helping=false; left=keep;
    }
    void Repairs(ref double clock)
    {
        void Fix(ref bool ok,double s,int n) { if(!ok && Use(n)) { ok=true; Pass("mending the house",s*who.plan); } }
        Fix(ref door,8,1); Fix(ref gate,6,1); Fix(ref line,6,1);
        if(wrecked && Use(3)) { wrecked=false; Pass("mending the house",20*who.plan); }
    }
    void Heal()
    {
        if(meds>0) meds--;
        else if(cash>=N.medkit+(day<3 ? 0 : 50)) Spend("medkit",N.medkit);
        else if(left>90) Pass("mushrooms",80*who.plan);     // three of them, more than 200 m away, and the kettle
        else return;
        bleeding=false; hearts=Math.Min(3*N.P,hearts+1);
    }
    // Where the most is left, from day 3 on.
    void Bed() { bed=day<3 ? f.den : f.sites.Where(s=>s.Heavy>0).OrderByDescending(Value).FirstOrDefault() ?? f.den; }
    static double Value(Place s)=>s.pieces.Sum(p=>p.Value*N.Full(p.Key))+s.taken.Sum(p=>p.box ? N.strongbox : N.Full(p.craft));

    double PartsWanted()
    {
        double n=4+(day<6 ? 3 : 0);
        for(int i=1;i<4;i++) if(!machine[i] && no!=Refusal.NoMending) n+=N.bolt*.7;
        foreach(var p in home) if(!p.Mended) n+=p.done>0 ? 0 : N.Need(p.craft);
        n+=5; return no==Refusal.NoMending ? 5 : n;
    }
    double PartWorth=>parts<PartsWanted() ? 22 : 4;
    double PocketWorth(string s)=>s=="Canister" ? no==Refusal.NoFuel ? 0 : FuelShort()>0 ? 110 : 45 : s=="Medkit" ? 50 : s=="Flare" ? 35 : Math.Max(R.Raw(s)*rate,R.PartsIn(s)*PartWorth);
    void Pocket(string s)
    {
        if(s=="Canister") { if(no!=Refusal.NoFuel) cans++; return; } if(s=="Medkit") { meds++; return; } if(s=="Flare") { flares++; return; }
        if(parts<PartsWanted() && R.PartsIn(s)*PartWorth>R.Raw(s)*rate) parts+=R.PartsIn(s); else Earn("small things",R.Raw(s)*rate);
    }
    double FuelNeed(int d)=>N.burn*N.Night(d)+N.Acts(d)*2*N.touch+N.surge+15;
    double FuelShort()=>FuelNeed(day)+(day<6 ? FuelNeed(day+1)*.5 : 0)-fuel-cans*N.canFuel;

    double PieceWorth(Craft c)
    {
        double raw=N.Raw(c)*rate; if(no==Refusal.NoMending) return raw;
        double late=day>=6 ? .8 : 1; int waiting=home.Count(p=>!p.Mended);
        double gain=(N.Full(c)-N.Raw(c))*rate-N.Need(c)*14;
        double chance=machine[(int)c] ? .95 : f.sites.Any(s=>s.machine && s.rank==(int)c && (no!=Refusal.NearOnly || s.rank<3)) ? .8 : 0;
        return raw+gain*chance*late*(waiting>6 ? .5 : 1);
    }

    sealed class Trip { public Place to; public double seconds,value; public List<Craft> load=new(); public List<Piece> again=new(); public bool machine,box,road; public List<Spot> spots=new(); public string text; }
    bool Best()
    {
        Trip best=null; double most=0;
        void Try(Trip x) { if(x==null || x.seconds>left+(x.to==null ? 12 : who.dark)) return; double v=x.value/x.seconds; if(x.seconds>left+12) v*=.8; if(who.noise>0) v*=1-who.noise+2*who.noise*rng.NextDouble(); if(!who.bestTrip) v*=.5+rng.NextDouble(); if(v>most) { most=v; best=x; } }
        foreach(var s in f.sites) if(no!=Refusal.NearOnly || s.rank<3) for(int n=4+2*N.P;n>=1;n--) Try(Haul(s,n));
        if(no!=Refusal.NearOnly && f.den.box && no!=Refusal.NoCart) Try(Box());
        Try(Stroll());
        // At home: whatever can be mended by daylight.
        var work=Next(); double bench=0;
        if(work!=null && fuel+cans*N.canFuel>FuelNeed(day)*.6+8) bench=Gain(work)*rate/(Work(work)/1.4+8);
        // By day only what will not fit into the night: outside is where the light is needed.
        double nightRoom=N.Night(day)*.55, waiting=home.Where(p=>!p.Mended && Can(p.craft)).Sum(p=>Work(p)*(1-p.done)/1.4+6);
        bool needy=waiting>nightRoom || best==null;
        if(work!=null && bench>0 && (N.P==1 || best==null) && needy && (bench>most || best==null)) { MendByDay(work); return true; }
        if(best==null) return false;
        Go(best); return true;
    }

    // With the cart: out empty, home loaded. Without it: one piece in the arms, or what fits into the pockets.
    Trip Haul(Place s,int n)
    {
        if(s.Heavy==0 && !s.machine && !s.can && s.things==0) return null;
        var x=new Trip {to=s}; int room=(int)N.cartRoom+2*(N.P-1),pockets=4; double speed=N.cart+(N.P>2 ? .8 : 0); bool cart=no!=Refusal.NoCart;
        int c=s.rank; bool take=s.machine && no!=Refusal.NoMending, heavy=take && c==1; double boards=heavy ? 2 : 0;
        if(take) { x.machine=true; x.value+=heavy ? 170 : 210; if(!heavy) pockets--; }
        int fit=cart ? (int)Math.Min(n,room-boards) : heavy || n>1 ? 0 : 1;
        if(cart ? n>fit : n>1) return null;
        foreach(var p in s.taken.OrderByDescending(p=>p.Mended ? p.Worth : N.Full(p.craft)*.7)) if(x.again.Count<fit) { x.again.Add(p); x.value+=p.Mended ? p.Worth*rate*.9 : p.box ? 300 : PieceWorth(p.craft); }
        fit-=x.again.Count;
        foreach(var k in s.pieces.Where(p=>p.Value>0).OrderByDescending(p=>PieceWorth(p.Key))) for(int i=0;i<k.Value && x.load.Count<fit;i++) { x.load.Add(k.Key); x.value+=PieceWorth(k.Key); }
        int got=x.load.Count+x.again.Count; if(got<n && n>1) return null;
        boards+=got;
        if(s.can && no!=Refusal.NoFuel) { pockets--; x.value+=PocketWorth("Canister"); }
        double go=s.road/(cart ? N.cart*who.cart : who.foot),t=got*who.load+(x.machine ? who.load : 0)+(s.can ? 4 : 0);
        if(s==bed) { x.value*=1-who.wake*.5; t+=20; }
        double back=cart ? Math.Max(N.cartOff,speed-N.cartPerBoard*boards)*who.cart : got>0 || x.machine && c==1 ? N.arms*.97 : who.foot;
        go+=s.road/back; t+=got*4+6;
        int shelf=Math.Min(pockets,s.things); if(shelf>0) { t+=shelf*5; x.value+=shelf*Math.Max(16*rate,1.4*PartWorth); pockets-=shelf; }
        foreach(var q in f.spots) if(pockets>0 && !q.done && (q.beside>>s.rank&1)!=0 && q.offRoad<18) { double v=Guess(q),sec=2*q.offRoad/who.foot+6; if(v/sec>2) { x.spots.Add(q); x.value+=v*who.find; t+=sec; pockets-=q.kind=="Fuel" ? 1 : 1; } }
        x.seconds=t*who.plan+go*(1+(who.plan-1)*.3); x.text=$"{s.kind} (rank {s.rank}, {s.road:0} m) {got} pieces{(x.machine ? " and the machine" : "")}";
        return x.value>0 ? x : null;
    }
    Trip Box()
    {
        double t=f.den.road/(N.cart*who.cart)+who.load*2+f.den.road/((N.cart-3*N.cartPerBoard)*who.cart)+25;
        return new Trip {to=f.den,box=true,value=(N.boxRaw>=0 ? machine[1] ? N.strongbox*.8 : no==Refusal.NoMending ? N.boxRaw : N.strongbox*.4 : N.strongbox)*rate*(1-who.wake)*(day<3 ? .8 : 1),seconds=t*who.plan,text=$"Den ({f.den.road:0} m), strongbox"};
    }
    double Guess(Spot q)
    {
        double part=PartWorth,stuff=Math.Max(15*rate,2*part),junk=Math.Max(18*rate,part),v=q.far<N.nearTo ? .5*stuff+.4*junk+4 : .4*stuff+.38*junk+12;
        return q.kind=="Fuel" ? PocketWorth("Canister")+.3*v : (1+N.two)*v;
    }
    // A round on foot through the small places, four pockets full.
    Trip Stroll()
    {
        Trip best=null; double most=0; double reach=no==Refusal.NearOnly ? 260 : 330;
        var open=f.spots.Where(q=>!q.done && q.far<reach).ToList();
        foreach(var first in open.OrderByDescending(q=>Guess(q)/(2*q.far*1.2/who.foot+8)).Take(6))
        {
            var x=new Trip {text="small places"}; double px=f.hx,pz=f.hz,t=6; int room=4; var q=first; var used=new HashSet<Spot>();
            while(q!=null && room>0)
            {
                double go=Math.Sqrt((q.x-px)*(q.x-px)+(q.z-pz)*(q.z-pz))*1.2/who.foot+5/who.find; t+=go; px=q.x; pz=q.z; used.Add(q); x.spots.Add(q); x.value+=Guess(q); room--;
                double back=q.far*1.2/who.foot,v=x.value/((t+back)*who.plan); 
                if(v>most && (t+back)*who.plan<left+5) { most=v; best=new Trip {text="small places",value=x.value,seconds=(t+back)*who.plan,spots=x.spots.ToList()}; }
                q=open.Where(o=>!used.Contains(o)).OrderByDescending(o=>Guess(o)/(Math.Sqrt((o.x-px)*(o.x-px)+(o.z-pz)*(o.z-pz))*1.2/who.foot+7+(o.far-Math.Sqrt((px-f.hx)*(px-f.hx)+(pz-f.hz)*(pz-f.hz)))/who.foot*.5)).FirstOrDefault();
            }
        }
        return best;
    }
    void Go(Trip x)
    {
        Pass(x.to==null ? "small places" : x.box ? "the den" : "hauling",x.seconds); b.trips.Add($"{x.text} {x.seconds:0} s, dusk in {left:0}");
        // Whoever robs him while he sleeps may wake him.
        if(x.to!=null && x.to==bed && rng.NextDouble()<who.wake) { Bitten("in his bed"); if(end!="" || rng.NextDouble()<.5) return; }
        if(left<-25 && rng.NextDouble()<who.biteRelic*.5) Bitten("late on the road");
        if(end!="") return;
        if(x.box) { f.den.box=false; if(N.boxRaw>=0) { var q=new Piece {craft=Craft.Metal,box=true}; home.Add(q); if(no==Refusal.NoMending && N.sale<2 && Room(q)) { sold+=Places(q); Sell(q); } } else Earn("strongbox",N.strongbox*rate); return; }
        if(x.to!=null)
        {
            foreach(var p in x.again) { x.to.taken.Remove(p); home.Add(p); }
            foreach(var c in x.load) { x.to.pieces[c]--; home.Add(new Piece {craft=c}); }
            if(x.machine) { x.to.machine=false; owned.Add(x.to.rank); }
            if(x.to.can && no!=Refusal.NoFuel) { x.to.can=false; cans++; }
            if(x.to.med) { x.to.med=false; meds++; }
            int shelf=Math.Min(x.to.things,4-x.spots.Count-(x.to.can ? 1 : 0)); for(int i=0;i<shelf;i++) { x.to.things--; Pocket(rng.Next(100)<60 ? Forest.Pick(rng,"Loot_ScrapMetal Loot_OldTools Loot_CopperCoil") : Forest.Pick(rng,"Loot_Boots Loot_Kettle Loot_Brandy Loot_Antlers Loot_Lamp Loot_Radio")); }
        }
        foreach(var q in x.spots) { q.done=true; foreach(string s in q.things) Pocket(s); }
        Bolt();
        if(no==Refusal.NoMending && N.sale<2) foreach(var p in home.OrderByDescending(p=>p.Worth).ToList()) if(N.sale<1 || Room(p)) { sold+=Places(p); Sell(p); }
    }
    readonly List<int> owned=new();
    void Bolt() { foreach(int m in owned.ToList()) if(Use((int)N.bolt)) { machine[m]=true; owned.Remove(m); Pass("bench",4); } }

    // --- the bench --------------------------------------------------------------------------------------------
    static double Work(Piece p)=>p.box ? N.boxWork : N.Work(p.craft);
    static double Gain(Piece p)=>p.box ? N.strongbox-N.boxRaw : N.Full(p.craft)-N.Raw(p.craft);
    Piece Next()
    {
        Piece best=null; double most=0;
        foreach(var p in home)
        {
            if(p.Mended || !Can(p.craft) || p.done==0 && parts<N.Need(p.craft)) continue;
            double v=Gain(p)/(Work(p)*(1-p.done)+6)+p.done*5; if(v>most) { most=v; best=p; }
        }
        return best;
    }
    void MendByDay(Piece p)
    {
        if(p.done==0) Use(N.Need(p.craft)); if(!line) { if(!Use(1)) { left=0; return; } line=true; }
        double s=3; Refuel(20);
        while(p.done<1 && p.cracks<2 && s<240) { double w=hands.Step(.05,out bool crack); s+=.05; if(crack) { p.cracks++; b.cracks++; } p.done+=w/Work(p); if(fuel<=0) { Refuel(20); if(fuel<=0) break; } Burn((N.burn+N.burnWork)*.05); }
        Pass("bench",s); mendingSeconds+=s; Finished(p); if(s<4) left=Math.Min(left,0);
    }
    void Finished(Piece p)
    {
        if(p.cracks>1) { home.Remove(p); parts+=2; }
        else if(p.Mended) { b.mended++; if(N.sale<=0 || N.sale==1 && !night && Room(p)) { sold+=Places(p); Sell(p); } }
    }
    void Refuel(double low) { while(cans>0 && no!=Refusal.NoFuel && (fuel<low || fuel<=N.tank-N.canFuel)) { cans--; fuel=Math.Min(N.tank,fuel+N.canFuel); } }
    void Supplies()
    {
        if(rng.NextDouble()<who.forget) { return; }
        Refuel(50);
        if(no!=Refusal.NoFuel && fuel+cans*N.canFuel<FuelNeed(day)-8 && cash>=CanPrice) { Spend("fuel",CanPrice); cans++; Refuel(50); }
        if(who.flare && no!=Refusal.NoDefence && flares==0 && day>1 && home.Count>0 && cash>Due(R.NextVisit(day+1))+N.flare*2) { Spend("flare",N.flare); flares++; }
    }

    // --- the night, in steps of a twentieth of a second ---------------------------------------------------------
    void Night()
    {
        night=true; surged=false; noPower=strike; strike=false; double L=N.Night(day),next=N.Sign(day),away=0,busy=0,dt=.05; bool fought=false; double mate=0; int extra2=0,acts=0,most=(int)N.Acts(day),relics=0,all=(N.fewRelics>0 ? day<3 ? 1 : 2 : R.Relics(day,1))+N.P-1,visits=0;
        bool pair=R.Wolves(day,Clause.None)>1; Piece now=null; hands.hot=0; Siege z=null; double atHome=N.asItIs>0 ? home.Sum(p=>p.Worth) : home.Sum(p=>p.box ? N.strongbox : N.Full(p.craft)*(1+p.polish/100)); b.atDusk=atHome;
        if(atHome<N.little) most=Math.Max(1,most-1); if(N.much>0 && atHome>N.much) most++; int planned=most;
        t=Math.Max(0,-left); // late on the road
        void End(bool won,string what) { z=null; next=N.spread>0 ? Math.Max(t+R.QuietAfter(day),acts<planned ? R.SignAt(acts,planned,(float)N.Sign(day),(float)L,rng.NextDouble()*2-1) : 0) : t+(day==6 ? N.quiet6 : N.quiet); if(won) b.actsWon++; if(what!=null) { b.took.Add(what); if(extra2<N.bold && !fought) { extra2++; most++; next=t+N.boldQuiet; } } }
        for(;t<L && end=="";t+=dt)
        {
            if(fuel<=0) Refuel(1);
            bool power=!noPower && fuel>0 && line;
            if(power && (!who.thrifty || z!=null || now!=null)) Burn(N.burn*dt);
            if(away>0) away-=dt; if(busy>0) busy-=dt;
            bool due=visits==0 && L-t<N.act+10 && L-t>25;
            if(z==null && (acts<most && t>=next && L-t>30 || due))
            {
                acts++; b.acts++; actNo++;
                if(away>0 && !due && rng.NextDouble()<N.follows)
                {   // It goes after whoever is outside.
                    double x=rng.NextDouble(); if(x<who.huntDead) { Died("hunted outside"); if(end!="") return; continue; } if(x<who.huntDead+who.huntBite) { Bitten("hunted outside"); if(end!="") return; }
                    if(!pair) { b.actsWon++; next=t+35+N.quiet; continue; }     // the second one has the cabin for itself
                }
                visits++; bool wire=power && gate;
                z=new Siege {torn=!wire,line=visits%2==0,here=no!=Refusal.NoDefence && away<=0 && rng.NextDouble()>who.forget*.5,pair=pair,at=N.touch1,eye=N.touch1,reach=who.reach}; fought=false; if(!wire) z.enter=N.touch1+3+(door ? N.door : 0); if(z.here) { busy=0; if(N.P==1) now=null; }
            }
            if(z!=null)
            {
                z.gone+=dt; double c=z.gone;
                if(!z.torn)
                {
                    if(c>=z.at)
                    {
                        if(z.touches<3) { z.touches++; Burn(N.touch); z.at=c+(z.touches<3 ? N.touchEvery : N.tearAfter); }
                        else { z.torn=true; gate=false; if(z.line) line=false; }
                    }
                    if(fuel<=0) z.torn=true;
                    if(!z.torn && z.here && c>=z.reach && c>=N.touch1 && c>=z.eye)
                    {   // The lamp: aim, hold, it shies away for a while.
                        if(z.aimed<0) z.aimed=c+who.aim+N.lampHold;
                        else if(c>=z.aimed)
                        {
                            z.aimed=-1; z.eye=c+2;
                            if(rng.NextDouble()<who.lamp)
                            {
                                z.held++; fought=true; z.eye=c+N.shy; z.at=c+N.touchEvery;
                                if(z.held>=N.lampEnds)
                                {
                                    if(!z.pair || rng.NextDouble()<who.notice) { End(true,null); busy=2; continue; }
                                    z.torn=true; gate=false; z.pair=false; z.quiet=true;     // the quiet one has come through meanwhile
                                }
                                else if(z.held==2) { z.gone=0; z.at=z.eye=N.touch1; z.touches=0; z.reach=who.reach*.6; continue; }   // round to the next gate
                            }
                        }
                    }
                    // The surge when the lamp is about to lose, and for the second wolf.
                    if(!z.torn && z.here && !surged && power && fuel>=N.surge && z.touches>=(z.pair ? 1 : 2) && !z.thought && c>z.reach+4) { z.thought=true; if(rng.NextDouble()<who.surge) { surged=true; fought=true; Burn(N.surge); busy=3; End(true,null); continue; } }
                }
                if(z.torn && (z.enter<0 || z.first))
                {
                    z.first=false; if(z.here && z.enter>0) { if(rng.NextDouble()<who.surge) { z.enter+=N.lean; fought=true; } }
                    if(flares>0 && z.here) { flares--; if(rng.NextDouble()<.6) { busy=4; End(true,null); continue; } }
                    if(z.here && !surged && !noPower && line && fuel>=N.surge && rng.NextDouble()<who.surge*.6) { surged=true; Burn(N.surge); busy=3; End(true,null); continue; }
                    if(z.enter<0) { bool lean=door && z.here && rng.NextDouble()<who.surge; fought|=lean; z.enter=z.gone+3+(door ? N.door+(lean ? N.lean : 0) : 0); }
                }
                if(z.torn && z.gone>=z.enter)
                {
                    door=false; double bite=away>0 ? 0 : no==Refusal.NoDefence ? N.atBench : who==Skill.Careless ? .35 : who==Skill.Average ? .15 : .04;
                    if(z.quiet && N.thief>0) bite=0; bool nobody=!fought;
                    var prey=home.OrderByDescending(p=>p.Worth).ThenByDescending(p=>N.Full(p.craft)).FirstOrDefault(); string what; if(away<=0) busy=N.inside;
                    if(rng.NextDouble()<bite) { what="a heart"; Bitten("in the cabin"); if(end!="") return; }
                    else if(prey!=null) { home.Remove(prey); if(prey==now) now=null; bed.taken.Add(prey); b.pieces++; what=(prey.Mended ? "mended " : "raw ")+(prey.box ? "box" : prey.craft.ToString()); }
                    else if(cans>0) { cans--; what="a can"; }
                    else { wrecked=true; what="the bench"; }
                    if(nobody && pair && N.thief>0 && home.OrderByDescending(p=>p.Worth).FirstOrDefault() is Piece other) { home.Remove(other); if(other==now) now=null; bed.taken.Add(other); b.pieces++; what+=" and one more"; }
                    if(nobody) for(int i=0;i<(N.P-1)*(int)N.mateTakes;i++) if(home.OrderByDescending(p=>p.Worth).FirstOrDefault() is Piece gone) { home.Remove(gone); if(gone==now) now=null; bed.taken.Add(gone); b.pieces++; }
                    if(nobody) for(int i=0;i<(N.P-1)*(int)N.mateCracks;i++) if(home.Where(p=>p.Mended).OrderByDescending(p=>p.Worth).FirstOrDefault() is Piece hurt) { hurt.cracks++; b.cracks++; if(hurt.cracks>1) { home.Remove(hurt); parts+=2; } }
                    End(false,what);
                }
            }
            if(end!="") continue;
            if(N.P>1 && mate>0 && (mate-=dt)<=0)
            {
                double x=rng.NextDouble()*2; if(x<who.deadRelic) Died("for a relic"); else if(x<who.deadRelic+who.biteRelic) Bitten("for a relic"); if(end!="") return; Earn("relics",N.relic*rate);
            }
            if(N.P>1 && who.relics && mate<=0 && relics<all && (N.P>2 || now==null && z==null) && t<L-70)
            {
                var (lo,hi)=R.RelicRing(day); double d=lo+rng.NextDouble()*(hi-lo); relics++; mate=(2*d*1.2/(who.foot*.93)+8)*who.plan; Add(b.seconds,"relics",mate); if(t+mate>L+5) mate=0;
            }
            if(busy>0 || away>0 || z!=null && z.here && N.P==1) continue;
            if(z==null && no!=Refusal.NoDefence)
            {
                if(!line && Use(1)) { line=true; busy=8*who.plan; continue; }
                if(!door && Use(1)) { door=true; busy=9*who.plan; continue; }
                if(!gate && Use(1)) { gate=true; busy=8*who.plan; continue; }
                if(wrecked && Use(3)) { wrecked=false; busy=20*who.plan; continue; }
            }
            if(bleeding && meds>0) { meds--; bleeding=false; hearts=Math.Min(3*N.P,hearts+1); busy=4; continue; }
            power=!noPower && fuel>0 && line;
            if(now==null && power) { now=Next(); if(now!=null) { if(now.done==0) Use(N.Need(now.craft)); busy=3+who.react*.5; continue; } }
            if(now!=null && power)
            {
                double w=hands.Step(dt,out bool crack); if(hands.Hot && z==null) next-=dt; Burn(N.burnWork*dt); now.done+=w/Work(now); mendingSeconds+=dt; Add(b.seconds,"bench at night",dt);
                if(crack) { now.cracks++; b.cracks++; }
                if(now.Mended || now.cracks>1) { Finished(now); now=null; }
                continue;
            }
            // Relics, between two visits.
            if(N.P==1 && who.relics && relics<all && z==null && hearts>1 && !bleeding && t<L-60)
            {
                var (lo,hi)=R.RelicRing(day); double d=lo+rng.NextDouble()*(hi-lo),s=(2*d*1.2/(who.foot*.93)+8)*who.plan; if(no==Refusal.NearOnly && d>260) { relics++; continue; }
                if(t+s>L+5) { relics=all; continue; }
                relics++; away=s; Add(b.seconds,"relics",s); double x=rng.NextDouble();   // the visits that come meanwhile are reckoned above
                if(x<who.deadRelic*.4) { Died("for a relic"); if(end!="") return; }
                else { if(x<(who.deadRelic+who.biteRelic)*.4) Bitten("for a relic"); if(end!="") return; Earn("relics",N.relic*rate); }
                continue;
            }
            // Time left: polish what is sold tomorrow. Only the hot seconds count.
            var shine=who.polishes && power && N.sale>0 && no!=Refusal.NoMending && fuel+cans*N.canFuel>30 ? home.Where(p=>p.Mended && !p.box && p.polish<N.polish && Can(p.craft)).OrderByDescending(p=>p.Worth).FirstOrDefault() : null;
            if(shine!=null) { hands.Step(dt,out bool crack); if(hands.Hot) { if(z==null) next-=dt; shine.polish=Math.Min(N.polish,shine.polish+dt); } if(crack) { shine.cracks++; b.cracks++; if(shine.cracks>1) { home.Remove(shine); parts+=2; } } Burn((N.burn+N.burnWork)*dt); Add(b.seconds,"polishing",dt); continue; }
            busy=.5;
        }
        noPower=false; left=0;
    }
    sealed class Siege { public double gone,reach,at,eye,aimed=-1,enter=-1; public int touches,held; public bool torn,line,here,pair,thought,quiet,first=true; }
    bool noPower;
    void Bitten(string where)
    {
        b.wounds++; hearts--; bleeding=true; if(hearts<=0) Died(where);
    }
    // Alone: the rangers bring him back half a day later. What is at home stays there, the wolf has its way until then.
    void Died(string where)
    {
        b.deaths++; if(rescues--<=0) { end="dead"; why=$"day {day}, {where}"; return; }
        extra+=N.deathCost; hearts=1; bleeding=false; b.took.Add("a life "+where);
        if(night)
        {
            var prey=home.OrderByDescending(p=>p.Worth).FirstOrDefault(); if(prey!=null) { home.Remove(prey); bed.taken.Add(prey); }
            Burn(N.burn*(N.Night(day)-t)); lateWake=true; t=1e9;
        }
        else left=Math.Min(left,0);
    }
    bool lateWake;
}

static class Program
{
    public static bool conditions=true;
    static string F(double v,string f="0")=>double.IsNaN(v) ? "-" : v.ToString(f,CultureInfo.InvariantCulture);
    static int Main(string[] args)
    {
        string chart=args[0],outDir=args[1]; int per=10,tries=60; string label=null; var brief=new StringBuilder(); bool books=false; var who=new List<(Skill s,Refusal r)>(); var said=new List<string>();
        for(int i=2;i<args.Length;i++)
        {
            if(args[i]=="--runs") per=int.Parse(args[++i]);
            else if(args[i]=="--brief") label=args[++i];
            else if(args[i]=="--tries") tries=int.Parse(args[++i]);
            else if(args[i]=="--calm") conditions=false;
            else if(args[i]=="--books") books=true;
            else if(args[i]=="--set") { foreach(var p in args[++i].Split(',')) { var q=p.Split('='); if(q.Length!=2 || !N.Set(q[0],double.Parse(q[1],CultureInfo.InvariantCulture))) { Console.WriteLine("unknown number "+p); return 2; } said.Add(p); } }
            else { Console.WriteLine("unknown word "+args[i]); return 2; }
        }
        { var a=Skill.Average; a.lamp+=N.sureLamp; a.surge+=N.sureLamp; a.idle-=N.sureIdle; a.release+=N.sureHands; a.huntBite-=N.sureLamp*.7; a.biteRelic-=N.sureLamp*.5; a.foot+=N.sureIdle*.02; }
        var forests=Forest.Read(chart);
        var skills=new[]{Skill.Strong,Skill.Average,Skill.Careless};
        foreach(var s in skills) who.Add((s,Refusal.None));
        foreach(var s in skills.Take(2)) foreach(Refusal r in Enum.GetValues(typeof(Refusal))) if(r!=Refusal.None) who.Add((s,r));
        var o=new StringBuilder(); void Say(string s="") { o.Append(s).Append('\n'); if(label==null) Console.WriteLine(s); }
        Say($"{forests.Count} forests, {per} campaigns in each, alone, first campaign, debt ${N.Whole}, {N.P} player{(N.P>1 ? "s" : "")}{(conditions ? ", the forest's own condition" : ", no conditions")}{(said.Count>0 ? "; changed: "+string.Join(" ",said) : "")}");
        Say("roads m, rank 1 to 4: "+string.Join(" | ",Enumerable.Range(1,4).Select(k=> { var d=forests.Select(f=>f.sites.First(s=>s.rank==k).road).ToList(); return $"{F(d.Average())} ({F(d.Min())}..{F(d.Max())})"; }))+$" | den {F(forests.Average(f=>f.den.road))}");
        Say(); Say("player                 wins  $ at dusk 1 (max)   total earned by dawn 2     3     4     5     6     7   debt could be paid: day (first, share)   deaths wounds mended cracks pieces lost    fuel   value at home at dusk 2..6");
        var json=new StringBuilder("{\"debt\":"+F(N.debt)+",\"set\":\""+string.Join(" ",said)+"\",\"rows\":[");
        bool first=true; var why=new StringBuilder(); var bookText=new StringBuilder();
        foreach(var (s,r) in who)
        {
            var runs=new List<Run>(); foreach(var f in forests) for(int k=0;k<per;k++) { var x=new Run(f,s,r,f.code*31+k*7919); x.Play(); runs.Add(x); }
            // Money made by a dawn, whatever has been paid of it since: cash and paid together. Whoever is out counts as nothing.
            double At(int d)=>runs.Average(x=>double.IsNaN(x.dawnCash[d]) ? x.end=="won" ? N.Whole : 0 : x.dawnCash[d]+x.dawnPaid[d]);
            var clear=runs.Where(x=>x.clearAt>0).Select(x=>x.clearAt).ToList(); double wins=runs.Count(x=>x.end=="won")/(double)runs.Count;
            string name=s.name+(r==Refusal.None ? "" : r switch {Refusal.NoFuel=>", no fuel",Refusal.NoCart=>", no cart",Refusal.NoDefence=>", no defence",Refusal.NoMending=>", no mending",_=>", only near"});
            string When(double c)=>$"{Math.Floor(c)}{(c%1<.5 ? " day" : " night")}";
            double lostToWolf=runs.Average(x=>x.book.Sum(b=>b.took.Count));
            Say($"{name,-22}{wins*100,4:0}%  {F(runs.Average(x=>x.book[0].cashAtDusk)),6} ({F(runs.Max(x=>x.book[0].cashAtDusk)),4})             {F(At(2)),5} {F(At(3)),5} {F(At(4)),5} {F(At(5)),5} {F(At(6)),5} {F(At(7)),5}   "+
                $"{(clear.Count==0 ? "never" : F(clear.Average(),"0.0")+" ("+When(clear.Min())+", "+F(clear.Count*100.0/runs.Count)+"%)"),-34}{F(runs.Average(x=>x.book.Sum(b=>b.deaths)),"0.0"),6}{F(runs.Average(x=>x.book.Sum(b=>b.wounds)),"0.0"),7}{F(runs.Average(x=>x.book.Sum(b=>b.mended)),"0.0"),7}{F(runs.Average(x=>x.book.Sum(b=>b.cracks)),"0.0"),7}{F(runs.Average(x=>x.book.Sum(b=>b.pieces)),"0.0"),10}{F(runs.Average(x=>x.book.Sum(b=>b.fuelBurnt))),10}   {string.Join(" ",Enumerable.Range(2,5).Select(d=> { var l=runs.Where(x=>x.lastDay>=d).ToList(); return l.Count==0 ? "-" : F(l.Average(x=>x.book[d-1].atDusk)); }))}");
            if(r==Refusal.None) { clear.Sort(); brief.Append($"{s.name} {wins*100:0}% clear {(clear.Count<runs.Count/2 ? "-" : F(clear[runs.Count/2-1],"0.0"))} early<5 {runs.Count(x=>x.clearAt>0 && x.clearAt<5)*100/runs.Count}% <6 {runs.Count(x=>x.clearAt>0 && x.clearAt<6)*100/runs.Count}% lost/n {F(runs.Average(x=>x.book.Where(b=>b.day is >1 and <7).Sum(b=>b.pieces))/5,"0.0")} earned {F(runs.Average(x=>x.earned))} | "); }
            else if(s==Skill.Strong) brief.Append($"{r} {wins*100:0} ");
            why.Append($"{name}: "+string.Join(", ",runs.Where(x=>x.end!="won").GroupBy(x=>x.end=="dead" ? "dead for good" : x.why).OrderByDescending(g=>g.Count()).Select(g=>$"{g.Count()*100.0/runs.Count:0}% {g.Key}"))+"\n");
            json.Append(first ? "" : ",").Append($"\n{{\"player\":\"{name}\",\"wins\":{F(wins,"0.000")},\"dusk1\":{F(runs.Average(x=>x.book[0].cashAtDusk))},\"dusk1_max\":{F(runs.Max(x=>x.book[0].cashAtDusk))},\"made_by_dawn\":[{string.Join(",",Enumerable.Range(2,6).Select(d=>F(At(d))))}],\"clear\":[{string.Join(",",clear.Select(c=>F(c,"0.00")))}],\"days\":["); first=false;
            // The book of a day: means over all who lived to see it.
            for(int d=1;d<7;d++)
            {
                var bs=runs.SelectMany(x=>x.book.Where(b=>b.day==d && x.lastDay>=d && b.seconds.Count>0)).ToList(); if(bs.Count==0) continue;
                string Sum(Func<DayBook,Dictionary<string,double>> of,string q,Func<string,string,string> put)=>string.Join(q,bs.SelectMany(b=>of(b)).GroupBy(p=>p.Key).Select(g=>(g.Key,v:g.Sum(p=>p.Value)/bs.Count)).Where(p=>Math.Abs(p.v)>=.5).OrderByDescending(p=>p.v).Select(p=>put(p.Key,F(p.v))));
                json.Append(d>1 ? "," : "").Append($"\n {{\"day\":{d},\"played\":{bs.Count},\"dollars\":{{{Sum(b=>b.dollars,",",(k,v)=>$"\"{k}\":{v}")}}},\"seconds\":{{{Sum(b=>b.seconds,",",(k,v)=>$"\"{k}\":{v}")}}},\"fuel\":{F(bs.Average(b=>b.fuelBurnt))},\"parts_used\":{F(bs.Average(b=>b.partsUsed),"0.0")},\"acts\":{F(bs.Average(b=>b.acts),"0.0")},\"won\":{F(bs.Average(b=>b.actsWon),"0.0")},\"wounds\":{F(bs.Average(b=>b.wounds),"0.00")},\"deaths\":{F(bs.Average(b=>b.deaths),"0.00")}}}");
                if(r==Refusal.None || books) bookText.Append($"{name}, day {d}: $ {Sum(b=>b.dollars,", ",(k,v)=>k+" "+v)}; s {Sum(b=>b.seconds,", ",(k,v)=>k+" "+v)}; fuel {F(bs.Average(b=>b.fuelBurnt))}, left: parts {F(bs.Average(b=>b.parts),"0.0")} cans {F(bs.Average(b=>b.cans),"0.0")}; acts {F(bs.Average(b=>b.acts),"0.0")}, beaten {F(bs.Average(b=>b.actsWon),"0.0")}, wolf took {string.Join(", ",bs.SelectMany(b=>b.took).GroupBy(k=>k).OrderByDescending(g=>g.Count()).Select(g=>$"{g.Key} {g.Count()/(double)bs.Count:0.00}"))}\n");
            }
            json.Append("]}");
            if(r==Refusal.None) { var x=runs[0]; bookText.Append($"one campaign, forest {x.f.code}: {x.end} {x.why}\n"); foreach(var b in x.book) bookText.Append($"  day {b.day}: {string.Join("; ",b.trips)} | took {string.Join(", ",b.took)} | cash {F(b.cash)}\n"); }
        }
        // The upper limit: the best of many plans in every forest.
        if(tries>0)
        {
            var firstDay=new List<double>(); var dusk=new List<double>(); var dawn=new List<double>();
            foreach(var f in forests)
            {
                double early=99,rich=0,four=0;
                for(int k=0;k<tries;k++) { var x=new Run(f,Skill.Best,Refusal.None,f.code*17+k*104729); x.Play(); if(x.clearAt>0) early=Math.Min(early,x.clearAt); rich=Math.Max(rich,x.book[0].cashAtDusk); if(!double.IsNaN(x.dawnCash[4])) four=Math.Max(four,x.dawnCash[4]+x.dawnPaid[4]); }
                firstDay.Add(early); dusk.Add(rich); dawn.Add(four);
            }
            firstDay.Sort();
            brief.Append($"| limit {F(firstDay[0],"0.0")} {F(firstDay[firstDay.Count/2],"0.0")} dusk1 {F(dusk.Max())}");
            Say($"upper limit, best of {tries} plans per forest: debt payable first {F(firstDay[0],"0.00")}, middle {F(firstDay[firstDay.Count/2],"0.00")}, last {F(firstDay[^1],"0.00")} (x.5 = dusk of day x); cash at dusk 1 {F(dusk.Average())} (most {F(dusk.Max())}); earned by dawn 4 {F(dawn.Average())} (most {F(dawn.Max())})");
        }
        {
            var deals=forests.SelectMany(f=>Enumerable.Range(0,20).Select(k=>f.Deal(new Random(k*31+f.code)))).ToList(); double Small(Forest f,double far)=>f.spots.Where(q=>q.far<far).Sum(q=>q.things.Sum(x=>(double)R.Raw(x)));
            var near=deals.Select(f=>Small(f,180)).OrderBy(v=>v).ToList(); var full=deals.Select(f=>Small(f,1e9)).ToList();
            Say($"small places, sold: within 180 m {F(near.Average())} (most {F(near[^1])}, over 300 in {F(near.Count(v=>v>300)*100.0/near.Count)}%), whole forest {F(full.Average())}; fuel cans in them {F(deals.Average(f=>f.spots.Sum(q=>q.things.Count(x=>x=="Canister"))),"0.0")}");
            double Six(Forest f,Skill w,int rank) { double road=f.sites.First(x=>x.rank==rank).road; return (road/(N.cart*w.cart)+road/((N.cart-6*N.cartPerBoard)*w.cart))*(1+(w.plan-1)*.3)+(6*w.load+30)*w.plan+w.idle; }
            Say("six pieces by road, out and home, in how many forests: "+string.Join("; ",new[]{(3,3),(4,1),(4,2),(4,4)}.Select(q=>$"rank {q.Item1} within day {q.Item2} ({F(N.Day(q.Item2))} s): "+string.Join(", ",skills.Select(w=>$"{w.name} {forests.Count(f=>Six(f,w,q.Item1)<N.Day(q.Item2))}")))));
        }
        json.Append("]}\n"); Say(); Say("why they lost"); Say(why.ToString()); Say(bookText.ToString());
        Say("a pair of hands at the bench (one second of work = one second at normal speed), 4000 s each"); 
        foreach(var (n,s,hi,lo) in new[]{("strong",Skill.Strong,0.0,0.0),("average",Skill.Average,0,0),("careless",Skill.Careless,0,0),("good hand, only slow",Skill.Strong,30,10),("good hand, only normal",Skill.Strong,64,45),("good hand, only hot",Skill.Strong,94,80)})
        {
            var g=new Hands(s,new Random(5),hi,lo); double w=0; int c=0; for(int i=0;i<80000;i++) { w+=g.Step(.05,out bool k); if(k) c++; }
            Say($"  {n,-24} speed {F(w/4000,"0.00")}, hot {F(g.hot/40)}% of the time, a crack every {(c==0 ? "never" : F(w/c)+" s of work, = "+F(30*c/w,"0.00")+" for an electric piece")}");
        }
        if(label!=null) { Console.WriteLine($"{label,-26} {brief}"); return 0; }
        File.WriteAllText(Path.Combine(outDir,"model.json"),json.ToString()); File.WriteAllText(Path.Combine(outDir,"model.txt"),o.ToString()); return 0;
    }
}
