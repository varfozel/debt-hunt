using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // The repair sandbox from the front page: everything is there, it can be mended at once, and nothing of it is saved.
    internal sealed partial class CampaignAutotest
    {
        IEnumerable<Step> Sandboxes()
        {
            yield return Must("into the sandbox",600,IntoSandbox());
            yield return Do("everything is there",60,SandboxStock());
            yield return Do("one after the other",200,SandboxRound());
            yield return Do("leave",120,LeaveIfInside());
            yield return Do("no trace of it",30,NoTrace());
        }

        readonly HashSet<string> seenWork=new();
        string[] savesBefore;
        int lastBefore;
        static string[] SavesNow() => Directory.GetFiles(WorldCampaign.Folder,"world-*").Select(f=>f+File.GetLastWriteTimeUtc(f).Ticks).OrderBy(f=>f).ToArray();

        IEnumerator IntoSandbox()
        {
            Need("the menu is ready",session && !session.Playing && !session.Failed);
            savesBefore=SavesNow();
            lastBefore=CampaignLobby.Last;
            const System.Reflection.BindingFlags any=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance;
            var lobby=(CampaignLobby)typeof(WorldExplorer).GetFields(any).First(f=>f.FieldType==typeof(CampaignLobby)).GetValue(session);
            if(!Blind) yield return Portrait("a_front");
            lobby.Practise(session);
            yield return Soon("the sandbox starts",420,()=>session.Failed || session.Playing,()=>session.Message);
            Need("no failure on the way in",!session.Failed,session.Message);
            yield return Wait(1.5f);
        }

        LootItem[] Lying() => LootItem.All.Where(i=>i && !i.IsInInventory && CampaignRules.CraftOf(i.Prefab)!=Craft.None && Flat(i.transform.position,State.Home.transform.position)<7).ToArray();

        IEnumerator SandboxStock()
        {
            Check("he stands before the bench",Flat(Feet,State.Scenery.BenchTop)<1.8f,Flat(Feet,State.Scenery.BenchTop));
            void All(string when)
            {
                var lie=Lying();
                foreach(var kind in CampaignState.Broken_.GroupBy(b=>b.prefab)) Same($"{when}: {kind.Key}",lie.Count(i=>i.Prefab==kind.Key),kind.Count());
                Check(when+": all of them are broken",lie.All(i=>CampaignRules.WorkState(i.mended)==0));
                Same(when+": they stand in their places",lie.Count(i=>State.ShelfOf(i)>=0),lie.Length);
            }
            All("at the start");
            Check("machines, power, parts",State.Machine(Craft.Metal) && State.Machine(Craft.Electric) && State.Machine(Craft.Fine) && State.Powered && State.Parts>=20,State.Parts);
            foreach(var spare in new[]{CampaignRules.Spare.Supply,CampaignRules.Spare.Screen,CampaignRules.Spare.Impeller,CampaignRules.Spare.Oil,CampaignRules.Spare.Wire}) Check("spare "+spare,State.StockOf(spare)>1,State.StockOf(spare));
            float at=Day.PhaseProgress;
            yield return Wait(2);
            Check("the day stands still",Day.IsPaused && Day.PhaseProgress==at);
            if(!Blind) yield return Portrait("b_sandbox");
            State.SandboxUnbolt(Bag);
            yield return Frames(3);
            Check("the machines are off, one is in his arms",!State.Machine(Craft.Metal) && !State.Machine(Craft.Fine) && Bag.Carried && Bag.Carried.Prefab=="Loot_DrillPress");
            State.SandboxFill();
            yield return Frames(3);
            Check("his arms are free and the machines are back",!Bag.Carried && State.Machine(Craft.Metal));
            All("laid out again");
        }

        IEnumerator SandboxRound()
        {
            foreach(var (prefab,roll) in CampaignState.Broken_)
            {
                State.SandboxNext();
                Same("on the bench",State.Word(CampaignState.OnBench).Split('|')[0],prefab);
                yield return Frames(3);
                Use(Anvil.id);
                Hands("careful");
                for(float t=0;t<40 && Lies(out int now,out _,out _) && now<CampaignRules.Whole;t+=UnityEngine.Time.deltaTime)
                {
                    if(!Blind && CampaignToil.Job is {Done: false, pressed: true} job && seenWork.Add(job.step.kind)) Snap("work_"+job.step.kind);
                    yield return null;
                }
                Check(prefab+" is mended",Lies(out int done,out _,out _) && done==CampaignRules.Whole,State.Word(CampaignState.OnBench));
                CampaignToil.Pilot=false;
                for(float t=0;t<6 && CampaignToil.On;t+=UnityEngine.Time.deltaTime) yield return null;
                yield return Frames(3);
            }
            Check("the tin and the tank are not empty",State.Parts>=20 && State.Powered,State.Parts);
        }

        IEnumerator NoTrace()
        {
            Check("no saved game is new or changed",SavesNow().SequenceEqual(savesBefore),string.Join(", ",SavesNow().Except(savesBefore)));
            Same("the last forest is the same",CampaignLobby.Last,lastBefore);
            Check("the menu is an ordinary one again",!CampaignState.Sandbox);
            yield break;
        }
    }
}
