using System;
using System.Collections.Generic;
using Mirror;
using UnityEngine;
using static DebtHunt.World.CampaignSkin;

namespace DebtHunt.World
{
    // Settings and the list of keys. The lobby shows the same two pages.
    public sealed partial class CampaignMenu
    {
        internal static class Settings
        {
            static readonly string[] qualities={"Low","Medium","High"}, windows={"Borderless","Full screen","Window"},
                marks={"All","Fewer","None"};
            static readonly List<Vector2Int> sizes=new();
            static string[] devices=Array.Empty<string>();
            static int size,window,device;
            static AudioClip heard;
            static string listens;
            static float level,peak;
            static readonly float[] wave=new float[1024];

            internal static void Open()
            {
                sizes.Clear();
                foreach(var r in Screen.resolutions)
                {
                    var one=new Vector2Int(r.width,r.height);
                    if(r.width>=1280 && r.height>=720 && !sizes.Contains(one)) sizes.Add(one);
                }
                var now=new Vector2Int(Screen.width,Screen.height);
                if(!sizes.Contains(now)) sizes.Add(now);
                sizes.Sort((a,b)=>a.x!=b.x ? a.x-b.x : a.y-b.y);
                size=sizes.IndexOf(now);
                window=CampaignProfile.Window;
                devices=Microphone.devices;
                // A headset that is not plugged in is shown as the usual one, but stays chosen until somebody picks another.
                device=Array.IndexOf(devices,CampaignProfile.Microphone)+1;
            }

            internal static void Close()
            {
                Listen(false);
                CampaignProfile.Save();
            }

            // --- microphone ---------------------------------------------------------------------

            static bool Networked => NetworkServer.active || NetworkClient.active;

            static void Listen(bool on)
            {
                if(heard)
                {
                    Microphone.End(listens);
                    UnityEngine.Object.Destroy(heard);
                }
                heard=null;
                level=peak=0;
                if(!on || devices.Length==0) return;
                listens=device>0 ? devices[device-1] : null;
                heard=Microphone.Start(listens,true,1,16000);
            }

            // Loudness of the last sixteenth of a second, on a scale the ear would agree with.
            static void Measure()
            {
                int at=Microphone.GetPosition(listens);
                if(at<=0) return;
                heard.GetData(wave,(at-wave.Length+heard.samples)%heard.samples);
                float sum=0;
                foreach(float v in wave) sum+=v*v;
                float loud=Mathf.Clamp01(1+Mathf.Log10(Mathf.Sqrt(sum/wave.Length)+.0001f)/2.4f);
                float dt=Time.unscaledDeltaTime;
                level=loud>level ? loud : Mathf.MoveTowards(level,loud,dt*1.6f);
                peak=level>peak ? level : Mathf.MoveTowards(peak,level,dt*.35f);
            }

            // --- the page -----------------------------------------------------------------------

            static void Head(ref float y,float x,string text)
            {
                Write(new Rect(x,y,400,40),text,Face.Strong,26,Pale);
                y+=54;
            }

            static float Line(ref float y,float x,float wide,int id,string name,string value,float now,float min,float max,float grain)
            {
                Write(new Rect(x,y,wide-90,30),name,Face.Text,21,Pale,TextAnchor.MiddleLeft);
                Write(new Rect(x+wide-90,y,90,30),value,Face.Text,21,Muted,TextAnchor.MiddleRight);
                now=Slider(id,new Rect(x,y+31,wide,28),now,min,max,grain);
                y+=74;
                return now;
            }

            static bool Switch(ref float y,float x,float wide,int id,string name,bool on)
            {
                Write(new Rect(x,y,wide-76,40),name,Face.Text,21,Pale,TextAnchor.MiddleLeft);
                on=Toggle(id,new Rect(x,y,wide,40),on);
                y+=56;
                return on;
            }

            static int Pick(ref float y,float x,float wide,int id,string name,string value,int index,int count,float part=.56f)
            {
                Write(new Rect(x,y,wide*(1-part)-10,44),name,Face.Text,21,Pale,TextAnchor.MiddleLeft);
                index=Choice(id,new Rect(x+wide*(1-part),y,wide*part,44),value,index,count);
                y+=58;
                return index;
            }

            static readonly Dictionary<int,string> percents=new();
            static string Percent(float v)
            {
                int n=Mathf.RoundToInt(v*100);
                return percents.TryGetValue(n,out var s) ? s : percents[n]=n+"%";
            }
            static readonly Dictionary<int,string> degrees=new();
            static string Degrees(float v)
            {
                int n=Mathf.RoundToInt(v);
                return degrees.TryGetValue(n,out var s) ? s : degrees[n]=n+"°";
            }
            static readonly Dictionary<Vector2Int,string> shapes=new();
            static string Shape(Vector2Int v) => shapes.TryGetValue(v,out var s) ? s : shapes[v]=$"{v.x} × {v.y}";

            internal static void Draw(Rect area)
            {
                if(sizes.Count==0) Open();
                float gap=Mathf.Min(96,area.width*.08f),wide=(area.width-gap)*.5f,x=area.x,y=area.y;

                Head(ref y,x,"Sound");
                CampaignProfile.Volume=Line(ref y,x,wide,40,"Master volume",Percent(CampaignProfile.Volume),CampaignProfile.Volume,0,1,.01f);
                CampaignProfile.Music=Line(ref y,x,wide,41,"Music",Percent(CampaignProfile.Music),CampaignProfile.Music,0,1,.01f);
                y+=14;
                Head(ref y,x,"Voice");
                CampaignProfile.Voice=Switch(ref y,x,wide,42,"Voice chat",CampaignProfile.Voice);
                if(CampaignProfile.Voice)
                {
                    CampaignProfile.VoiceVolume=Line(ref y,x,wide,43,"Voice volume",Percent(CampaignProfile.VoiceVolume),
                        CampaignProfile.VoiceVolume,0,1.5f,.01f);
                    string name=devices.Length==0 ? "Not found" : device==0 ? "Default" : Short(devices[device-1],Face.Text,21,wide*.62f-84);
                    int chosen=Pick(ref y,x,wide,44,"Microphone",name,device,devices.Length+1,.62f);
                    if(chosen!=device)
                    {
                        device=chosen;
                        CampaignProfile.Microphone=device>0 ? devices[device-1] : "";
                        if(heard) Listen(true);
                    }
                    Test(x,y,wide);
                    // Below the test, which belongs to the microphone.
                    y+=60;
                    CampaignProfile.Repeats=Switch(ref y,x,wide,46,"The forest may repeat voices",CampaignProfile.Repeats);
                }
                else if(heard) Listen(false);
                // The one line that is the same in every language.
                y+=6;
                CampaignWords.Now=(Tongue)Pick(ref y,x,wide,47,"Language",CampaignWords.Names[(int)CampaignWords.Now],(int)CampaignWords.Now,CampaignWords.Names.Length,.62f);

                x=area.x+wide+gap;
                y=area.y;
                Head(ref y,x,"Camera");
                CampaignProfile.Sensitivity=Line(ref y,x,wide,50,"Mouse sensitivity",Percent(CampaignProfile.Sensitivity),
                    CampaignProfile.Sensitivity,CampaignProfile.SenseMin,CampaignProfile.SenseMax,.05f);
                CampaignProfile.Fov=Line(ref y,x,wide,51,"Field of view",Degrees(CampaignProfile.Fov),
                    CampaignProfile.Fov,CampaignProfile.FovMin,CampaignProfile.FovMax,1);
                CampaignProfile.HeadBob=Switch(ref y,x,wide,52,"Camera sway and shake",CampaignProfile.HeadBob);
                y+=14;
                Head(ref y,x,"Picture");
                CampaignProfile.Quality=Pick(ref y,x,wide,53,"Quality",qualities[CampaignProfile.Quality],CampaignProfile.Quality,3);
                window=Pick(ref y,x,wide,54,"Display",windows[window],window,3);
                size=Pick(ref y,x,wide,55,"Resolution",Shape(sizes[size]),size,sizes.Count);
                // On a fast screen the first step draws an even part of what it could show.
                int beat=CampaignProfile.Beat,pace=CampaignProfile.Frames;
                string many=pace==2 ? "No limit" : CampaignProfile.Refresh/(pace==0 ? beat : 1)+" FPS";
                CampaignProfile.Frames=beat>1 ? Pick(ref y,x,wide,56,"Frame rate",many,pace,3) : 2*Pick(ref y,x,wide,56,"Frame rate",many,pace/2,2);
                HudMarks.Level=Pick(ref y,x,wide,58,"Marks on the screen",marks[HudMarks.Level],HudMarks.Level,3);
                // Trying a size out would throw the window about at every step, so it waits for a yes.
                if(sizes[size]==new Vector2Int(Screen.width,Screen.height) && window==CampaignProfile.Window) return;
                if(Button(57,new Rect(x+wide*.44f,y+4,wide*.56f,48),"Apply",Look.Main,size:21))
                    CampaignProfile.Show(sizes[size].x,sizes[size].y,window);
            }

            static void Test(float x,float y,float wide)
            {
                if(devices.Length==0)
                {
                    Write(new Rect(x,y,wide,30),"Plug in a microphone and open the settings again.",Face.Text,19,Muted);
                    return;
                }
                // In a game with friends the voice chat already listens. A second ear on the same device would cut it off.
                if(Networked)
                {
                    var me=NetworkClient.localPlayer;
                    bool speaks=me && CampaignVoice.Talking(me.netId);
                    Sign(Icon.Mic,new Rect(x,y+6,30,30),speaks ? Amber : Fade(Muted,.6f));
                    Write(new Rect(x+42,y,wide-42,42),speaks ? "Your friends hear you." : "Hold V and speak. The icon lights up.",Face.Text,20,
                        speaks ? Pale : Muted,TextAnchor.MiddleLeft);
                    return;
                }
                float button=wide*.44f;
                if(Button(45,new Rect(x,y,button,46),heard ? "Stop" : "Test",icon:Icon.Mic,size:20)) Listen(!heard);
                var bar=new Rect(x+button+24,y+18,wide-button-24,10);
                if(heard && Event.current.type==EventType.Repaint) Measure();
                Bar(bar,level,Color.Lerp(Muted,Amber,Mathf.Clamp01(level*1.6f)));
                if(peak>.02f) Fill(new Rect(bar.x+bar.width*Mathf.Min(peak,.995f),bar.y-3,3,16),Fade(Pale,.8f));
            }

            // --- keys ---------------------------------------------------------------------------

            // Legs, light and voice on the left, hands on the right.
            static readonly (string[] keys,string what)[] keyboard=
            {
                (new[]{"W","A","S","D"},"Walk"),
                (new[]{"Shift"},"Run, and be heard"),
                (new[]{"Ctrl"},"Crouch: quiet, hard to see"),
                (new[]{"Space"},"Jump, or climb over a rail"),
                (new[]{"F"},"Flashlight"),
                (new[]{"Q"},"Whistle. The wolf hears it, too"),
                (new[]{"V"},"Talk to those nearby"),
                (new[]{"B"},"Radio, once the mast works"),
                (new[]{"Tab"},"Journal. Hold: cash, fuel, jobs"),
                (new[]{"E"},"Take, open, read. Hold it to work"),
                (new[]{Left},"Use what you hold, or throw it"),
                (new[]{Middle},"Show friends a place"),
                (new[]{"RMB"},"Hold to inspect loot"),
                (new[]{"X"},"Strap cargo, fit part. Shift: donor"),
                (new[]{"1","2","3","4"},"Slot, or scroll. Backpack: 5-8"),
                (new[]{"G"},"Drop it. Shift: all of it"),
                (new[]{"R"},"Unload the cart, sell at the bench"),
                (new[]{"Esc"},"Pause"),
                (new[]{"Space","Shift"},"As a raven: up and down")
            };
            const string Left="mouse left",Middle="mouse middle";

            // A mouse is known faster as a picture than as a word on a key.
            static void Click(float x,float y,bool middle)
            {
                var r=new Rect(x-6,y-25,50,50);
                Sign(HudIcon.Mouse,r,Pale);
                if(middle) Round(new Rect(r.center.x-3,r.center.y-17,6,12),3,Amber);
                else Sign(HudIcon.MouseLeft,r,Amber);
            }

            internal static float Keys(Rect area)
            {
                // In a 4:3 window the words move closer to the keys. What is still too long makes all of them a little smaller,
                // so that every line stays one line.
                bool narrow=area.width<1060;
                float gap=narrow ? 44 : 60,hand=narrow ? 184 : 204,wide=(area.width-gap)*.5f,pitch=62,size=21;
                foreach(var line in keyboard) size=Fits(line.what,size,wide-hand);
                int half=(keyboard.Length+1)/2;
                for(int i=0;i<keyboard.Length;i++)
                {
                    float x=area.x+(i/half)*(wide+gap),y=area.y+i%half*pitch;
                    float at=x;
                    foreach(string key in keyboard[i].keys)
                        if(key==Left || key==Middle) Click(at,y+pitch*.5f,key==Middle);
                        else at+=Cap(at,y+pitch*.5f,key,19)+7;
                    Write(new Rect(x+hand,y,wide-hand,pitch),keyboard[i].what,Face.Text,size,Pale,TextAnchor.MiddleLeft,true);
                    if(i%half>0) Rule(x,y,wide,.07f);
                }
                return half*pitch;
            }
        }
    }
}
