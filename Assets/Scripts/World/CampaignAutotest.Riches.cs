using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace DebtHunt.World
{
    // How much money lies in the whole forest on the first morning: in what kind of place, and how far from the cabin. Nobody plays. The rules
    // say what every place holds, the test only asks them.
    internal sealed partial class CampaignAutotest
    {
        // One thing that somebody could sell.
        sealed class Trove { public int code,place,dollars,mended; public string kind="",thing=""; public float far; public bool big; }
        readonly List<Trove> troves=new();
        readonly List<(int code,string kind,float far,float seconds,bool big)> hollows=new(); // every place, also the ones with nothing to sell
        static readonly int[] everyForest={8651,24489,111,777,103,888,4242,5,64,1234};
        static readonly float[] girdles={120,250,400,9999};
        static string Girdle(float far) => far<girdles[0] ? "0-120 m" : far<girdles[1] ? "120-250 m" : far<girdles[2] ? "250-400 m" : "over 400 m";

        // What somebody gets for it who knows the game: the collector pays more for gold than the workbench.
        int Dollars(string prefab) => prefab=="Loot_GoldBar" ? CampaignRules.GoldCredit : State.TestPrefabs.TryGetValue(prefab,out var model) && model.CanBeSold ? model.Value : 0;
        int AtBest(string prefab) => CampaignRules.Mendable(prefab) ? CampaignRules.Mended(Dollars(prefab),CampaignRules.Blows) : Dollars(prefab);
        string Real_(string prefab) => State.TestPrefabs.ContainsKey(prefab) ? prefab : CampaignRules.Stand(prefab);
        List<string> InSpot(int i,int again=0)
        {
            var spot=State.Spots[i];
            var rng=new System.Random(State.TestData.recipe.Stream(WorldRecipe.Domain.Spots,1+i,again));
            return CampaignRules.Finds(spot.kind,rng,(Vector3.Distance(spot.at,State.Home.transform.position)-60)/440).Select(Real_).ToList();
        }
        string InCrate(WorldPoi site,int index)
        {
            var rng=new System.Random(State.TestData.recipe.Stream(WorldRecipe.Domain.Loot,(int)site.kind,index));
            return CampaignRules.Loot((WorldPoiKind)(int)site.kind,rng.Next(100),rng.Next(6));
        }

        IEnumerable<Step> Riches()
        {
            Quick();
            foreach(int code in Argument("-dhcodes") is string only ? only.Split(',').Select(int.Parse).ToArray() : everyForest)
            {
                yield return Chapter(code.ToString());
                yield return Must($"{code}: start",900,Enter(code));
                yield return Do($"{code}: what lies there",60,Counts(code));
                yield return Do($"{code}: leave",120,LeaveIfInside());
            }
            yield return Do("what the forest is worth",30,Treasury());
        }

        IEnumerator Counts(int code)
        {
            yield return Wait(.5f);
            var home=State.Home.transform.position;
            if(troves.Count==0)
                Note("prices: "+string.Join(", ",State.TestPrefabs.Where(p=>p.Value.CanBeSold).OrderByDescending(p=>p.Value.Value).Select(p=>$"{p.Key.Replace("Loot_","")} {p.Value.Value}{(CampaignRules.Mendable(p.Key) ? $" ({AtBest(p.Key)} fixed up)" : "")}")));
            int n=0;
            void Add(string kind,Vector3 at,string prefab,bool big)
            {
                int d=Dollars(prefab);
                n++;
                troves.Add(new Trove {code=code,place=hollows.Count,kind=kind,thing=prefab,far=Flat(at,home),dollars=d,mended=AtBest(prefab),big=big});
            }
            for(int i=0;i<State.Spots.Count;i++)
            {
                var spot=State.Spots[i];
                hollows.Add((code,WorldSpots.Name(spot.kind),Flat(spot.at,home),CampaignState.LabourAt(spot.kind).seconds,false));
                foreach(string one in InSpot(i)) Add(WorldSpots.Name(spot.kind),spot.at,one,false);
            }
            foreach(var site in State.Grid.locations)
            {
                if(!site) continue;
                string kind=CampaignState.PlaceName(site.kind);
                if(site.kind!=WorldPoi.Kind.Base) hollows.Add((code,kind,Flat(site.transform.position,home),0,true));
                // What lies there is there already. What is in the crates is drawn when somebody opens one.
                foreach(var pair in State.TestItems)
                    if(pair.Value && pair.Key.StartsWith(site.Id+"/",StringComparison.Ordinal)) Add(kind,pair.Value.transform.position,Plain(pair.Value),true);
                foreach(var d in State.devices.Values)
                    if(d.site==site && d.action==WorldDevice.Action.Chest) Add(kind,d.transform.position,InCrate(site,100+int.Parse(d.id.Substring(d.id.LastIndexOf('/')+1))),true);
            }
            var mine=troves.Where(t=>t.code==code).ToList();
            Check($"{code}: something lies there",mine.Sum(t=>t.dollars)>0 && n==mine.Count,mine.Sum(t=>t.dollars),false);
            // What would the best four things within a short walk bring?
            string Best4(float r) => string.Join("+",mine.Where(t=>t.far<r).OrderByDescending(t=>t.dollars).Take(4).Select(t=>t.dollars));
            Note($"{code}: ${mine.Sum(t=>t.dollars)} in {mine.Count(t=>t.dollars>0)} things for sale, {mine.Count(t=>t.thing=="Loot_GoldBar")} gold bars; the best four within 120 m {Best4(120)}, 250 m {Best4(250)}, 400 m {Best4(400)}; "+
                $"double price on day 1 {State.DoubleToday}; {CampaignRules.Relics(1,1)} relics in the first night at ${Dollars(CampaignState.Relics)}; work by day {State.WorkText(false)} for {State.Work(false).pay}, by night {State.WorkText(true)} for {State.Work(true).pay}");
        }

        IEnumerator Treasury()
        {
            yield return null;
            var codes=troves.Select(t=>t.code).Distinct().ToArray();
            int forests=codes.Length;
            if(!Check("some forests have been counted",forests>0)) yield break;
            string Mean(double v) => v.ToString("0",System.Globalization.CultureInfo.InvariantCulture);
            string Spread(Func<int,int> of) => $"{Mean(codes.Average(of)),6} ({codes.Min(of)}..{codes.Max(of)})";
            var json=new StringBuilder("{\"game\":\""+report.game+"\",\"forests\":["+string.Join(",",codes)+"]");
            void Table(string name,string head,IEnumerable<(string key,Func<Trove,bool> has,Func<(int code,string kind,float far,float seconds,bool big),bool> stands)> rows)
            {
                Note(head);
                json.Append($",\n\"{name}\":[");
                bool first=true;
                foreach(var (key,has,stands) in rows)
                {
                    var things=troves.Where(has).ToList();
                    int places=hollows.Count(stands);
                    if(places==0 && things.Count==0) continue;
                    double sum=things.Sum(t=>t.dollars)/(double)forests,best=things.Sum(t=>t.mended)/(double)forests,per=things.Sum(t=>t.dollars)/(double)Mathf.Max(1,places);
                    int gold=things.Count(t=>t.thing=="Loot_GoldBar"),dear=things.Count(t=>t.dollars>=100);
                    float seconds=hollows.Where(stands).Select(h=>h.seconds).DefaultIfEmpty(0).Average();
                    Note(FormattableString.Invariant($"{key,-22} {places/(float)forests,5:0.0} places, {things.Count(t=>t.dollars>0)/(float)forests,5:0.0} things, ")+
                        $"${Spread(c=>things.Where(t=>t.code==c).Sum(t=>t.dollars))} a forest, fixed up {Mean(best)}, {Mean(per)} a place"+
                        FormattableString.Invariant($"{(seconds>0 ? $" in {seconds:0.0} s" : "")}, gold bars {gold/(float)forests:0.0}, things of 100 and more {dear/(float)forests:0.0}"));
                    json.Append(FormattableString.Invariant($"{(first ? "" : ",")}\n {{\"key\":\"{key}\",\"places\":{places/(float)forests:0.0},\"things\":{things.Count(t=>t.dollars>0)/(float)forests:0.0},\"dollars\":{sum:0},\"lowest\":{codes.Min(c=>things.Where(t=>t.code==c).Sum(t=>t.dollars))},\"highest\":{codes.Max(c=>things.Where(t=>t.code==c).Sum(t=>t.dollars))},\"fixed_up\":{best:0},\"per_place\":{per:0},\"seconds\":{seconds:0.0},\"gold\":{gold/(float)forests:0.0},\"dear\":{dear/(float)forests:0.0}}}"));
                    first=false;
                }
                json.Append(']');
            }
            Table("all",$"the whole world on day 1, {forests} forests",new (string,Func<Trove,bool>,Func<(int code,string kind,float far,float seconds,bool big),bool>)[]
                {("everything",t=>true,h=>true),("small places",t=>!t.big,h=>!h.big),("big places",t=>t.big,h=>h.big)});
            Table("rings","by distance from the cabin",girdles.SelectMany(g=>{ string k=Girdle(g-1); return new (string,Func<Trove,bool>,Func<(int code,string kind,float far,float seconds,bool big),bool>)[]
                {(k,t=>Girdle(t.far)==k,h=>Girdle(h.far)==k),(k+", small",t=>!t.big && Girdle(t.far)==k,h=>!h.big && Girdle(h.far)==k),(k+", big",t=>t.big && Girdle(t.far)==k,h=>h.big && Girdle(h.far)==k)}; }));
            Table("small","small places by kind",hollows.Where(h=>!h.big).Select(h=>h.kind).Distinct().OrderByDescending(k=>troves.Where(t=>!t.big && t.kind==k).Sum(t=>t.dollars))
                .Select(k=>((string,Func<Trove,bool>,Func<(int code,string kind,float far,float seconds,bool big),bool>))(k,t=>!t.big && t.kind==k,h=>!h.big && h.kind==k)));
            Table("big","big places by kind",hollows.Where(h=>h.big).Select(h=>h.kind).Distinct().OrderByDescending(k=>troves.Where(t=>t.big && t.kind==k).Sum(t=>t.dollars))
                .Select(k=>((string,Func<Trove,bool>,Func<(int code,string kind,float far,float seconds,bool big),bool>))(k,t=>t.big && t.kind==k,h=>h.big && h.kind==k)));
            Table("things","by thing",troves.Select(t=>t.thing).Distinct().OrderByDescending(k=>troves.Where(t=>t.thing==k).Sum(t=>t.dollars))
                .Select(k=>((string,Func<Trove,bool>,Func<(int code,string kind,float far,float seconds,bool big),bool>))(k,t=>t.thing==k,h=>false)));
            // How far somebody has to go for the whole first debt, if he took everything on his way.
            foreach(int code in codes)
            {
                float so=0,at=0;
                foreach(var t in troves.Where(t=>t.code==code).OrderBy(t=>t.far)) { so+=t.dollars; at=t.far; if(so>=Bank0) break; }
                Note(FormattableString.Invariant($"{code}: ${Bank0} lie within {at:0} m of the cabin"));
            }
            json.Append("}\n");
            File.WriteAllText(Path.Combine(folder,"riches.json"),json.ToString());
            var csv=new StringBuilder("forest;place;big;kind;metres;thing;dollars;fixed_up\n");
            foreach(var t in troves) csv.Append(FormattableString.Invariant($"{t.code};{t.place};{(t.big ? 1 : 0)};{t.kind};{t.far:0};{t.thing};{t.dollars};{t.mended}\n"));
            File.WriteAllText(Path.Combine(folder,"riches.csv"),csv.ToString());
        }
        static int Bank0 => CampaignRules.Debt(1);
    }
}
