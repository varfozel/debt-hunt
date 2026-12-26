using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.World
{
    // What the graphics card has never drawn costs a short standstill the first time, on a fresh PC a long one. The worst moment
    // for it is the one when the wolf steps out of the trees. So everything is drawn once on a small picture that nobody sees,
    // while the loading screen still stands.
    static class CampaignWarm
    {
        const float Patience=6;       // Seconds. A slow card learns the rest while playing, as before.
        const int Row=6,Rows=4;

        internal static IEnumerator<object> Up(Camera eyes)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null || !eyes) yield break;
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var stage=new GameObject("Warm up").transform;
            var plate=new RenderTexture(320,180,24,RenderTextureFormat.DefaultHDR) {name="Warm up"};
            var card=Card();
            int kinds=0;
            try
            {
                // High above the forest, so that nothing else gets into the picture.
                stage.position=eyes.transform.position+Vector3.up*420;
                var lens=new GameObject("Lens").AddComponent<Camera>();
                lens.enabled=false;
                lens.CopyFrom(eyes);
                lens.targetTexture=plate;
                lens.nearClipPlane=.1f;
                lens.farClipPlane=60;
                lens.fieldOfView=60;
                lens.transform.SetParent(stage,false);
                lens.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                lens.GetUniversalAdditionalCameraData().renderPostProcessing=false;

                // The same light as in his hand: with a shadow and with a pattern on the glass, that is another surface for the card.
                Light lamp=null;
                foreach(var light in eyes.GetComponentsInChildren<Light>(true))
                {
                    if(light.type!=LightType.Spot || light.shadows==LightShadows.None) continue;
                    lamp=new GameObject("Lamp").AddComponent<Light>();
                    lamp.type=LightType.Spot;
                    lamp.shadows=light.shadows;
                    lamp.cookie=light.cookie;
                    lamp.range=30;
                    lamp.spotAngle=100;
                    lamp.intensity=20;
                    lamp.transform.SetParent(stage,false);
                    lamp.enabled=false;
                    break;
                }

                // One card for every kind of surface that is in memory, 24 of them in a picture.
                var cards=new MeshRenderer[Row*Rows];
                for(int i=0;i<cards.Length;i++)
                {
                    var go=new GameObject("Card");
                    go.transform.SetParent(stage,false);
                    go.transform.localPosition=new Vector3((i%Row-(Row-1)*.5f)*1.15f,(i/Row-(Rows-1)*.5f)*1.05f,5);
                    go.AddComponent<MeshFilter>().sharedMesh=card;
                    cards[i]=go.AddComponent<MeshRenderer>();
                }
                var all=Kinds();
                kinds=all.Count;
                for(int from=0;from<all.Count && watch.Elapsed.TotalSeconds<Patience;from+=cards.Length)
                    for(int lit=0;lit<(lamp ? 2 : 1);lit++)
                    {
                        for(int i=0;i<cards.Length;i++)
                        {
                            cards[i].enabled=from+i<all.Count;
                            if(cards[i].enabled) cards[i].sharedMaterial=all[from+i];
                        }
                        if(lamp) lamp.enabled=lit==1;
                        lens.Render();
                        yield return null;
                    }
                foreach(var c in cards) c.gameObject.SetActive(false);

                // The wolf himself, with his bones and his coat. From near and from afar he is another mesh, and between two of them he is both.
                var steps=new[]{40f,28,20,14,10,7,4.5f,2.2f};
                foreach(var wolf in Object.FindObjectsByType<WerewolfAI>(FindObjectsInactive.Exclude,FindObjectsSortMode.None))
                {
                    var body=wolf.Body;
                    if(!body || body.activeInHierarchy || watch.Elapsed.TotalSeconds>Patience) continue;
                    body.SetActive(true);
                    try
                    {
                        foreach(float far in steps)
                        {
                            lens.transform.SetPositionAndRotation(body.transform.position+new Vector3(0,1.7f,-far),Quaternion.identity);
                            if(lamp) lamp.transform.SetPositionAndRotation(lens.transform.position,Quaternion.identity);
                            lens.Render();
                            yield return null;
                            if(!body || watch.Elapsed.TotalSeconds>Patience) break;
                        }
                    }
                    finally { if(body) body.SetActive(false); }
                    steps=new[]{4.5f}; // The next one is made of the same.
                }
                lens.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                if(lamp) lamp.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);

                // A flare burns for a moment, and who comes later stands there once.
                var flare=new GameObject("Flare").transform;
                flare.SetParent(stage,false);
                flare.localPosition=new Vector3(0,-.5f,6);
                CampaignFx.Burn(flare,Vector3.zero,4);
                int place=0;
                foreach(string name in new[]{"Collector","Raven","DH_KIT_TRUCK_V01"})
                {
                    if(!CampaignKit.Has(name)) continue;
                    var t=CampaignKit.Place(name,stage,stage.position+new Vector3(place++*2-2,-1,8),Quaternion.Euler(0,180,0));
                    foreach(var voice in t.GetComponentsInChildren<AudioSource>(true)) voice.enabled=false;
                }
                for(int i=0;i<4 && watch.Elapsed.TotalSeconds<Patience;i++)
                {
                    lens.Render();
                    yield return null;
                }
            }
            finally
            {
                Object.Destroy(stage.gameObject);
                plate.Release();
                Object.Destroy(plate);
                Object.Destroy(card,1);
                Debug.Log($"Warm up: {kinds} surfaces in {watch.ElapsedMilliseconds} ms");
            }
        }

        // Every combination of a shader and its switches once.
        static List<Material> Kinds()
        {
            var seen=new HashSet<string>();
            var list=new List<Material>();
            foreach(var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if(!m || !m.shader || !m.shader.isSupported) continue;
                string name=m.shader.name;
                if(name.StartsWith("Hidden/") || name.StartsWith("UI/") || name.StartsWith("GUI/") || name.StartsWith("Skybox/") ||
                    name.StartsWith("Sprites/") || name.StartsWith("TextMeshPro/") || name.Contains("Terrain") || name.Contains("Sky")) continue;
                var words=m.shaderKeywords;
                System.Array.Sort(words,System.StringComparer.Ordinal);
                if(seen.Add(name+"|"+string.Join(" ",words)+"|"+m.renderQueue)) list.Add(m);
            }
            return list;
        }

        static Mesh Card()
        {
            var back=Vector3.back;
            var along=new Vector4(1,0,0,-1);
            var mesh=new Mesh {name="Warm up"};
            mesh.vertices=new[]{new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),new Vector3(-.5f,.5f),new Vector3(.5f,.5f)};
            mesh.normals=new[]{back,back,back,back};
            mesh.tangents=new[]{along,along,along,along};
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
            mesh.colors=new[]{Color.white,Color.white,Color.white,Color.white};
            mesh.triangles=new[]{0,2,1,2,3,1};
            return mesh;
        }
    }
}
