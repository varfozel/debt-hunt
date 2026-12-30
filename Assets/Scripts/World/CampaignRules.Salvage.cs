namespace DebtHunt.World
{
    public static partial class CampaignRules
    {
        // Bits 0..15 hold work, quality and cracks, 16..18 the fault, 20 whether its spare was fitted. Untagged saves have the first fault.
        internal enum Spare { None, Supply, Screen, Impeller, Oil, Wire }
        internal const int RadioPrice=55;
        internal const string RadioGoods="Loot_Radio";
        internal static int WorkState(int state) => state<0 ? 0 : state&65535;
        internal static Spare Fault(int state) => state>0 && ((state>>16)&7) is >0 and <=(int)Spare.Wire and var one ? (Spare)one : Spare.None;
        internal static int WithFault(int state,Spare fault) => WorkState(state) | ((int)fault<<16);

        internal static int AsFound(string prefab,int roll)
        {
            if(prefab==RadioGoods) return WithFault(0,Spare.Wire);
            if(prefab is not ("Loot_Television" or "Loot_Pump")) return 0;
            bool first=(roll&1)==0;
            return WithFault(0,prefab=="Loot_Television" ? first ? Spare.Supply : Spare.Screen :
                first ? Spare.Impeller : Spare.Oil);
        }

        internal static Spare Salvage(string prefab,int state) => prefab switch
        {
            RadioGoods => Spare.Supply,
            "Loot_CopperCoil" => Spare.Wire,
            "Loot_Generator" => Spare.Oil,
            "Loot_Television" => Fault(state)==Spare.Supply ? Spare.Screen : Spare.Supply,
            "Loot_Pump" => Fault(state)==Spare.Impeller ? Spare.Oil : Spare.Impeller,
            _ => Spare.None
        };

        internal static string PartName(Spare part) => part switch
        {
            Spare.Supply => "power module", Spare.Screen => "screen", Spare.Impeller => "impeller",
            Spare.Oil => "oil", Spare.Wire => "antenna wire", _ => ""
        };
        internal static string Symptom(Spare part) => part switch
        {
            Spare.Supply => "Power light dead", Spare.Screen => "Sound but shattered glass",
            Spare.Impeller => "Impeller rattles", Spare.Oil => "Shaft seized",
            Spare.Wire => "Static. Antenna snapped", _ => ""
        };
        internal static string SourceOf(Spare part) => part switch
        {
            Spare.Supply => "radio or a TV with sound", Spare.Screen => "TV with dead power",
            Spare.Impeller => "pump with a seized shaft", Spare.Oil => "small generator or rattling pump",
            Spare.Wire => "copper coil", _ => ""
        };
    }
}
