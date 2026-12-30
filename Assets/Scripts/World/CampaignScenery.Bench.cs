using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;

namespace DebtHunt.World
{
    // What is seen and heard at the workbench: the machines that were bolted on, the tin with the parts, and the piece somebody works on,
    // at its true size and in front of everybody, opened as long as he does. See CampaignMend.
    public sealed partial class CampaignScenery
    {
        // Meters of the cabin, x to the bench, z to the back wall. The bench is .7 deep, and whoever works at it looks along +x.
        static readonly Vector3 benchTop=new(2.68f,.868f,-1.11f);
        internal Vector3 BenchTop => state.Home.transform.TransformPoint(benchTop)+Vector3.up*.15f;

        // Where one stands to work at it, and what he looks at. Before a tall piece a little farther back and higher. aside: to his right.
        internal Vector3 BenchFoot(float aside,out Vector3 aim)
        {
            float tall=Mathf.InverseLerp(.35f,.6f,pieceHigh);
            aim=BenchTop+Vector3.up*(.2f+.06f*tall);
            return state.Home.transform.TransformPoint(benchTop.x-1.06f-.12f*tall,0,benchTop.z-aside);
        }
        float pieceHigh;

        readonly Transform[] machines=new Transform[4];
        readonly Transform[] bits=new Transform[10];
        readonly Transform[] tins=new Transform[3];
        Transform piece,rubble;
        string pieceWord,pieceName="";
        Vector3 pieceAt;
        Quaternion pieceTurn;
        float felt;

        void Benches()
        {
            var home=state.Home.transform;
            var turn=home.rotation*Quaternion.Euler(0,90,0);
            float top=benchTop.y;
            // Plain boxes where the kit has no model yet. The front of every one looks to -z of its own.
            Transform Bolted(string prop,float x,float y,float z,params (string part,Vector3 middle,Vector3 size)[] plain)
            {
                var t=Piece(prop,home.TransformPoint(x,y,z),turn,plain);
                t.gameObject.SetActive(false);
                return t;
            }
            machines[(int)Craft.Metal]=Bolted("DH_BENCH_PRESS",2.64f,top,-.55f,("Foot",new Vector3(0,.02f,0),new Vector3(.24f,.04f,.34f)),
                ("Post",new Vector3(0,.32f,.1f),new Vector3(.06f,.6f,.06f)),("Head",new Vector3(0,.58f,0),new Vector3(.18f,.17f,.32f)),
                ("Drill",new Vector3(0,.43f,-.1f),new Vector3(.025f,.16f,.025f)));
            machines[(int)Craft.Electric]=Bolted("DH_BENCH_SOLDER",2.97f,top,-1.67f,("Station",new Vector3(0,.06f,0),new Vector3(.18f,.12f,.12f)),
                ("Iron",new Vector3(.12f,.05f,0),new Vector3(.02f,.02f,.1f)));
            machines[(int)Craft.Fine]=Bolted("DH_BENCH_JEWEL",2.93f,top,-1.985f,("Case",new Vector3(0,.03f,0),new Vector3(.26f,.06f,.18f)),
                ("Lid",new Vector3(0,.12f,.09f),new Vector3(.26f,.17f,.02f)));
            rubble=Bolted("DH_BENCH_WRECK",1.95f,.02f,benchTop.z,("Board",new Vector3(0,.03f,0),new Vector3(.9f,.04f,.2f)),("Leg",new Vector3(.2f,.06f,-.2f),new Vector3(.08f,.08f,.6f)));
            // The middle of the bench belongs to the piece. The logbook moves aside, the lamp onto the wall.
            var book=CampaignState.Find(state.Home,"Logbook");
            if(book) book.position+=home.TransformPoint(2.5f,top,-1.95f)-home.TransformPoint(2.487f,top,-1.199f);
            var glow=CampaignState.Find(state.Home,"Workbench light");
            if(glow && CampaignKit.Has("DH_LAMP_HOOK"))
            {
                Transform lamp=null;
                foreach(var t in CampaignState.FindAll(state.Home,"StormLamp"))
                    if(!lamp || (t.position-glow.position).sqrMagnitude<(lamp.position-glow.position).sqrMagnitude) lamp=t;
                CampaignKit.Place("DH_LAMP_HOOK",root,home.TransformPoint(3.1f,1.65f,-2.25f),turn);
                if(lamp)
                {
                    var way=home.TransformPoint(2.95f,1.3f,-2.25f)-lamp.position;
                    lamp.position+=way;
                    if(!glow.IsChildOf(lamp)) glow.position+=way;
                }
            }
            if(CampaignKit.Has("DH_PARTS_TIN_0"))
            {
                for(int i=0;i<tins.Length;i++) tins[i]=CampaignKit.Place("DH_PARTS_TIN_"+i,root,home.TransformPoint(2.5f,top,-1.65f),turn);
                Tins(state.Parts);
                return;
            }
            var tin=Piece("Bench tin",home.TransformPoint(2.5f,top,-1.65f),turn,("Floor",new Vector3(0,.005f,0),new Vector3(.17f,.01f,.12f)),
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

        // Empty, a few, full.
        void Tins(float parts)
        {
            int look=parts<1 ? 0 : parts<6 ? 1 : 2;
            for(int i=0;i<tins.Length;i++) if(tins[i]) tins[i].gameObject.SetActive(i==look);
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
                Tins(value);
                for(int i=0;i<bits.Length;i++) if(bits[i]) bits[i].gameObject.SetActive(i<value);
                return true;
            }
            if(id==CampaignState.Wrecked) { if(rubble) rubble.gameObject.SetActive(value>.5f); return true; }
            if(!id.StartsWith("machine/",System.StringComparison.Ordinal)) return false;
            return true;     // Mends shows them
        }

        internal void BenchCracks()
        {
            Sparks(BenchTop,46,1.1f);
            felt=1;
        }

        static int FinishStage(int status)
        {
            CampaignRules.Unpack(status,out int done,out _,out int cracks);
            return cracks>0 ? 1 : done>=CampaignRules.Whole ? 3 : done>0 ? 2 : 0;
        }

        // Baked models use a single atlas per tier. Keep the shared material, including its existing tint.
        internal static void ShowCondition(Transform visual,string id,int status)
        {
            if(!visual || id is not ("Loot_Television" or "Loot_Pump" or CampaignRules.RadioGoods)) return;
            int stage=FinishStage(status);
            var tint=stage switch
            {
                1 => new Color(.73f,.58f,.48f),
                2 => new Color(.94f,.88f,.79f),
                3 => Color.white,
                _ => new Color(.72f,.76f,.74f)
            };
            var block=new MaterialPropertyBlock();
            foreach(var mesh in visual.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mat=mesh.sharedMaterial;
                if(!mat || !mat.HasProperty("_BaseColor")) continue;
                mesh.GetPropertyBlock(block);
                block.SetColor("_BaseColor",mat.GetColor("_BaseColor")*tint);
                block.SetFloat("_Smoothness",stage==3 ? .48f : .17f);
                mesh.SetPropertyBlock(block);
            }
        }

        void Lie(string word)
        {
            bool fresh=pieceWord==null;
            string old=pieceName;
            CampaignState.Loaded(pieceWord ?? "",out int previous);
            pieceWord=word;
            string name=CampaignState.Loaded(word,out int status);
            if(name==pieceName)
            {
                if(piece && FinishStage(status)!=FinishStage(previous)) ShowCondition(piece,name,status);
                return;
            }
            pieceName=name;
            if(Mend!=null) { Mend.Destroy(); Mend=null; }
            if(piece) { piece.SetPositionAndRotation(pieceAt,pieceTurn); Goes(piece,old); }
            piece=null;
            pieceHigh=0;
            if(name.Length==0) return;
            var home=state.Home.transform;
            var at=home.TransformPoint(benchTop);
            var turn=home.rotation*Quaternion.Euler(0,90,0);
            var look=state.Look(name);
            piece=look ? Copy(look,at,turn) : Piece(name,at,turn,("Body",new Vector3(0,.18f,0),new Vector3(.42f,.36f,.34f)));
            piece.name="On the bench";
            ShowCondition(piece,name,status);
            pieceAt=piece.position;
            pieceTurn=piece.rotation;
            if(!fresh) Comes(piece,name);
            foreach(var r in piece.GetComponentsInChildren<Renderer>()) pieceHigh=Mathf.Max(pieceHigh,r.bounds.max.y-at.y);
        }

        void MoveBench()
        {
            string word=state.Word(CampaignState.OnBench);
            if(!ReferenceEquals(word,pieceWord)) Lie(word);
            Mends();
            felt=Mathf.MoveTowards(felt,0,Time.deltaTime*3);
            if(!piece || felt<=0) return;
            float shake=felt*.012f,t=Time.time;
            piece.SetPositionAndRotation(pieceAt+new Vector3(Mathf.Sin(t*71),Mathf.Abs(Mathf.Sin(t*93))*.7f,Mathf.Sin(t*83))*shake,
                pieceTurn*Quaternion.Euler(Mathf.Sin(t*77)*shake*160,0,Mathf.Sin(t*89)*shake*160));
        }

        // --- the opened piece ------------------------------------------------------------------------------------

        internal MendStage Mend { get; private set; }
        int mendSeed;

        // The same on every machine: somebody works, so it is open, at the step the word on the bench stands at.
        void Mends()
        {
            MendLoops.Run(Ears);
            bool machine=state.Installs.Length>0;
            string name=machine ? state.Installs : pieceName;
            bool works=state.Worker!=0 && state.Challenge!=0 && name.Length>0 && (machine || piece);
            var craft=(int)CampaignRules.MachineFor(name);
            if(Mend!=null && (!works || Mend.prefab!=name)) Mend.Close();
            if(Mend!=null && Mend.Closed) { Mend.Destroy(); Mend=null; }
            for(int i=1;i<machines.Length;i++)
            {
                bool stands=state.Machine((Craft)i) || works && machine && craft==i;
                if(machines[i] && machines[i].gameObject.activeSelf!=stands) machines[i].gameObject.SetActive(stands);
            }
            if(works && Mend==null) { Settle_(); Mend=Opened(name,machine,craft); mendSeed=0; }
            if(works && Mend.prefab==name)
            {
                int mended=0;
                if(!machine) CampaignState.Loaded(state.Word(CampaignState.OnBench),out mended);
                CampaignRules.Unpack(mended,out int done,out _,out _);
                var recipe=CampaignRules.Recipe(name,mended);
                int now=machine ? state.MendOver ? 1 : 0 : CampaignRules.StepAt(done,recipe.Length);
                bool other=mendSeed!=state.Challenge;
                // What has just been finished stays for a breath before the next step comes.
                if(now<recipe.Length && (other || now!=Mend.Index && (Mend.DoneFor>.65f || Mend.Job==null || !Mend.Job.Done && !Mend.Job.mine)))
                {
                    mendSeed=state.Challenge;
                    var me=PlayerHealth.LocalPlayer;
                    Mend.Begin(recipe[now],now,mendSeed,CampaignToil.Bench && me && state.Worker==CampaignState.Number(me));
                }
            }
            Mend?.Step(Time.deltaTime);
        }

        MendStage Opened(string name,bool machine,int craft)
        {
            var turn=state.Home.transform.rotation*Quaternion.Euler(0,90,0);
            if(machine)
            {
                // Its foot, on the wood before it. One looks down on it.
                var foot=machines[craft] ? machines[craft].position : BenchTop;
                float before=machines[craft] ? LocalBounds(machines[craft]).min.z*machines[craft].lossyScale.z : 0;
                return new MendStage(root,name,foot+turn*new Vector3(0,.014f,Mathf.Clamp(before-.075f,-.36f,-.10f)),turn*Quaternion.Euler(76,0,0),.92f,true);
            }
            var b=LocalBounds(piece);
            var scale=piece.lossyScale;
            float wide=b.size.x*scale.x,tall=b.size.y*scale.y,size=Mathf.Clamp(wide/.45f,.74f,1);
            float low=b.min.y*scale.y,high=Mathf.Max(low+.172f*size,low+tall*.52f);
            var at=piece.position+piece.rotation*new Vector3(b.center.x*scale.x,high,b.min.z*scale.z-.056f*size);
            return new MendStage(root,name,at,piece.rotation,size,false);
        }
    }
}
