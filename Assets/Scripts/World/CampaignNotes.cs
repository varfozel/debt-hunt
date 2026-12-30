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
            new("Notebook by the bunk",
                "The cabin is yours now, until you settle up.\n\nWhat fits a pocket won't save you. The good things are heavy, broken and far away. Take the cart, bring them home and mend them at the bench. "+
                "It needs the generator, a few spare parts and a steady hand. Clean work pays better than quick work.\n\nThe beast hears the work. While there is power it won't get through the fence, but every time it tries, the fence drinks fuel. "+
                "In the end it goes for the best thing you have.\n\nStepan Huk, ranger"),
            new("Shift log at the sawmill",
                "Shift 14. The boss pays for sawing at night only, when nobody counts the logs. Filled the tank, sawed for a minute, got a hundred and eighty. Ivan says you could hear it all the way to the village.\n\n"+
                "Then he went back for his gloves. We found the gloves.\n\nThe good machines are all still out here. A drill press takes two men, or one and a cart. Nobody has come for them.\n\n"+
                "And walk past the crows by the road, don't run. You can hear them scream from a hundred meters."),
            new("Sheet of paper by the receiver",
                "The winding has burned out again, it needs a copper coil. Without it the mast is silent, and so are the radios.\n\n"+
                "I watched the ravens from up here. By day they circle over the place where it sleeps. First that was always the den. Now it lies down where the most is left to carry off, as if it knew what we come for.\n\n"+
                "Last night somebody pressed the button and breathed into the radio. For a long time. Then it said my name in Stepan's voice.\n\nStepan has been gone since Thursday.\n\nOlya"),
            new("Letter without an envelope",
                "Mom, we're all fine here. We eat porridge out of tins. At night we shut the door, and when it comes Dad leans on it with his whole back. He says it isn't stronger than him, it only has more time.\n\n"+
                "Yesterday it got in. We sat in the dark, in the corner far from the door, and kept quiet. It took the television and went. It never looked at us.\n\n"+
                "You don't need to come. We'll come to you instead, once they fix the truck."),
            new("Waybill at the depot",
                "Containers sealed until the owner arrives. The owner never arrived, and there are no keys.\n\n"+
                "Tools or an axe will break a seal, one for each container, and you won't get them back. The crash can be heard fifty meters away.\n\n"+
                "Open it, take what is there and leave. Don't sort it on the spot. Petro sorted it on the spot."),
            new("Torn page",
                "By day I still remember my name. That is why I write by day.\n\nA bite doesn't close by itself. As long as it bleeds, it can smell you wherever you hide. "+
                "A brew of three mushrooms stops it. They grow far from the cabin, and I was too tired to go far.\n\nNow I sleep here. Keep quiet. If I wake up, it won't be me anymore.\n\nS."),
            new("Writing on a board, the lookout",
                "You can see everything from up here, even in fog. Light the lamp, and everyone can see you, too. We lit it for our own, so they would know where to go. The beast came as well.\n\n"+
                "It doesn't climb the ladder. It takes hold of it and shakes. In forty seconds nobody can hold on any longer. Come down before that, or throw a light in its eyes.\n\n"+
                "Yesterday a light went by down there. Steady, it never swayed once. People don't walk like that. Don't follow it."),
            new("Diary page, the camp",
                "A fire holds it off better than a fence. It circles, its eyes shine, but it won't come closer.\n\n"+
                "The trouble is, there is brushwood for a minute and a half, and it can see a fire from far away. So you are the one who calls it, and you are the one who won't let it in.\n\n"+
                "Oleh says it won't work twice in one night. We are not going to find out. In the rain it won't burn at all."),
            new("Price list under the shelter",
                "I take what fits a pocket. I pay half. I have a can of fuel, one a day, for those who ask nicely and pay first.\n\n"+
                "Heavy things I don't touch. Somebody always comes for them at night, and it isn't the owner.\n\n"+
                "I don't recommend haggling after sunset, not for your sake and not for mine."),
            new("Note under a windshield wiper",
                "She still runs. She needs old tools, a can of fuel, and the insides of something electric, a television or a stove. She takes about a minute to warm up, and the whole forest hears it.\n\n"+
                "They watch the road until the fifth night. After that they think you're dead.\n\nWe all go, or nobody goes.\n\nIf you are reading this and the truck is still here, we waited too long for somebody. "+
                "Don't wait.\n\nNo. Wait."),
            new("Notches on a doorpost",
                "There is an axe on the nail, take it. I won't need it where I'm going.\n\nIt sticks in the thing and you are left with empty hands, but you have three seconds. "+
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
        const int w=256,h=362;
        static Texture2D Handwriting(int note)
        {
            var sheet=new Texture2D(w,h,TextureFormat.RGBA32,true) {name="Note "+note,wrapMode=TextureWrapMode.Clamp,anisoLevel=4};
            sheet.SetPixels32(CampaignDrafts.Take("Note "+note,()=>Written(note)));
            sheet.Apply(true,true);
            return sheet;
        }

        // Runs on any thread.
        internal static Color32[] Written(int note)
        {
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
            return px32;
        }
    }
}
