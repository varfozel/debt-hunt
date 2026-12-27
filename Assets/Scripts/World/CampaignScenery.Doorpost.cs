using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using TMPro;
using UnityEngine;

namespace DebtHunt.World
{
    // Beside the door of the cabin everybody who ends here cuts a line into a board. Only somebody who has been here before has one.
    public sealed partial class CampaignScenery
    {
        internal Transform Doorpost { get; private set; }
        const float BoardWide=.5f,BoardTall=.62f;

        void Doorposts()
        {
            var leaf=state.Home.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="CabinDoor");
            if(!leaf) return;
            // Where it stands when it is shut, as CampaignState.Bind shuts it. The house has its middle behind it.
            var door=leaf.parent.TransformPoint(0,.11f,2.8f);
            var outward=Vector3.ProjectOnPlane(leaf.parent.forward,Vector3.up).normalized;
            if(Vector3.Dot(door-leaf.parent.position,outward)<0) outward=-outward;
            var side=Vector3.Cross(Vector3.up,outward);
            for(float off=.95f;off<2.4f;off+=.15f)
                foreach(int s in new[]{1,-1})
                {
                    if(!Wall(door+side*(s*off)+Vector3.up*1.5f,outward,side,out var at)) continue;
                    doorpost=(at+outward*.02f,Quaternion.LookRotation(-outward));
                    return;
                }
        }
        (Vector3 at,Quaternion turn)? doorpost;

        // What is cut into it is known only when the campaign has been read.
        internal void Carve()
        {
            string cut=state.Carved;
            if(cut.Length==0) return;
            if(doorpost is not var (at,turn)) { Debug.LogWarning("No wall for the doorpost."); return; }
            Doorpost=new GameObject("Doorpost").transform;
            Doorpost.SetParent(root,false);
            Doorpost.SetPositionAndRotation(at,turn);
            var board=new GameObject("Boards");
            board.transform.SetParent(Doorpost,false);
            board.AddComponent<MeshFilter>().sharedMesh=PostMesh();
            // The same timber as the ladder of the tower. It is laid out by the metre, the furniture is not.
            var tower=state.SiteOf(WorldPoi.Kind.Lookout);
            var wood=tower ? tower.GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="KitTimber")?.GetComponentInChildren<MeshRenderer>() : null;
            board.AddComponent<MeshRenderer>().sharedMaterial=wood ? wood.sharedMaterial : CampaignKit.Active.metal;
            var box=Doorpost.gameObject.AddComponent<BoxCollider>();
            box.isTrigger=true;
            box.size=new Vector3(BoardWide,BoardTall,.1f);
            var lines=cut.Split('\n');
            float step=(BoardTall-.06f)/CampaignProfile.Kept;
            for(int i=0;i<lines.Length;i++)
            {
                var t=Letter(Doorpost,new Vector3(0,BoardTall*.5f-.03f-step*(i+.5f),-.0195f),(i*37%5-2)*.35f,lines[i]);
                t.rectTransform.sizeDelta=new Vector2(BoardWide-.05f,step*.86f);
                t.fontSizeMin=.1f;
                t.textWrappingMode=TextWrappingModes.NoWrap;
                t.alignment=TextAlignmentOptions.Left;
            }
        }

        // Three upright boards, not quite of one length.
        static Mesh PostMesh()
        {
            var v=new List<Vector3>();
            var uv=new List<Vector2>();
            var tri=new List<int>();
            float wide=BoardWide/3;
            for(int n=0;n<3;n++)
            {
                var c=new Vector3((n-1)*wide,(n-1)*.006f,0);
                var s=new Vector3(wide-.003f,BoardTall+n%2*.014f,.035f);
                foreach(var side in new[]{Vector3.up,Vector3.down,Vector3.left,Vector3.right,Vector3.forward,Vector3.back})
                {
                    var a=side.y!=0 ? Vector3.right : Vector3.up;
                    var b=Vector3.Cross(side,a);
                    float w=Mathf.Abs(Vector3.Dot(s,b)),h=Mathf.Abs(Vector3.Dot(s,a));
                    int i=v.Count;
                    for(int k=0;k<4;k++)
                    {
                        float x=k is 1 or 2 ? .5f : -.5f,y=k>1 ? .5f : -.5f;
                        v.Add(c+Vector3.Scale(s,side*.5f+b*x+a*y));
                        uv.Add(new Vector2((x+.5f)*w+.74f,(y+.5f)*h+.42f+n*.03f)*.5f);   // a clean piece of the sheet
                    }
                    tri.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
                }
            }
            var m=new Mesh {name="Doorpost"};
            m.SetVertices(v);
            m.SetUVs(0,uv);
            m.SetTriangles(tri,0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            return m;
        }

        // A flat piece of the front, wide enough for the board, with nothing before it.
        static bool Wall(Vector3 middle,Vector3 outward,Vector3 side,out Vector3 at)
        {
            at=default;
            float near=float.MaxValue,far=0;
            for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                {
                    var from=middle+side*(x*BoardWide*.5f)+Vector3.up*(y*BoardTall*.5f)+outward*.9f;
                    if(!Physics.Raycast(from,-outward,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore) || Vector3.Dot(hit.normal,outward)<.9f) return false;
                    for(var t=hit.transform;t;t=t.parent) if(t.name is "CabinDoor" or "KitLeaf" || t.GetComponent<Mirror.NetworkIdentity>()) return false;
                    near=Mathf.Min(near,hit.distance);
                    far=Mathf.Max(far,hit.distance);
                    if(x==0 && y==0) at=hit.point;
                }
            at+=outward*(.9f-near-Vector3.Dot(at-middle,outward));
            return far-near<.07f;
        }
    }
}
