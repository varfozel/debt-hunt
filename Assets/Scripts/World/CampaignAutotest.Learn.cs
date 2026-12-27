using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Mirror;
using UnityEngine;
using UnityEngine.AI;

namespace DebtHunt.World
{
    // The seconds in which the wolf learns his paths: the loading screen lives, nothing of the game is there yet, and whoever turns
    // back or closes the window then leaves nothing behind. And the paths in numbers, so that two builds can be laid side by side.
    internal sealed partial class CampaignAutotest
    {
        // Builds before 26 December learn everything in one go and have no such word.
        static readonly PropertyInfo learns=typeof(WorldExplorer).GetProperty("Learning",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        bool Learning => learns!=null && session && (bool)learns.GetValue(session);
        static readonly PropertyInfo lesson=typeof(WorldExplorer).GetProperty("Learned",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        float Learned => lesson!=null && session ? (float)lesson.GetValue(session) : 0;
        double learned=3;                                               // seconds it took him the first time
        (int corners,int maps) emptyMap;                                // of the menu
        readonly Dictionary<int,string> printed=new();

        // The world is set up in slices, and where a slice ends is a matter of luck. It must not matter: "each" ends one after every step,
        // "none" never. -dhslices each|none sets one of them for any other scenario.
        static string sliced=Argument("-dhslices");
        internal static long Slices(long usual) => !Wanted || sliced==null ? usual : sliced=="each" ? 0 : sliced=="none" ? long.MaxValue : usual;

        readonly Dictionary<string,string[]> laidOut=new();

        // Host and guest set up their world each for himself, so both extremes have to give the same one.
        IEnumerable<Step> Extremes()
        {
            var codes=Argument("-dhcodes",Home+",777,24489,1234,103").Split(',').Select(int.Parse).ToArray();
            yield return Must("menu",60,MenuIsThere());
            foreach(int code in codes)
            {
                foreach(string mode in code==codes[0] ? new[]{"solo","host"} : new[]{"solo"})
                    foreach(string way in new[]{"each","none"})
                    {
                        yield return Must($"{code} {mode}, {way}",900,Spread(code,mode,way,true));
                        yield return Do("leave",120,LeaveIfInside());
                    }
                if(code!=codes[0]) continue;
                foreach(string way in new[]{"each","none"})
                {
                    yield return Must($"{code} loaded, {way}",900,Spread(code,"solo",way,false));
                    yield return Do("leave",120,LeaveIfInside());
                }
            }
        }

        IEnumerator Spread(int code,string mode,string way,bool fresh)
        {
            sliced=way;
            yield return Enter(code,fresh,mode);
            sliced=Argument("-dhslices");
            yield return Frames(3);
            string V(Vector3 p) => FormattableString.Invariant($"{p.x:R} {p.y:R} {p.z:R}");
            var rows=new List<string>();
            // The second loaded game was saved once more than the first, and every save turns what lies askew by about a hundredth of a degree.
            string Turn(Vector3 p) => fresh ? V(p) : FormattableString.Invariant($"{p.x:0.0} {p.y:0.0} {p.z:0.0}");
            foreach(var p in State.TestItems.Where(p=>p.Value)) rows.Add($"thing {p.Key} {p.Value.name} {V(p.Value.transform.position)} / {Turn(p.Value.transform.eulerAngles)}");
            // The collector breathes.
            foreach(var d in FindObjectsByType<WorldDevice>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                if(d.action!=WorldDevice.Action.Collector) rows.Add($"device {d.id} {d.action} {d.opened} {V(d.transform.position)} / {V(d.transform.eulerAngles)}");
            foreach(Transform t in Hunt.transform) if(t.name.EndsWith(" patrol")) rows.Add($"{t.name} {V(t.position)}");
            // The birth is thrown anew for every game. What the test itself has set while going in (first/) stands here only after the next save.
            foreach(var m in State.TestData.marks) if(m.id!="legacy/birth" && !m.id.StartsWith("first/",StringComparison.Ordinal)) rows.Add($"mark {m.id} {m.value:R}");
            var net=NavMesh.CalculateTriangulation();
            rows.Add($"net {net.vertices.Length} {net.indices.Length}");
            rows.Sort(StringComparer.Ordinal);
            string key=$"{code}_{(fresh ? mode : "loaded")}";
            File.WriteAllLines(Path.Combine(folder,$"world_{key}_{way}.txt"),rows);
            Check("there is a world to compare",rows.Count>100,rows.Count);
            if(way=="each") { laidOut[key]=rows.ToArray(); yield break; }
            var other=laidOut[key];
            var odd=rows.Except(other).Concat(other.Except(rows)).ToArray();
            Check($"{key}: the same world, wherever the slices end",odd.Length==0 && rows.Count==other.Length,odd.Length==0 ? $"{rows.Count} lines" : string.Join(" | ",odd.Take(4)));
            if(fresh && mode=="host" && laidOut.TryGetValue($"{code}_solo",out var alone)) Same("host and lonely one have the same slips",
                string.Join(";",rows.Where(r=>r.StartsWith("device slip/"))),string.Join(";",alone.Where(r=>r.StartsWith("device slip/"))));
        }

        IEnumerable<Step> Lesson()
        {
            int seed=report.seed;
            yield return Must("menu",60,MenuIsThere());
            // Whether the picture stands still is a matter of luck on a busy PC. So it can be asked many times: -dhloads 8.
            for(int i=Argument("-dhloads",0);i>0;i--)
            {
                yield return Do("he learns once more",600,Loads(seed));
                yield return Do("his paths in numbers",120,Prints(seed));
                yield return Do("leave",120,LeaveIfInside());
                if(i==1) yield break;
            }
            yield return Must("the screen lives while he learns",900,Loads(seed));
            yield return Do("his paths in numbers",120,Prints(seed));
            yield return Do("into the yard",60,InTheYard());
            yield return Do("leave",120,LeaveIfInside());
            foreach(string mode in new[]{"solo","host"}) yield return Do($"turning back while he learns ({mode})",900,TurnsAway(seed,mode));
            yield return Must("the same forest again",900,Enter(seed));
            yield return Do("the same paths",120,Prints(seed));
            yield return Do("leave once more",120,LeaveIfInside());
            yield return Do("the window is closed while he learns",600,GoesHome(seed));
        }

        static (int,int) Map() => (NavMesh.CalculateTriangulation().vertices.Length,Resources.FindObjectsOfTypeAll<NavMeshData>().Length);

        // Every picture from the click to the first step, and what was already there while the wolf was still learning.
        IEnumerator Loads(int seed)
        {
            emptyMap=Map();
            Note($"in the menu: {emptyMap.corners} corners of paths, {emptyMap.maps} maps of them");
            Slot(seed);
            Wipe(seed);
            Winner(wins);
            bake="";
            if(itsPace>0) yield return Rest(2);
            int shows=Time.frameCount;
            double clicked=Real;
            if(itsPace>0)
            {
                yield return Rest(2);
                Note(FormattableString.Invariant($"the menu: {(Time.frameCount-shows)/(Real-clicked):0} pictures a second, vsync {QualitySettings.vSyncCount}, screen {CampaignProfile.Refresh} Hz"));
            }
            clicked=Real;
            session.Launch("solo",seed,"127.0.0.1",(ushort)Port);
            double last=Real,grows=0,begins=0,lives=0,ends=0,since=0,until=0;
            int pictures=0;
            string line=null,early=null;
            var pace=new List<string>();
            bool same=true;
            while(!session.Playing && !session.Failed)
            {
                yield return null;
                double now=Real,gap=now-last;
                last=now;
                if(Learning)
                {
                    if(line==null) { line=session.Message; since=now; begins=gap; continue; }
                    pictures++;
                    lives=Math.Max(lives,gap);
                    if(now-since>pace.Count+1) pace.Add(Learned.ToString("0.00"));
                    same&=session.Message==line;
                    early??=session.State && session.State.Owner ? "the campaign" : session.Playing ? "the first step" : session.player && session.player.gameObject.activeSelf ? "the player" :
                        PlayerHealth.AllPlayers.Count>0 ? "somebody" : WerewolfAI.All.Count>0 ? "a wolf" : File.Exists(session.SavePath) ? "a saved game" :
                        Cursor.lockState!=CursorLockMode.None ? "a locked mouse" : null;
                }
                else if(line==null) grows=Math.Max(grows,gap);
                else if(until==0) { until=now; lives=Math.Max(lives,gap); }
                else ends=Math.Max(ends,gap);
            }
            Need("no failure on the way in",!session.Failed,session.Message);
            Measure("from the click to the first step",Real-clicked,"s");
            State.Patience=0;
            eyes=0;
            routes=null;
            Measure("longest pause while the forest grows",grows*1000,"ms");
            Measure("longest pause after it",ends*1000,"ms");
            Check("the screen lives after it, too",ends<.6,FormattableString.Invariant($"{ends*1000:0} ms"));
            if(learns==null) { Note("This build learns everything in one go."); yield break; }
            learned=until-since;
            Measure("he learns for",learned,"s");
            Note("second by second: "+string.Join(" ",pace));
            Measure("pictures meanwhile",pictures);
            Measure("pause before the first of them",begins*1000,"ms");
            Measure("longest pause while he learns",lives*1000,"ms");
            Check("he was seen learning",line!=null && pictures>3,pictures);
            Check("the screen goes on living",lives<.4,FormattableString.Invariant($"{lives*1000:0} ms"));
            Check("it says the same all the time",same && !string.IsNullOrWhiteSpace(line),line);
            Check("nothing of the game is there yet",early==null,early);
        }

        // At once, half way through, and with the last square in his hands.
        IEnumerator TurnsAway(int seed,string mode)
        {
            if(learns==null) { Note("This build learns everything in one go."); yield break; }
            foreach(float part in new[]{0,.5f,.92f})
            {
                Need("the menu is ready",session && !session.Playing && !session.Failed);
                Wipe(seed);
                session.Launch(mode,seed,"127.0.0.1",(ushort)Port);
                yield return Soon("he begins to learn",420,()=>session.Failed || session.Playing || Learning,()=>session.Message);
                Need("no failure on the way in",!session.Failed && !session.Playing,session.Message);
                double since=Real;
                while(Learning && Learned<part) yield return null;
                bool begun=session.State && session.State.Owner;
                Note(FormattableString.Invariant($"back after {Real-since:0.0} s at {Learned:0.00}, {(begun ? "the game has begun" : Learning ? "he is still learning" : "he is done")}"));
                yield return Leave();
                Check("nothing of it is left in the menu",!session.State && WerewolfAI.All.Count==0 && !NetworkServer.active && !NetworkClient.active,
                    $"{WerewolfAI.All.Count} wolves, server {NetworkServer.active}, client {NetworkClient.active}");
                if(!begun) Check("nothing was saved",!File.Exists(WorldCampaign.PathFor(seed)));
                yield return Done(Resources.UnloadUnusedAssets());
                yield return Frames(3);
                Same("no paths are left",Map(),emptyMap);
            }
        }

        // The last step of all: the test ends here, and the game with it.
        IEnumerator GoesHome(int seed)
        {
            if(learns==null) { Note("This build learns everything in one go."); yield break; }
            session.Launch("solo",seed,"127.0.0.1",(ushort)Port);
            yield return Soon("he begins to learn",420,()=>session.Failed || session.Playing || Learning,()=>session.Message);
            Need("he is learning",Learning,session.Message);
            yield return Rest(.3f*(float)learned);
            Note($"the window is closed, he is {(Learning ? "still learning" : "done")}");
        }

        // The mesh in one number, whatever order its squares and corners are in, and the length of the wolf's own ways.
        IEnumerator Prints(int seed)
        {
            yield return Frames(3);
            static ulong Mix(ulong x)
            {
                x=(x^x>>33)*0xff51afd7ed558ccdUL;
                x=(x^x>>33)*0xc4ceb9fe1a85ec53UL;
                return x^x>>33;
            }
            static ulong Corner(Vector3 p) =>
                Mix((ulong)Mathf.RoundToInt(p.x*100)+Mix((ulong)Mathf.RoundToInt(p.y*100)+Mix((ulong)Mathf.RoundToInt(p.z*100))));
            var all=NavMesh.CalculateTriangulation();
            ulong sum=0;
            double area=0;
            for(int i=0;i+2<all.indices.Length;i+=3)
            {
                Vector3 a=all.vertices[all.indices[i]],b=all.vertices[all.indices[i+1]],c=all.vertices[all.indices[i+2]];
                sum+=Mix(Corner(a)+Corner(b)+Corner(c)+(ulong)all.areas[i/3]);
                area+=Vector3.Cross(b-a,c-a).magnitude*.5;
            }
            string print=FormattableString.Invariant($"{all.indices.Length/3} triangles, {area:0.00} m2, {sum:x16}");
            Note($"paths of {seed}: {print}");
            if(printed.TryGetValue(seed,out var before)) Same("the same paths as before",print,before);
            printed[seed]=print;
            if(!Hunt || !Hunt.Ready) yield break;
            var own=new HuntRoutes(State.Grid);
            var legs=new List<Vector3>();
            var ways=new List<string>();
            foreach(var site in State.Grid.locations.Where(l=>l).ToArray())
            {
                var goal=site.transform.TransformPoint(site.entrances.Length>0 ? site.entrances[0] : Vector3.zero);
                float far=-1;
                if(NavMesh.SamplePosition(goal,out var end,3,NavMesh.AllAreas) && own.Plan(Hunt.Lair,end.position,legs))
                {
                    far=0;
                    var at=Hunt.Lair;
                    foreach(var leg in legs) { far+=OnFoot(at,leg); at=leg; }
                }
                ways.Add(FormattableString.Invariant($"{site.kind} {far:0.00}"));
                yield return null;
            }
            Note($"ways of {seed}, m from the lair at {Text(Hunt.Lair)}: {string.Join(", ",ways)}");
        }

        static float OnFoot(Vector3 from,Vector3 to)
        {
            var way=new NavMeshPath();
            if(!NavMesh.CalculatePath(from,to,NavMesh.AllAreas,way)) return float.NaN;
            float sum=0;
            for(int i=1;i<way.corners.Length;i++) sum+=Vector3.Distance(way.corners[i-1],way.corners[i]);
            return sum;
        }
    }
}
