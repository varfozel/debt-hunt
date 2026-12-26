using System;
using System.Collections.Generic;
using DebtHunt.Art;
using UnityEngine;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // What the owner brings with him from earlier campaigns: his signature, his trust, his last run. Taken from his profile once, when the
    // campaign begins, and from then on it belongs to the campaign. Guests, saves and tests see the same.
    public sealed partial class CampaignState
    {
        internal const string SignedKey="legacy/clauses",TrustKey="legacy/trust",WonKey="legacy/won",BirthKey="legacy/birth",
            PostKey="legacy/post",OwnSlipKey="legacy/slip",HostKey="legacy/host";

        internal Clause Signed => (Clause)(int)Level(SignedKey);
        internal int Trust => (int)Level(TrustKey);
        internal int Birth => (int)Level(BirthKey);
        // Somebody may say what kind of night it will be.
        internal bool Foretold => !Signed.Has(Clause.NoForecast);
        internal string DuskText(int day) => Foretold ? CampaignRules.Dusk(day) : $"Night {day}. Nobody knows what it will do tonight.";

        CampaignProfile.Run lastRun;

        // Before anything is built.
        void BringLegacy()
        {
            // A game from before this was counted keeps the ordinary debt.
            bool fresh=data.tier==0 && data.debt==0;
            if(data.tier==0) data.tier=fresh ? 1+CampaignProfile.Wins : 2;
            if(fresh)
            {
                if(CampaignProfile.Played>0) levels[SeasonedKey]=1;
                data.trust=CampaignProfile.Trust;
                data.clauses=(int)CampaignProfile.Signed;
                CampaignProfile.Signed=Clause.None;
                data.birth=1+(Guid.NewGuid().GetHashCode()&0x3fffff);
                if(CampaignProfile.Lines.Count>0) data.last=JsonUtility.ToJson(CampaignProfile.Lines[0]);
                var post=new List<string>();
                foreach(var run in CampaignProfile.Lines) post.Insert(0,Notch(run));
                data.post=string.Join("\n",post);
            }
            void Set(string id,int value) { if(value!=0) levels[id]=value; else levels.Remove(id); }
            Set(SignedKey,data.clauses);
            Set(TrustKey,data.trust);
            Set(WonKey,data.tier-1);
            Set(BirthKey,data.birth);
            if(data.last.Length>0)
                try { lastRun=JsonUtility.FromJson<CampaignProfile.Run>(data.last); }
                catch(Exception e) { Debug.LogWarning("The last run is illegible: "+e.Message); }
            if(data.post.Length>0) SetWord(PostKey,data.post);
            if(lastRun!=null) SetWord(OwnSlipKey,SlipOf(lastRun));
        }

        // Nobody here has won yet. A guest has no file of the campaign, he goes by what the host tells everybody.
        bool FirstGame => data!=null ? data.tier<=1 : Level(WonKey)<.5f;

        // On every machine, as soon as the clock is known.
        void ApplyClauses()
        {
            CampaignRules.Tier=(int)Level(WonKey);
            clock.MoreNight=CampaignRules.NightLength(1,Signed)-CampaignRules.NightLength(1);
        }

        // --- words about an earlier run ---------------------------------------------------------------

        static string Upper(string name) => string.IsNullOrEmpty(name) ? "NO NAME" : name.ToUpperInvariant();
        static string Where(CampaignProfile.Run run) => run.place is >=0 and <=(int)Kind.Shed ? At((Kind)run.place) : "in the forest";

        // The slip in the backpack.
        internal static string SlipOf(CampaignProfile.Run run) => (GameManager.RunState)run.end switch
        {
            GameManager.RunState.Extracted or GameManager.RunState.CompleteVictory => $"Debtor: {Upper(run.name)}. Paid. Came back anyway.",
            GameManager.RunState.Escaped => $"Debtor: {Upper(run.name)}. World {run.seed}. Drove off on day {run.day}. Came back anyway.",
            _ => $"Debtor: {Upper(run.name)}. World {run.seed}. Taken on day {run.day}, {Where(run)}. Same lender."
        };

        // The lines beside the door, the oldest above.
        internal string Carved => Word(PostKey);

        // One line in the wood.
        internal static string Notch(CampaignProfile.Run run) => $"{Upper(run.name)}. World {run.seed}. "+(GameManager.RunState)run.end switch
        {
            GameManager.RunState.Extracted => $"Paid, day {run.day}",
            GameManager.RunState.CompleteVictory => "Paid, and killed it",
            GameManager.RunState.Escaped => $"Drove off, night {run.day}",
            _ => $"Taken on day {run.day}, {Where(run)}"
        };

        // --- what this run leaves behind -----------------------------------------------------------------

        // On the machine of each player, for his own profile.
        internal CampaignProfile.Run RunOf(PlayerController me,GameManager.RunState end)
        {
            var run=new CampaignProfile.Run
            {
                name=CampaignProfile.Name,seed=Grid.seed,birth=Birth,day=Mathf.Clamp(clock.CurrentDay,1,CampaignRules.Nights),
                night=clock.IsNight,end=(int)end,clauses=(int)Signed
            };
            if(!me) return run;
            var site=Nearest(me.transform.position);
            if(site && Vector3.ProjectOnPlane(site.transform.position-me.transform.position,Vector3.up).magnitude<site.radius+30) run.place=(int)site.kind;
            run.thing=Keepsake(me);
            return run;
        }

        // One thing out of his pockets, the one that was worth most. Not what was in his arms, no gold, no machine and nothing that dawn takes.
        static string Keepsake(PlayerController me)
        {
            string best="";
            int worth=-1;
            void Look(LootItem item)
            {
                if(!item) return;
                string prefab=item.Prefab;
                if(!Keeps(prefab) || CampaignRules.Raw(prefab)<=worth) return;
                worth=CampaignRules.Raw(prefab);
                best=prefab;
            }
            var inv=me.GetComponent<PlayerInventory>();
            for(int i=0;i<PlayerInventory.SlotCount;i++) Look(inv.GetSlot(i));
            if(best.Length==0 && me.GetComponent<PlayerHealth>() is {LastDeathBackpack: {} bag} && bag) foreach(var item in bag.Contents()) Look(item);
            return best;
        }
        static bool Keeps(string prefab) => !string.IsNullOrEmpty(prefab) && !CampaignRules.Heavy(prefab) && CampaignRules.MachineFor(prefab)==CampaignRules.Craft.None &&
            prefab is not (Gold or "Loot_SwampArtifact" or "ForestMushroom" or "SwampMushroom");

        // The dead man's backpack is his own. What lies in it, or null for what lies in everybody's.
        internal bool OwnPack => Seasoned && Word(OwnSlipKey).Length>0;
        internal string PackSlip => Word(OwnSlipKey);
        string PackThing => OwnPack && lastRun!=null && Keeps(lastRun.thing) && prefabs.ContainsKey(lastRun.thing) ? lastRun.thing : null;
    }
}
