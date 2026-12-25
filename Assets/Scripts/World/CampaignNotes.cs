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

        // The order follows WorldPoi.Kind. The last one lies in a second house of the settlement.
        public static readonly Note[] All=
        {
            new("Зошит на столі у хатині",
                "Хатина тепер твоя, доки не розрахуєшся.\n\nГенератор за рогом тримає паркан. Є струм, є межа, і звір її не переступить. "+
                "Але генератор гуде, і звір завжди знає, де ти. Пальне бережи на ніч.\n\nЗнайдене в лісі продавай на верстаку, гроші клади на стіл. "+
                "Він приїде на третій ранок. Він завжди приїздить.\n\nСтепан Гук, лісник"),
            new("Журнал змін на лісопилці",
                "Зміна 14. Залили каністру, пиляли хвилину, отримали сто вісімдесят. Іван каже, що чути було аж у селищі.\n\n"+
                "Увечері він повернувся по рукавиці. Рукавиці ми знайшли.\n\nВідтепер пиляємо тільки вдень і тільки коли є куди бігти. "+
                "І повз ворон біля дороги ходіть кроком. Їхній крик чути далі за пилу."),
            new("Листок біля приймача",
                "Обмотка знову згоріла, потрібна мідна котушка. Без неї щогла мовчить, і рації теж.\n\n"+
                "Коли працює, я ловлю місто: там кажуть, що завтра братимуть дорожче. А вчора вночі хтось натиснув кнопку й дихав у рацію. Довго. "+
                "Потім назвав моє ім’я Степановим голосом.\n\nСтепана немає з четверга.\n\nОля"),
            new("Лист без конверта",
                "Мамо, у нас усе добре. Їмо кашу з бляшанок. На ніч зачиняємо двері й підпираємо їх залізякою: тоді він б’ється, але не заходить.\n\n"+
                "Тато каже не світити у вікна. Сусіди світили.\n\nПриїздити не треба. Краще ми до вас, коли полагодять машину."),
            new("Накладна на складі",
                "Контейнери опломбовано до приїзду власника. Власник не приїхав, ключів немає.\n\n"+
                "Пломбу беруть інструменти або сокира, по одному на контейнер, і назад їх не отримаєш. Гуркіт такий, що чути за півсотні метрів.\n\n"+
                "Відчинив, забирай і йди. Не сортуй на місці. Петро сортував."),
            new("Вирвана сторінка",
                "Удень я ще пам’ятаю, як мене звати. Тому пишу вдень.\n\nУкус гоїть відвар із трьох грибів. Я знав це, я сам казав іншим. "+
                "Але того тижня грибів не було, а борг був.\n\nТепер я сплю тут. Не шуми. Якщо прокинусь, це буду вже не я.\n\nС."),
            new("Напис на дошці, вежа",
                "Звідси видно все, навіть у туман. Засвітиш лампу, і тебе теж видно звідусіль. Ми світили своїм, щоб знали, куди йти. Звір теж приходив.\n\n"+
                "На драбину він не лізе. Стоїть унизу й чекає, доки догорить. Горить вона півтори хвилини.\n\n"+
                "Учора внизу йшов ліхтар. Рівно, ні разу не хитнувся. Люди так не ходять. Не йдіть за ним."),
            new("Сторінка щоденника, табір",
                "Вогнище тримає його краще за паркан. Ходить колом, очі світяться, а ближче не йде.\n\n"+
                "Біда в тому, що хмизу тут на півтори хвилини, а вогонь він бачить здалеку. Виходить, сам кличеш і сам не пускаєш.\n\n"+
                "Олег каже, що двічі за ніч це не спрацює. Перевіряти не будемо. У дощ воно не горить узагалі."),
            new("Цінник під навісом",
                "Беру все. Плачу половину. Не подобається, неси до хатини, тут недалеко, лісом.\n\n"+
                "Торгуватись після заходу сонця не раджу ні тобі, ні собі.\n\n"+
                "Золотий злиток краще віддай тому, що їздить на вантажівці. Він спише за нього більше, ніж дадуть на верстаку. Любить блискуче."),
            new("Записка під двірником",
                "Машина жива. Бракує котушки, інструментів і каністри. Прогрівається секунд двадцять і реве на весь ліс.\n\n"+
                "Поїдемо всі разом або ніхто.\n\nЯкщо ти це читаєш, а машина стоїть, значить, ми чекали на когось надто довго. "+
                "Не чекай.\n\nНі. Чекай."),
            new("Зарубки на одвірку",
                "Сокира висить, бери. Щоранку вішаю нову, сам не знаю навіщо.\n\nВона застрягає в ньому, і ти лишаєшся з порожніми руками, зате маєш три секунди. "+
                "Три секунди це багато. Я за три секунди добіг до дверей.\n\nСписом краще, але сліпого. Спершу фаєр в очі, потім спис."),
            new("Остання сторінка",
                "Я знаю, чому він дає в борг саме нам. Боржників ніхто не шукає.\n\n"+
                "Ліс треба годувати, інакше звір вийде до траси, а там його дорога. Хто не приніс грошей, той лишається на ніч без паркана. "+
                "Збереш усе, і він тебе відпустить. Слово він тримає.\n\nАле звір лишиться. І після тебе в хатині буде хтось інший. "+
                "Степан колись теж був просто боржником.")
        };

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
