using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace DebtHunt.World
{
    [Serializable]
    public sealed class WorldRecipe
    {
        public const int Version=2;
        public int version=Version;
        public int seed=8651, size=1000, chunk=250, resolution=257;
        public float relief=1;
        public bool roads=true;
        public float biomes=1,trees=1,vegetation=1,streaming=350,lod=1;

        // Shared by the editor, the save browser and LAN admission. Reject NaN as well as infinities.
        public string Problem(WorldGrid target=null)
        {
            static bool Range(float n,float min,float max) => n>=min && n<=max;
            if(version!=Version) return $"This world was made by generator {version}. Version {Version} is needed.";
            if(!roads) return "A campaign needs roads.";
            if(size<500 || size>2000 || chunk<100 || chunk>500 || size%chunk!=0 || size/chunk>8)
                return "The world must be 500 to 2000 m wide, a sector 100 to 500 m, with no more than 8 whole sectors on a side.";
            if(resolution!=129 && resolution!=257 && resolution!=513)
                return "The terrain resolution must be 129, 257 or 513.";
            if(!Range(relief,.6f,1.15f) || !Range(biomes,.5f,1.5f) || !Range(trees,0,1.5f) ||
                !Range(vegetation,0,2) || !Range(streaming,150,600) || !Range(lod,.5f,1.5f))
                return "Terrain, plants or view distance are outside the limits of the generator.";
            if(target && (size!=target.size || chunk!=target.chunkSize || resolution!=target.resolution))
                return $"This campaign needs a map of {size} m, sectors of {chunk} m and a resolution of {resolution}. "+
                    $"The open one has {target.size} / {target.chunkSize} / {target.resolution}.";
            return null;
        }

        public bool Matches(WorldGrid g) => g.recipe!=null && g.recipe.version==version && g.recipe.biomes==biomes && g.size==size && g.chunkSize==chunk && g.seed==seed &&
            g.resolution==resolution && g.roads==roads && Approximately(g.relief,relief);
        public void Apply(WorldGrid g)
        {
            if(version!=Version) throw new InvalidOperationException("Unsupported world generator version");
            g.recipe=(WorldRecipe)MemberwiseClone();
            g.seed=seed; g.size=size; g.chunkSize=chunk; g.resolution=resolution;
            g.roads=roads; g.relief=relief;
        }

        public static int RandomSeed() => BitConverter.ToInt32(Guid.NewGuid().ToByteArray(),0);

        // Domain values are part of the versioned world format.
        public enum Domain { Terrain=1, Water=2, Biomes=3, Sites=4, Roads=5, Forest=6, Grass=7, Props=8, Loot=9, SoloSpawn=10, Condition=11, Forage=12, Notes=13, Prices=14, Hunt=15, Wisp=16, Work=17, Finds=18, Safe=19, Traps=20, Spots=21, Relics=22, Undergrowth=23, Nights=24, Faults=25, Hazards=26, Tales=40 }
        public int Stream(Domain domain,int x=0,int z=0,int cell=0)
        {
            unchecked
            {
                uint h=(uint)seed;
                Mix(ref h,(uint)version);
                Mix(ref h,(uint)domain);
                Mix(ref h,(uint)x);
                Mix(ref h,(uint)z);
                Mix(ref h,(uint)cell);
                return (int)(h&0x7fffffff);
            }
        }

        static void Mix(ref uint h,uint value)
        {
            unchecked
            {
                h=(h^value)*0x9e3779b1u;
                h=(h^(h>>16))*0x85ebca6bu;
                h^=h>>13;
            }
        }
    }

    // The file is whole, but its campaign was played by other rules.
    public sealed class OldCampaignException : InvalidOperationException
    {
        public OldCampaignException() : base("This campaign belongs to an older version. Start a new one.") { }
    }

    // Saved by the campaign owner, never by a streamed cell.
    [Serializable]
    public sealed class WorldCampaign
    {
        [Serializable] public class Item
        {
            public string id, prefab;
            public Vector3 position;
            public int slot, count, mended;
            public float turn; // only of heavy things
        }
        [Serializable] public class Survivor
        {
            public string key;
            public int hearts, selected, bite;
            public int fell, order;  // The half day in which he died, see CampaignState.Half, and who was first.
            public int stood;        // The half day in which he stood here.
            public Vector3 at;
            public float turn;
            public bool light;
            public bool backpack;    // he has bought the hiking backpack
            public List<Item> items=new();
        }
        [Serializable] public class Bag
        {
            public string key; // whose
            public Vector3 position;
            public float turn;
            public List<Item> items=new();
        }
        [Serializable] public class Happened // see CampaignState.Deeds.cs
        {
            public int tale,day,weight;
            public bool night;
            public string who="",what="",whom="";
        }
        [Serializable] public class Mark
        {
            public string id;
            public float value;
        }
        public int edition; // The design it was begun with, see CampaignRules.Edition. Older files have none.
        public int format=1, balance, debt, day=1;
        // Everything below may be missing in older saves. Field defaults then stand for a fresh campaign.
        public int paidIn, strikes, crew=1, extra, made, earned, deaths, hits, cured, kills;
        public int tier; // How often its owner had won before, plus one.
        // What its owner brought from earlier campaigns, see CampaignState.Clauses.cs. Older files have none of it.
        public int trust, clauses, birth;
        public string last="", post="";
        public List<Happened> story=new(); // for the card at the end
        public bool called;
        public string news="",bench=""; // bench: the piece on it, "prefab|mended"
        public string siege="",stolen="";  // The act of tonight, and what the wolf has in its bed until morning.
        public List<CampaignState.Deeds> deeds=new();
        public float fuel=-1, waited;
        public Vector4 cart;
        public List<Mark> marks=new(), running=new();
        public List<Item> load=new();
        public bool paid, night, permanent;
        public float progress;
        public GameManager.RunState state;
        public List<string> open=new();
        public List<Item> dropped=new();
        public List<Survivor> survivors=new();
        public List<Bag> bags=new();
        public WorldRecipe recipe;
        public List<string> collected=new();
        public static string SpawnId(WorldGrid.Site site,string socket) => $"poi/{(int)site}/{socket}";
        public bool Take(string id)
        {
            if(collected.Contains(id)) return false;
            collected.Add(id);
            return true;
        }

        public static WorldCampaign Create(WorldRecipe template,int? seed=null)
        {
            var recipe=JsonUtility.FromJson<WorldRecipe>(JsonUtility.ToJson(template));
            recipe.seed=seed??WorldRecipe.RandomSeed();
            return new WorldCampaign { recipe=recipe, edition=CampaignRules.Edition };
        }

        public string Save() => JsonUtility.ToJson(this);
        public WorldCondition Condition => CampaignRules.Condition(recipe.Stream(WorldRecipe.Domain.Condition));
        public bool Finished => state is not (GameManager.RunState.Playing or GameManager.RunState.DebtPaidDecision
            or GameManager.RunState.EndlessHunt);
        // Two games on one computer, as in the self-test with a guest, keep apart what they save: -dhsaves NAME is a folder inside the usual one.
        public static string Folder => folder??=Apart();
        static string folder;
        static string Apart()
        {
            string all=Application.persistentDataPath;
            var words=Environment.GetCommandLineArgs();
            int at=Array.IndexOf(words,"-dhsaves");
            string name=at>=0 && at+1<words.Length ? System.IO.Path.GetFileName(words[at+1]) : "";
            if(name.Length==0 || name.Trim('.').Length==0) return all;
            return System.IO.Directory.CreateDirectory(System.IO.Path.Combine(all,name)).FullName;
        }
        public static string PathFor(int seed) => System.IO.Path.Combine(Folder,
            $"world-v{WorldRecipe.Version}-{seed}.json");

        // Another program may hold a file for a moment: a virus scanner, a backup, a second game on this computer. That passes, damage does not.
        public const float Patience=1;
        public const string DamagedTail=".damaged";
        public const int DamagedKept=9;
        public static bool Passing(Exception e) => e is UnauthorizedAccessException || e is System.IO.IOException
            and not (System.IO.FileNotFoundException or System.IO.DirectoryNotFoundException or System.IO.PathTooLongException) && (e.HResult&0xffff) is not (39 or 112);   // a full disk

        static void Patiently(float seconds,Action act)
        {
            var since=System.Diagnostics.Stopwatch.StartNew();
            while(true)
            {
                try { act(); return; }
                catch(Exception e) when(Passing(e) && since.Elapsed.TotalSeconds<seconds) { System.Threading.Thread.Sleep(25); }
            }
        }

        // Whoever reads leaves the file free for everybody else.
        static string Text(string path,float seconds)
        {
            string text="";
            Patiently(seconds,()=>
            {
                using var file=new System.IO.FileStream(path,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.ReadWrite|System.IO.FileShare.Delete);
                using var reader=new System.IO.StreamReader(file);
                text=reader.ReadToEnd();
            });
            return text;
        }

        // The previous file stays beside the new one. A crash or a full disk never leaves an empty campaign.
        // Without patience the caller has to come back by himself.
        public static void Write(string path,string json,float seconds=Patience) => Patiently(seconds,()=>
        {
            string fresh=path+".tmp";
            System.IO.File.WriteAllText(fresh,json);
            if(System.IO.File.Exists(path)) System.IO.File.Replace(fresh,path,path+".bak");
            else System.IO.File.Move(fresh,path);
        });

        // The next save would write over it. Somebody may still want to look at it.
        static void Keep(string path)
        {
            try
            {
                string bad=Text(path,0);
                for(int i=1;i<=DamagedKept;i++)
                {
                    string beside=path+DamagedTail+i;
                    if(!System.IO.File.Exists(beside)) { System.IO.File.Copy(path,beside); return; }
                    if(System.IO.File.ReadAllText(beside)==bad) return;
                }
            }
            catch(Exception e) { Debug.LogWarning("The damaged file could not be kept: "+e.Message); }
        }

        // The lobby only looks: it neither waits nor keeps anything, and shows the previous copy until the file is free.
        public static WorldCampaign ReadSlot(int seed,WorldGrid grid,bool look=false)
        {
            WorldCampaign data;
            string path=PathFor(seed);
            float seconds=look ? 0 : Patience;
            try { data=Load(Text(path,seconds)); }
            catch(Exception e) when(e is not OldCampaignException && System.IO.File.Exists(path+".bak"))
            {
                bool busy=Passing(e);
                if(!look) Debug.LogWarning(busy ? $"Campaign {seed} is held by another program ({e.Message}), reading the previous copy." :
                    $"Campaign {seed} is damaged ({e.Message}), reading the previous copy.");
                data=Load(Text(path+".bak",seconds));
                if(!busy && !look) Keep(path);
            }
            catch(Exception e) when(Passing(e)) { throw new System.IO.IOException("Another program is using this saved game. Try again in a moment.",e); }
            if(data.recipe.seed!=seed) throw new InvalidOperationException("The world code doesn't match the name of the saved game.");
            if(data.recipe.Problem(grid) is string error) throw new InvalidOperationException(error);
            return data;
        }
        public static WorldCampaign Load(string json)
        {
            var state=JsonUtility.FromJson<WorldCampaign>(json);
            if(state?.recipe?.version!=WorldRecipe.Version || state.collected==null || state.format<0 || state.format>1)
                throw new InvalidOperationException("The saved game comes from a different version.");
            if(state.edition!=CampaignRules.Edition) throw new OldCampaignException();
            // Early v2 snapshots contained only the recipe and consumed sockets.
            state.format=1;
            state.open??=new();
            state.dropped??=new();
            state.survivors??=new();
            state.bags??=new();
            state.marks??=new();
            state.running??=new();
            state.load??=new();
            state.deeds??=new();
            state.news??="";
            state.last??="";
            state.post??="";
            state.story??=new();
            state.siege??="";
            state.stolen??="";
            // Legacy snapshots can contain a carried/drop record without its consumed socket.
            // Reserve the ID before the POI tables run. Ambiguous ownership cannot be restored safely.
            var owned=new HashSet<string>(StringComparer.Ordinal);
            var profiles=new HashSet<string>(StringComparer.Ordinal);
            void Reserve(Item item)
            {
                if(item==null || string.IsNullOrEmpty(item.id) || !owned.Add(item.id))
                    throw new InvalidOperationException("The saved game is damaged, one thing is in it twice: "+item?.id);
                state.Take(item.id);
            }
            foreach(var item in state.dropped) Reserve(item);
            foreach(var item in state.load) Reserve(item);
            foreach(var bag in state.bags) foreach(var item in bag.items??=new()) Reserve(item);
            foreach(var profile in state.survivors)
            {
                if(profile==null || string.IsNullOrEmpty(profile.key) || !profiles.Add(profile.key))
                    throw new InvalidOperationException("The saved game is damaged, one player is in it twice.");
                profile.items??=new();
                foreach(var item in profile.items) Reserve(item);
            }
            return state;
        }
    }
}
