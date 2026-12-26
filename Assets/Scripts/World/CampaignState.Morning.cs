using System;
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
            SetLevel(FirstMend,1);
        }

        void MorningAtDawn()
        {
            SetWord(MendedThen,Word(MendedNow));
            SetWord(MendedNow,"");
        }

        // One line for each thing worth knowing. The screen and the journal say the same.
        internal string MorningText()
        {
            int day=clock.CurrentDay;
            var text=new StringBuilder();
            string took=Things(Word(TakenKey)),mended=Things(Word(MendedThen));
            int bed=SleepsAt;
            string where=bed>0 ? "at "+The(bed) : "in the den";
            text.Append(took.Length>0 ? $"It took {took}. What it took lies beside its bed, {where}." : "The night took nothing.");
            if(took.Length==0 && bed>0) text.Append($"\nIt sleeps {where} now. Watch the ravens.");
            if(mended.Length>0) text.Append($"\nMended: {mended}.");
            if(game.IsDebtPaid) text.Append("\nThe debt is paid. What you earn is your own.");
            else if(DueNow<=0) text.Append("\nThe next payment is covered.");
            else
            {
                int cash=game.CurrentMoney;
                string when=day>=CampaignRules.LastMorning || CampaignRules.IsVisit(day) ? "today" : VisitDay==day+1 ? "tomorrow at dawn" : $"at dawn of day {VisitDay}";
                text.Append($"\n${DueNow} due {when}. ").Append(cash>=DueNow ? "It is in the cash box." : $"The cash box holds ${cash}.");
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
