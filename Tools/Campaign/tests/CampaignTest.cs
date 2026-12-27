// Console check of the saved game and of the debt: the real WorldRecipe.cs, CampaignRules.cs and CampaignState.Debt.cs run here,
// the engine is replaced by the few types they touch. Run through rules.py, it needs no editor and no licence.
// The parts marked REAL are cut out of the project by that script, so the order of an enum is always the one of the game.
using System; using System.Collections; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Reflection; using System.Text;
using UnityEngine; using DebtHunt.World;

namespace UnityEngine
{
    public struct Vector3 { public float x,y,z; public Vector3(float a,float b,float c) { x=a; y=b; z=c; } public static Vector3 zero=>default; public static Vector3 up=>new(0,1,0);
        public static Vector3 operator+(Vector3 a,Vector3 b)=>new(a.x+b.x,a.y+b.y,a.z+b.z); }
    public struct Vector4 { public float x,y,z,w; public Vector4(float a,float b,float c,float d) { x=a; y=b; z=c; w=d; } }
    public static class Mathf
    {
        public static bool Approximately(float a,float b)=>Math.Abs(b-a)<Math.Max(1E-06f*Math.Max(Math.Abs(a),Math.Abs(b)),float.Epsilon*8);
        public static int Min(int a,int b)=>Math.Min(a,b); public static int Max(int a,int b)=>Math.Max(a,b);
        public static float Max(float a,float b)=>Math.Max(a,b); public static float Floor(float a)=>(float)Math.Floor(a); public static int Clamp(int v,int a,int b)=>Math.Clamp(v,a,b);
    }
    public static class Debug { public static void LogWarning(string s) { } }
    public static class Application { public static string persistentDataPath; }
    public sealed class Place { public Vector3 position; }
    public sealed class GameObject { public PlayerInventory pockets=new(); public T GetComponent<T>() where T:class => pockets as T; }

    // The habits of the engine: public fields only, a missing field keeps what the constructor gave it, null becomes "" or an empty list or a fresh object.
    public static class JsonUtility
    {
        static IEnumerable<FieldInfo> Fields(Type t)=>t.GetFields(BindingFlags.Public|BindingFlags.Instance).Where(f=>!f.IsInitOnly && !f.IsNotSerialized);
        public static string ToJson(object o) { var b=new StringBuilder(); Put(b,o,o.GetType()); return b.ToString(); }
        static void Put(StringBuilder b,object v,Type t)
        {
            if(t==typeof(string)) { b.Append('"'); foreach(char c in (string)v ?? "") { if(c=='"' || c=='\\') b.Append('\\').Append(c); else if(c<' ') b.Append("\\u").Append(((int)c).ToString("x4")); else b.Append(c); } b.Append('"'); }
            else if(t==typeof(bool)) b.Append((bool)v ? "true" : "false");
            else if(t.IsEnum) b.Append(Convert.ToInt32(v));
            else if(t==typeof(float)) b.Append(((double)(float)v).ToString("R",CultureInfo.InvariantCulture));
            else if(t.IsPrimitive) b.Append(Convert.ToString(v,CultureInfo.InvariantCulture));
            else if(typeof(IList).IsAssignableFrom(t))
            {
                var kind=t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0]; b.Append('['); bool first=true;
                foreach(var x in (IList)v ?? Array.Empty<object>()) { if(!first) b.Append(','); first=false; Put(b,x,kind); }
                b.Append(']');
            }
            else
            {
                v??=Activator.CreateInstance(t); b.Append('{'); bool first=true;
                foreach(var f in Fields(t)) { if(!first) b.Append(','); first=false; b.Append('"').Append(f.Name).Append("\":"); Put(b,f.GetValue(v),f.FieldType); }
                b.Append('}');
            }
        }
        public static T FromJson<T>(string s)
        {
            if(string.IsNullOrWhiteSpace(s)) return default;
            int i=0; var tree=Read(s,ref i); Space(s,ref i);
            if(i<s.Length || tree is not Dictionary<string,object>) throw new ArgumentException("JSON parse error: Invalid value.");
            return (T)Make(tree,typeof(T),null);
        }
        static void Space(string s,ref int i) { while(i<s.Length && char.IsWhiteSpace(s[i])) i++; }
        static object Read(string s,ref int i)
        {
            Space(s,ref i); if(i>=s.Length) throw new ArgumentException("JSON parse error: The document is empty.");
            char c=s[i];
            if(c=='{')
            {
                var d=new Dictionary<string,object>(); i++; Space(s,ref i); if(s[i]=='}') { i++; return d; }
                while(true)
                {
                    var k=(string)Read(s,ref i); Space(s,ref i); if(i>=s.Length || s[i++]!=':') throw new ArgumentException("JSON parse error: Missing a colon.");
                    d[k]=Read(s,ref i); Space(s,ref i); if(i>=s.Length) throw new ArgumentException("JSON parse error: Missing a comma or '}'.");
                    if(s[i]=='}') { i++; return d; }
                    if(s[i++]!=',') throw new ArgumentException("JSON parse error: Missing a comma or '}'.");
                }
            }
            if(c=='[')
            {
                var l=new List<object>(); i++; Space(s,ref i); if(s[i]==']') { i++; return l; }
                while(true)
                {
                    l.Add(Read(s,ref i)); Space(s,ref i); if(i>=s.Length) throw new ArgumentException("JSON parse error: Missing a comma or ']'.");
                    if(s[i]==']') { i++; return l; }
                    if(s[i++]!=',') throw new ArgumentException("JSON parse error: Missing a comma or ']'.");
                }
            }
            if(c=='"')
            {
                var b=new StringBuilder(); i++;
                while(true)
                {
                    if(i>=s.Length) throw new ArgumentException("JSON parse error: Missing a closing quotation mark.");
                    if(s[i]=='"') { i++; return b.ToString(); }
                    if(s[i]!='\\') { b.Append(s[i++]); continue; }
                    char e=s[i+1]; i+=2;
                    if(e=='u') { b.Append((char)int.Parse(s.Substring(i,4),NumberStyles.HexNumber)); i+=4; } else b.Append(e switch {'n'=>'\n','r'=>'\r','t'=>'\t',_=>e});
                }
            }
            int from=i; while(i<s.Length && "+-.0123456789eEtrufalsn".IndexOf(s[i])>=0) i++;
            string w=s.Substring(from,i-from);
            return w switch {"true"=>true,"false"=>false,"null"=>null,_=>double.TryParse(w,NumberStyles.Float,CultureInfo.InvariantCulture,out double n) ? n : throw new ArgumentException("JSON parse error: Invalid value.")};
        }
        static object Make(object v,Type t,object old)
        {
            if(t==typeof(string)) return v as string ?? "";
            if(t==typeof(bool)) return v is bool b ? b : v is double d && d!=0;
            if(t.IsEnum) return Enum.ToObject(t,(int)Convert.ToDouble(v ?? 0.0));
            if(t.IsPrimitive) return Convert.ChangeType(v is double or bool ? v : 0.0,t,CultureInfo.InvariantCulture);
            if(typeof(IList).IsAssignableFrom(t))
            {
                var kind=t.IsArray ? t.GetElementType() : t.GetGenericArguments()[0]; var all=(v as List<object> ?? new()).Select(x=>Make(x,kind,null)).ToArray();
                if(t.IsArray) { var a=Array.CreateInstance(kind,all.Length); for(int i=0;i<all.Length;i++) a.SetValue(all[i],i); return a; }
                var l=(IList)Activator.CreateInstance(t); foreach(var x in all) l.Add(x); return l;
            }
            var o=old ?? Activator.CreateInstance(t);
            if(v is Dictionary<string,object> known) foreach(var f in Fields(t)) if(known.TryGetValue(f.Name,out var x)) f.SetValue(o,Make(x,f.FieldType,f.GetValue(o)));
            return o;
        }
    }
}
namespace Mirror { public sealed class SyncVarAttribute : Attribute { public string hook; } }
namespace DebtHunt.Art { }

public class PlayerInventory { public string held; public string SelectedItem=>held; public int SelectedSlotIndex; public void ServerConsume(int slot) { held=null; } }

// Only the money of the real one. It says no where the real one says no.
public class GameManager
{
    /*REAL RunState*/
    public int CurrentMoney,TargetDebt; public bool IsDebtPaid; public RunState CurrentRunState;
    public bool SpendMoney(int n) { if(n<=0) return true; if(CurrentMoney<n) return false; CurrentMoney-=n; return true; }
    public void AddMoney(int n) { if(n>0) CurrentMoney+=n; }
    internal void SetDebt(int n) => TargetDebt=Math.Max(1,n);
    internal void Ask(bool open) => CurrentRunState=open ? RunState.DebtPaidDecision : RunState.Playing;
    internal void SettleDebt() { if(IsDebtPaid) return; IsDebtPaid=true; CurrentRunState=RunState.DebtPaidDecision; }
}

namespace DebtHunt.World
{
    public class WorldGrid { public enum Site { Base } public WorldRecipe recipe=new(); public int seed=8651,size=1000,chunkSize=250,resolution=257; public bool roads=true; public float relief=1; public static implicit operator bool(WorldGrid g)=>g!=null; }
    public sealed class Clock { public int CurrentDay=1; public bool IsNight,IsPaused; public void SetPaused(bool p) => IsPaused=p; }
    public sealed class Hunt { public bool Ready=true; public void Calm() { } public void Players(int n) { } }
    public sealed class Scenery { public Vector3 TruckStop; public float DriveTime=9,WalkTime=4; }
    public sealed class Yard { public Place transform=new(); }

    // The other parts of the class, as far as the debt reaches into them.
    public sealed partial class CampaignState
    {
        /*REAL Deeds*/
        internal WorldCampaign data; internal GameManager game=new(); internal Clock clock=new(); internal WorldCondition World; internal Clause Signed => (Clause)data.clauses; void Happens(Tale t,GameObject a=null,string what="",int worth=0,string whom="") { }
        readonly Hunt hunt=new(); readonly Scenery scenery=new(); internal Yard Home=new(); bool dirty; internal bool ownsCampaign=true;
        internal static double Now; internal int saves,taken,hunts; internal readonly List<string> heard=new();
        void Sound(string clip,Vector3 at,float volume=1,float range=40) { }
        internal bool Meeting => false; void TickMeeting() { }
        void Say(string text,float seconds=7) => heard.Add(text); void Tell(GameObject a,string text,float seconds=4) => heard.Add(text);
        static bool Is(string item,string prefab) => item!=null && item.StartsWith(prefab);
        void Track(GameObject a,float noise=0,int gold=0,int bites=0,int deaths=0) { }
        void SetWisp(Vector3 at) { }
        void Then(string text) { if(text.Length>0) heard.Add(text); } class Table { internal bool Playing=true; } readonly Table session=new(); CampaignRules.Want Promised => CampaignRules.Want.None; int SlipBy => 0;
        void Soon(float delay,string text,float seconds=9) => heard.Add(text); void RestoreNight() { } static bool Hosts(GameObject a) => true;
        float Level(string id) => data.marks.Find(m=>m.id==id)?.value ?? 0; bool On(string id) => Level(id)>.5f;
        void SetLevel(string id,float v) { data.marks.RemoveAll(m=>m.id==id); data.marks.Add(new() {id=id,value=v}); }
        void TakeGenerator() => taken++;
        const string GaveKey="gave"; static string Word(string id) => ""; static string Things(string words) => "the television";
        internal int mendedHere; int TakeMended(int missing) { int g=mendedHere>=missing ? mendedHere : 0; if(g>0) mendedHere=0; sold+=g; return g; }
        void CountRescues() { }
        bool SlipKept() => false; string SlipBroken(bool lost,bool settled) => ""; void LaySlips(int visit) { } void SlipsVoid() { }
        internal int Fines;
        void LastHunt() { hunts++; game.CurrentRunState=GameManager.RunState.EndlessHunt; }
        void Recall(GameManager.RunState end) { }
        void Finish(GameManager.RunState end) { game.CurrentRunState=end; SaveNow(); }

        // --- what CampaignState.cs does around it, line for line -------------------------------------------------
        internal int dead,revived,yard,sold;
        int GoodsAtHome() { int g=yard; yard=0; sold+=CampaignRules.Pledged(g); return g; }
        internal void Raise()
        {
            int back=dead; dead=0; if(back==0) return;
            int cost=back*CampaignRules.ReviveCost;
            if(game.IsDebtPaid) { cost=Mathf.Min(cost,game.CurrentMoney); game.SpendMoney(cost); revived+=cost; return; }
            Fines+=cost; game.SetDebt(game.TargetDebt+cost);
        }
        internal void Dawn(int day) { clock.CurrentDay=day; clock.IsNight=false; Raise(); FixDebt(); DebtAtDawn(day); data.called=!CampaignRules.IsVisit(day); }
        internal void Dusk() { clock.IsNight=true; if(CollectorHere) Settle(); }
        internal void SaveNow()
        {
            saves++;
            data.balance=game.CurrentMoney; data.debt=game.TargetDebt; data.paid=game.IsDebtPaid; data.state=game.CurrentRunState;
            data.day=clock.CurrentDay; data.night=clock.IsNight; data.paidIn=paidIn; data.strikes=strikes;
            data.waited=Collector==Call.Waiting ? Mathf.Max(.1f,CallTime) : 0;
        }
        internal static CampaignState Open(WorldCampaign d)
        {
            var s=new CampaignState {data=d,World=d.Condition};
            s.game.CurrentMoney=Math.Max(0,d.balance); s.game.TargetDebt=d.debt>0 ? d.debt : 1000; s.game.IsDebtPaid=d.paid; s.game.CurrentRunState=d.state;
            s.clock.CurrentDay=d.day; s.clock.IsNight=d.night;
            s.RestoreDebt();
            return s;
        }
        internal void Tick() => TickDebt();
        internal void Pay(GameObject a) => PayIn(a);
        internal void Hand(GameObject a) => PayCollector(a);
        internal void Found(int sum) => Earn(sum);
    }
}

static class CampaignTest
{
    static int failed,checks;
    static void Is(string what,object got,object want) => True(what,Equals(got,want),$"{got}, expected {want}");
    static void True(string what,bool ok,string detail="") { checks++; if(ok) return; if(++failed<40) Console.WriteLine($"FAIL {what}: {detail}"); }
    static string Throws(Action a) { try { a(); return null; } catch(Exception e) { return e.GetType().Name+": "+e.Message; } }

    static int Main(string[] a)
    {
        Application.persistentDataPath=a[0]; Directory.CreateDirectory(a[0]);
        Worlds(); Files(); Slots(); Friends(); Weeks(a.Length>1 ? int.Parse(a[1]) : 1500);
        Console.WriteLine(failed==0 ? $"campaign: all {checks} checks passed" : $"campaign: {failed} of {checks} FAILED");
        return failed>0 ? 1 : 0;
    }

    // --- worlds ---------------------------------------------------------------------------------------------------
    static void Worlds()
    {
        WorldCondition Of(int seed) => new WorldRecipe {seed=seed}.Stream(WorldRecipe.Domain.Condition) is int s ? CampaignRules.Condition(s) : default;
        int stream=new WorldRecipe {seed=8651}.Stream(WorldRecipe.Domain.Condition);
        Console.WriteLine($"8651: stream {stream}, condition {Of(8651)}");
        Is("8651 is a world without a condition",Of(8651),WorldCondition.Calm);
        if(Of(8651)!=WorldCondition.Calm) Console.WriteLine($"  the offset in CampaignRules.Condition that makes it so: {(7-((uint)stream>>3)%7)%7}");
        var count=new int[4]; const int n=70000; var rng=new Random(1);
        for(int i=0;i<n;i++) count[(int)Of(i%2==0 ? i/2 : rng.Next(int.MinValue,int.MaxValue))]++;
        for(int i=0;i<4;i++) True($"{(WorldCondition)i} is as likely as it should be",Math.Abs(count[i]*7.0/n/(i==0 ? 4 : 1)-1)<.05,$"{100.0*count[i]/n:0.0} %");
        // Neighbouring codes must not look alike, and the streams of one world must not follow one another.
        int same=0; for(int s=1;s<20000;s++) if(new WorldRecipe {seed=s}.Stream(WorldRecipe.Domain.Loot,1,2)%100==new WorldRecipe {seed=s+1}.Stream(WorldRecipe.Domain.Loot,1,2)%100) same++;
        True("neighbouring codes differ",same<320,same+" of 20000 alike");
    }

    // --- files ----------------------------------------------------------------------------------------------------
    static readonly string[] prefabs={"Loot_ScrapMetal","Loot_OldTools","Canister","Medkit","ForestMushroom"};
    static string Thing(Random r) => prefabs[r.Next(prefabs.Length)];
    static float F(Random r) => (float)((r.NextDouble()-.5)*Math.Pow(10,r.Next(-3,4)));
    static WorldCampaign Any(Random r)
    {
        int id=0; WorldCampaign.Item New(int slot) => new() {id=$"made/{++id}",prefab=Thing(r),position=new Vector3(F(r),F(r),F(r)),slot=slot,count=1+r.Next(5)};
        var d=WorldCampaign.Create(new WorldRecipe(),r.Next(int.MinValue,int.MaxValue));
        d.balance=r.Next(5000); d.debt=2300+r.Next(3000); d.day=1+r.Next(7); d.paidIn=r.Next(4000); d.strikes=r.Next(2); d.crew=1+r.Next(4); d.extra=r.Next(4)*150; d.made=r.Next(999);
        d.earned=r.Next(9000); d.deaths=r.Next(9); d.hits=r.Next(9); d.cured=r.Next(3); d.kills=r.Next(2); d.called=r.Next(2)==0; d.news=r.Next(2)==0 ? "" : "Day 3: \"double\" for\nscrap \\ coil"; d.fuel=F(r); d.waited=Math.Abs(F(r));
        d.cart=new Vector4(F(r),F(r),F(r),F(r)); d.paid=r.Next(2)==0; d.night=r.Next(2)==0; d.permanent=r.Next(9)==0; d.progress=(float)r.NextDouble(); d.state=(GameManager.RunState)r.Next(7);
        for(int i=r.Next(9);i>0;i--) d.marks.Add(new() {id="poi/1/door/"+i,value=F(r)});
        for(int i=r.Next(3);i>0;i--) d.running.Add(new() {id="poi/1/saw"+i,value=Math.Abs(F(r))});
        for(int i=r.Next(4);i>0;i--) d.open.Add("poi/2/crate/"+i);
        for(int i=r.Next(6);i>0;i--) d.dropped.Add(New(-1));
        for(int i=r.Next(6);i>0;i--) d.load.Add(new() {id="cart/"+d.made+"/"+i,prefab=Thing(r),count=1});
        for(int i=r.Next(4);i>0;i--)
        {
            var s=new WorldCampaign.Survivor {key=i==1 ? "owner" : Guid.NewGuid().ToString("N"),hearts=r.Next(3),selected=r.Next(4),bite=r.Next(4),light=r.Next(2)==0};
            for(int k=0;k<4;k++) if(r.Next(2)==0) s.items.Add(New(k));
            d.survivors.Add(s); d.deeds.Add(new() {key=s.key,name="Іван \"Wolf\" <"+i,noise=F(r),walked=F(r),gold=r.Next(900),bites=r.Next(4),deaths=r.Next(3)});
        }
        foreach(var x in d.dropped.Concat(d.load).Concat(d.survivors.SelectMany(s=>s.items))) d.Take(x.id);
        for(int i=r.Next(30);i>0;i--) d.Take("poi/3/loot/"+i);
        return d;
    }

    static void Files()
    {
        var r=new Random(7);
        for(int i=0;i<3000;i++)
        {
            var d=Any(r); string one=d.Save(),two=WorldCampaign.Load(one).Save();
            True("a saved game comes back as it was",one==two,Difference(one,two));
        }
        // A campaign of the old design is refused with a clear word, also when there is an older copy beside it, and it is not taken for a damaged one.
        var stale=Any(r); stale.edition=0; string word=Throws(()=>WorldCampaign.Load(stale.Save()));
        True("an old campaign is refused",word!=null && word.StartsWith("OldCampaignException: This campaign belongs to an older version."),word);
        // Files with nothing but the recipe in them.
        var bare=WorldCampaign.Load("{\"edition\":"+CampaignRules.Edition+",\"recipe\":{\"version\":2,\"seed\":5,\"size\":1000,\"chunk\":250,\"resolution\":257,\"relief\":1.0,\"roads\":true,\"biomes\":1.0,\"trees\":1.0,\"vegetation\":1.0,\"streaming\":350.0,\"lod\":1.0},\"collected\":[\"poi/1/loot/0\"]}");
        Is("an old file: day",bare.day,1); Is("an old file: fuel",bare.fuel,-1f); Is("an old file: crew",bare.crew,1); Is("an old file: state",bare.state,GameManager.RunState.Playing);
        True("an old file: lists",bare.marks!=null && bare.running!=null && bare.load!=null && bare.deeds!=null && bare.survivors!=null && bare.news=="");
        string good=Any(new Random(3)).Save();
        foreach(int cut in new[]{0,1,good.Length/3,good.Length-1}) True($"a file cut after {cut} letters is refused",Throws(()=>WorldCampaign.Load(good.Substring(0,cut)))!=null);
        True("a file of zeros is refused",Throws(()=>WorldCampaign.Load(new string('\0',500)))!=null);
        True("another generator is refused",Throws(()=>WorldCampaign.Load(good.Replace("\"recipe\":{\"version\":2","\"recipe\":{\"version\":3")))!=null);
        var twice=Any(new Random(4)); twice.dropped.Add(new() {id="x",prefab="Medkit",count=1}); twice.load.Add(new() {id="x",prefab="Medkit",count=1});
        True("one thing in two places is refused",Throws(()=>WorldCampaign.Load(twice.Save()))!=null);
        var pair=Any(new Random(5)); pair.survivors.Clear(); pair.survivors.Add(new() {key="a"}); pair.survivors.Add(new() {key="a"});
        True("one player twice is refused",Throws(()=>WorldCampaign.Load(pair.Save()))!=null);
        // Every load of a game with things on the cart leaves their numbers behind.
        var cart=Any(new Random(6)); cart.load.Clear(); int before=0;
        for(int i=0;i<50;i++) { cart.made++; cart.load.Clear(); for(int k=0;k<6;k++) cart.load.Add(new() {id=$"cart/{cart.made}/{k}",prefab="Loot_ScrapMetal",count=1}); if(i==0) before=cart.collected.Count; cart=WorldCampaign.Load(cart.Save()); }
        Console.WriteLine($"fifty loads with a full cart: the list of taken things grew from {before} to {cart.collected.Count}");
    }

    static string Difference(string a,string b) { int i=0; while(i<a.Length && i<b.Length && a[i]==b[i]) i++; int f=Math.Max(0,i-30); return a.Substring(f,Math.Min(60,a.Length-f))+" / "+b.Substring(f,Math.Min(60,b.Length-f)); }

    static void Slots()
    {
        var grid=new WorldGrid(); const int seed=4711; string path=WorldCampaign.PathFor(seed);
        foreach(var f in Directory.GetFiles(Application.persistentDataPath)) File.Delete(f);
        var d=WorldCampaign.Create(grid.recipe,seed);
        d.balance=1; WorldCampaign.Write(path,d.Save());
        d.balance=2; WorldCampaign.Write(path,d.Save());
        d.balance=3; WorldCampaign.Write(path,d.Save());
        Is("the newest file counts",WorldCampaign.ReadSlot(seed,grid).balance,3);
        Is("nothing half written stays",File.Exists(path+".tmp"),false);
        foreach(var bad in new[]{"","{","\0\0\0\0",d.Save().Substring(0,200)})
        {
            File.WriteAllText(path,bad);
            string issue=Throws(()=>Is($"after a crash the copy before it is read ({bad.Length} letters left)",WorldCampaign.ReadSlot(seed,grid).balance,2));
            True("a damaged file does not stop the game",issue==null,issue);
            True("and is kept",Directory.GetFiles(Application.persistentDataPath,"*"+WorldCampaign.DamagedTail+"*").Any(f=>File.ReadAllText(f)==bad));
        }
        int kept=Directory.GetFiles(Application.persistentDataPath,"*"+WorldCampaign.DamagedTail+"*").Length;
        WorldCampaign.ReadSlot(seed,grid); Is("the same damage is kept once",Directory.GetFiles(Application.persistentDataPath,"*"+WorldCampaign.DamagedTail+"*").Length,kept);
        // Held by somebody else: for a moment, and for longer than anybody waits.
        d.balance=7; File.WriteAllText(path+".bak",d.Save()); d.balance=8; File.WriteAllText(path,d.Save());
        System.Threading.Thread Hold(int ms)
        {
            var ready=new System.Threading.ManualResetEventSlim();
            var t=new System.Threading.Thread(()=> { using(new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) { ready.Set(); System.Threading.Thread.Sleep(ms); } });
            t.Start(); ready.Wait(); return t;
        }
        var hold=Hold(300); Is("held for a moment: the newest is read",WorldCampaign.ReadSlot(seed,grid).balance,8); hold.Join();
        hold=Hold(300); Is("the lobby does not wait",WorldCampaign.ReadSlot(seed,grid,true).balance,7); True("it is still held",hold.IsAlive); hold.Join();
        hold=Hold(1600); Is("held for long: the copy before it",WorldCampaign.ReadSlot(seed,grid).balance,7); hold.Join();
        Is("nobody calls that damaged",Directory.GetFiles(Application.persistentDataPath,"*"+WorldCampaign.DamagedTail+"*").Length,kept);
        d.balance=9; hold=Hold(300); WorldCampaign.Write(path,d.Save()); hold.Join(); Is("written as soon as it is free",WorldCampaign.ReadSlot(seed,grid).balance,9);
        d.balance=10; hold=Hold(300); True("without patience the writer is told",Throws(()=>WorldCampaign.Write(path,d.Save(),0))!=null); hold.Join(); Is("and the old one is whole",WorldCampaign.ReadSlot(seed,grid).balance,9);
        File.Delete(path+".tmp"); File.WriteAllText(path,"{");
        File.WriteAllText(path+".bak","{"); True("two damaged files are an error, not a new game",Throws(()=>WorldCampaign.ReadSlot(seed,grid))!=null);
        File.Delete(path+".bak"); True("a damaged file without a copy is an error",Throws(()=>WorldCampaign.ReadSlot(seed,grid))!=null);
        d.recipe.seed=1; File.WriteAllText(path,d.Save()); True("a file under the wrong name is refused",Throws(()=>WorldCampaign.ReadSlot(seed,grid))!=null);
        d.recipe.seed=seed; d.recipe.size=1500; File.WriteAllText(path,d.Save()); True("a world of another size is refused",Throws(()=>WorldCampaign.ReadSlot(seed,grid))!=null);
    }

    // --- friends who come later ---------------------------------------------------------------------------------------

    static void Friends()
    {
        for(int before=1;before<4;before++) for(int now=before+1;now<=4;now++)
        {
            int full=CampaignRules.Debt(now)-CampaignRules.Debt(before),last=int.MaxValue; string row="";
            for(int half=0;half<14;half++)
            {
                int more=CampaignRules.Joined(before,now,1+half/2,half%2==1); row+=" "+more;
                True($"from {before} to {now}, half day {half}: between nothing and the whole difference",more>=0 && more<=full,$"{more} of {full}");
                True($"from {before} to {now}, half day {half}: never more than earlier",more<=last,$"{more} after {last}"); last=more;
            }
            Is($"from {before} to {now} on the first morning",CampaignRules.Joined(before,now,1,false),full);
            Is($"from {before} to {now} on the last morning",CampaignRules.Joined(before,now,7,false),0);
            Console.WriteLine($"from {before} to {now} people, day and night from 1 to 7:{row}");
        }
        // Come, leave, come back: the campaign asks only once. Two who come one after the other owe about what two at once owe.
        for(int d=1;d<=6;d++) foreach(bool dark in new[]{false,true})
        {
            int steps=CampaignRules.Joined(1,2,d,dark)+CampaignRules.Joined(2,3,d,dark),both=CampaignRules.Joined(1,3,d,dark);
            True($"one after the other or both at once, day {d}",Math.Abs(steps-both)<=10,$"{steps} and {both}");
            var s=CampaignState.Open(WorldCampaign.Create(new WorldRecipe(),5)); s.Crew(1); s.clock.CurrentDay=d; s.clock.IsNight=dark;
            s.Crew(3); s.Crew(1); s.Crew(3); s.Crew(2); s.Dawn(Math.Min(7,d+1));
            Is($"come, leave, come back on day {d}{(dark ? " at night" : "")}",s.game.TargetDebt,CampaignRules.Debt(1)+both);
        }
    }

    // --- weeks ----------------------------------------------------------------------------------------------------

    // Random people with random luck. Half of the weeks are saved and loaded again and again, the other half is not: both must end the same way.
    static void Weeks(int n)
    {
        var ends=new Dictionary<string,int>(); int loads=0,saved_by_goods=0; double longest=0;
        for(int i=0;i<n;i++)
        {
            var plain=Week(i,false,ref loads,ref longest); var saved=Week(i,true,ref loads,ref longest);
            True($"week {i} ends the same with and without loading",plain==saved,plain+" / "+saved);
            if(plain.EndsWith("goods taken") && !plain.StartsWith("Defeated")) saved_by_goods++;
            string end=plain.Split(' ')[0]; ends[end]=ends.TryGetValue(end,out int c) ? c+1 : 1;
        }
        Console.WriteLine($"{n} weeks twice, {loads} times saved and loaded: {string.Join(", ",ends.OrderByDescending(e=>e.Value).Select(e=>$"{e.Key} {e.Value}"))}; the collector stayed {longest:0.0} s at most");
        foreach(var end in new[]{"Extracted","EndlessHunt","Defeated"}) True("some weeks end with "+end,ends.ContainsKey(end));
        Console.WriteLine($"{stays/2} of them stayed after paying and earned ${own/Math.Max(1,stays)} for themselves"); True("somebody stays",stays>0);
        Console.WriteLine($"{saved_by_goods} weeks were saved by goods in the yard"); True("some weeks are saved by goods",saved_by_goods>0);
    }

    static int stays; static long own;
    static readonly float[] day=Enumerable.Range(1,6).Select(CampaignRules.DayLength).ToArray(),night=Enumerable.Range(1,6).Select(d=>CampaignRules.NightLength(d)).ToArray();
    static string Week(int number,bool reload,ref int loads,ref double longest)
    {
        // Two streams: what happens must not depend on whether somebody saves.
        var luck=new Random(number); var habit=new Random(number*7+1);
        var actor=new GameObject(); CampaignState.Now=1000;
        var d=WorldCampaign.Create(new WorldRecipe(),luck.Next()); d.crew=1+luck.Next(4); int people=d.crew;
        var s=CampaignState.Open(d); s.Crew(people);
        int start=s.game.TargetDebt,earned=0,credit=0; double here=0; double wealth=luck.NextDouble()*3.4,thrift=luck.NextDouble(); string tag=$"week {number}";
        int gone=0,goods=0; bool over=false,stayed=false;                                    // what the dead have cost in earlier sittings
        Is(tag+": debt at the start",start,CampaignRules.Debt(people));
        void Sum(CampaignState c,int today,int half)
        {
            int paid=c.game.IsDebtPaid ? credit : c.PaidIn; checks+=2;
            if(earned+c.sold+goods!=c.game.CurrentMoney+paid+c.revived+gone) True($"{tag}: money on day {today}, half {half}",false,$"earned {earned}, box {c.game.CurrentMoney}, paid {paid}, revived {c.revived+gone}");
            if(c.game.CurrentMoney<0 || c.DueNow<0 || c.StillOwed<0 || c.PaidIn>c.game.TargetDebt) True(tag+": nothing below zero",false,$"{c.game.CurrentMoney} {c.DueNow} {c.PaidIn}/{c.game.TargetDebt}");
            if(!c.game.IsDebtPaid && c.game.TargetDebt<start) True(tag+": the debt never shrinks",false,$"{start} then {c.game.TargetDebt}");
        }
        void Watch(Action act)                          // what a payment took, also the one that closes the debt
        {
            int box=s.game.CurrentMoney,paid=s.PaidIn; bool was=s.game.IsDebtPaid; int rev=s.revived,had=s.sold; act();
            if(!was && s.game.IsDebtPaid) credit=paid+(box-s.game.CurrentMoney)-(s.revived-rev)+(s.sold-had);
        }
        for(int today=1;today<=CampaignRules.LastMorning && !over;today++)
        {
            for(int half=0;half<2 && !over;half++)
            {
                bool last=today==CampaignRules.LastMorning; if(last && half==1) { True(tag+": the last morning has an end",false,s.game.CurrentRunState.ToString()); break; }
                double length=last ? 400 : half==0 ? day[today-1] : night[today-1];
                if(half==1) Watch(()=>s.Dusk());
                for(double t=0;t<length && !over;t+=.5)
                {
                    CampaignState.Now+=.5; Watch(()=>s.Tick());
                    if(s.Collector==CampaignState.Call.Waiting) { here+=.5; longest=Math.Max(longest,here); } else if(s.Collector==CampaignState.Call.None) here=0;
                    // Always the same number of throws, so that both sittings of a week see the same luck.
                    double find=luck.NextDouble(),table=luck.NextDouble(),hand=luck.NextDouble(),bite=luck.NextDouble(); int worth=(1+luck.Next(8))*25,comes=luck.Next(4000);
                    if(s.game.CurrentRunState==GameManager.RunState.Playing)
                    {
                        if(find<.006*wealth) { s.Found(worth); earned+=worth; }
                        if(find>.9995) s.mendedHere+=worth*3; else if(find>.999) s.yard+=worth;                                 // left lying in the yard, sold only when he would take the house
                        if(table<.004*thrift)
                        {
                            int due=s.DueNow,had=s.PaidIn; Watch(()=>s.Pay(actor));
                            True(tag+": nobody pays more than is due",(s.game.IsDebtPaid ? credit : s.PaidIn)-had<=due || due==0 && today>=CampaignRules.AllFrom,$"{due} due, {s.PaidIn-had} paid");
                        }
                        if(s.Collector==CampaignState.Call.Waiting && s.game.CurrentRunState==GameManager.RunState.Playing && hand<.03*thrift)
                        {
                            Watch(()=>s.Hand(actor));
                        }
                        if(half==1 && bite<.0009) s.dead=Math.Min(people,s.dead+1);
                        if(comes<3 && people<4) s.Crew(++people);                  // somebody new, at any hour
                        if(comes==9) { s.Crew(Math.Max(1,people-1)); s.Crew(people); }   // out for a coffee
                    }
                    // Loading while he drives up lets him drive up again, a few seconds more. That is allowed and would only blur the comparison.
                    if(reload && habit.NextDouble()<.01 && s.Collector!=CampaignState.Call.Arriving)
                    {
                        // Out, a coffee, in again. The dead stay dead in the file.
                        s.SaveNow(); string text=s.data.Save(); var c=(s.PaidIn,s.Strikes,s.DueNow,s.game.TargetDebt,s.game.CurrentMoney,s.game.CurrentRunState,s.Collector==CampaignState.Call.Waiting); int dead=s.dead,yard=s.yard,fines=s.Fines,mended=s.mendedHere; gone+=s.revived; goods+=s.sold;
                        double waited=s.CallTime; CampaignState.Now+=habit.Next(5000);
                        s=CampaignState.Open(WorldCampaign.Load(text)); s.Crew(people); s.dead=dead; s.yard=yard; s.mendedHere=mended; s.Fines=fines; loads++;
                        var b=(s.PaidIn,s.Strikes,s.DueNow,s.game.TargetDebt,s.game.CurrentMoney,s.game.CurrentRunState,s.Collector==CampaignState.Call.Waiting);
                        True(tag+": the same after loading",b.Equals(c),$"day {today}, half {half}: {c} became {b}");
                        if(c.Item7) True(tag+": he does not wait longer because somebody loads",Math.Abs(s.CallTime-waited)<.2,$"{waited} became {s.CallTime}");
                    }
                    Sum(s,today,half);
                    if(s.game.CurrentRunState!=GameManager.RunState.Playing)
                    {
                        if(s.game.CurrentRunState==GameManager.RunState.DebtPaidDecision)
                        {
                            True(tag+": paid means paid",s.game.IsDebtPaid && s.StillOwed==0 && s.clock.IsPaused);
                            Watch(()=>s.Decide(number%2==0));
                            var want=number%2!=0 ? GameManager.RunState.Extracted : last ? GameManager.RunState.EndlessHunt : GameManager.RunState.Playing;
                            True(tag+": the decision counts",s.game.CurrentRunState==want,s.game.CurrentRunState.ToString());
                            if(want==GameManager.RunState.Playing) { stayed=true; True(tag+": the clock runs on",!s.clock.IsPaused); }
                        }
                        over=s.game.CurrentRunState!=GameManager.RunState.Playing;
                    }
                }
            }
            if(!over && today<CampaignRules.LastMorning) Watch(()=>s.Dawn(today+1));
        }
        True(tag+" ends",over);
        if(stayed) { stays++; own+=s.Own; }
        True(tag+": what is his own was earned",s.Own>=0 && (stayed || s.sold+goods>0 || s.Own==0) && s.Own<=earned+s.sold+goods,$"{s.Own} of {earned}");
        True(tag+": the buyer pays more only for payments in time",s.BuyerRate==1 || s.PaidIn>0,$"{s.BuyerRate}");
        if(!s.game.IsDebtPaid) True(tag+": nobody owes more than a full crew and its dead",s.game.TargetDebt<=CampaignRules.Debt(people)+20*CampaignRules.ReviveCost,$"{s.game.TargetDebt} for {people}");
        if(s.game.CurrentRunState==GameManager.RunState.Defeated) True(tag+": lost for a reason",s.Strikes>0 || s.clock.CurrentDay>=CampaignRules.LastMorning,$"day {s.clock.CurrentDay}, strikes {s.Strikes}");
        return $"{s.game.CurrentRunState} on day {s.clock.CurrentDay}{(s.clock.IsNight ? " at night" : "")}, paid {s.PaidIn} of {s.game.TargetDebt}, {s.game.CurrentMoney} in the box, strikes {s.Strikes}{(s.sold+goods>0 ? ", goods taken" : "")}";
    }
}
