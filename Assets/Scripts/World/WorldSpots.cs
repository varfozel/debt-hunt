using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    internal struct Spot { internal SpotKind kind; internal Vector3 at; internal float yaw,radius; }

    // The small places between the big ones: something to search, dig up or pry open every fifty steps, so that no way through the forest is empty.
    // Worked out from the seed and the finished ground, so every machine finds the same ones and nothing of them is saved or sent.
    internal static class WorldSpots
    {
        const int Most=64,Woods=32;
        // Not more than these within the near woods: whoever stays there shall not live on them.
        const int Close=11;
        const float Near=58,NearTo=138,Second=88,SecondTo=178;     // metres from the cabin
        static readonly SpotKind[] beside={SpotKind.Trailer,SpotKind.Freight,SpotKind.Pole,SpotKind.Shrine,SpotKind.Table,SpotKind.Cart,SpotKind.Fuel,SpotKind.Pack};
        static readonly SpotKind[] inside={SpotKind.Tent,SpotKind.Grave,SpotKind.Hollow,SpotKind.Hide,SpotKind.Woodpile,SpotKind.Rock,SpotKind.Cabinet,SpotKind.Well};
        // Around the cabin, one in every direction. Whoever does not dare to go far finds these, and among them for certain one can of fuel.
        static readonly SpotKind[] first={SpotKind.Fuel,SpotKind.Tent,SpotKind.Grave,SpotKind.Table,SpotKind.Woodpile};
        // And behind them, in the gaps.
        static readonly SpotKind[] second={SpotKind.Cart,SpotKind.Pack,SpotKind.Hide};

        internal static string Name(SpotKind kind) => kind switch
        {
            SpotKind.Tent => "Abandoned tent", SpotKind.Well => "Old well", SpotKind.Grave => "Nameless grave", SpotKind.Trailer => "Broken trailer",
            SpotKind.Freight => "Lost freight", SpotKind.Hollow => "Hollow tree", SpotKind.Hide => "Hunter's hide", SpotKind.Table => "Laid table",
            SpotKind.Woodpile => "Woodpile", SpotKind.Pole => "Fallen power pole", SpotKind.Shrine => "Wayside shrine", SpotKind.Fuel => "Fuel drums",
            SpotKind.Cart => "Overturned cart", SpotKind.Rock => "Camp under a rock", SpotKind.Cabinet => "Cabinet in the woods", _ => "Lost backpack"
        };

        // "the abandoned tent", in the middle of a sentence
        internal static string The(SpotKind kind)
        {
            string name=Name(kind);
            return "the "+char.ToLowerInvariant(name[0])+name.Substring(1);
        }

        static float Radius(SpotKind kind) => kind is SpotKind.Trailer or SpotKind.Pole ? 4.5f : 3.2f;

        static Vector2 Flat(Vector3 p) => new(p.x,p.z);

        internal static Spot[] Plan(WorldGrid grid)
        {
            var list=new List<Spot>();
            if(grid.locations==null || grid.locations.Length==0 || !grid.locations[0]) return list.ToArray();
            var rng=new System.Random(grid.recipe.Stream(WorldRecipe.Domain.Spots));
            var soil=new Soil {grid=grid};
            float Any() => (float)rng.NextDouble();
            float edge=grid.size*.5f-42;
            var home=Flat(grid.locations[0].transform.position);
            // x, y and how far away a small place has to stay.
            var places=new List<Vector3>();
            foreach(var l in grid.locations)
            {
                if(!l) continue;
                var p=Flat(l.transform.position);
                places.Add(new Vector3(p.x,p.y,l.kind switch { WorldPoi.Kind.Base => 45, WorldPoi.Kind.Danger => l.radius+45, _ => l.radius+22 }));
            }
            var legs=new List<(Vector2 a,Vector2 b,float half)>();
            foreach(var route in grid.routes)
                for(int i=1;i<route.points.Length;i++) legs.Add((Flat(route.points[i-1]),Flat(route.points[i]),route.width*.5f));
            for(int i=0;grid.roadsideLinks!=null && i<grid.roadsideLinks.Length;i++) legs.Add((Flat(grid.roadsideLinks[i]),Flat(grid.roadside[i]),1));

            // From here to the edge of the nearest road, and where that is.
            float Road(Vector2 p,out Vector2 at)
            {
                float best=float.MaxValue;
                at=home;
                foreach(var (a,b,half) in legs)
                {
                    var way=b-a;
                    var q=a+way*Mathf.Clamp01(Vector2.Dot(p-a,way)/Mathf.Max(.01f,way.sqrMagnitude));
                    float d=Vector2.Distance(p,q)-half;
                    if(d>=best) continue;
                    best=d;
                    at=q;
                }
                return best;
            }

            int close=0;
            bool Fits(Vector2 p,float r,float apart,float fromRoad,out float y)
            {
                y=0;
                if(Mathf.Abs(p.x)>edge || Mathf.Abs(p.y)>edge || close>=Close && (p-home).sqrMagnitude<CampaignRules.NearWoods*CampaignRules.NearWoods) return false;
                foreach(var q in places) if((new Vector2(q.x,q.y)-p).sqrMagnitude<(q.z+r)*(q.z+r)) return false;
                foreach(var s in list) if((Flat(s.at)-p).sqrMagnitude<apart*apart) return false;
                return Road(p,out _)>fromRoad+r && soil.Level(p,r,out y);
            }

            void Add(SpotKind kind,Vector2 p,float y,Vector2 face,float loose)
            {
                float yaw=Mathf.Atan2(face.x-p.x,face.y-p.y)*Mathf.Rad2Deg+(Any()-.5f)*loose;
                if((p-home).sqrMagnitude<CampaignRules.NearWoods*CampaignRules.NearWoods) close++;
                list.Add(new Spot {kind=kind,at=new Vector3(p.x,y,p.y),yaw=yaw,radius=Radius(kind)});
            }

            // Of the next three cards the one whose like is farthest away.
            int Draw(List<SpotKind> deck,SpotKind[] full,Vector2 p)
            {
                if(deck.Count<3)
                {
                    int from=deck.Count;
                    deck.AddRange(full);
                    for(int i=deck.Count-1;i>from;i--)
                    {
                        int j=rng.Next(from,i+1);
                        (deck[i],deck[j])=(deck[j],deck[i]);
                    }
                }
                int best=0;
                float most=-1;
                for(int i=0;i<3;i++)
                {
                    float near=float.MaxValue;
                    foreach(var s in list) if(s.kind==deck[i]) near=Mathf.Min(near,(Flat(s.at)-p).sqrMagnitude);
                    if(near>most) { most=near; best=i; }
                }
                return best;
            }

            float turn=Any()*360;
            void Around(SpotKind[] kinds,float from,float to,float offset)
            {
                for(int i=0;i<kinds.Length;i++)
                    for(int tries=0;tries<140;tries++)
                    {
                        float angle=(turn+(i+offset+Any()*.9f)*360/kinds.Length)*Mathf.Deg2Rad;
                        var p=home+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*Mathf.Lerp(from,to,Any());
                        if(!Fits(p,Radius(kinds[i]),40,1.2f,out float y)) continue;
                        Add(kinds[i],p,y,home,50);
                        break;
                    }
            }
            Around(first,Near,NearTo,0);
            // Steep or wet all around in that direction: then anywhere else near the cabin.
            for(int tries=0;tries<900 && !list.Exists(s=>s.kind==SpotKind.Fuel);tries++)
            {
                float angle=Any()*360*Mathf.Deg2Rad;
                var p=home+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*Mathf.Lerp(Near,SecondTo,Any());
                if(Fits(p,Radius(SpotKind.Fuel),30,1.2f,out float y)) Add(SpotKind.Fuel,p,y,home,50);
            }
            Around(second,Second,SecondTo,.5f);

            var deck=new List<SpotKind>();
            foreach(var route in grid.routes)
            {
                float next=20+Any()*30,gone=0;
                float side=rng.Next(2)*2-1;
                for(int i=1;i<route.points.Length;i++)
                {
                    Vector2 a=Flat(route.points[i-1]),b=Flat(route.points[i]);
                    float leg=Vector2.Distance(a,b);
                    // Where the ground is too steep beside the road he goes on a few steps and tries again.
                    bool put=false;
                    for(;next<gone+leg && list.Count<Most-Woods+12;next+=put ? 50+Any()*16 : 6)
                    {
                        put=false;
                        var on=Vector2.Lerp(a,b,(next-gone)/leg);
                        var way=(b-a)/leg;
                        for(int tries=0;tries<14;tries++)
                        {
                            // The best card may be too big for the few flat metres here. Then one of the others.
                            int card=tries<6 ? Draw(deck,beside,on) : tries%3;
                            float r=Radius(deck[card]);
                            var p=on+new Vector2(way.y,-way.x)*(side*(route.width*.5f+r+1.4f+Any()*(3+tries%8)));
                            side=-side;
                            if(!Fits(p,r,42,1,out float y)) continue;
                            Add(deck[card],p,y,on,30);
                            deck.RemoveAt(card);
                            put=true;
                            break;
                        }
                    }
                    gone+=leg;
                }
            }

            // Away from the roads: one square of the map after the other, in any order.
            deck.Clear();
            const float square=82;
            int across=Mathf.FloorToInt(edge*2/square),woods=0;
            var order=new int[across*across];
            for(int i=0;i<order.Length;i++) order[i]=i;
            for(int i=order.Length-1;i>0;i--)
            {
                int j=rng.Next(i+1);
                (order[i],order[j])=(order[j],order[i]);
            }
            foreach(int cell in order)
            {
                if(list.Count>=Most || woods>=Woods) break;
                for(int tries=0;tries<6;tries++)
                {
                    var p=new Vector2(-edge+(cell%across+Any())*square,-edge+(cell/across+Any())*square);
                    int card=Draw(deck,inside,p);
                    if(!Fits(p,Radius(deck[card]),56,24,out float y)) continue;
                    Road(p,out var road);
                    Add(deck[card],p,y,road,90);
                    deck.RemoveAt(card);
                    woods++;
                    break;
                }
            }
            return list.ToArray();
        }

        // The finished ground. The bytes of a tile are copied whenever somebody asks for them, so they are asked for once.
        sealed class Soil
        {
            internal WorldGrid grid;
            readonly Dictionary<WorldChunk,byte[]> tiles=new();

            float Height(Vector2 p)
            {
                var at=new Vector3(p.x,0,p.y);
                var tile=grid.At(at);
                return tile ? tile.surface.SampleHeight(at) : -99;
            }

            bool Wet(Vector2 p)
            {
                var tile=grid.At(new Vector3(p.x,0,p.y));
                if(!tile) return true;
                if(!tiles.TryGetValue(tile,out var bytes)) tiles[tile]=bytes=tile.generated ?? (tile.forest ? tile.forest.bytes : null);
                if(bytes==null) return false;
                int n=grid.chunkSize,x=Mathf.FloorToInt(p.x+grid.size*.5f)-tile.index.x*n,z=Mathf.FloorToInt(p.y+grid.size*.5f)-tile.index.y*n;
                return x>=0 && z>=0 && x<n && z<n && (Biome)(bytes[z*n+x]>>5)==Biome.Wetlands;
            }

            // The height in the middle, if the ground is dry and even enough to put something on it.
            internal bool Level(Vector2 p,float r,out float y)
            {
                y=Height(p);
                if(Wet(p)) return false;
                float x=(Height(p+Vector2.right*r)-Height(p-Vector2.right*r))/(2*r),z=(Height(p+Vector2.up*r)-Height(p-Vector2.up*r))/(2*r);
                if(x*x+z*z>.135f*.135f) return false;
                for(int i=0;i<8;i++)
                {
                    float a=i*Mathf.PI/4;
                    var d=new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                    if(Wet(p+d) || Mathf.Abs(Height(p+d)-y-x*d.x-z*d.y)>.18f+.03f*r) return false;
                }
                return true;
            }
        }

        // How the ground leans under it.
        internal static Vector3 Normal(WorldGrid grid,Vector3 at)
        {
            var tile=grid.At(at);
            if(!tile) return Vector3.up;
            var from=at-tile.surface.transform.position;
            var size=tile.surface.terrainData.size;
            return tile.surface.terrainData.GetInterpolatedNormal(from.x/size.x,from.z/size.z);
        }
    }
}
