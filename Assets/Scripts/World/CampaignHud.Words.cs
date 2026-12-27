namespace DebtHunt.World
{
    // Everything the HUD says by itself. No engine types, so that a console check can read every line.
    internal static class HudWords
    {
        internal const string Time="{0}:{1:00}",Money="${0}",Percent="{0}%",Metres="{0} m",Pieces="x{0}",Gain="+${0}",Loss="−${0}",
            Progress="{0}/{1}";
        // What the game marks in the world by itself, see CampaignState.MarkAll. Every other name is a friend.
        internal const string Beast="Wolf",Crate="Crate",Crows="Crows";
        internal const string Cash="CASH",Machine="GENERATOR",Wolf="WOLF",Double="x2",You="You";
        // What the clock counts to. The number alone reads as an hour of the morning.
        internal const string UntilDark="until dark",UntilDawn="until dawn",UntilSale="until dark. It waits while you are home";
        internal const string Paid="Debt paid",MyPack="Your backpack";
        internal const string Exposed="It can't see a thing. Strike now",Snare="The trap has your boot",Glass="E: put them down",
            Bunk="E: get up",Others="Waiting for the others. {0} of {1} lying down";
        internal const string Sum="${0} of ${1}",Count="{0} of {1}",Cabin="Cabin",Hold="Hold",Ease="Let go",Mend="Hold to work",Polish="Hold to polish",Steady="Hold to steady it",Broken="Cracked",Shiny="+{0}%",
            Half="x1/2",Once="x1",Twice="x2",Next="Next",Space="Space";
        internal const string RavenNight="You are a raven. Space: up. Shift: down. Left button: caw. Dawn in {0}:{1:00}.",
            RavenDay="You are a raven. Space: up. Shift: down. Left button: caw. You'll be back at dawn.",
            RavenLast="You are a raven. Space: up. Shift: down. Left button: caw. You're back in about a minute.";

        internal static string Phase(int day,bool night,bool last) => last ? "THE LAST NIGHT" :
            night ? $"NIGHT {day} OF {CampaignRules.Nights}" :
            day>CampaignRules.Nights ? "THE LAST MORNING" : $"DAY {day} OF {CampaignRules.Nights}";

        // The big title of a day or a night, with a smaller word below it.
        internal static string Title(int day,bool night,bool last) => last ? "THE LAST NIGHT" : night ? $"NIGHT {day}" :
            day>CampaignRules.Nights ? "THE LAST MORNING" : $"DAY {day}";
        internal const string Payday="COLLECTION DAY";

        // 1: today's. 2: it was not treated before the dawn.
        internal static string Bite(int level) => level<2 ? "You are bleeding. It smells you from 60 meters. A brew, a medkit or a ration stops it" :
            "Still bleeding. One heart is all you have until it stops";

        internal const string ThisMorning="THIS MORNING",Down="Put it down";
        internal static string Van(int room,bool night) => night ? "\nThe buyer's van comes by day" : room>90 ? "" : room<1 ? "\nThe buyer's van is full for today" :
            $"\nThe buyer's van takes {room} more today";
        internal static string Parts(int n) => n==1 ? "1 spare part" : n+" spare parts";

        // Collector: 0 away, 1 on the road, 2 waits, 3 leaves.
        internal static string Payment(int collector,int visit,int due,int owed,string wants)
        {
            if(collector==1) return due>0 ? $"The collector is coming. Have ${due} ready" : "The collector is coming. The payment is ready";
            if(collector==2) return due>0 ? $"The collector is waiting for ${due}" : wants!=null ? $"He is waiting for {wants}" : "The collector is counting the money";
            if(due<=0) return $"Payment made. ${owed} of the debt left";
            return visit>=CampaignRules.LastMorning ? $"${due} due by the last morning" : $"${due} due by dawn of day {visit}, ${owed} in all";
        }

        // Low: the tank does not hold what the night will cost.
        internal static string Generator(bool taken,bool on,int tank,bool low,int needs,bool night,bool bitten,bool can)
        {
            if(taken) return "The collector has it. No fence and no bench tonight";
            if(bitten) return "The fuel line is bitten through. The fence is dead";
            if(night && !on) return tank<=0 ? can ? "The fence is dead. Pour the can into the generator" : "The tank is empty. The fence is dead" : "Switched off. The fence is dead";
            if(needs<=0) return "";
            // Some nights want more than a full tank: then the can has to wait until it fits.
            bool fits=tank<=CampaignRules.TankSize-(night ? 55 : 25);
            if(low && !fits && (can || !night && needs>CampaignRules.TankSize))
                return night ? $"Until dawn it needs {needs}. The tank holds {tank}: keep the can at hand" : $"Tonight needs {needs}. The tank holds {tank}: keep a can at hand";
            if(low && can) return night ? $"Pour the can. Until dawn it needs {needs}, the tank holds {tank}" : $"Pour the can. Tonight needs {needs}, the tank holds {tank}";
            if(low) return night ? $"Until dawn it needs {needs}. The tank holds {tank}" : $"Tonight needs {needs}. The tank holds {tank}";
            return night ? "Enough until dawn" : $"Enough for tonight: {needs}";
        }

        // What stays of the rule of the night when its two lines are gone: what the wolf does, not what the night is called.
        internal static string Reminder(NightRule rule) => rule switch
        {
            NightRule.Light => "It sees lamps from afar", NightRule.Pair => "Two wolves tonight", NightRule.Hearing => "It hears twice as far",
            NightRule.Loner => "It follows whoever is out there", NightRule.Silence => "It makes no sound", NightRule.Hunger => "More relics, a keener nose",
            NightRule.Wire => "It goes for the fuel line", NightRule.Voices => "It asks to be let in", NightRule.Siege => "They come to the cabin", _ => ""
        };

        internal static string Short(string prefab) => prefab switch
        {
            "Medkit" => "Medkit", "Flare" => "Flare", "HuntingWeapon" => "Spear",
            "Defibrillator" => "Defibrillator", "Canister" => "Fuel can", "Axe" => "Axe",
            "Loot_ScrapMetal" => "Scrap", "Loot_OldTools" => "Tools", "Loot_CopperCoil" => "Coil",
            "Loot_SwampArtifact" => "Relic", "Loot_MilitaryCase" => "Case", "Loot_GoldBar" => "Gold", "Trap" => "Trap",
            "Loot_Boots" => "Boots", "Loot_Kettle" => "Kettle", "Loot_Brandy" => "Brandy", "Loot_Lamp" => "Storm lamp", "Loot_Antlers" => "Antlers",
            "Loot_Radio" => "Radio", "Loot_Coins" => "Coins", "Loot_Glasses" => "Binoculars", "Loot_Watch" => "Watch", "Loot_Camera" => "Camera",
            "Loot_Candlestick" => "Candlestick", "Loot_Samovar" => "Samovar", "Loot_Violin" => "Violin",
            "Loot_DrillPress" => "Drill press", "Loot_SolderSet" => "Soldering set", "Loot_JewelCase" => "Jeweler's case", "Loot_ToolChest" => "Tool chest",
            "Loot_Register" => "Cash register", "Loot_Generator" => "Small generator",
            // Something new nobody has told the HUD about.
            _ when prefab.StartsWith("Loot_",System.StringComparison.Ordinal) => prefab.Substring(5), _ => "Mushrooms"
        };

        internal static HudIcon Picture(string prefab) => prefab switch
        {
            "Medkit" => HudIcon.Medkit, "Flare" => HudIcon.Flare, "HuntingWeapon" => HudIcon.Spear,
            "Defibrillator" => HudIcon.Defibrillator, "Canister" => HudIcon.Can, "Axe" => HudIcon.Axe,
            "Loot_ScrapMetal" => HudIcon.Scrap, "Loot_OldTools" => HudIcon.Tools, "Loot_CopperCoil" => HudIcon.Coil,
            "Loot_SwampArtifact" => HudIcon.Artifact, "Loot_MilitaryCase" => HudIcon.Case, "Loot_GoldBar" => HudIcon.Gold,
            "Trap" => HudIcon.Trap, "Loot_Boots" => HudIcon.Boots, "Loot_Kettle" => HudIcon.Kettle, "Loot_Brandy" => HudIcon.Brandy,
            "Loot_Lamp" => HudIcon.Lamp, "Loot_Antlers" => HudIcon.Antlers, "Loot_Radio" => HudIcon.Radio, "Loot_Coins" => HudIcon.Coins,
            "Loot_Glasses" => HudIcon.Binoculars, "Loot_Watch" => HudIcon.Watch, "Loot_Camera" => HudIcon.Camera,
            "Loot_Candlestick" => HudIcon.Candlestick, "Loot_Samovar" => HudIcon.Samovar, "Loot_Violin" => HudIcon.Violin,
            _ when prefab.StartsWith("Loot_",System.StringComparison.Ordinal) => HudIcon.Pack, _ => HudIcon.Mushroom
        };

        // What the thing in the hand is for. True when the left mouse button does it, false when it is used on something with E.
        // The button stands before the first sentence, so that one says what the button does.
        internal static bool Use(string prefab,bool healthy,int brew,out string text)
        {
            text=prefab switch
            {
                "Medkit" => healthy ? "Gives back a heart. You're not hurt now" : "Get a heart back and stop the bleeding",
                "Flare" => "Throw it. Blinds a wolf nearby",
                "HuntingWeapon" => "Fire. Only a blind wolf feels it",
                "Defibrillator" => "Bring a friend back at their backpack",
                "Axe" => "One blow stops the wolf, but costs you the axe",
                "Loot_SwampArtifact" => "Throw it as bait. The wolf will go to it",
                "Loot_MilitaryCase" => "Open it. It may be empty",
                "Trap" => "Set the trap. It holds the wolf",
                "Loot_ScrapMetal" => "Throw it to make a noise. Or take it apart for parts at the bench",
                "Loot_OldTools" => "Throw them to make a noise. Or take them apart, break a seal, fix the truck",
                "Loot_CopperCoil" => "Throw it to make a noise. Or take it apart, or mend the radio mast with it",
                "Loot_GoldBar" => "Throw it to make a noise. It sells at the workbench. You can't run with it",
                "Canister" => "For the generator, the sawmill or the truck",
                "Loot_Boots" or "Loot_Antlers" or "Loot_Glasses" or "Loot_Coins" => "Throw them to make a noise. Or sell them at the workbench",
                _ when prefab.StartsWith("Loot_",System.StringComparison.Ordinal) => "Throw it to make a noise. Or sell it at the workbench",
                _ => $"For the stove in the cabin. A brew takes {brew}"
            };
            return prefab is "Medkit" or "Flare" or "HuntingWeapon" or "Defibrillator" or "Axe" or "Trap" ||
                prefab.StartsWith("Loot_",System.StringComparison.Ordinal);
        }
    }
}
