using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    // The other language: -dhtest words -dhlang uk. With -dhwords FILE every line of that file is translated into words.txt.
    // -dhlang uk works with every scenario, what found no translation is in missing.txt of its folder.
    internal sealed partial class CampaignAutotest
    {
        internal static string Speaks => Argument("-dhlang","en");

        IEnumerable<Step> Words_()
        {
            yield return Do("the book",30,Book_());
            if(Argument("-dhwords")!=null) yield return Do("a list",120,List_());
            // With --window there are pictures of every page.
            if(Blind || Application.isBatchMode) yield break;
            yield return Do("the front pages",60,Fronts_());
            yield return Must("enter",600,Enter(report.seed));
            yield return Do("the pages inside",120,Pages_());
            yield return Do("another window",60,Resized_());
            yield return Do("leave",120,LeaveIfInside());
        }

        IEnumerator Book_()
        {
            var faults=CampaignWords.Faults().ToArray();
            Check("the book is written properly",faults.Length==0,string.Join("; ",faults.Take(20)));
            CampaignWords.Now=Tongue.Ukrainian;
            foreach(var (english,ukrainian) in new[]
            {
                ("Take the television. It fits a pocket","Взяти телевізор. Влізе в кишеню"),("[E] Lift the water pump. As found $20, mended $130","[E] Підняти водяний насос. Зараз $20, після ремонту $130"),
                ("Carry the iron stove to the bench","Віднеси до верстака чавунну піч"),("21 heavy pieces are still there","Там ще 21 важка річ"),("3 heavy pieces are still there","Там ще 3 важкі речі"),
                ("12 heavy pieces are still there","Там ще 12 важких речей"),("NIGHT 2 OF 6","НІЧ 2 З 6"),("It took the television and broke the pump.","Він забрав телевізор і зламав насос."),
                ("$360 due by dawn of day 3, $2400 in all","$360 до світанку дня 3, усього $2400"),("Оленка is on the cart","На візку: Оленка")
            }) Same(english,CampaignWords.T(english),ukrainian);
            CampaignWords.Now=Tongue.English;
            Same("English stays English",CampaignWords.T("Take the television"),"Take the television");
            CampaignWords.Now=Tongue.Ukrainian;
            yield break;
        }

        IEnumerator Portrait(string name)
        {
            yield return Rest(1);
            ScreenCapture.CaptureScreenshot(Path.Combine(Pictures,name+".png"));
            yield return Frames(3);
        }

        IEnumerator Fronts_()
        {
            const System.Reflection.BindingFlags any=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance;
            var lobby=typeof(WorldExplorer).GetFields(any).First(f=>f.FieldType==typeof(CampaignLobby)).GetValue(session);
            var turn=typeof(CampaignLobby).GetMethod("Turn",any);
            foreach(var page in System.Enum.GetValues(turn.GetParameters()[0].ParameterType))
            {
                turn.Invoke(lobby,new[]{page});
                yield return Portrait("a_"+page);
            }
        }

        IEnumerator Pages_()
        {
            yield return Portrait("b_yard");
            paused=true;
            foreach(var page in new[]{CampaignMenu.Page.Pause,CampaignMenu.Page.Settings,CampaignMenu.Page.Shop,CampaignMenu.Page.Board,CampaignMenu.Page.Journal,CampaignMenu.Page.Doorpost})
            {
                CampaignMenu.Show(page);
                yield return Portrait("c_"+page);
                CampaignMenu.Close();
                yield return Frames(3);
            }
            CampaignMenu.Read(0);
            yield return Portrait("c_Note");
            CampaignMenu.Close();
            yield return Frames(3);
            CampaignWords.Now=Tongue.English;
            yield return Portrait("d_yard_english");
            CampaignMenu.Show(CampaignMenu.Page.Board);
            yield return Portrait("d_board_english");
            CampaignWords.Now=Tongue.Ukrainian;
            yield return Portrait("d_board_again");
            CampaignMenu.Close();
            yield return Frames(3);
            paused=false;
        }

        // There and back leaves every text in the memory of the engine. Only a window of another size has them all made anew.
        IEnumerator Resized_()
        {
            int wide=Screen.width,tall=Screen.height,broken=0;
            void Hear(string text,string trace,LogType type) { if(type==LogType.Exception) broken++; }
            Application.logMessageReceived+=Hear;
            paused=true;
            CampaignMenu.Show(CampaignMenu.Page.Settings);
            yield return Frames(5);
            foreach(var tongue in new[]{Tongue.English,Tongue.Ukrainian,Tongue.English,Tongue.Ukrainian})
            {
                CampaignWords.Now=tongue;
                yield return Frames(5);
            }
            Screen.SetResolution(1600,900,FullScreenMode.Windowed);
            yield return Portrait("e_settings_larger");
            Check("the window has another size",Screen.width!=wide,Screen.width);
            CampaignMenu.Show(CampaignMenu.Page.Pause);
            yield return Portrait("e_pause_larger");
            Screen.SetResolution(wide,tall,FullScreenMode.Windowed);
            yield return Portrait("e_pause_again");
            CampaignMenu.Close();
            yield return Frames(3);
            paused=false;
            Application.logMessageReceived-=Hear;
            Same("texts that could not be drawn",broken,0);
        }

        IEnumerator List_()
        {
            File.WriteAllLines(Path.Combine(folder,"words.txt"),File.ReadAllLines(Argument("-dhwords")).Select(l=>l+"  =  "+CampaignWords.T(l.Replace("\\n","\n")).Replace("\n","\\n")));
            yield break;
        }
    }
}
