using System;
using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    public sealed class WorldPoi : MonoBehaviour
    {
        public enum Kind { Base, Sawmill, Radio, Settlement, Storage, Danger, Lookout, Camp, Shelter, Truck, Shed }
        public Kind kind;
        public int variant;
        public float radius, maxSlope=12, separation;
        public Biome[] biomes;
        public Vector3[] entrances,loot,patrol,interactions;
        public Bounds[] decor;
        public Vector3 audioOrigin;
        public Vector3[] roadLinks;
        public string Id => (int)kind<6 ? $"poi/{(int)kind}" : $"roadside/{(int)kind-6}";
        public string Socket(string name) => Id+"/"+name;

        public static int Layout(WorldRecipe recipe,int site) =>
            site==0 ? 0 : site>=6 ? site+5 : 1+(site-1)*2+(recipe.Stream(WorldRecipe.Domain.Props,site)&1);

        public static void Place(WorldGrid grid,WorldLandscape field,Func<WorldPoi,Transform,WorldPoi> create=null)
        {
            var previous=grid.locations;
            grid.locations=new WorldPoi[6+grid.roadside.Length];
            for(int i=0;i<grid.locations.Length;i++)
            {
                var source=grid.library[Layout(grid.recipe,i)];
                var p=i<6 ? grid.sites[i] : grid.roadside[i-6];
                var links=new List<Vector3>();
                if(i>=6) links.Add(grid.roadsideLinks[i-6]);
                else foreach(var road in grid.routes)
                {
                    if((int)road.from==i) links.Add(road.points[0]);
                    if((int)road.to==i) links.Add(road.points[road.points.Length-1]);
                }
                Vector3 front=links.Count>0 ? links[0]-p : Vector3.back;
                front.y=0;
                var rotation=Quaternion.LookRotation(-front);
                float maxRadius=i>=6 ? 6 : field.Radius((WorldGrid.Site)i)-2;
                var tile=grid.At(p);
                var biome=field.Habitat(new Vector2(p.x,p.z),out _,out _,out _);
                if(source.radius>maxRadius+.01f || Array.IndexOf(source.biomes,biome)<0)
                    throw new InvalidOperationException("Invalid pad for "+source.Id);
                for(int j=0;j<i;j++)
                {
                    var other=grid.locations[j];
                    if(Vector3.Distance(p,other.transform.position)<source.radius+other.radius+Mathf.Max(other.separation,source.separation))
                        throw new InvalidOperationException("Overlapping pads "+source.Id);
                }
                for(int k=0;k<8;k++)
                {
                    var edge=p+Quaternion.Euler(0,45*k,0)*Vector3.forward*source.radius;
                    var ground=grid.At(edge).surface;
                    if(Mathf.Abs(ground.SampleHeight(edge)-p.y)>Mathf.Tan(source.maxSlope*Mathf.Deg2Rad)*source.radius)
                        throw new InvalidOperationException("Excessive slope at "+source.Id);
                }
                var obj=previous!=null && i<previous.Length ? previous[i] : null;
                if(obj && (obj.variant!=source.variant || obj.kind!=source.kind))
                {
                    Retire(obj);
                    obj=null;
                }
                if(!obj) obj=create!=null ? create(source,tile.transform) : Instantiate(source,tile.transform);
                obj.transform.SetParent(tile.transform,false);
                obj.transform.SetPositionAndRotation(p,rotation);
                obj.roadLinks=links.ConvertAll<Vector3>(obj.transform.InverseTransformPoint).ToArray();
                grid.locations[i]=obj;
#if UNITY_EDITOR
                if(!Application.isPlaying)
                {
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(obj.transform);
                    UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
                }
#endif
            }
            if(previous!=null)
                for(int i=grid.locations.Length;i<previous.Length;i++) if(previous[i]) Retire(previous[i]);
        }

        static void Retire(WorldPoi obj)
        {
            if(Application.isPlaying) { obj.gameObject.SetActive(false); Destroy(obj.gameObject); }
            else DestroyImmediate(obj.gameObject);
        }

        Renderer[] visuals;
        bool hidden;
        public void Stream(Vector3 cameraPosition,float distance)
        {
            float limit=distance+radius+(hidden?0:24);
            bool far=(cameraPosition-transform.position).sqrMagnitude>limit*limit;
            if(far==hidden) return;
            hidden=far;
            visuals??=GetComponentsInChildren<Renderer>(true);
            foreach(var visual in visuals) if(visual) visual.forceRenderingOff=far;
        }
    }

    public sealed partial class WorldLandscape
    {
        // Small, flat pull-offs are chosen after the main network, before terrain painting.
        void Roadside()
        {
            var stops=new List<Vector3>();
            var links=new List<Vector3>();
            for(int i=0;i<5;i++)
            {
                var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.Props,100+i));
                for(int attempt=0;attempt<300;attempt++)
                {
                    var road=grid.routes[rng.Next(grid.routes.Length)];
                    if(road.points.Length<3) continue;
                    int j=rng.Next(1,road.points.Length-1);
                    var link=road.points[j];
                    var right=Vector3.Cross(Vector3.up,road.points[j+1]-road.points[j-1]).normalized;
                    var p=link+right*(rng.Next(2)==0?-15:15);
                    var q=new Vector2(p.x,p.z);
                    p.y=Sample(q,out _,out _,out float gap);
                    if(gap<10 || Basin(q/scale)<115+10/scale ||
                        Mathf.Max(Mathf.Abs(q.x),Mathf.Abs(q.y))>grid.size*.5f-14 ||
                        stops.Exists(s=>Vector3.Distance(s,p)<40)) continue;
                    bool valid=true;
                    for(int k=0;k<locations.Length;k++)
                        if(Vector2.Distance(locations[k]*scale,q)<pads[k]*scale+20) valid=false;
                    for(int k=0;k<8 && valid;k++)
                    {
                        var edge=q+new Vector2(Mathf.Cos(k*Mathf.PI/4),Mathf.Sin(k*Mathf.PI/4))*6;
                        if(Mathf.Abs(Sample(edge,out _,out _)-p.y)>1.45f) valid=false;
                    }
                    if(!valid) continue;
                    stops.Add(p); links.Add(link);
                    break;
                }
                if(stops.Count<=i) throw new InvalidOperationException("No roadside pad "+i);
            }
            grid.roadside=stops.ToArray();
            grid.roadsideLinks=links.ToArray();
        }
    }
}
