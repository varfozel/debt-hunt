namespace DebtHunt.World
{
    // Every size, place, colour and time of the HUD, in units of a 1600 x 900 picture.
    // Distances are measured from the corner or edge a block belongs to. No engine types: the preview reads this file as it is.
    internal static class HudLook
    {
        internal const float Width=1600,Height=900,Match=.5f;

        // Colours of the lobby. Its ink is brighter than a forest at night and would lie there as a pale box, so everything that
        // has to darken the picture uses Shadow. Blood and Blow are only for the rim and the wound, never for words.
        // Clear: what is muted by night, in front of a bright sky
        internal static readonly float[] Light={.9f,.93f,.88f},Muted={.62f,.75f,.73f},Clear={.84f,.91f,.87f},
            Amber={1,.69f,.34f},Alarm={1,.58f,.45f},Shadow={.008f,.016f,.018f},Blood={.36f,.020f,.014f},Blow={.86f,.13f,.08f},
            Rust={.79f,.36f,.23f},                                  // the wolf among the signs
            Glimmer={.60f,.95f,.83f},                               // a relic in the dark
            Price={.78f,.97f,.76f};                                 // what a thing on the ground is worth

        // Four corner blocks
        internal const float Side=46,Top=38,Bottom=36;
        internal const float Ring=54,RingShare=.052f,RingIcon=25,RingGap=14,RingBack=.17f;
        internal const float Caps=13,CapsSpacing=7,Number=27,LineSize=15.5f,TitleSize=19,LetterShade=.85f;
        internal const float CapsDrop=5,NumberDrop=19;              // from the top of the ring
        internal const float UntilGap=9;                            // from the time to the words that say what it counts to
        internal const float RingWords=90;                          // room for the words beside it, at least
        internal const float ShadeWide=700,ShadeTall=360,Shade=.96f;

        // Words under the clock: rule of the night, condition of the forest
        internal const float NoteDrop=22,NoteIn=7,NoteBar=2,NoteIndent=15,NoteWide=330,NoteGap=4,
            NoteShadeWide=1100,NoteShadeTall=520,NoteShade=.80f;
        internal const float PayDrop=13;                            // from the ring to the line with the next payment

        // What to do next: the line below the clock that never goes out. Its icon stands under the ring, its words under the hours.
        internal const float GoalDrop=18,GoalIcon=33,GoalSize=23.5f,GoalTall=30,GoalWide=590,GoalMoreTall=20,GoalBarDrop=11,GoalBarWide=190,
            GoalBarTall=4,GoalUnder=16,GoalSlide=36,GoalStrike=2.2f,GoalGlow=96,GoalWave=.5f,GoalShine=.36f,GoalHeat=.20f,GoalShineNight=.55f,GoalShade=.74f,
            GoalShadeNight=.50f;
        // Behind the goal stands more than behind other words: it is read in front of a machine, a window, the lamp in the cabin.
        internal const float PlateSide=120,PlateOver=50,PlateCorner=.46f,PlateDay=.88f,PlateNight=.46f,PlateHome=.80f;
        // The shade that is as wide as the words themselves: whom you owe how much must be readable in front of a white cloud, too
        internal const float PatchDay=.70f,PatchNight=.22f,PatchSide=60,PatchOver=27,PatchCorner=.74f;
        // Its mark in the world and the way home: how large, how bright, from where on, and when both are the same place
        internal const float GoalMark=1.26f,GoalAway=15.5f,GoalPrompt=3.4f,HomeMark=1.06f,HomeDay=.96f,HomeTone=.80f,HomeFrom=35,HomeSame=22,HomeTall=4.5f;

        // The card of the morning below the money, the parts above the generator
        // A card has a picture for each row: the news, and in small what it means. Its ground is as dark as a page, for it is read, not glanced at.
        internal const float CardTop=132,CardWide=372,CardIcon=26,CardIndent=42,CardSize=19,CardMore=16,CardRow=15,CardTime=15,CardPad=38,CardShade=.80f,TinRise=132;

        // Work from the radio, below the words under the clock: a line for the day, a line for the dark
        internal const float WorkDrop=11,WorkStep=25,WorkTall=22,WorkIcon=18,WorkIndent=24,WorkSpace=13,WorkSlide=14,
            WorkShade=.62f,WorkMark=.86f,WorkTone=.72f,WorkAside=.80f;

        // Lower left: the body. The lamp stands after the hearts, the noise after the lamp.
        internal const float HeartSize=30,HeartStep=35,LampSize=30,LampLeft=88,NoiseSize=36,NoiseLeft=46;
        internal const float BodyRise=10,StaminaWide=170,StaminaTall=3.5f;
        internal const float BiteRise=62,BiteIcon=24,TalkRise=98,TalkStep=26,TalkIcon=17,TalkWide=180;

        // Lower middle: four slots and what the hand can do
        internal const float SlotWide=108,SlotTall=84,SlotGap=6,SlotRise=22,SlotIcon=36;
        internal const float SlotIconDrop=24,SlotNameDrop=46,SlotWorthDrop=63,SlotName=13,SlotWorth=13,SlotSmall=13;
        internal const float SlotLineWide=30,SlotLineTall=2.5f,SlotPlate=.55f,SlotCloud=.62f,SlotTwice=39,SlotCount=1;
        internal const float UseRise=124,UseIcon=21,UseGap=9;

        // The thing in the right hand comes up from the lower edge and begins 60 to the right of the middle. What he reads while he holds
        // it stands left of it, in shorter lines: how far its middle is moved, how wide it may be.
        internal const float HeldAside=130,HeldWide=380;
        // A heavy thing in both arms fills the lower half up to 60 below the middle. Key and sentences stand above it: the prompt close
        // under the point, or over it when it has more than one row, the way to put it down and the sentences over that.
        internal const float ArmsPrompt=36,ArmsOver=26,ArmsUse=44,ArmsSay=74;

        // Messages, newest at the bottom
        internal const float SayRise=166,SayWide=700,SaySize=19.5f,SayGap=0,SayPadX=30,SayPadY=10,SayPlate=.62f,SaySlide=16,CloudCorner=2.4f;
        internal static readonly float[] SayAge={1,.74f};            // two sentences at once, how bright they are
        internal const float SayPush=.25f;                          // how fast an older one goes out, the last one takes its time

        // Middle of the screen
        internal const float DotSmall=5,DotLarge=9.5f,DotAlpha=.55f,DotRoom=12;
        internal const float PromptDrop=66,PromptSize=18.5f,PromptWide=640,PromptStep=9,KeySize=29,KeyText=15.5f,KeyGap=11;
        // He asks for what can't be had: the words under the crosshair shake their head once. How far, how long, and how old the key may be.
        internal const float NodFar=8,NodTime=.26f,NodKey=1;
        internal const float SnareRing=50,SnareBack=.22f;

        // Work of the hands: a ring around the point that fills while the key is held.
        internal const float ToilRing=84,ToilWords=78,ToilLinger=.9f;
        // At the workbench: an open ring for the tension with its three zones, a thin closed one inside it for the work. How much of the
        // round the open one takes, its gaps, the words of the zones outside, the title above, prices and key below.
        internal const float BenchRing=212,BenchShare=.115f,BenchSweep=.75f,BenchSeam=.006f,BenchInner=146,BenchZones=139,BenchSign=21,BenchTitle=176,BenchNumber=38,
            BenchPrices=112,BenchWords=149,BenchPip=14,BenchPips=24,BenchPipDrop=36,BenchNeedle=4,BenchShake=9,BenchTremble=2.2f,BenchPriceSize=22;

        // Somebody speaks: lower third, and nothing else on the screen
        internal const float SpeechRise=72,SpeechWide=880,SpeechName=15,SpeechSize=26,SpeechDrop=40,SpeechGap=13,SpeechPlate=.86f,SpeechCorner=1.2f,
            SpeechPadX=170,SpeechPadY=34,SpeechDot=7,SpeechDots=17,SpeechPace=64,SpeechHush=.88f;

        // Last hunt
        internal const float WolfDrop=34,WolfWide=460,WolfTall=5,WolfHintDrop=42;

        // Rim of the screen
        internal const float DreadRest=.20f,DreadBeat=.46f,SenseLow=.16f,SenseHigh=.74f,FlashHigh=.20f,WoundHigh=.86f,WoundTime=1.7f,
            BlowTime=1.2f,BlowSize=430;
        // The wolf that only watches: how dark his side is at the edge of the light and close by, how much of it the heart moves,
        // what is left of it under a lamp. Straight ahead there is nothing to point at.
        internal const float StalkLow=.72f,StalkHigh=.95f,StalkBeat=.30f,StalkLit=.30f,StalkWide=1.6f,StalkAhead=.88f,StalkAside=.47f;

        // Signs in the world
        internal const float MarkIcon=24,MarkName=14,MarkAway=13,MarkRim=70,MarkArrow=17,MarkWords=18,MarkLift=54,SameWolf=8,NameSize=14.5f,
            HeadHeight=2.02f,CrouchHeight=1.5f;
        // How far a sign reaches from its point: to both sides, upwards with a name and without one, downwards.
        internal const float SignHalf=30,SignRise=37,SignBare=19,SignDrop=36;
        // The same with the arrow beside, above the name, above the bare sign, below the distance. An arrow in the picture, too, when the
        // sign had to go that far away from its thing.
        internal const float AimHalf=36,AimRise=52,AimBare=33,AimDrop=52,SignAway=40;

        // Things on the ground: how large near by and at the end of the range, how far above the thing, how far they may be moved up
        internal const int WareMost=6;
        internal const float WareFar=14,WareNight=8,WareSmall=6,WareSize=16,WarePrice=18.5f,WareIcon=22,WareTall=26,WareGap=6,WarePad=13,WarePlate=.66f,WareLift=34,
            WareLarge=1.22f,WareLittle=.84f,WareMostLift=170;
        // Small places nobody has searched, and the names of the big ones: metres, brightness, size
        internal const float AskFar=70,AskName=25,AskSame=3.5f,AskDone=2,AskTall=2.2f,AskTone=.92f,AskNight=.60f,AskLarge=1.08f,AskSmall=.86f,AskGlass=2.2f;
        internal const float PlaceFar=250,PlaceTall=7,PlaceSize=14.5f,PlaceTone=.82f,PlaceNight=.44f,PlaceRoom=17,RelicFar=120;

        // Binoculars: radius of the two openings against half of the screen, distance of their middles from the middle of the screen
        // against the radius, the angle the eyes see (as in PlayerCamera) for the scale, how much of the light on the glass is left at night
        internal const float GlassTall=.95f,GlassApart=.62f,GlassView=12,GlassWords=32,GlassNight=.16f,GlassIn=.15f,GlassOut=.2f;

        // Eyelids over the bunk: how far they are apart when they are open, when he lies there and when the hours run, against half of
        // the screen; the lower one against the upper one; the line on which they meet, below the middle; where the corners of the
        // eye are against half of the width; how soft the edge is; how far and how fast the slit moves with the breath
        internal const float LidOpen=6,LidHalf=.62f,LidSlit=.055f,LidLower=.84f,LidLine=.05f,LidCorner=1.22f,LidSoft=.30f,LidSway=.20f,LidBreath=1.3f;
        internal static readonly float[] LidSkin={.105f,.040f,.030f};    // daylight through the skin
        internal const float BedClock=1.5f,BedWords=60;                 // the clock grows, the line above the one with the key

        // Raven
        internal const float RavenRise=62,RavenSize=18.5f;

        // Title of a day or a night: worn stamp above the middle, a small word below it. A long one is set smaller, so that it ends
        // before the lines of work in the corner.
        internal const float StampRise=196,StampSize=88,StampWide=640,StampWord=17,StampWordDrop=62,StampSpacing=2,
            StampWait=.7f,StampTime=5.6f,StampGrow=.035f,StampLate=14;

        // How bright a block rests at night when nothing happens. By day a weak letter drowns in the sky, so the rest is lifted towards 1.
        internal const float RestClock=.52f,RestMoney=.68f,RestMachine=.56f,RestHearts=.38f,RestLamp=.42f,RestSlot=.38f,RestHeld=.66f,
            RestEmpty=.20f,RestBite=.70f,DayLift=.74f,NightDim=.90f;

        // Seconds
        internal const float WakeStart=9,WakeShort=4,WakeLong=6,RuleTime=10,WorldTime=12,NoteQuiet=6,UseTime=6,UseRest=1.8f,MarkTime=6,GlassTime=10,GainTime=2.6f,
            LastSeconds=30,AllFallenTime=7;                         // the last one as in CampaignState.Wiped
        internal const float LidLie=.4f,LidDoze=.9f,LidRise=.35f,LidStart=.12f;
        internal const float WorkFresh=8,WorkDone=6;
        internal const float GoalIn=.6f,GoalDone=1.3f,GoalOut=.32f,GoalCool=2.4f,GoalBreath=2.8f,GoalKnown=25,GoalQuiet=5,GoalHeard=1.6f,ToilStale=.5f;
        internal const float WorkFirst=26,WorkDawn=13,WorkPayday=20;    // when the radio speaks: after the first sale, after a dawn

        // Metres
        internal const float BaseNear=40,NameNear=25,SenseFar=80,DreadFar=42,PointFar=300,StalkFar=26,WayNear=12,WayClear=20;
        // How far a noise carries before each of the four waves begins and before it is bright.
        internal static readonly float[] NoiseSteps={.4f,1.5f,3,6,8,14,16,28};
        // Percent in the tank that is an alarm at night
        internal const float TankAlarm=15;
        // Seconds before the dark in which a machine that stands still is a warning
        internal const float TankWarns=60;
    }
}
