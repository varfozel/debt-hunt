using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.Art
{
    // Draw small, opaque, two-sided ground plants in spatial batches.
    [ExecuteAlways]
    public sealed class GroundCover : MonoBehaviour
    {
        [Serializable]
        public struct Patch
        {
            public Mesh mesh;
            public Vector4[] placements; // x,z, yaw, uniform scale
            public float distance;
        }

        public Terrain terrain;
        public Material material;
        public Patch[] patches;
#if UNITY_EDITOR
        [HideInInspector] public Transform[] generated;
#endif

        sealed class Cell
        {
            public Mesh mesh;
            public Bounds bounds;
            public Matrix4x4[] instances;
            public float rangeSquared;
            public MaterialPropertyBlock properties;
        }
        readonly List<Cell> cells = new();
        readonly Plane[] planes = new Plane[6];

        void OnEnable()
        {
            cells.Clear();
            RenderPipelineManager.beginCameraRendering += Draw;
        }
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;
        void OnValidate() => cells.Clear();

        void Cache()
        {
            foreach (var patch in patches)
            {
                var properties = new MaterialPropertyBlock();
                properties.SetFloat("_CoverDistance", patch.distance);
                var groups = new Dictionary<Vector2Int,List<Matrix4x4>>();
                foreach (Vector4 p in patch.placements)
                {
                    var key = new Vector2Int(Mathf.FloorToInt(p.x/12), Mathf.FloorToInt(p.y/12));
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new();
                    var pos = new Vector3(p.x,0,p.y);
                    pos.y = terrain.SampleHeight(pos) + terrain.transform.position.y;
                    var normal = terrain.terrainData.GetInterpolatedNormal(.5f+p.x/terrain.terrainData.size.x,.5f+p.y/terrain.terrainData.size.z);
                    var rot = Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(0,p.z,0);
                    list.Add(Matrix4x4.TRS(pos,rot,Vector3.one*p.w));
                }
                foreach (var group in groups.Values)
                for (int i=0;i<group.Count;i+=1023)
                {
                    var instances = group.GetRange(i,Math.Min(1023,group.Count-i)).ToArray();
                    var bounds = new Bounds(instances[0].GetColumn(3), Vector3.zero);
                    foreach (var m in instances) bounds.Encapsulate((Vector3)m.GetColumn(3));
                    bounds.Expand(4f);
                    cells.Add(new Cell { properties=properties, mesh=patch.mesh, instances=instances, bounds=bounds,
                        rangeSquared=patch.distance*patch.distance });
                }
            }
        }

        void Draw(ScriptableRenderContext context, Camera cam)
        {
            if (!terrain || !material || patches==null || cam.cameraType==CameraType.Preview ||
                (cam.cullingMask & (1<<gameObject.layer))==0) return;
            if (cells.Count==0) Cache();
            GeometryUtility.CalculateFrustumPlanes(cam,planes);
            var rp = new RenderParams(material) { camera=cam, layer=gameObject.layer,
                shadowCastingMode=ShadowCastingMode.Off, receiveShadows=true, lightProbeUsage=LightProbeUsage.Off };
            foreach (var cell in cells)
            {
                if (cell.bounds.SqrDistance(cam.transform.position)>cell.rangeSquared ||
                    !GeometryUtility.TestPlanesAABB(planes,cell.bounds)) continue;
                rp.worldBounds=cell.bounds;
                rp.matProps=cell.properties;
                if (material.enableInstancing && SystemInfo.supportsInstancing)
                    Graphics.RenderMeshInstanced(rp,cell.mesh,0,cell.instances);
                else
                    foreach (var matrix in cell.instances)
                        Graphics.RenderMesh(rp,cell.mesh,0,matrix);
            }
        }
    }
}
