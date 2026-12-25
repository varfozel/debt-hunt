namespace DebtHunt.World
{
    // Everything the HUD says by itself. No engine types, so that a console check can read every line.
    internal static class HudWords
    {
        // CampaignFonts paints the Ukrainian letters by itself.
        internal const string Latin="ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz_";

        internal const string Time="{0}:{1:00}",Money="{0} $",Percent="{0} %",Metres="{0} м",Pieces="{0} шт.",Gain="+{0} $",Loss="−{0} $";
        internal const string Cash="КАСА",Machine="ГЕНЕРАТОР",Wolf="ВОВК",Double="x2",You="Ти";
        internal const string Paid="Борг сплачено",MyPack="Твій рюкзак";
        internal const string Exposed="Він нічого не бачить. Бий зараз";
        internal const string RavenNight="Ти ворон. Ліва кнопка: каркнути. Світанок через {0}:{1:00}.",
            RavenDay="Ти ворон. Ліва кнопка: каркнути. Повернешся на світанку.",
            RavenLast="Ти ворон. Ліва кнопка: каркнути. Світанку вже не буде.";

        // "ІЗ", because a capital "З" between two numbers is read as a three.
        internal static string Phase(int day,bool night,bool last) => last ? "ОСТАННЯ НІЧ" :
            night ? $"НІЧ {day} ІЗ {CampaignRules.Nights}" :
            day>CampaignRules.Nights ? "ОСТАННІЙ РАНОК" : $"ДЕНЬ {day} ІЗ {CampaignRules.Nights}";

        // The big title of a day or a night, with a smaller word below it.
        internal static string Title(int day,bool night,bool last) => last ? "ОСТАННЯ НІЧ" : night ? $"НІЧ {day}" :
            day>CampaignRules.Nights ? "ОСТАННІЙ РАНОК" : $"ДЕНЬ {day}";
        internal const string Payday="ДЕНЬ ВИПЛАТИ";

        internal static string Bite(int level) => level switch
        {
            1 => "Укус. Ти гарчиш раз на хвилину",
            2 => "Укус глибшає. Гарчиш двічі на хвилину",
            _ => "Укус палає. Гарчиш тричі на хвилину"
        };

        // Collector: 0 away, 1 on the road, 2 waits, 3 leaves.
        internal static string Payment(int collector,int visit,int due,int owed)
        {
            if(collector==1) return due>0 ? $"Їде колектор. Приготуй {due} $" : "Їде колектор. Виплата готова";
            if(collector==2) return due>0 ? $"Колектор чекає {due} $" : "Колектор рахує гроші";
            if(due<=0) return $"Виплату внесено. Лишилось {owed} $";
            return visit>=CampaignRules.LastMorning ? $"До останнього ранку ще {due} $" : $"До ранку {visit}-го дня ще {due} $";
        }

        // Low: the tank is empty before the night is over.
        internal static string Generator(bool taken,bool on,int tank,bool low,int minutes)
        {
            if(taken) return "Колектор забрав його до завтра";
            if(!on) return tank<=0 ? "Бак порожній. Паркан не тримає" : "Заглушено. Паркан не тримає";
            if(low) return "До світанку пального не вистачить";
            return minutes<1 ? "Пального менш як на хвилину" : $"Працює. Пального на {minutes} хв";
        }

        internal static string Short(string prefab) => prefab switch
        {
            "Medkit" => "Аптечка", "Flare" => "Фаєр", "HuntingWeapon" => "Електроспис",
            "Defibrillator" => "Дефібрилятор", "Canister" => "Каністра", "Axe" => "Сокира",
            "Loot_ScrapMetal" => "Металобрухт", "Loot_OldTools" => "Інструменти", "Loot_CopperCoil" => "Котушка",
            "Loot_SwampArtifact" => "Артефакт", "Loot_MilitaryCase" => "Кейс", "Loot_GoldBar" => "Злиток", _ => "Гриби"
        };

        internal static HudIcon Picture(string prefab) => prefab switch
        {
            "Medkit" => HudIcon.Medkit, "Flare" => HudIcon.Flare, "HuntingWeapon" => HudIcon.Spear,
            "Defibrillator" => HudIcon.Defibrillator, "Canister" => HudIcon.Can, "Axe" => HudIcon.Axe,
            "Loot_ScrapMetal" => HudIcon.Scrap, "Loot_OldTools" => HudIcon.Tools, "Loot_CopperCoil" => HudIcon.Coil,
            "Loot_SwampArtifact" => HudIcon.Artifact, "Loot_MilitaryCase" => HudIcon.Case, "Loot_GoldBar" => HudIcon.Gold, _ => HudIcon.Mushroom
        };

        // What the thing in the hand is for. True when the left mouse button does it, false when it is used on something with E.
        internal static bool Use(string prefab,bool healthy,int brew,out string text)
        {
            text=prefab switch
            {
                "Medkit" => healthy ? "Повертає серце. Зараз ти цілий" : "Повернути серце",
                "Flare" => "Кинути. Осліпить вовка поруч",
                "HuntingWeapon" => "Постріл. Осліпленого ранить учетверо сильніше",
                "Defibrillator" => "Підняти друга біля його рюкзака",
                "Axe" => "Один удар зупинить вовка, але сокира пропаде",
                "Loot_SwampArtifact" => "Кинути приманку. Вовк піде до неї",
                "Loot_MilitaryCase" => "Відкрити. Може бути порожнім",
                "Canister" => "Для генератора, пилорами або вантажівки",
                "Loot_OldTools" => "Зламає пломбу контейнера, полагодить вантажівку",
                "Loot_CopperCoil" => "Для генератора, щогли або вантажівки",
                "Loot_ScrapMetal" => "Підіпре зачинені двері",
                "Loot_GoldBar" => $"Важкий, бігти не вийде. Колектор зарахує {CampaignRules.GoldCredit} $",
                _ => $"На піч у хатині. На відвар треба {brew}"
            };
            return prefab is "Medkit" or "Flare" or "HuntingWeapon" or "Defibrillator" or "Axe" or "Loot_SwampArtifact" or "Loot_MilitaryCase";
        }
    }
}
