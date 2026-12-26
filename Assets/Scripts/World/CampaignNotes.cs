using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // What the people before left behind. Every sheet tells a piece of one story and one thing that keeps you alive.
    public static class CampaignNotes
    {
        public struct Note
        {
            public string title,text;
            public Note(string title,string text) { this.title=title; this.text=text; }
        }

        // The order follows WorldPoi.Kind. The twelfth lies in a second house of the settlement, the thirteenth in Stepan's safe.
        public static readonly Note[] All=
        {
            new("Notebook on the cabin table",
                "The cabin is yours now, until you settle up.\n\nThe generator around the corner feeds the fence. While there is power there is a line, and the beast won't cross it. "+
                "But the generator hums, and the beast always knows where you are. Save your fuel for the night.\n\nSell what you find in the forest at the workbench and put the money on the table. "+
                "He comes on the third morning. He always comes.\n\nStepan Huk, ranger"),
            new("Shift log at the sawmill",
                "Shift 14. Filled the tank, sawed for a minute, got a hundred and eighty. Ivan says you could hear it all the way to the village.\n\n"+
                "In the evening he went back for his gloves. We found the gloves.\n\nFrom now on we saw only by day, and only with somewhere to run. "+
                "And walk past the crows by the road, don't run. You can hear them scream from a hundred meters."),
            new("Sheet of paper by the receiver",
                "The winding has burned out again, it needs a copper coil. Without it the mast is silent, and so are the radios.\n\n"+
                "When it works I can pick up the city: they say what will sell for double tomorrow. Last night somebody pressed the button and breathed into the radio. For a long time. "+
                "Then it said my name in Stepan's voice.\n\nStepan has been gone since Thursday.\n\nOlya"),
            new("Letter without an envelope",
                "Mom, we're all fine here. We eat porridge out of tins. At night we shut the door and wedge it with a piece of iron. It slams against the door, the iron bends, and it goes away. Then we need a new piece.\n\n"+
                "Dad says not to show a light in the windows. The neighbors did.\n\nYou don't need to come. We'll come to you instead, once they fix the truck."),
            new("Waybill at the depot",
                "Containers sealed until the owner arrives. The owner never arrived, and there are no keys.\n\n"+
                "Tools or an axe will break a seal, one for each container, and you won't get them back. The crash can be heard fifty meters away.\n\n"+
                "Open it, take what is there and leave. Don't sort it on the spot. Petro sorted it on the spot."),
            new("Torn page",
                "By day I still remember my name. That is why I write by day.\n\nA brew of three mushrooms heals the bite. I knew that, I told others so myself. "+
                "But that week there were no mushrooms, and there was the debt.\n\nNow I sleep here. Keep quiet. If I wake up, it won't be me anymore.\n\nS."),
            new("Writing on a board, the lookout",
                "You can see everything from up here, even in fog. Light the lamp, and everyone can see you, too. We lit it for our own, so they would know where to go. The beast came as well.\n\n"+
                "It doesn't climb the ladder. It takes hold of it and shakes. In forty seconds nobody can hold on any longer. Come down before that, or throw a light in its eyes.\n\n"+
                "Yesterday a light went by down there. Steady, it never swayed once. People don't walk like that. Don't follow it."),
            new("Diary page, the camp",
                "A fire holds it off better than a fence. It circles, its eyes shine, but it won't come closer.\n\n"+
                "The trouble is, there is brushwood for a minute and a half, and it can see a fire from far away. So you are the one who calls it, and you are the one who won't let it in.\n\n"+
                "Oleh says it won't work twice in one night. We are not going to find out. In the rain it won't burn at all."),
            new("Price list under the shelter",
                "I take everything. I pay half. If you don't like it, carry it to the cabin, it isn't far, just through the forest.\n\n"+
                "I don't recommend haggling after sunset, not for your sake and not for mine.\n\n"+
                "A gold bar is better given to the man with the truck. He writes off more for it than the workbench pays. He likes things that shine."),
            new("Note under a windshield wiper",
                "She still runs. She needs a coil, tools and a can of fuel. She takes about a minute to warm up, and the whole forest hears it.\n\n"+
                "We all go, or nobody goes.\n\nIf you are reading this and the truck is still here, we waited too long for somebody. "+
                "Don't wait.\n\nNo. Wait."),
            new("Notches on a doorpost",
                "There is an axe on the nail, take it. I hang up a new one every morning, I don't know why.\n\nIt sticks in the thing and you are left with empty hands, but you have three seconds. "+
                "Three seconds is a lot. I made it to the door in three.\n\nA spear is better, but only when it is blind. First a flare in its eyes, then the spear."),
            new("The last page",
                "I know why he lends to us, of all people. Nobody goes looking for debtors.\n\n"+
                "The forest has to be fed. Otherwise the beast comes out to the highway, and the highway is his. Whoever doesn't bring the money spends the night without a fence. "+
                "Bring all of it, and he will let you go. He keeps his word.\n\nBut the beast stays. And after you there will be somebody else in the cabin. "+
                "Stepan was only a debtor once, too."),
            new("Letter from the safe",
                "If you are reading this, you went to all four places. Then you know the forest better by now than the man you owe.\n\n"+
                "The gold is for him. The spear is for me, if it comes to that. Don't wait for me to say your name.\n\n"+
                "One more thing. What comes out of the swamp belongs to it. Lay two of those relics in its den while it sleeps, and it stays home that night. "+
                "I tried it. In the morning they were gone, and so was the hunger.\n\nWhose hunger, I can't tell anymore.\n\nStepan")
        };

        // What he wrote on the edge of four of them: one number of the safe each.
        static readonly string[] order={"first","second","third","last"};
        internal static string Pencil(CampaignState state,int note)
        {
            if(!state) return null;
            int digit=state.Pencilled(note,out int k);
            return digit<0 ? null : $"The {order[k]} number is {digit}. S.";
        }

        // --- a sheet of paper from a distance ------------------------------------------------------

        static readonly Dictionary<int,Material> sheets=new();

        internal static Material Sheet(int note)
        {
            note=Mathf.Clamp(note,0,All.Length-1);
            if(sheets.TryGetValue(note,out var old) && old) return old;
            var paper=CampaignKit.Active.paper;
            if(!paper) return null;
            var m=new Material(paper) {name="Note "+note};
            m.SetTexture("_BaseMap",Handwriting(note));
            m.SetColor("_BaseColor",Color.white);
            return sheets[note]=m;
        }

        // Nobody can read it from where he stands, but it has as many lines and words as the real text.
        static Texture2D Handwriting(int note)
        {
            const int w=256,h=362;
            var rng=new System.Random(4211+note*97);
            float R(float a,float b) => a+(float)rng.NextDouble()*(b-a);
            var light=new float[w*h];
            var ink=new float[w*h];
            float ox=R(0,90),oy=R(0,90),foldX=R(.46f,.54f),foldY=R(.46f,.54f);
            for(int y=0;y<h;y++)
                for(int x=0;x<w;x++)
                {
                    float u=(x+.5f)/w,v=(y+.5f)/h;
                    float stain=Mathf.PerlinNoise(ox+u*2.3f,oy+v*3.1f),grain=Mathf.PerlinNoise(ox+x*.31f,oy+y*.31f);
                    float edge=Mathf.Min(Mathf.Min(u,1-u),Mathf.Min(v,1-v)*1.4f);
                    float s=.9f-.2f*Mathf.Clamp01((stain-.52f)*2.4f)+.05f*(grain-.5f)-.22f*Mathf.Exp(-edge*26);
                    s-=.1f*Mathf.Exp(-Mathf.Abs(u-foldX)*w*.55f)+.1f*Mathf.Exp(-Mathf.Abs(v-foldY)*h*.55f);
                    light[y*w+x]=s;
                }
            void Dab(float x,float y,float strength)
            {
                int cx=Mathf.RoundToInt(x),cy=Mathf.RoundToInt(y);
                for(int j=-1;j<=1;j++)
                    for(int i=-1;i<=1;i++)
                    {
                        int px=cx+i,py=cy+j;
                        if(px<0 || py<0 || px>=w || py>=h) continue;
                        float d=(px-x)*(px-x)+(py-y)*(py-y);
                        float a=strength*Mathf.Exp(-d*1.5f);
                        int k=py*w+px;
                        ink[k]=ink[k]+a*(1-ink[k]);
                    }
            }
            float slant=R(-.02f,.035f),size=R(3.2f,4.1f),line=h-34;
            foreach(string paragraph in All[note].text.Split('\n'))
            {
                float x=R(20,26);
                foreach(string word in paragraph.Split(' '))
                {
                    float width=word.Length*size*.93f;
                    if(x+width>w-18) { x=R(18,24); line-=R(13.5f,15); }
                    float phase=R(0,6),wild=R(.75f,1.25f);
                    for(float t=0;t<width;t+=.55f)
                    {
                        float a=phase+t*(2.1f/size*1.5f);
                        float up=Mathf.Sin(a)*size*.42f*wild+Mathf.Sin(a*2.7f+phase)*size*.2f;
                        if(Mathf.Repeat(t*.37f+phase,size*2.6f)<.8f) up*=2.1f;
                        Dab(x+t+Mathf.Cos(a)*size*.22f,line+up+x*slant,.62f+.2f*Mathf.Sin(t*.6f+phase));
                    }
                    x+=width+size*1.35f;
                }
                line-=R(13.5f,15);
                if(line<20) break;
            }
            var px32=new Color32[w*h];
            for(int i=0;i<px32.Length;i++)
            {
                float s=Mathf.Clamp01(light[i]),k=ink[i]*.9f;
                px32[i]=new Color32((byte)(255*Mathf.Lerp(s*.93f,.13f,k)),(byte)(255*Mathf.Lerp(s*.88f,.13f,k)),(byte)(255*Mathf.Lerp(s*.74f,.19f,k)),255);
            }
            var t2=new Texture2D(w,h,TextureFormat.RGBA32,true) {name="Note "+note,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            t2.SetPixels32(px32);
            t2.Apply(true,true);
            return t2;
        }
    }
}
