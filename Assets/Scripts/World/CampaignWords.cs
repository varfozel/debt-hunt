using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace DebtHunt.World
{
    internal enum Tongue { English, Ukrainian }

    // The language of the screen. Inside the game everything stays English: the state, the network, the saves, the self-test. A sentence is
    // translated at the very last moment, where it is drawn, so two players may read the same game in two languages.
    // The words are in CampaignUkrainian*.cs. What is not there is shown in English, and the self-test writes it down (-dhlang uk).
    internal static class CampaignWords
    {
        const string Key="DebtHunt.Language";
        static Tongue? tongue;

        // Until somebody chooses, the language of the computer decides. A test speaks English unless it is told otherwise.
        internal static Tongue Now
        {
            get
            {
                if(tongue is Tongue known) return known;
                if(CampaignAutotest.Wanted) tongue=CampaignAutotest.Speaks=="uk" ? Tongue.Ukrainian : Tongue.English;
                else tongue=(Tongue)Mathf.Clamp(PlayerPrefs.GetInt(Key,Application.systemLanguage==SystemLanguage.Ukrainian ? 1 : 0),0,1);
                return tongue.Value;
            }
            set
            {
                if(Now==value) return;
                tongue=value;
                if(!CampaignAutotest.Wanted) PlayerPrefs.SetInt(Key,(int)value);
                CampaignSkin.Forget();
                for(int i=dressed.Count-1;i>=0;i--)
                    if(dressed[i]) dressed[i].ForceMeshUpdate(true,true);
                    else dressed.RemoveAt(i);
                CampaignHud.Again();
                CampaignMenu.Again();
            }
        }
        // Each in its own language: whoever is lost has to find his own.
        internal static readonly string[] Names={"English","Українська"};

        // --- a text of TextMesh Pro keeps its English words and shows the others --------------------------------------

        sealed class Reader : ITextPreprocessor { public string PreprocessText(string text) => T(text); }
        static readonly Reader reader=new();
        static readonly List<TMP_Text> dressed=new();
        internal static void Dress(TMP_Text t)
        {
            t.textPreprocessor=reader;
            // Those of the HUD are made anew when the language changes, those in the forest stand there.
            if(t is TextMeshPro) dressed.Add(t);
        }

        // --- looking it up ---------------------------------------------------------------------------------------------

        sealed class Pattern { internal string first,right; internal Regex form; internal int weight; }
        static Dictionary<string,string> exact;
        static Dictionary<string,string[]> nouns;       // who, whom, of whom
        static List<Pattern> patterns;
        static readonly Dictionary<string,string> known=new(StringComparer.Ordinal);
        internal static readonly HashSet<string> Missing=new();         // only the self-test asks

        internal static string T(string text)
        {
            if(string.IsNullOrEmpty(text) || Now==Tongue.English) return text;
            if(known.TryGetValue(text,out var s)) return s;
            Read();
            var lines=text.Replace('\u00a0',' ').Split('\n');
            for(int i=0;i<lines.Length;i++) lines[i]=Line(lines[i]);
            if(known.Count>6000) known.Clear();
            return known[text]=string.Join("\n",lines);
        }

        static void Read()
        {
            if(exact!=null) return;
            exact=new(StringComparer.OrdinalIgnoreCase);
            nouns=new(StringComparer.OrdinalIgnoreCase);
            patterns=new();
            foreach(string raw in CampaignUkrainian.Nouns.Split('\n'))
            {
                var part=raw.Trim().Split('|');
                if(part.Length<2) continue;
                string who=part[1].Trim(),whom=part.Length>2 ? part[2].Trim() : who;
                nouns[part[0].Trim()]=new[]{who,whom,part.Length>3 ? part[3].Trim() : whom};
            }
            foreach(string book in CampaignUkrainian.Books)
                foreach(string raw in book.Split('\n'))
                {
                    int at=raw.IndexOf(" => ",StringComparison.Ordinal);
                    if(at<0) continue;
                    string left=Bare(raw.Substring(0,at).Trim()),right=raw.Substring(at+4).Trim();
                    if(exact.ContainsKey(left)) continue;
                    exact[left]=right;
                    if(left.IndexOf('{')<0) continue;
                    // A hole never reaches over the end of a sentence.
                    var form=new StringBuilder("^");
                    int from=0,weight=0;
                    string first=null;
                    foreach(Match hole in Regex.Matches(left,@"\{(\d)(#?)\}"))
                    {
                        string plain=left.Substring(from,hole.Index-from);
                        first??=plain;
                        weight+=plain.Length;
                        form.Append(Regex.Escape(plain)).Append("(?<h").Append(hole.Groups[1].Value).Append('>')
                            .Append(hole.Groups[2].Length>0 ? @"[\d.,]+" : @"(?:(?!\. |  /  ).)+?").Append(')');
                        from=hole.Index+hole.Length;
                    }
                    if(first==null) continue;
                    string rest=left.Substring(from);
                    weight+=rest.Length;
                    form.Append(Regex.Escape(rest)).Append('$');
                    patterns.Add(new Pattern {first=first,right=right,weight=weight,form=new Regex(form.ToString(),RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)});
                }
            // The one that says most by itself is the right one.
            patterns.Sort((a,b)=>b.weight-a.weight);
        }

        // The end of a sentence is not a part of it: the same words stand in a goal without a stop and in a message with one.
        static string Bare(string s) => s.Length>1 && s[s.Length-1]=='.' && s[s.Length-2]!='.' ? s.Substring(0,s.Length-1) : s;

        static readonly Regex seams=new(@"(?<=[.?!”])\s+(?=\S)|  /  ",RegexOptions.CultureInvariant);

        static string Line(string line)
        {
            int from=0,to=line.Length;
            while(from<to && line[from]==' ') from++;
            while(to>from && line[to-1]==' ') to--;
            if(from==to) return line;
            string head=line.Substring(0,from),tail=line.Substring(to);
            line=line.Substring(from,to-from);
            // The key before a prompt stays what it is.
            if(line[0]=='[' && line.IndexOf(']') is var end and >0)
            {
                head+=line.Substring(0,end+1)+" ";
                line=line.Substring(end+1).TrimStart();
                if(line.Length==0) return head.TrimEnd()+tail;
            }
            // The same for a clock and the signs of TextMesh Pro in front of the words.
            if(line.LastIndexOf('>') is var sign and >0 && sign<line.Length-1)
            {
                head+=line.Substring(0,sign+1);
                line=line.Substring(sign+1);
            }
            if(!Latin(line))
            {
                if(line.EndsWith(" m",StringComparison.Ordinal)) line=line.Substring(0,line.Length-1)+"м";
                return head+line+tail;
            }
            if(Whole(line) is string all) return head+all+tail;
            // Sentence by sentence, but always as many of them at once as the book knows together.
            var cuts=new List<(int at,int length)>();
            foreach(Match m in seams.Matches(line)) cuts.Add((m.Index,m.Length));
            cuts.Add((line.Length,0));
            var s=new StringBuilder(head);
            int start=0;
            for(int i=0;i<cuts.Count;)
            {
                string found=null;
                int last=cuts.Count-1;
                for(;last>=i && found==null;last--) found=Whole(line.Substring(start,cuts[last].at-start));
                if(found!=null) last++;
                else
                {
                    last=i;
                    found=line.Substring(start,cuts[i].at-start);
                    if(Latin(found) && Missing.Count<4000) Missing.Add(found);
                }
                s.Append(found).Append(line,cuts[last].at,cuts[last].length);
                start=cuts[last].at+cuts[last].length;
                i=last+1;
            }
            return s.Append(tail).ToString();
        }

        // At least two Latin letters side by side. Numbers, keys and what somebody wrote in Cyrillic pass as they are.
        static bool Latin(string s)
        {
            int n=0;
            foreach(char c in s) if(c is >='a' and <='z' or >='A' and <='Z') { if(++n>1) return true; } else n=0;
            return false;
        }

        static string Whole(string s)
        {
            string bare=Bare(s),stop=bare.Length<s.Length ? "." : "";
            if(!exact.TryGetValue(bare,out string right) || right.IndexOf('{')>=0 && bare.IndexOf('{')<0)
            {
                right=Noun(bare,0);
                if(right==null)
                    foreach(var p in patterns)
                    {
                        if(!bare.StartsWith(p.first,StringComparison.OrdinalIgnoreCase)) continue;
                        var m=p.form.Match(bare);
                        if(!m.Success) continue;
                        right=Filled(p.right,m);
                        break;
                    }
                if(right==null) return null;
            }
            right=Cased(bare,right);
            // An answer that ends with a sign of its own needs no stop.
            return stop.Length>0 && right.Length>0 && right[right.Length-1] is '.' or '!' or '?' or '…' ? right : right+stop;
        }

        // Written like the English one: all large, or with the same first letter.
        static string Cased(string like,string s)
        {
            if(s.Length==0) return s;
            bool large=false,small=false;
            foreach(char c in like) { large|=char.IsUpper(c); small|=char.IsLower(c); }
            if(large && !small && like.Length>1) return s.ToUpper(culture);
            // The book has it as a heading only.
            if(small && s.Length>4 && s==s.ToUpper(culture) && s!=s.ToLower(culture)) s=s.Substring(0,1)+s.Substring(1).ToLower(culture);
            if(!char.IsLetter(like[0]) || !char.IsLetter(s[0]) || char.IsUpper(like[0])==char.IsUpper(s[0]) || !char.IsUpper(like[0]) && Names_(s)) return s;
            return (char.IsUpper(like[0]) ? char.ToUpper(s[0],culture) : char.ToLower(s[0],culture))+s.Substring(1);
        }
        static bool Names_(string s) => s.StartsWith("Степан",StringComparison.Ordinal);
        static readonly CultureInfo culture=CultureInfo.InvariantCulture;

        // "the television", "a fuel can". 0: who, 1: whom, 2: of whom. Null: nobody knows it.
        static string Noun(string s,int form)
        {
            string name=s;
            foreach(string article in new[]{"the ","a ","an "})
                if(name.StartsWith(article,StringComparison.OrdinalIgnoreCase)) { name=name.Substring(article.Length); break; }
            if(nouns.TryGetValue(name,out var forms)) return forms[form];
            // "the television and the clock", "three pumps, a stove"
            foreach(string seam in new[]{", "," and "})
            {
                int at=name.IndexOf(seam,StringComparison.Ordinal);
                if(at<=0) continue;
                string a=Noun(name.Substring(0,at),form),b=Noun(name.Substring(at+seam.Length),form);
                if(a!=null && b!=null) return a+(seam==", " ? ", " : " і ")+b;
            }
            return null;
        }

        // {0} the words, {0:a} whom, {0:g} of whom, {0:one/few/many} the word that goes with this number.
        static readonly Regex holes=new(@"\{(\d)(?::([^}]+))?\}",RegexOptions.CultureInvariant);
        static string Filled(string right,Match m) => holes.Replace(right,h=>
        {
            string value=m.Groups["h"+h.Groups[1].Value].Value,how=h.Groups[2].Value;
            if(how.IndexOf('/')>0) return Count(value,how.Split('/'));
            if((how is "a" ? Noun(value,1) : how is "g" ? Noun(value,2) : null) is string bent) return bent;
            return Line(value);
        });

        static string Count(string value,string[] words)
        {
            value=Line(value);
            int n=0;
            foreach(char c in value) if(char.IsDigit(c)) n=Mathf.Min(n*10+c-'0',1000000);
            int ten=n%10,hundred=n%100;
            return words[ten==1 && hundred!=11 ? 0 : ten is >1 and <5 && hundred is <12 or >14 ? 1 : words.Length-1];
        }

        // For the check of the book: everything the English side promises is there on the other side, and nothing else.
        internal static IEnumerable<string> Faults()
        {
            Read();
            foreach(string book in CampaignUkrainian.Books)
                foreach(string raw in book.Split('\n'))
                {
                    int at=raw.IndexOf(" => ",StringComparison.Ordinal);
                    if(at<0) { if(raw.Trim().Length>0) yield return "no arrow: "+raw.Trim(); continue; }
                    string left=raw.Substring(0,at),right=raw.Substring(at+4);
                    foreach(Match hole in Regex.Matches(right,@"\{(\d)"))
                        if(left.IndexOf("{"+hole.Groups[1].Value,StringComparison.Ordinal)<0) yield return "a hole from nowhere: "+raw.Trim();
                    foreach(char c in right) if(c is 'ы' or 'э' or 'ъ' or 'ё') { yield return "not Ukrainian: "+raw.Trim(); break; }
                }
        }
    }
}
