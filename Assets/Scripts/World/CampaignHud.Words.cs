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
        internal const string Paid="Debt paid",MyPack="Your backpack";
        internal const string Exposed="It can't see a thing. Strike now",Snare="The trap has your boot",Glass="E: put them down",
            Bunk="E: get up",Others="Waiting for the others. {0} of {1} lying down";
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

        internal static string Bite(int level) => level switch
        {
            1 => "Bitten. You growl once a minute",
            2 => "The bite is spreading. You growl twice a minute",
            _ => "The bite burns. You growl three times a minute"
        };

        // Collector: 0 away, 1 on the road, 2 waits, 3 leaves.
        internal static string Payment(int collector,int visit,int due,int owed)
        {
            if(collector==1) return due>0 ? $"The collector is coming. Have ${due} ready" : "The collector is coming. The payment is ready";
            if(collector==2) return due>0 ? $"The collector is waiting for ${due}" : "The collector is counting the money";
            if(due<=0) return $"Payment made. ${owed} of the debt left";
            return visit>=CampaignRules.LastMorning ? $"${due} due by the last morning" : $"${due} due by dawn of day {visit}, ${owed} in all";
        }

        // Low: the tank is empty before the night is over.
        internal static string Generator(bool taken,bool on,int tank,bool low,int minutes)
        {
            if(taken) return "The collector has it until tomorrow";
            if(!on) return tank<=0 ? "The tank is empty. The fence is dead" : "Switched off. The fence is dead";
            if(low) return "Not enough fuel to last until dawn";
            return minutes<1 ? "Less than a minute of fuel left" : $"Running. Fuel for {minutes} min";
        }

        internal static string Short(string prefab) => prefab switch
        {
            "Medkit" => "Medkit", "Flare" => "Flare", "HuntingWeapon" => "Spear",
            "Defibrillator" => "Defibrillator", "Canister" => "Fuel can", "Axe" => "Axe",
            "Loot_ScrapMetal" => "Scrap", "Loot_OldTools" => "Tools", "Loot_CopperCoil" => "Coil",
            "Loot_SwampArtifact" => "Relic", "Loot_MilitaryCase" => "Case", "Loot_GoldBar" => "Gold", "Trap" => "Trap", _ => "Mushrooms"
        };

        internal static HudIcon Picture(string prefab) => prefab switch
        {
            "Medkit" => HudIcon.Medkit, "Flare" => HudIcon.Flare, "HuntingWeapon" => HudIcon.Spear,
            "Defibrillator" => HudIcon.Defibrillator, "Canister" => HudIcon.Can, "Axe" => HudIcon.Axe,
            "Loot_ScrapMetal" => HudIcon.Scrap, "Loot_OldTools" => HudIcon.Tools, "Loot_CopperCoil" => HudIcon.Coil,
            "Loot_SwampArtifact" => HudIcon.Artifact, "Loot_MilitaryCase" => HudIcon.Case, "Loot_GoldBar" => HudIcon.Gold,
            "Trap" => HudIcon.Trap, _ => HudIcon.Mushroom
        };

        // What the thing in the hand is for. True when the left mouse button does it, false when it is used on something with E.
        // The button stands before the first sentence, so that one says what the button does.
        internal static bool Use(string prefab,bool healthy,int brew,out string text)
        {
            text=prefab switch
            {
                "Medkit" => healthy ? "Gives back a heart. You're not hurt now" : "Get a heart back",
                "Flare" => "Throw it. Blinds a wolf nearby",
                "HuntingWeapon" => "Fire. Only a blind wolf feels it",
                "Defibrillator" => "Bring a friend back at their backpack",
                "Axe" => "One blow stops the wolf, but costs you the axe",
                "Loot_SwampArtifact" => "Throw it as bait. The wolf will go to it",
                "Loot_MilitaryCase" => "Open it. It may be empty",
                "Trap" => "Set the trap. It holds the wolf",
                "Loot_ScrapMetal" => "Throw it to make a noise. Or wedge a shut door with it",
                "Loot_OldTools" => "Throw them to make a noise. Or break a container's seal, or fix the truck",
                "Loot_CopperCoil" => "Throw it to make a noise. Or fit it to the generator, the radio mast or the truck",
                "Loot_GoldBar" => $"Throw it to make a noise. Or give it to the collector for ${CampaignRules.GoldCredit}. You can't run with it",
                "Canister" => "For the generator, the sawmill or the truck",
                _ => $"For the stove in the cabin. A brew takes {brew}"
            };
            return prefab is "Medkit" or "Flare" or "HuntingWeapon" or "Defibrillator" or "Axe" or "Trap" ||
                prefab.StartsWith("Loot_",System.StringComparison.Ordinal);
        }
    }
}
