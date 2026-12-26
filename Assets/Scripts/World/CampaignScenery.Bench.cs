using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // What is seen and heard at the workbench: the machines that were bolted on, the tin with the parts, and the piece somebody works on,
    // at its true size and in front of everybody. It creaks and trembles before it cracks.
    public sealed partial class CampaignScenery
    {
        // Meters of the cabin, x to the bench, z to the back wall. The bench is .7 deep, and whoever works at it looks along +x.
        static readonly Vector3 benchTop=new(2.68f,.872f,-1.24f);
        const float BenchRight=-1.92f,BenchLeft=-.62f;
        internal Vector3 BenchTop => state.Home.transform.TransformPoint(benchTop)+Vector3.up*.15f;

        readonly Transform[] machines=new Transform[4];
        readonly Transform[] bits=new Transform[10];
        Transform piece;
        string pieceWord,pieceName="";
        Vector3 pieceAt;
        Quaternion pieceTurn;
        float benchHit,benchCreak,benchGlint,felt;

        void Benches()
        {
            var home=state.Home.transform;
            var turn=home.rotation*Quaternion.Euler(0,-90,0);
            Transform Bolted(string loot,Vector3 at,params (string part,Vector3 middle,Vector3 size)[] plain)
            {
                var place=home.TransformPoint(at);
                var look=state.Look(loot);
                var t=look ? Copy(look,place,turn) : Piece(loot,place,turn,plain);
                t.name="Bench "+loot;
                t.gameObject.SetActive(false);
                return t;
            }
            float top=benchTop.y;
            machines[(int)Craft.Metal]=Bolted("Loot_DrillPress",new Vector3(2.84f,top,BenchLeft),("Foot",new Vector3(0,.02f,0),new Vector3(.24f,.04f,.34f)),
                ("Post",new Vector3(0,.32f,-.1f),new Vector3(.06f,.6f,.06f)),("Head",new Vector3(0,.58f,0),new Vector3(.18f,.17f,.32f)),
                ("Drill",new Vector3(0,.43f,.1f),new Vector3(.025f,.16f,.025f)),("Table",new Vector3(0,.25f,.05f),new Vector3(.2f,.02f,.2f)));
            machines[(int)Craft.Electric]=Bolted("Loot_SolderSet",new Vector3(2.88f,top,BenchRight),("Station",new Vector3(0,.06f,0),new Vector3(.18f,.12f,.14f)),
                ("Iron",new Vector3(.14f,.05f,.04f),new Vector3(.02f,.02f,.2f)),("Spool",new Vector3(-.13f,.03f,.05f),new Vector3(.06f,.06f,.06f)));
            machines[(int)Craft.Fine]=Bolted("Loot_JewelCase",new Vector3(2.5f,top,BenchLeft),("Case",new Vector3(0,.03f,0),new Vector3(.26f,.06f,.18f)),
                ("Lid",new Vector3(0,.12f,-.09f),new Vector3(.26f,.17f,.02f)));
            var tin=Piece("Bench tin",home.TransformPoint(new Vector3(2.46f,top,-1.74f)),turn,("Floor",new Vector3(0,.005f,0),new Vector3(.17f,.01f,.12f)),
                ("Front",new Vector3(0,.025f,.06f),new Vector3(.17f,.05f,.005f)),("Back",new Vector3(0,.025f,-.06f),new Vector3(.17f,.05f,.005f)),
                ("Left",new Vector3(-.085f,.025f,0),new Vector3(.005f,.05f,.12f)),("Right",new Vector3(.085f,.025f,0),new Vector3(.005f,.05f,.12f)));
            for(int i=0;i<bits.Length;i++)
            {
                // Bolts and cogs, more of them the more parts there are.
                var bit=bits[i]=GameObject.CreatePrimitive(i%3==0 ? PrimitiveType.Cylinder : PrimitiveType.Cube).transform;
                DestroyImmediate(bit.GetComponent<Collider>());
                bit.name="Part";
                bit.SetParent(tin,false);
                bit.localPosition=new Vector3(-.06f+i%4*.04f,.018f+i/4*.012f,-.035f+i%3*.034f);
                bit.localRotation=Quaternion.Euler(i%3==0 ? 90 : 0,i*47,i*11);
                bit.localScale=i%3==0 ? new Vector3(.018f,.02f,.018f) : new Vector3(.034f,.014f,.02f);
                if(CampaignKit.Active.metal) bit.GetComponent<MeshRenderer>().sharedMaterial=CampaignKit.Active.metal;
                bit.gameObject.SetActive(false);
            }
        }

        // Only what can be seen of a thing.
        Transform Copy(GameObject look,Vector3 at,Quaternion turn)
        {
            var thing=Instantiate(look,root);
            foreach(var c in thing.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach(var r in thing.GetComponentsInChildren<Renderer>(true)) { r.enabled=true; r.forceRenderingOff=false; }
            var t=thing.transform;
            t.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            var b=LocalBounds(t);
            var middle=Vector3.Scale(new Vector3(b.center.x,b.min.y,b.center.z),t.localScale);
            t.SetPositionAndRotation(at-turn*middle,turn);
            return t;
        }

        bool ShowBench(string id,float value)
        {
            if(id==CampaignState.PartsTin)
            {
                for(int i=0;i<bits.Length;i++) if(bits[i]) bits[i].gameObject.SetActive(i<value);
                return true;
            }
            if(!id.StartsWith("machine/",System.StringComparison.Ordinal)) return false;
            for(int i=1;i<machines.Length;i++)
                if(id==CampaignState.MachineId((Craft)i) && machines[i]) machines[i].gameObject.SetActive(value>.5f);
            return true;
        }

        internal void BenchCracks()
        {
            Sparks(BenchTop,46,1.1f);
            felt=1;
        }

        void Lie(string word)
        {
            pieceWord=word;
            string name=word.Length>0 ? CampaignState.Loaded(word,out _) : "";
            if(name==pieceName) return;
            pieceName=name;
            if(piece) Destroy(piece.gameObject);
            piece=null;
            if(name.Length==0) return;
            var home=state.Home.transform;
            var at=home.TransformPoint(benchTop);
            var turn=home.rotation*Quaternion.Euler(0,-90,0);
            var look=state.Look(name);
            piece=look ? Copy(look,at,turn) : Piece(name,at,turn,("Body",new Vector3(0,.18f,0),new Vector3(.42f,.36f,.34f)));
            piece.name="On the bench";
            pieceAt=piece.position;
            pieceTurn=piece.rotation;
        }

        void MoveBench()
        {
            string word=state.Word(CampaignState.OnBench);
            if(!ReferenceEquals(word,pieceWord)) Lie(word);
            // His own hands are felt at once. What the others see of a friend's is a moment old.
            bool mine=CampaignToil.Bench && !CampaignToil.Steadies,pushes=mine ? CampaignToil.Pushes : state.Worker!=0 && state.Level(CampaignState.Heat)>0;
            float tension=mine ? CampaignToil.Tension : state.Level(CampaignState.Heat),dt=Time.deltaTime;
            felt=Mathf.MoveTowards(felt,0,dt*3);
            if(piece)
            {
                float shake=Mathf.InverseLerp(CampaignRules.Taut,CampaignRules.Breaks,tension),t=Time.time;
                shake=shake*shake*.0035f+(pushes ? .0004f : 0)+felt*.012f;
                piece.SetPositionAndRotation(pieceAt+new Vector3(Mathf.Sin(t*71),Mathf.Abs(Mathf.Sin(t*93))*.7f,Mathf.Sin(t*83))*shake,
                    pieceTurn*Quaternion.Euler(Mathf.Sin(t*77)*shake*160,0,Mathf.Sin(t*89)*shake*160));
            }
            bool hot=tension>=CampaignRules.Taut;
            var at=BenchTop;
            bool low=CampaignKit.Clips("bench_low").Length>0,sings=CampaignKit.Clips("bench_hot").Length>0;
            // Nobody at it: whatever was reported last is over.
            if(low && sings) Ears.Bench(at,mine || state.Worker!=0 ? tension : 0,pushes);
            if(!pushes) { benchHit=0; benchCreak=.05f; return; }
            // Until the kit has these two: strokes of the hammer, quicker and quicker.
            if((!low || !sings) && (benchHit-=dt)<=0)
            {
                benchHit=Mathf.Lerp(.62f,.20f,tension/100);
                CampaignSound.At("bench_hit",at,hot ? .9f : .55f,hot ? 45 : 18);
            }
            if(tension>=CampaignRules.Creaks && (benchCreak-=dt)<=0)
            {
                benchCreak=Mathf.Lerp(.60f,.30f,Mathf.InverseLerp(CampaignRules.Creaks,CampaignRules.Breaks,tension)); // sooner and sooner
                CampaignSound.At(CampaignState.Cue("bench_creak","pry"),at,.95f,20);
            }
            if(hot && (benchGlint-=dt)<=0)
            {
                benchGlint=Random.Range(.08f,.3f);
                Sparks(at,Random.Range(1,4),.5f);
            }
        }
    }
}
