using System.Linq;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed partial class CampaignScenery
    {
        // Two places that the ready-made pieces leave open.
        void Shut()
        {
            // From the barrels onto the woodshed and from there onto the cabin: up there no wolf gets at anybody. Nobody stands on that roof.
            var shed=CampaignState.Find(state.Home,"Woodshed");
            if(shed)
            {
                var b=LocalBounds(shed);
                const float from=2.3f,to=5.2f;      // over the heads of those inside
                Box("Over the woodshed",shed,new Vector3(b.center.x,(from+to)*.5f,b.center.z),new Vector3(b.size.x+.1f,to-from,b.size.z+.1f));
            }
            // Between two piles of a row there is just room enough to come down in and hardly any to get out of.
            foreach(var site in state.Grid.locations)
            {
                if(!site) continue;
                var piles=site.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="SplitLogs").ToArray();
                for(int i=0;i<piles.Length;i++)
                    for(int j=i+1;j<piles.Length;j++)
                    {
                        Transform a=piles[i].transform,b=piles[j].transform;
                        Vector3 at=a.TransformPoint(piles[i].center),way=b.TransformPoint(piles[j].center)-at;
                        if(a.parent!=b.parent || way.magnitude>1.8f || Quaternion.Angle(a.rotation,b.rotation)>8) continue;
                        // As wide as the piles, from the middle of the one to the middle of the other.
                        var local=Quaternion.Inverse(a.rotation)*way;
                        var size=Vector3.Scale(piles[i].size,a.lossyScale);
                        bool deep=Mathf.Abs(local.z)>Mathf.Abs(local.x);
                        if(Mathf.Abs(deep ? local.x : local.z)>.4f) continue;
                        size=deep ? new Vector3(size.x,size.y-.02f,Mathf.Abs(local.z)) : new Vector3(Mathf.Abs(local.x),size.y-.02f,size.z);
                        Box("Between the piles",a,a.InverseTransformPoint(at+way*.5f),size);
                    }
            }
        }

        // Unseen and solid. In metres, whatever size the piece has.
        void Box(string called,Transform beside,Vector3 local,Vector3 size)
        {
            var t=new GameObject(called).transform;
            t.SetParent(root,false);
            t.SetPositionAndRotation(beside.TransformPoint(local),beside.rotation);
            t.gameObject.AddComponent<BoxCollider>().size=size;
        }
    }
}
