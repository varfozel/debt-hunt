using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.EditorTools
{
    // Lab only, not part of the delivery: pictures of the people from the engine, with the light of the game.
    //   -executeMethod DebtHunt.EditorTools.PeopleLook.Run -shots FILE
    // One picture per line of FILE:  out.jpg WxH columns | cell | cell ...
    //   cell: who[+who..]@clip:part  light=day|dusk|night|torch  d=distance y=height az=degrees el=degrees fov=degrees gap=metres lod=-1..2 speed=.. (state machine instead of a clip: anim=Speed:4,Light:1,t:2)
    public static class PeopleLook
    {
        static float F(string s) => float.Parse(s,CultureInfo.InvariantCulture);

        public static void Run()
        {
            int code=1;
            try
            {
                var args=Environment.GetCommandLineArgs();
                string file=args[Array.IndexOf(args,"-shots")+1];
                ShaderUtil.allowAsyncCompilation=false;
                Shoot(file);
                code=0;
            }
            catch(Exception e) { Debug.LogError("[look] "+e); }
            EditorApplication.Exit(code);
        }

        internal static void Shoot(string file)
        {
            foreach(string line in File.ReadAllLines(file))
                if(line.StartsWith("!normals ")) Normals((ModelImporterNormals)Enum.Parse(typeof(ModelImporterNormals),line.Substring(9).Trim()));
                else if(line.Trim().Length>0 && line[0]!='#') Sheet(line);
        }

        // How the lids get their normals: out of the file or worked out by the engine.
        static void Normals(ModelImporterNormals how)
        {
            foreach(string who in new[]{"Debtor_1","Debtor_2","Debtor_3","Debtor_4","Collector"})
            {
                var m=(ModelImporter)AssetImporter.GetAtPath("Assets/Art/Production/People/Source/"+who+".fbx");
                if(m.importBlendShapeNormals!=how) { m.importBlendShapeNormals=how; m.SaveAndReimport(); }
                foreach(var mesh in AssetDatabase.LoadAllAssetsAtPath(m.assetPath).OfType<Mesh>().Where(x=>x.GetBlendShapeIndex("Blink")>=0))
                {
                    var move=new Vector3[mesh.vertexCount]; var turn=new Vector3[mesh.vertexCount]; var tangent=new Vector3[mesh.vertexCount];
                    mesh.GetBlendShapeFrameVertices(0,0,move,turn,tangent);
                    var normals=mesh.normals;
                    var bent=Enumerable.Range(0,move.Length).Where(i=>turn[i].sqrMagnitude>1e-6f).ToArray();
                    Debug.Log($"[look] {how} {mesh.name}: {move.Count(x=>x.sqrMagnitude>1e-10f)} corners move, normals of {bent.Length} change, by {(bent.Length>0 ? bent.Average(i=>turn[i].magnitude) : 0):F2} on average, length after it {(bent.Length>0 ? bent.Min(i=>(normals[i]+turn[i]).magnitude) : 1):F2} to {(bent.Length>0 ? bent.Max(i=>(normals[i]+turn[i]).magnitude) : 1):F2}");
                }
            }
        }

        static void Sheet(string line)
        {
            var parts=line.Split('|').Select(p=>p.Trim()).ToArray();
            var head=parts[0].Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var wh=head[1].Split('x').Select(int.Parse).ToArray();
            int columns=int.Parse(head[2]),n=parts.Length-1,rows=(n+columns-1)/columns;
            var sheet=new Texture2D(wh[0]*columns,wh[1]*rows,TextureFormat.RGB24,false) {hideFlags=HideFlags.HideAndDontSave};   // a new scene throws loose pictures away
            for(int i=0;i<n;i++)
            {
                var cell=Cell(parts[i+1],wh[0],wh[1]);
                sheet.SetPixels(i%columns*wh[0],(rows-1-i/columns)*wh[1],wh[0],wh[1],cell.GetPixels());
                UnityEngine.Object.DestroyImmediate(cell);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(head[0]));
            File.WriteAllBytes(head[0],head[0].EndsWith(".png") ? sheet.EncodeToPNG() : sheet.EncodeToJPG(90));
            Debug.Log("[look] "+head[0]);
        }

        static Texture2D Cell(string text,int w,int h)
        {
            var words=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
            var o=words.Skip(1).Select(x=>x.Split('=')).ToDictionary(x=>x[0],x=>x[1]);
            bool world=o.ContainsKey("world");
            if(world) World(o["world"]);
            else { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single); inWorld=false; spot=default; }
            var before=EditorSceneManager.GetActiveScene().GetRootGameObjects().ToHashSet();
            float Get(string k,float d) => o.TryGetValue(k,out var v) ? F(v) : d;
            string light=o.TryGetValue("light",out var l) ? l : "day";
            var pose=words[0].Split('@');
            var who=pose[0].Split('+');
            float gap=Get("gap",1);
            for(int i=0;i<who.Length;i++)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Production/People/"+who[i]+".prefab");
                var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
                go.transform.SetPositionAndRotation(Ground(spot+new Vector3(((who.Length-1)*.5f-i)*gap,0,0)),Quaternion.Euler(0,Get("turn",0),0));
                Pose(go,pose.Length>1 ? pose[1] : "",o.TryGetValue("anim",out var a) ? a : "");
                int lod=(int)Get("lod",-1);
                if(lod>=0 && go.TryGetComponent<LODGroup>(out var g)) g.ForceLOD(lod);
                foreach(var skin in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        float shut=Get("blink",0);
                        if(skin.sharedMesh.GetBlendShapeIndex("Blink") is var k && k>=0) skin.SetBlendShapeWeight(k,100*shut);
                        if(skin.sharedMesh.GetBlendShapeIndex("BlinkArc") is var round && round>=0 && Get("arc",1)>0) skin.SetBlendShapeWeight(round,400*shut*(1-shut));
                    }
            }
            if(!world) Stage();
            Light(light,world);
            var cam=new GameObject("Camera").AddComponent<Camera>();
            float az=Get("az",25)*Mathf.Deg2Rad,el=Get("el",3)*Mathf.Deg2Rad,d=Get("d",4);
            var at=spot+new Vector3(Get("x",0),Get("y",.95f),0);
            cam.transform.position=at+new Vector3(Mathf.Sin(az)*Mathf.Cos(el),Mathf.Sin(el),Mathf.Cos(az)*Mathf.Cos(el))*d;
            cam.transform.LookAt(at);
            if(o.ContainsKey("eyes"))      // straight into the face, wherever the head is
            {
                var bones=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None);
                Vector3 le=bones.First(b=>b.name=="LeftEye").position,re=bones.First(b=>b.name=="RightEye").position;
                at=(le+re)*.5f;
                var ahead=Vector3.ProjectOnPlane(Vector3.Cross(re-le,Vector3.up),Vector3.up).normalized;
                cam.transform.position=at+Quaternion.AngleAxis(az*Mathf.Rad2Deg,Vector3.up)*ahead*d+Vector3.up*(Mathf.Sin(el)*d);
                cam.transform.LookAt(at);
            }
            cam.fieldOfView=Get("fov",27);
            cam.nearClipPlane=.03f;
            cam.farClipPlane=400;
            cam.allowHDR=true;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=RenderSettings.fogColor;
            var data=cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality=AntialiasingQuality.High;
            if(light=="torch")
            {
                var lamp=new GameObject("Lamp").AddComponent<Light>();
                lamp.transform.SetPositionAndRotation(cam.transform.TransformPoint(new Vector3(-.22f,-.22f,.25f)),cam.transform.rotation);
                lamp.transform.LookAt(at);
                lamp.type=LightType.Spot;
                lamp.spotAngle=74;
                lamp.innerSpotAngle=24;
                lamp.range=52;
                lamp.intensity=Get("power",63);
                lamp.color=new Color(1,.95f,.84f);
                lamp.shadows=LightShadows.Soft;
                lamp.shadowNormalBias=.1f;
                lamp.shadowBias=.4f;
                lamp.GetUniversalAdditionalLightData().usePipelineSettings=false;
            }
            var volume=new GameObject("Volume").AddComponent<Volume>();
            volume.isGlobal=true;
            volume.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/ForestPicture.asset") ?? AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/DebtHunt_PostProcessProfile.asset");
            // The eye: brighter at night, less so when the torch lies on something near.
            var eye=new GameObject("Eye").AddComponent<Volume>();
            eye.isGlobal=true;
            eye.priority=9;
            var grade=eye.profile.Add<ColorAdjustments>();
            grade.postExposure.Override(exposure+(light=="torch" ? -1.6f/Mathf.Max(d,2) : 0));
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB) {antiAliasing=1};
            rt.Create();
            var request=new UniversalRenderPipeline.SingleCameraRequest {destination=rt};
            for(int i=0;i<3;i++) RenderPipeline.SubmitRenderRequest(cam,request);
            RenderTexture.active=rt;
            var t=new Texture2D(w,h,TextureFormat.RGB24,false);
            t.ReadPixels(new Rect(0,0,w,h),0,0);
            t.Apply();
            RenderTexture.active=null;
            rt.Release();
            if(world) foreach(var go in EditorSceneManager.GetActiveScene().GetRootGameObjects()) if(!before.Contains(go)) UnityEngine.Object.DestroyImmediate(go);
            return t;
        }

        static bool inWorld;
        static Vector3 spot;
        static Light sunOfWorld;

        // The real forest, people stand in a gap between the trees. n: which of the gaps found.
        static void World(string n)
        {
            if(!inWorld)
            {
                EditorSceneManager.OpenScene("Assets/Scenes/DebtHuntWorld.unity",OpenSceneMode.Single);
                inWorld=true;
                foreach(var c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.enabled=false;
                sunOfWorld=RenderSettings.sun;
                Physics.SyncTransforms();
            }
            var terrain=Terrain.activeTerrain;
            var size=terrain.terrainData.size;
            var random=new System.Random(5);
            int found=0,want=int.Parse(n);
            for(int i=0;i<20000;i++)
            {
                float u=.35f+.3f*(float)random.NextDouble(),v=.35f+.3f*(float)random.NextDouble();
                if(terrain.terrainData.GetSteepness(u,v)>7) continue;
                var p=terrain.transform.position+new Vector3(u*size.x,0,v*size.z);
                p.y=terrain.SampleHeight(p)+terrain.transform.position.y;
                if(Physics.CheckSphere(p+Vector3.up*3.6f,3.1f) || Physics.CheckCapsule(p+new Vector3(0,1.4f,1.5f),p+new Vector3(0,1.4f,6),.9f) || !Physics.CheckSphere(p+Vector3.up*4,9)) continue;
                if(found++<want) continue;
                spot=p;
                Debug.Log($"[look] gap {want} at {p}");
                return;
            }
            throw new InvalidDataException("no gap in the forest");
        }

        static Vector3 Ground(Vector3 p)
        {
            if(inWorld) p.y=Terrain.activeTerrain.SampleHeight(p)+Terrain.activeTerrain.transform.position.y;
            return p;
        }

        static void Pose(GameObject go,string clip,string anim)
        {
            var a=go.GetComponentInChildren<Animator>();
            if(!a || !a.runtimeAnimatorController) return;
            if(anim!="")
            {
                a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                a.Rebind();
                a.SetBool("Grounded",true);
                foreach(string step in anim.Split(','))
                {
                    var kv=step.Split(':');
                    if(kv[0]=="t") { for(float t=0;t<F(kv[1]);t+=1/60f) a.Update(1/60f); continue; }
                    var p=a.parameters.First(x=>x.name==kv[0]);
                    if(p.type==AnimatorControllerParameterType.Float) a.SetFloat(kv[0],F(kv[1]));
                    else if(p.type==AnimatorControllerParameterType.Bool) a.SetBool(kv[0],kv[1]=="1");
                    else a.SetTrigger(kv[0]);
                }
                return;
            }
            if(clip=="") return;
            var c=clip.Split(':');
            var found=a.runtimeAnimatorController.animationClips.FirstOrDefault(x=>x.name==c[0]) ?? throw new InvalidDataException("no clip "+c[0]);
            var place=go.transform.position;
            var turn=go.transform.rotation;
            found.SampleAnimation(go,found.length*(c.Length>1 ? F(c[1]) : 0));
            go.transform.SetPositionAndRotation(place,turn);
        }

        static void Stage()
        {
            var ground=GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale=Vector3.one*30;
            var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor",new Color(.20f,.19f,.15f));
            m.SetFloat("_Smoothness",.12f);
            ground.GetComponent<Renderer>().sharedMaterial=m;
            // Trunks, for the size and for the light behind a body.
            var bark=new Material(m);
            bark.SetColor("_BaseColor",new Color(.17f,.14f,.12f));
            var random=new System.Random(3);
            for(int i=0;i<60;i++)
            {
                float r=7+40*(float)random.NextDouble(),q=(float)random.NextDouble()*Mathf.PI*2;
                var p=new Vector3(Mathf.Sin(q)*r,6,Mathf.Cos(q)*r);
                if(Mathf.Abs(p.x)<3 && p.z>0) continue;
                var tree=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tree.transform.position=p;
                tree.transform.localScale=new Vector3(.3f,7,.3f);
                tree.GetComponent<Renderer>().sharedMaterial=bark;
            }
        }

        // The numbers of the game: CampaignLook.asset.
        static void Light(string kind,bool world)
        {
            var all=Resources.Load<DebtHunt.World.CampaignLook>("CampaignLook") ?? ScriptableObject.CreateInstance<DebtHunt.World.CampaignLook>();
            string hour=kind=="torch" ? "night" : kind=="dusk" ? "golden" : kind;
            var h=(DebtHunt.World.CampaignLook.Hour)typeof(DebtHunt.World.CampaignLook).GetField(hour).GetValue(all);
            var sun=world && sunOfWorld ? sunOfWorld : new GameObject("Sun").AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.shadows=LightShadows.Soft;
            sun.color=h.light;
            sun.intensity=h.power;
            sun.transform.rotation=Quaternion.Euler(hour=="day" ? 42 : hour=="golden" ? 11 : 30,-35+180,0);
            RenderSettings.sun=sun;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=h.sky;
            RenderSettings.ambientEquatorColor=h.equator;
            RenderSettings.ambientGroundColor=h.ground;
            RenderSettings.fog=true;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=h.fog;
            RenderSettings.fogDensity=h.density;
            RenderSettings.reflectionIntensity=h.mirror;
            if(!world) RenderSettings.defaultReflectionMode=DefaultReflectionMode.Custom;
            exposure=h.exposure;
        }
        static float exposure;
    }
}
