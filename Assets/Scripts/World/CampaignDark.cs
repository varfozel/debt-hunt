using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DebtHunt.World
{
    // Black, and a few lines about the hours nobody saw. He already lies in the cabin behind it, so it holds his hands until it is gone.
    [DefaultExecutionOrder(410)]
    internal sealed class CampaignDark : MonoBehaviour
    {
        const float Comes=.5f,Goes=1.3f,Least=2;
        static CampaignDark active;
        internal static bool On => active;

        Image black;
        TextMeshProUGUI words;
        Canvas canvas;
        float age,length;
        bool leaving,held;

        internal static void Show(string text,float seconds)
        {
            if(active) Destroy(active.gameObject);
            var go=new GameObject("Dark",typeof(Canvas),typeof(CanvasScaler));
            if(CampaignState.Active) go.transform.SetParent(CampaignState.Active.transform,false);
            active=go.AddComponent<CampaignDark>();
            active.Build(text,seconds);
            CampaignSound.Carried(seconds);
        }

        // The clock of a test runs far ahead of the seconds in which a man reads.
        internal static void Close() { if(active) DestroyImmediate(active.gameObject); }

        void Build(string text,float seconds)
        {
            length=seconds;
            canvas=GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=510; // over the curtain of the HUD
            canvas.additionalShaderChannels=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.Normal|AdditionalCanvasShaderChannels.Tangent;
            var scaler=GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(HudLook.Width,HudLook.Height);
            scaler.matchWidthOrHeight=HudLook.Match;
            black=Fill("Black").gameObject.AddComponent<Image>();
            black.color=Color.black;
            black.raycastTarget=false;
            var box=Fill("Words");
            box.offsetMin=new Vector2(330,120);
            box.offsetMax=new Vector2(-330,-120);
            words=box.gameObject.AddComponent<TextMeshProUGUI>();
            CampaignWords.Dress(words);
            HudArt.Load();
            HudArt.Dress(words,HudFace.Text);
            words.fontSize=27;
            words.lineSpacing=16;
            words.color=new Color(.80f,.79f,.74f);
            words.alignment=TextAlignmentOptions.Center;
            words.richText=false;
            words.raycastTarget=false;
            words.text=text;
            words.canvasRenderer.SetAlpha(0);
        }

        RectTransform Fill(string name)
        {
            var r=(RectTransform)new GameObject(name,typeof(RectTransform)).transform;
            r.SetParent(transform,false);
            r.anchorMin=Vector2.zero;
            r.anchorMax=Vector2.one;
            r.offsetMin=r.offsetMax=Vector2.zero;
            return r;
        }

        void Update()
        {
            canvas.enabled=!CampaignMenu.Open;
            if(!canvas.enabled) return;
            age+=Mathf.Min(.1f,Time.unscaledDeltaTime);
            if(!held && !leaving) Hold(true);
            if(!leaving && (age>=length || age>Least && Input.anyKeyDown)) { leaving=true; age=0; Hold(false); }
            float part=leaving ? 1-Mathf.Clamp01(age/Goes) : 1;
            black.canvasRenderer.SetAlpha(1-Mathf.Pow(1-part,2.2f));
            words.canvasRenderer.SetAlpha(leaving ? Mathf.Clamp01(part*2-1) : Mathf.Clamp01(age/Comes));
            if(leaving && age>=Goes) Destroy(gameObject);
        }

        // The message that he is alive may come a moment later than the card. The dead are not touched.
        void Hold(bool on)
        {
            var me=PlayerHealth.LocalPlayer;
            if(!me || me.IsDead) return;
            held=on;
            if(me.TryGetComponent<PlayerController>(out var legs)) legs.SetMovementEnabled(!on);
            if(me.TryGetComponent<PlayerInteraction>(out var hands)) hands.SetInteractionEnabled(!on);
            if(me.TryGetComponent<PlayerInventory>(out var pockets)) pockets.SetInputEnabled(!on);
        }

        void OnDestroy()
        {
            if(held) Hold(false);
            if(active==this) active=null;
        }
    }
}
