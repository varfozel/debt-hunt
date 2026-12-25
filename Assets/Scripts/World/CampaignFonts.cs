using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DebtHunt.World
{
    /// <summary>The three typefaces of the game. Made on first use from the .ttf files in Resources/Fonts, so there is no baked font asset to keep up to date.</summary>
    public static class CampaignFonts
    {
        const string Usual="АБВГҐДЕЄЖЗИІЇЙКЛМНОПРСТУФХЦЧШЩЬЮЯабвгґдеєжзиіїйклмнопрстуфхцчшщьюя0123456789 .,:;!?'’\"«»()[]/+-–—…%$№·×";
        static TMP_FontAsset text,strong,stamp;

        /// <summary>Running text, 13 points and up.</summary>
        public static TMP_FontAsset Text => text?text:text=Make("DebtHunt-Text",72,7,1024,2048);
        /// <summary>Buttons, prompts, numbers, small headings.</summary>
        public static TMP_FontAsset Strong => strong?strong:strong=Make("DebtHunt-Strong",72,7,1024,2048);
        /// <summary>Worn rubber stamp. Titles only, 26 points and up; one or two on a screen.</summary>
        public static TMP_FontAsset Stamp => stamp?stamp:stamp=Make("DebtHunt-Stamp",112,7,2048,2048);

        static TMP_FontAsset Make(string name,int size,int padding,int width,int height)
        {
            TMP_FontAsset spare=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF Dynamic");
            if(!spare) spare=TMP_Settings.defaultFontAsset;
            Font source=Resources.Load<Font>("Fonts/"+name);
            TMP_FontAsset made=source?TMP_FontAsset.CreateFontAsset(source,size,padding,GlyphRenderMode.SDFAA,width,height):null;
            if(!made) { Debug.LogWarning("Font "+name+" is missing, the standard one is used instead."); return spare; }
            made.name=name; made.hideFlags=HideFlags.DontSave;
            if(spare) made.fallbackFontAssetTable=new System.Collections.Generic.List<TMP_FontAsset>{spare};
            made.TryAddCharacters(Usual);
            return made;
        }
    }
}
