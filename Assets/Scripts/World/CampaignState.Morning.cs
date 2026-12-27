using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace DebtHunt.World
{
    // What the card of the morning tells: what the night took, what was mended, what is due, where it sleeps.
    public sealed partial class CampaignState
    {
        // Words: pieces that were mended since the last dawn, and what the card of today says about them.
        const string MendedNow="mended/now",MendedThen="mended/then",TakenKey="took";
        string benchBefore;                 // the piece as it was a moment ago, only on the machine of the owner

        void TickMorning()
        {
            string word=Word(OnBench);
            if(word==benchBefore) return;
            bool before=benchBefore is {Length: >0} && Mended(benchBefore) && Loaded(benchBefore,out _)==Loaded(word,out _),first=benchBefore==null;
            benchBefore=word;
            if(first || before || word.Length==0 || !Mended(word)) return;
            string all=Word(MendedNow);
            SetWord(MendedNow,(all.Length>0 ? all+";" : "")+Loaded(word,out _));
            if(!On(FirstMend)) Happens(Tale.Mended,null,Named(Loaded(word,out _)));
            SetLevel(FirstMend,1);
        }

        void MorningAtDawn()
        {
            SetWord(MendedThen,Word(MendedNow));
            SetWord(MendedNow,"");
            SetWord(GaveKey,"");
        }

        // One row of the card: what it is about, the news, and in small what it means.
        internal readonly struct MorningRow
        {
            internal readonly HudIcon icon;
            internal readonly string text,more;
            internal readonly bool alarm;
            internal MorningRow(HudIcon icon,string text,string more="",bool alarm=false) { this.icon=icon; this.text=text; this.more=more; this.alarm=alarm; }
        }

        // What the night took, where it sleeps, what waits at home, what is due. Everything a morning needs, and each of it once.
        internal List<MorningRow> MorningRows()
        {
            var rows=new List<MorningRow>();
            string took=Things(Word(TakenKey)),broke=Things(Word(Smashed));
            int bed=SleepsAt;
            string where=bed>0 ? "at "+The(bed) : "in its den";
            rows.Add(took.Length==0 && broke.Length>0 ? new(HudIcon.Wolf,$"It broke {broke}",$"It sleeps {where}. A second crack is the end of a piece",true) :
                took.Length>0 ? new(HudIcon.Wolf,broke.Length>0 ? $"It took {took} and broke {broke}" : $"It took {took}",$"It sleeps {where}. What it took lies there",true) : new(HudIcon.Wolf,"The night took nothing",$"It sleeps {where}"));
            if(Word(TookOut) is {Length: >0} found) rows.Add(new(HudIcon.Pack,Plain(found),"",true));

            int mended=0,broken=0;
            void Count(string prefab,int state)
            {
                if(CampaignRules.CraftOf(prefab)==CampaignRules.Craft.None || !CampaignRules.Heavy(prefab)) return;
                CampaignRules.Unpack(state,out int done,out _,out int cracks);
                if(cracks>1) return;
                if(done>=CampaignRules.Whole) mended++; else broken++;
            }
            foreach(var item in LootItem.All) if(item && !item.IsInInventory && Fenced(item.transform.position)) Count(item.Prefab,item.mended);
            if(CartHome) foreach(string load in Word("cart").Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries)) Count(Loaded(load,out int state),state);
            if(Word(OnBench) is {Length: >0} bench) Count(Loaded(bench,out int state),state);
            string van=VanRoom<=0 ? "" : $"The buyer's van takes {VanRoom} heavy {(VanRoom==1 ? "piece" : "pieces")} today";
            rows.Add(new(HudIcon.House,mended+broken==0 ? "Nothing to sell at home" : mended==0 ? $"At home: {broken} to mend" : broken==0 ? $"At home: {mended} mended, ready to sell" :
                $"At home: {mended} mended, {broken} to mend",mended+broken==0 ? LastHour ? "Search what is near. He won't wait long" : "What pays is heavy. Fetch it with the cart" : van));

            int cash=game.CurrentMoney,missing=Mathf.Max(0,DueNow-cash);
            if(game.IsDebtPaid) rows.Add(new(HudIcon.Coin,"The debt is paid","What you earn is your own"));
            else if(DueNow<=0) rows.Add(new(HudIcon.Coin,Ahead));
            else
            {
                int day=clock.CurrentDay;
                bool today=day>=CampaignRules.LastMorning || CampaignRules.IsVisit(day);
                string when=today ? "The collector comes this morning" : VisitDay==day+1 ? "The collector comes tomorrow at dawn" : $"The collector comes at dawn of day {VisitDay}",
                    gives=Taken();
                rows.Add(new(HudIcon.Coin,missing==0 ? $"{when}. ${DueNow} is ready" : when,missing==0 ? "" : cash<=0 ? $"You owe him ${DueNow}. The cash box is empty" :
                    $"You owe him ${DueNow}. ${missing} is missing",today && missing>0));
                if(gives.Length>0) rows.Add(new(HudIcon.Crate,Plain(gives)));
            }
            if(SlipMorning() is {Length: >0} slip) rows.Add(new(HudIcon.Mark,Plain(slip)));
            if(TonightLine is {Length: >0} tonight) rows.Add(new(HudIcon.Moon,Plain(tonight),TonightKnown && CampaignRules.Second(clock.CurrentDay)==null ? CampaignRules.Brief(CampaignRules.Rule(clock.CurrentDay)) : ""));
            return rows;
        }
        static string Plain(string s) => s.Trim().TrimEnd('.');

        // The same in one piece, for whoever wants to read it as a text.
        internal string MorningText()
        {
            var text=new StringBuilder();
            foreach(var row in MorningRows())
            {
                if(text.Length>0) text.Append('\n');
                text.Append(row.text).Append('.');
                if(row.more.Length>0) text.Append(' ').Append(row.more).Append('.');
            }
            return text.ToString();
        }

        // "the television, two clocks" is more than a card needs: the same thing twice gets a number.
        internal static string Things(string words)
        {
            if(string.IsNullOrEmpty(words)) return "";
            var all=words.Split(new[]{';'},StringSplitOptions.RemoveEmptyEntries);
            for(int i=0;i<all.Length;i++) all[i]=Loaded(all[i],out _);
            Array.Sort(all,StringComparer.Ordinal);
            var text=new StringBuilder();
            for(int i=0;i<all.Length;)
            {
                int n=1;
                while(i+n<all.Length && all[i+n]==all[i]) n++;
                if(text.Length>0) text.Append(i+n>=all.Length ? " and " : ", ");
                text.Append(Named(all[i]));
                if(n>1) text.Append(" x").Append(n);
                i+=n;
            }
            return text.ToString();
        }
    }
}
