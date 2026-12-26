using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The mark on the floor where the thing in his arms would stand, and the cards before what is mended. Every machine draws its own.
    public sealed partial class CampaignScenery
    {
        // The place that is marked for the player of this machine, -1: none.
        internal static int Shown { get; private set; }=-1;

        // He can also look at the spot and press E.
        sealed class Spot_ : MonoBehaviour,IInteractable
        {
            internal string text="";
            public void Interact(GameObject who) { if(who.TryGetComponent<PlayerInventory>(out var inv) && inv.Carried) inv.DropSelectedItem(); }
            public string GetInteractionPrompt() => text;
        }

        Spot_ spot_;
        readonly Transform[] chalk=new Transform[8];
        BoxCollider spotBox;
        LootItem spotOf;
        PlayerInventory spotBag;
        Camera spotEye;
        float nextSpot,nextCards;
        Material card;

        Material Card
        {
            get
            {
                if(card) return card;
                var kit=CampaignKit.Active;
                card=new Material(kit.paper ? kit.paper : kit.metal) {name="Card"};
                card.SetTexture("_BaseMap",Texture2D.whiteTexture);
                card.SetColor("_BaseColor",new Color(.86f,.80f,.64f));
                return card;
            }
        }

        // Both chairs are pushed under the table, the boots under the bunk: the walls belong to the goods.
        void MakeRoom()
        {
            var home=state.Home.transform;
            void Shift(string name,float x,float z,float toX,float toZ,float turn=0)
            {
                foreach(var t in CampaignState.FindAll(state.Home,name))
                {
                    var p=home.InverseTransformPoint(t.position);
                    if((p.x-x)*(p.x-x)+(p.z-z)*(p.z-z)>.3f*.3f) continue;
                    t.position+=home.TransformVector(toX-p.x,0,toZ-p.z);
                    t.RotateAround(t.position,Vector3.up,turn);
                    return;
                }
            }
            Shift("SpindleChair",-1.57f,-1.42f,-1.72f,-1.08f);
            Shift("SpindleChair",-1.90f,.01f,-1.90f,-.36f);
            Shift("DH_BOOT_PAIR",-1.1f,-2.18f,2.45f,.62f,80);
        }

        Transform Slab(Transform parent,string name)
        {
            var t=GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            DestroyImmediate(t.GetComponent<Collider>());
            t.name=name;
            t.SetParent(parent,false);
            t.GetComponent<MeshRenderer>().sharedMaterial=Card;
            return t;
        }

        void MoveStore()
        {
            if(Time.time>=nextCards) { nextCards=Time.time+.5f; Cards(); }
            if(Time.time<nextSpot) return;
            nextSpot=Time.time+.1f;
            var me=PlayerHealth.LocalPlayer;
            if(me && (!spotBag || spotBag.gameObject!=me.gameObject)) { spotBag=me.GetComponent<PlayerInventory>(); spotEye=me.GetComponentInChildren<Camera>(true); }
            var item=me && !me.IsDead && spotBag && !CampaignToil.On ? spotBag.Carried : null;
            int place=item && spotEye ? state.Aimed(spotBag,spotEye.transform,Shown) : -1;
            if(place==Shown && item==spotOf) return;
            Shown=place;
            spotOf=item;
            if(place<0) { if(spot_) spot_.gameObject.SetActive(false); return; }
            if(!spot_) BuildSpot();
            state.Pose_(place,item,out var at,out Quaternion turn);
            var size=item.TryGetComponent<BoxCollider>(out var box) ? box.size : Vector3.one*.5f;
            spot_.transform.SetPositionAndRotation(at-Vector3.up*(CampaignState.Rest(item)-.006f),turn);
            spotBox.size=size;
            spotBox.center=Vector3.up*size.y*.5f;
            spot_.text=$"[E] Put the {CampaignState.Name(item.Prefab)} down here";
            // Four corners in chalk.
            for(int i=0;i<4;i++)
            {
                float x=(i%2*2-1)*(size.x*.5f-.01f),z=(i/2*2-1)*(size.z*.5f-.01f),lx=Mathf.Min(.15f,size.x*.3f),lz=Mathf.Min(.15f,size.z*.3f);
                chalk[i*2].localPosition=new Vector3(x-Mathf.Sign(x)*lx*.5f,0,z);
                chalk[i*2].localScale=new Vector3(lx,.004f,.022f);
                chalk[i*2+1].localPosition=new Vector3(x,0,z-Mathf.Sign(z)*lz*.5f);
                chalk[i*2+1].localScale=new Vector3(.022f,.004f,lz);
            }
            spot_.gameObject.SetActive(true);
        }

        void BuildSpot()
        {
            spot_=new GameObject("Set down here").AddComponent<Spot_>();
            spot_.transform.SetParent(root,false);
            spotBox=spot_.gameObject.AddComponent<BoxCollider>();
            spotBox.isTrigger=true;
            for(int i=0;i<chalk.Length;i++) chalk[i]=Slab(spot_.transform,"Chalk");
            // Both arms are full, so nobody has a lamp for it.
            var glow=new GameObject("Glow point").transform;
            glow.SetParent(spot_.transform,false);
            glow.localPosition=Vector3.up*.16f;
            Flare(glow,new Color(1,.72f,.34f,.55f),.17f);
        }

        // --- for the self-test: the load of the cart ----------------------------------------------------------

        // How much of the middle of his picture (40 % wide, 40 % high) the load covers, in rays against the boxes of the things.
        internal float TestHidden(Camera eye,out string what)
        {
            what="";
            const int n=24;
            int hidden=0;
            var by=new Dictionary<string,int>();
            var boxes=new List<(Transform t,Bounds b)>();
            foreach(var thing in cargo) if(thing) boxes.Add((thing.transform,LocalBounds(thing.transform)));
            for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    var ray=eye.ViewportPointToRay(new Vector3(.3f+.4f*(x+.5f)/n,.3f+.4f*(y+.5f)/n));
                    foreach(var (t,b) in boxes)
                    {
                        var own=new Ray(t.InverseTransformPoint(ray.origin),t.InverseTransformDirection(ray.direction));
                        if(!b.IntersectRay(own,out float far) || far<0) continue;
                        hidden++;
                        by["thing "+boxes.FindIndex(p=>p.t==t)]=1;
                        break;
                    }
                }
            what=string.Join(",",by.Keys);
            return hidden/(float)(n*n);
        }

        // No thing in another one, none more than a third over the edge. In meters of the cart.
        internal string TestStowed(out string where)
        {
            var boxes=new List<Bounds>();
            string bad="";
            where="";
            for(int i=0;i<cargo.Count;i++)
            {
                if(!cargo[i]) continue;
                var t=cargo[i].transform;
                var b=LocalBounds(t);
                var size=t.localRotation*Vector3.Scale(b.size,t.localScale);
                var box=new Bounds(t.localPosition+t.localRotation*Vector3.Scale(b.center,t.localScale),new Vector3(Mathf.Abs(size.x),Mathf.Abs(size.y),Mathf.Abs(size.z)));
                where+=System.FormattableString.Invariant($" [{i} x {box.min.x:0.00}..{box.max.x:0.00} y {box.min.y:0.00}..{box.max.y:0.00} z {box.min.z:0.00}..{box.max.z:0.00}]");
                float over=Mathf.Max((-.54f-box.min.x)/box.size.x,(box.max.x-.54f)/box.size.x,(-.27f-box.min.z)/box.size.z,(box.max.z-1.29f)/box.size.z);
                if(over>.334f) bad+=$" {i} hangs over by {over:0.00}";
                for(int k=0;k<boxes.Count;k++)
                {
                    var a=boxes[k];
                    if(Mathf.Min(a.max.x,box.max.x)-Mathf.Max(a.min.x,box.min.x)>.03f && Mathf.Min(a.max.y,box.max.y)-Mathf.Max(a.min.y,box.min.y)>.03f && Mathf.Min(a.max.z,box.max.z)-Mathf.Max(a.min.z,box.min.z)>.03f) bad+=$" {i} stands in {k}";
                }
                boxes.Add(box);
            }
            return bad;
        }

        // --- what is mended ---------------------------------------------------------------------------------

        sealed class Tag { internal LootItem of; internal int worth; internal Transform card; internal TMPro.TextMeshPro text; internal bool used; internal Vector3 at; }
        readonly List<Tag> tags=new();

        // A small card leans before it: from the door one sees what is done and what still waits.
        void Cards()
        {
            foreach(var t in tags) t.used=false;
            var home=state.Home.transform.position;
            for(int i=0;i<LootItem.All.Count;i++)
            {
                var item=LootItem.All[i];
                if(!item || item.IsInInventory || item.mended==0 || !item.Heavy) continue;
                var at=item.transform.position;
                if((at-home).sqrMagnitude>12*12) continue;
                CampaignRules.Unpack(item.mended,out int done,out _,out int cracks);
                if(done<CampaignRules.Whole || cracks>1) continue;
                Tag tag=null;
                foreach(var t in tags) if(ReferenceEquals(t.of,item)) { tag=t; break; }
                if(tag==null) foreach(var t in tags) if(!t.of) { tag=t; break; }
                if(tag==null) tags.Add(tag=NewTag());
                tag.used=true;
                int worth=state.Price(item.Prefab,item.mended);
                if(ReferenceEquals(tag.of,item) && tag.worth==worth && tag.at==at) continue;
                if(tag.worth!=worth || !ReferenceEquals(tag.of,item)) tag.text.text=$"MENDED\n${worth}";
                tag.of=item;
                tag.worth=worth;
                tag.at=at;
                var size=item.TryGetComponent<BoxCollider>(out var box) ? box.size : Vector3.one*.5f;
                var turn=item.transform.rotation;
                bool side=state.Sideways(item);
                var front=side ? turn*Vector3.right : turn*Vector3.back;
                float deep=(side ? size.x : size.z)*.5f;
                tag.card.SetPositionAndRotation(at-Vector3.up*(CampaignState.Rest(item)-.076f)+front*(deep+.045f),Quaternion.LookRotation(-front)*Quaternion.Euler(24,0,0));
                tag.card.gameObject.SetActive(true);
            }
            foreach(var t in tags)
                if(!t.used && t.of is not null) { t.of=null; t.card.gameObject.SetActive(false); }
        }

        Tag NewTag()
        {
            var card_=new GameObject("Price card").transform;
            card_.SetParent(root,false);
            var paper=Slab(card_,"Paper");
            paper.localScale=new Vector3(.24f,.16f,.003f);
            var text=Letter(card_,new Vector3(0,0,-.004f),0,"");
            text.rectTransform.sizeDelta=new Vector2(.225f,.17f);
            text.enableAutoSizing=false;
            text.fontSize=.44f;
            text.textWrappingMode=TMPro.TextWrappingModes.NoWrap;
            text.lineSpacing=-22;
            // Ink takes no light, and it is not painted anew with the signs.
            letters.Remove(text);
            text.color=new Color(.05f,.04f,.03f);
            return new Tag {card=card_,text=text};
        }
    }
}
