using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.Art
{
    // One shared mesh for both hands. Cross sections run from elbow to fingertips.
    internal static class FieldGlove
    {
        public static Mesh Build()
        {
            const int sides = 12;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var faces = new[] {new List<int>(), new List<int>(), new List<int>()};

            void Sweep(int material, params (float x,float y,float z,float width,float depth)[] rings)
            {
                var tris = faces[material];
                int start = vertices.Count;
                for (int j = 0; j < rings.Length; j++)
                {
                    var r = rings[j];
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * 2 * Mathf.PI / sides;
                        vertices.Add(new Vector3(r.x + r.width * Mathf.Cos(a),
                            r.y + r.depth * Mathf.Sin(a), r.z) * .001f);
                        uv.Add(new Vector2((float)i / sides, r.z * .008f));
                        if (j == 0) continue;
                        int p = start + (j-1)*sides + i;
                        int q = i == sides-1 ? p-sides+1 : p+1;
                        tris.AddRange(new[]{p,q,p+sides,q,q+sides,p+sides});
                    }
                }
                int end = vertices.Count - sides;
                for (int i = 1; i < sides-1; i++)
                    tris.AddRange(new[]{start,start+i+1,start+i,end,end+i,end+i+1});
            }

            // Rolled field jacket, ribbed cuff, leather strap and brass keeper.
            Sweep(0,(32,-112,-305,83,79),(17,-52,-161,71,65),(9,-27,-107,62,58),
                (5,-20,-95,69,61),(3,-17,-82,58,52),(1,-12,-68,62,54),(0,-6,-44,46,39));
            Sweep(1,(0,-8,-58,49,42),(0,-6,-47,50,43),(0,-2,-12,41,34),(0,0,8,36,30));
            for (int i=0;i<3;i++)
                Sweep(0,(0,-6,-54+i*6,51-i,44-i),(0,-5,-51+i*6,51-i,44-i));
            Sweep(2,(-14,30,-37,12,4),(-14,32,-34,14,5),(-14,30,-20,12,4));
            Sweep(1,(0,0,-18,36,28),(0,0,14,40,27),(0,1,55,47,24),
                (0,3,81,44,20),(0,4,95,36,13));
            Sweep(0,(0,18,19,22,8),(0,16,54,34,10),(0,17,72,30,7));
            for (int i=0;i<4;i++)
            {
                float x = -32 + i*21;
                float length = new[]{69,76,68,52}[i];
                float tip = 80 + length;
                Sweep(1,(x,2,71,12,16),(x,6,94,11,14),(x,11,tip-26,10,12),
                    (x-2,21,tip-10,10,11),(x-4,26,tip-3,8,8),(x-5,27,tip,4,4));
                Sweep(0,(x,18,94,7,3),(x,21,101,8,4),(x,20,109,7,3));
            }
            Sweep(1,(-24,4,7,14,16),(-37,12,35,20,19),(-50,23,55,16,17),
                (-53,35,76,14,15),(-48,44,94,12,12),(-45,45,100,6,6));
            var mesh = new Mesh {name="Ranger glove", subMeshCount=3};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            for (int i=0;i<3;i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}
