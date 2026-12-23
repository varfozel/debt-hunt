using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // File access only on selection, refresh and launch.
    sealed class CampaignLobby
    {
        readonly WorldGrid grid;
        readonly List<(int id,DateTime date)> slots=new();
        string seed,address="127.0.0.1",port="7777",issue,summary,folderError;
        int page,value;
        bool saved;
        Vector2 scroll;
        GUIStyle title,label,small,bold,field,button;
        static readonly Color Ink=new(.043f,.087f,.096f);
        static readonly Color Panel=new(.075f,.14f,.15f);
        static readonly Color Slate=new(.115f,.21f,.22f);
        static readonly Color Light=new(.9f,.93f,.88f);
        static readonly Color Muted=new(.62f,.75f,.73f);
        static readonly Color Amber=new(1,.69f,.34f);
        static readonly Color Error=new(1,.58f,.45f);
        static readonly string[] Tabs={"Соло","Створити сервер","Приєднатися"};

        public CampaignLobby(WorldGrid world)
        {
            grid=world;
            seed=world.seed.ToString();
            Refresh();
        }

        void Refresh()
        {
            slots.Clear();
            folderError=null;
            string prefix=$"world-v{WorldRecipe.Version}-";
            try
            {
                foreach(string path in Directory.EnumerateFiles(Application.persistentDataPath,prefix+"*.json"))
                {
                    string stem=Path.GetFileNameWithoutExtension(path);
                    if(int.TryParse(stem.Substring(prefix.Length),out int id) && stem==prefix+id)
                        slots.Add((id,File.GetLastWriteTime(path)));
                }
                slots.Sort((a,b)=>b.date.CompareTo(a.date));
            }
            catch(IOException) { folderError="Не вдалося прочитати каталог кампаній."; }
            catch(UnauthorizedAccessException) { folderError="Немає доступу до збережень."; }
            Select(seed);
        }

        void Select(string input)
        {
            seed=input;
            saved=false;
            issue=folderError;
            summary="";
            if(issue!=null) return;
            if(!int.TryParse(seed,out value)) { issue="Введіть ціле число від −2147483648 до 2147483647."; return; }
            saved=File.Exists(WorldCampaign.PathFor(value));
            if(!saved)
            {
                issue=grid.recipe.Problem(grid);
                summary="Нова кампанія   /   6 днів на виплату боргу";
                return;
            }
            try
            {
                var data=WorldCampaign.ReadSlot(value,grid);
                string target=data.debt>0 ? $" із {data.debt:N0} $" : "";
                summary=$"{(data.night?"Ніч":"День")} {Math.Max(1,data.day)}   ·   {data.balance:N0} $"+target;
                if(data.paid) summary+="   ·   Борг сплачено";
            }
            catch(InvalidOperationException ex) { issue=ex.Message; }
            catch(Exception) { issue="Не вдалося прочитати кампанію. Виберіть інший код світу."; }
        }

        void Styles()
        {
            GUIStyle Font(int size,FontStyle weight=FontStyle.Normal) =>
                new(GUI.skin.label){fontSize=size,fontStyle=weight,alignment=TextAnchor.MiddleLeft,
                    wordWrap=true,padding=new RectOffset(),richText=false};
            title=Font(39,FontStyle.Bold);
            label=Font(16);
            small=Font(13);
            bold=Font(16,FontStyle.Bold);
            button=Font(16,FontStyle.Bold);
            button.alignment=TextAnchor.MiddleCenter;
            field=new GUIStyle(GUI.skin.textField){fontSize=18,alignment=TextAnchor.MiddleLeft,
                padding=new RectOffset(12,8,2,2)};
        }

        static void Fill(Rect rect,Color color)
        {
            var old=GUI.color;
            GUI.color=color;
            GUI.DrawTexture(rect,Texture2D.whiteTexture);
            GUI.color=old;
        }

        static void Text(Rect rect,string text,GUIStyle style,Color color)
        {
            style.normal.textColor=color;
            GUI.Label(rect,text,style);
        }

        bool Button(Rect rect,string caption,bool active=false,bool enabled=true)
        {
            bool over=enabled && rect.Contains(Event.current.mousePosition);
            Fill(rect,!enabled ? Panel : active ? (over ? Color.Lerp(Amber,Light,.24f) : Amber) :
                over ? Color.Lerp(Slate,Muted,.18f) : Slate);
            Text(rect,caption,button,enabled ? active ? Ink : Light : Muted);
            return enabled && GUI.Button(rect,GUIContent.none,GUIStyle.none);
        }

        public void Draw(WorldExplorer session,bool busy,string message,bool failed)
        {
            if(title==null) Styles();
            var matrix=GUI.matrix;
            float scale=Mathf.Min(Screen.width/936f,Screen.height/580f,1.35f);
            if(scale<=0) return;
            Fill(new Rect(0,0,Screen.width,Screen.height),Ink);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-884*scale)/2,(Screen.height-520*scale)/2,0),
                Quaternion.identity,new Vector3(scale,scale,1));
            Fill(new Rect(0,12,5,42),Amber);
            Text(new Rect(21,0,360,64),"DEBT HUNT",title,Light);
            Text(new Rect(610,10,274,22),$"КАРТА   {grid.size} × {grid.size} м",bold,Light);
            Text(new Rect(610,34,274,22),$"Генератор v{WorldRecipe.Version}     /     LAN v{WorldNetworkManager.Protocol}",small,Muted);
            Fill(new Rect(0,76,884,2),Slate);
            if(busy)
            {
                Text(new Rect(0,128,860,50),failed ? "Запуск перервано" : "Підготовка експедиції",title,failed ? Error : Light);
                Text(new Rect(0,184,850,124),message,label,failed ? Error : Muted);
                if(!failed)
                {
                    Fill(new Rect(0,322,884,4),Slate);
                    Fill(new Rect(Mathf.PingPong(Time.realtimeSinceStartup*230,758),322,126,4),Amber);
                }
                if(Button(new Rect(0,376,320,50),"Повернутися до меню     F10")) session.ReturnToMenu();
            }
            else Options(session);
            Text(new Rect(0,472,884,38),"E   Взаємодія        F   Ліхтарик        G   Кинути предмет        F8   Продуктивність        F10   Меню",small,Muted);
            GUI.matrix=matrix;
        }

        void Options(WorldExplorer session)
        {
            for(int i=0;i<3;i++)
                if(Button(new Rect(i*178,102,170,44),Tabs[i],i==page))
                {
                    page=i;
                    GUI.FocusControl(null);
                }
            if(page==2)
            {
                Text(new Rect(0,174,340,22),"АДРЕСА ХОСТА",small,Muted);
                address=GUI.TextField(new Rect(0,202,370,44),address,96,field);
                Text(new Rect(382,174,144,22),"ПОРТ UDP",small,Muted);
                port=GUI.TextField(new Rect(382,202,144,44),port,5,field);
            }
            else
            {
                Text(new Rect(0,174,350,22),"КОД СВІТУ",small,Muted);
                string input=GUI.TextField(new Rect(0,202,330,44),seed,11,field);
                if(input!=seed) Select(input);
                if(Button(new Rect(342,202,184,44),"Випадковий"))
                {
                    GUI.FocusControl(null);
                    Select(WorldRecipe.RandomSeed().ToString());
                }
            }
            if(page==1)
            {
                Text(new Rect(0,257,152,44),"Порт UDP",label,Muted);
                port=GUI.TextField(new Rect(162,257,168,44),port,5,field);
                Text(new Rect(348,257,176,44),"До 4 гравців",label,Muted);
            }
            bool portOK=ushort.TryParse(port,out ushort udp) && udp!=0;
            string error=page==2 ? null : issue;
            if(page!=0 && !portOK) error="Введіть порт UDP від 1 до 65535.";
            if(page==2 && string.IsNullOrWhiteSpace(address)) error="Введіть адресу хоста.";
            Text(new Rect(0,306,524,72),error ?? (page==2 ?
                "Карту та прогрес команди завантажить хост." : summary),label,error!=null ? Error : Light);
            string action=page==2 ? "Приєднатися" : page==1 ? saved ? "Продовжити як хост" : "Створити сервер" :
                saved ? "Продовжити соло" : "Почати соло";
            if(Button(new Rect(0,390,526,56),action,true,error==null))
                session.Launch(page==2 ? "join" : page==1 ? "host" : "solo",value,address.Trim(),udp);
            Fill(new Rect(552,102,332,344),Panel);
            if(page==2)
            {
                Text(new Rect(572,116,290,42),"МЕРЕЖЕВА ГРА",bold,Amber);
                Text(new Rect(572,168,284,164),"Використовуйте однакові збірки гри. Введіть локальну IP-адресу хоста й узгоджений порт.\n\nДля двох запусків на одному ПК введіть 127.0.0.1.",label,Light);
                return;
            }
            Text(new Rect(570,113,185,36),"ЗБЕРЕЖЕННЯ",bold,Light);
            if(Button(new Rect(762,114,108,34),"Оновити")) Refresh();
            if(slots.Count==0)
                Text(new Rect(572,173,274,90),"Тут з’являться ваші кампанії. Прогрес зберігається автоматично.",label,Muted);
            scroll=GUI.BeginScrollView(new Rect(564,160,308,274),scroll,new Rect(0,0,284,slots.Count*55));
            for(int i=0;i<slots.Count;i++)
            {
                var slot=slots[i];
                var row=new Rect(0,i*55,284,50);
                bool selected=saved && slot.id==value;
                Fill(row,selected || row.Contains(Event.current.mousePosition) ? Slate : Panel);
                if(selected) Fill(new Rect(0,row.y,3,50),Amber);
                Text(new Rect(12,row.y,258,27),slot.id.ToString(),bold,selected ? Amber : Light);
                Text(new Rect(12,row.y+24,258,22),slot.date.ToString("dd.MM.yyyy   HH:mm"),small,Muted);
                if(GUI.Button(row,GUIContent.none,GUIStyle.none))
                {
                    GUI.FocusControl(null);
                    Select(slot.id.ToString());
                }
            }
            GUI.EndScrollView();
        }
    }
}
