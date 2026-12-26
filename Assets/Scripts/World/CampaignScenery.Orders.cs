using System.Linq;
using UnityEngine;
using Want=DebtHunt.World.CampaignRules.Want;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // The slips on the table, and blade, stove and bell on their way to him: in their old place, on the cart, or standing somewhere.
    public sealed partial class CampaignScenery
    {
        readonly Transform[] slipPapers=new Transform[2],slipOld=new Transform[3],slipLooks=new Transform[3],slipBodies=new Transform[3];
        internal Transform SlipBedding { get; private set; }
        internal Vector3 SlipSpot => slipPapers[0] ? slipPapers[0].position : state.Home.transform.position+Vector3.up;
        internal Transform SlipPaper(int i) => slipPapers[i];
        static int Third(Want want) => want==Want.Blade ? 0 : want==Want.Stove ? 1 : 2;
        internal Transform SlipBody(Want want) => slipBodies[Third(want)];
        internal GameObject SlipLook(string word) => CampaignRules.SpecialOf(word) is var want && want!=Want.None && slipLooks[Third(want)] ? slipLooks[Third(want)].gameObject : null;

        void Slips()
        {
            Papers();
            slipOld[0]=Part(CampaignState.Find(state.SiteOf(Kind.Sawmill),"KitMillSaw"),"Blade");
            slipOld[1]=CampaignState.Find(state.SiteOf(Kind.Settlement),"IronStove");
            slipOld[2]=Part(Bell,"Bell");
            for(int i=0;i<3;i++)
            {
                slipLooks[i]=Likeness(slipOld[i],i==0,"Slip thing "+i);
                var body=Instantiate(slipLooks[i],nowhere,Quaternion.identity,root);
                body.name="Slip body "+i;
                if(i==0) Lean(body);
                foreach(var r in body.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff=false;
                CampaignState.Cover(body.gameObject);
                body.gameObject.SetActive(false);
                slipBodies[i]=body;
            }
            var rags=new GameObject("What it sleeps on").transform;
            rags.SetParent(root,false);
            rags.position=nowhere;
            // The bed itself lies there already. This is only where the hands go.
            var box=rags.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;
            box.center=new Vector3(0,.25f,0);
            box.size=new Vector3(1.1f,.6f,1.1f);
            SlipBedding=rags;
            rags.gameObject.SetActive(false);
        }

        // A copy that stands on its foot, in its true size. Hidden, but there: the cart asks for its measure.
        Transform Likeness(Transform old,bool flat,string name)
        {
            var whole=new GameObject(name).transform;
            whole.SetParent(root,false);
            whole.position=nowhere;
            Transform copy;
            if(old)
            {
                copy=Instantiate(old.gameObject,whole).transform;
                copy.gameObject.SetActive(true);
                foreach(var b in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(b);
                foreach(var c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                copy.localScale=old.lossyScale;
            }
            else
            {
                copy=GameObject.CreatePrimitive(flat ? PrimitiveType.Cylinder : PrimitiveType.Cube).transform;
                DestroyImmediate(copy.GetComponent<Collider>());
                copy.SetParent(whole,false);
                copy.localScale=flat ? new Vector3(.9f,.01f,.9f) : new Vector3(.5f,.6f,.5f);
                if(CampaignKit.Active.metal) copy.GetComponent<MeshRenderer>().sharedMaterial=CampaignKit.Active.metal;
            }
            copy.localPosition=Vector3.zero;
            copy.localRotation=Quaternion.identity;
            var b0=LocalBounds(whole);
            // A blade lies on its side: its thin way is up.
            if(flat && b0.size.y>Mathf.Min(b0.size.x,b0.size.z)) copy.localRotation=b0.size.x<b0.size.z ? Quaternion.Euler(0,0,90) : Quaternion.Euler(90,0,0);
            b0=LocalBounds(whole);
            copy.localPosition=new Vector3(-b0.center.x,-b0.min.y,-b0.center.z);
            foreach(var r in whole.GetComponentsInChildren<Renderer>(true)) { r.enabled=true; r.forceRenderingOff=true; }
            return whole;
        }

        // A blade with its shaft does not balance on a tooth: it rests on its rim and on the longer end of the shaft.
        static void Lean(Transform body)
        {
            var copy=body.GetChild(0);
            if(copy.localRotation!=Quaternion.identity) return;
            var b=LocalBounds(copy);
            var size=copy.localScale;
            float right=b.max.x*size.x,left=-b.min.x*size.x,rim=b.extents.y*size.y,end=Mathf.Max(right,left);
            if(end<.2f) return;
            float tilt=Mathf.Atan2(rim,end);
            copy.localRotation=Quaternion.Euler(0,0,tilt*Mathf.Rad2Deg*(right>left ? -1 : 1));
            copy.localPosition=new Vector3(0,rim*Mathf.Cos(tilt)-.01f,0);
        }

        // Side by side on the table, at the free places nearest to the one who comes in.
        void Papers()
        {
            var table=CampaignState.Find(state.Home,"TrestleTable");
            var paper=PaperMesh();
            var b=table ? LocalBounds(table) : new Bounds(Vector3.up*.8f,Vector3.one);
            float top=b.max.y;
            bool longX=b.size.x*table_(table).x>=b.size.z*table_(table).z;
            var spots=new System.Collections.Generic.List<Vector3>();
            // Only small things that stand on it: walls, chairs and the table itself are no clutter.
            var top_=table ? table.TransformPoint(new Vector3(b.center.x,top,b.center.z)) : Vector3.zero;
            var things=state.Home.GetComponentsInChildren<Renderer>().Where(r=>r.enabled && r.transform!=table && (r.bounds.center-top_).sqrMagnitude<1.6f*1.6f &&
                r.bounds.size.magnitude<.9f && r.bounds.max.y>top_.y+.001f && Mathf.Abs(r.bounds.min.y-top_.y-.08f)<.16f && r is not ParticleSystemRenderer).Select(r=>r.bounds).ToArray();
            // Glasses, plates and loose sheets have no body, but whoever looks for a slip sees them: the barest place wins.
            var free=new System.Collections.Generic.List<(Vector3 at,float hidden)>();
            for(int k=0;table && k<21*7;k++)
            {
                float along=((k%21)-10)/10f*.43f,across=.36f-k/21*.12f;
                var local=new Vector3(b.center.x+(longX ? along : across)*b.size.x,top,b.center.z+(longX ? across : along)*b.size.z);
                var at=table.TransformPoint(local);
                if(!Under(at+Vector3.up*.35f,out var hit) || Mathf.Abs(hit.point.y-at.y)>.06f || hit.normal.y<.9f) continue;
                if(Physics.CheckBox(hit.point+Vector3.up*.09f,new Vector3(.09f,.05f,.09f),table.rotation,~0,QueryTriggerInteraction.Ignore)) continue;
                if(Books.Any(book=>(book.position-hit.point).sqrMagnitude<.34f*.34f)) continue;
                float hidden=0;
                foreach(var t in things)
                    hidden+=Mathf.Max(0,Mathf.Min(t.max.x,hit.point.x+.13f)-Mathf.Max(t.min.x,hit.point.x-.13f))*Mathf.Max(0,Mathf.Min(t.max.z,hit.point.z+.13f)-Mathf.Max(t.min.z,hit.point.z-.13f));
                free.Add((hit.point,hidden));
            }
            foreach(var (at,_) in free.OrderBy(f=>f.hidden))
                if(spots.Count<2 && spots.All(s=>(s-at).sqrMagnitude>=.27f*.27f)) spots.Add(at);
            for(int i=0;i<2;i++)
            {
                var slip=new GameObject("Slip "+i).transform;
                slip.SetParent(root,false);
                var at=i<spots.Count ? spots[i] : (table ? table.TransformPoint(new Vector3(b.center.x,top,b.center.z)) : state.Home.transform.position+Vector3.up)+state.Home.transform.right*(i*.3f-.15f);
                slip.SetPositionAndRotation(at+Vector3.up*.004f,state.Home.transform.rotation*Quaternion.Euler(0,i==0 ? 11 : -16,0));
                var sheet=new GameObject("Sheet").transform;
                sheet.SetParent(slip,false);
                sheet.localScale=new Vector3(.75f,.75f,.62f);
                sheet.gameObject.AddComponent<MeshFilter>().sharedMesh=paper;
                sheet.gameObject.AddComponent<MeshRenderer>().sharedMaterial=CampaignNotes.Sheet(i==0 ? 4 : 5);
                var box=slip.gameObject.AddComponent<BoxCollider>();
                box.isTrigger=true;
                // Higher than the box of the table, or that one would be hit first.
                box.center=new Vector3(0,.1f,0);
                box.size=new Vector3(.24f,.24f,.26f);
                slip.gameObject.SetActive(false);
                slipPapers[i]=slip;
            }
        }
        static Vector3 table_(Transform t) => t ? t.lossyScale : Vector3.one;

        bool ShowSlip(string id)
        {
            if(!id.StartsWith(CampaignState.SlipKey,System.StringComparison.Ordinal)) return false;
            bool table=state.On(CampaignState.SlipTable);
            for(int i=0;i<2;i++) if(slipPapers[i]) slipPapers[i].gameObject.SetActive(table && state.Level(i==0 ? CampaignState.SlipA : CampaignState.SlipB)>0);
            foreach(var want in new[]{Want.Blade,Want.Stove,Want.Bell})
            {
                int k=Third(want),where=(int)state.Level(CampaignState.SpecialId(want));
                if(slipOld[k] && slipOld[k].gameObject.activeSelf!=(where==0)) slipOld[k].gameObject.SetActive(where==0);
                Set(slipBodies[k],where==2,CampaignState.SpecialId(want));
            }
            Set(SlipBedding,state.Promised==Want.Bedding && !state.On(CampaignState.SlipGot),CampaignState.SlipBed);
            return true;
        }

        void Set(Transform body,bool on,string id)
        {
            if(!body) return;
            if(body.gameObject.activeSelf!=on) body.gameObject.SetActive(on);
            if(!on) return;
            var pose=state.PoseOf(id);
            body.SetPositionAndRotation(pose.position,CampaignState.Slope(pose.position)*pose.rotation);
        }
    }
}
