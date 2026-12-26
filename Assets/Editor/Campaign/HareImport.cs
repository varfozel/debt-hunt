using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DebtHunt.EditorTools
{
    // The hare of the meadows. In batch mode:
    //   tools/unityrun.py NAME -- -projectPath PROJECT -executeMethod DebtHunt.EditorTools.HareImport.Run
    // Repeatable. Exit code 0 done, 1 failed. Afterwards tools/kit.py puts the prefab into the CampaignKit.
    //
    // CampaignHare.cs plays the states by name and moves the root. What it tells the animator:
    //   Phase  float  0 to 1, where in the cycle of the gait the legs are. The way over the ground turns it, so no foot slides.
    //   Speed  float  metres per second: 0.53 slow hop, 4.2 bound, 9 gallop, mixed in between
    //   Turn   float  -1 left, 1 right: a curve of 5 m in full gallop, the lean is in the movement
    //   Hook   float  0 to 1, where in a hook it is: a quarter turn within 0.37 s. HareImport does not know its way, CampaignHare.cs has it as a table.
    //   Pace   float  1 is normal, for everything done on the spot
    public static class HareImport
    {
        // Outside Assets/Art/Production: what ProductionSource sets there is meant for props, not for something with bones.
        const string Home="Assets/Art/Wildlife/Hare/";
        const string Model=Home+"Hare.fbx",Skin=Home+"Hare.mat",Moves=Home+"Hare.controller";
        const string Shelf="Assets/Art/Production",Folder=Shelf+"/People",Prefab=Folder+"/Hare.prefab";

        static readonly (string name,int frames,bool loop)[] clips=
        {
            ("Sit",600,true),("Feed",540,true),("Up",36,false),("Alert",480,true),("Down",36,false),("Thump",54,false),("Lie",360,true),
            ("Hop",34,true),("Bound",25,true),("Run",18,true),("RunLeft",18,true),("RunRight",18,true),("HookLeft",22,false),("HookRight",22,false),
        };
        // Share of the screen height at which the next level takes over; the last one ends the hare. With the PC's bias of 2 and 60 degrees of view: 9, 28 and 130 m.
        static readonly float[] until={.106f,.034f,.0073f};

        [MenuItem("Debt Hunt/Campaign/Import the hare")]
        static void FromMenu() => Make();

        public static void Run()
        {
            int code=1;
            try { Make(); code=0; }
            catch(Exception e) { Debug.LogError("[hare] "+e); }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        // Throws when something is wrong. For an import of several creatures in one go.
        public static void Make()
        {
            Textures();
            var movement=Rig();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var controller=Machine(movement);
            Build(model,Surface(),controller,movement);
            AssetDatabase.SaveAssets();
            Check();
        }

        static void Textures()
        {
            foreach(string kind in new[]{"BaseColor","Normal","Mask"})
            {
                string path=Home+"Hare_"+kind+".png";
                if(AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
                bool normal=kind=="Normal";
                t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.textureShape=TextureImporterShape.Texture2D;  // a .meta with nothing but a GUID makes Unity think of a cube map
                t.npotScale=TextureImporterNPOTScale.None;
                t.sRGBTexture=kind=="BaseColor";
                t.alphaSource=kind=="Mask" ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                t.alphaIsTransparency=false;
                t.mipmapEnabled=true;
                t.mipmapFilter=TextureImporterMipFilter.KaiserFilter;
                t.filterMode=FilterMode.Trilinear;
                t.anisoLevel=6;
                t.wrapMode=TextureWrapMode.Clamp;
                t.maxTextureSize=2048;
                t.textureCompression=normal ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
                t.isReadable=false;
                t.SaveAndReimport();
            }
        }

        static Dictionary<string,AnimationClip> Rig()
        {
            if(AssetImporter.GetAtPath(Model) is not ModelImporter m) throw new FileNotFoundException(Model);
            m.globalScale=1;
            m.useFileScale=m.useFileUnits=true;
            m.bakeAxisConversion=false;
            m.preserveHierarchy=true;                           // the root stays straight, Blender's quarter turn sits one step below
            m.importNormals=ModelImporterNormals.Import;
            m.importTangents=ModelImporterTangents.CalculateMikk;
            m.importCameras=m.importLights=m.importVisibility=m.importBlendShapes=m.importConstraints=m.addCollider=m.isReadable=false;
            m.meshCompression=ModelImporterMeshCompression.Off;
            m.materialImportMode=ModelImporterMaterialImportMode.None;
            m.skinWeights=ModelImporterSkinWeights.Standard;
            m.animationType=ModelImporterAnimationType.Generic;
            m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            m.motionNodeName="";
            m.optimizeGameObjects=false;
            m.importAnimation=true;
            m.resampleCurves=true;
            m.removeConstantScaleCurves=true;
            m.animationCompression=ModelImporterAnimationCompression.Optimal;
            m.animationRotationError=.1f;
            m.animationPositionError=.05f;                      // the feet stand still in the clips, that has to survive
            m.clipAnimations=Array.Empty<ModelImporterClipAnimation>();
            m.materialLocation=ModelImporterMaterialLocation.InPrefab;
            m.SaveAndReimport();
            // Unity's own first import, before it knew these settings, may have left a material of its own here.
            if(AssetDatabase.IsValidFolder(Home+"Materials")) AssetDatabase.DeleteAsset(Home+"Materials");

            // The file calls its takes "Rig|Run".
            var takes=m.defaultClipAnimations;
            m.clipAnimations=clips.Select(c=>
            {
                var t=takes.FirstOrDefault(x=>x.takeName==c.name || x.takeName.EndsWith("|"+c.name,StringComparison.Ordinal))
                    ?? throw new InvalidDataException($"No take {c.name} in {Model}, only {string.Join(", ",takes.Select(x=>x.takeName))}");
                t.name=c.name;
                t.loopTime=c.loop;
                t.loopPose=false;                               // first and last frame are the same already
                t.wrapMode=c.loop ? WrapMode.Loop : WrapMode.Default;
                return t;
            }).ToArray();
            m.SaveAndReimport();

            var found=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__")).ToDictionary(c=>c.name);
            foreach(var c in clips)
            {
                if(!found.TryGetValue(c.name,out var clip)) throw new InvalidDataException("No movement "+c.name+" after the import");
                bool loops=AnimationUtility.GetAnimationClipSettings(clip).loopTime;
                if(Mathf.Abs(clip.length-c.frames/60f)>.004f || loops!=c.loop)
                    throw new InvalidDataException($"{c.name}: {clip.length} s, loops {loops}; expected {c.frames/60f} s, {c.loop}");
            }
            return found;
        }

        // One closed hide, nothing cut out. The mask: R metal, G shade between the hairs, A how much it shines (nose and eye do).
        static Material Surface()
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader) throw new InvalidDataException("URP/Lit is missing");
            var m=AssetDatabase.LoadAssetAtPath<Material>(Skin);
            if(!m) AssetDatabase.CreateAsset(m=new Material(shader),Skin);
            m.shader=shader;
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>(Home+"Hare_"+kind+".png")
                ?? throw new InvalidDataException("Hare_"+kind+".png is no 2D texture");
            m.SetTexture("_BaseMap",Map("BaseColor"));
            m.SetColor("_BaseColor",new Color(.9f,.91f,.94f));     // a little greyer than painted, for the warm light of the meadows
            m.SetTexture("_BumpMap",Map("Normal"));
            m.SetFloat("_BumpScale",1);
            m.SetTexture("_MetallicGlossMap",Map("Mask"));
            m.SetTexture("_OcclusionMap",Map("Mask"));
            m.SetFloat("_WorkflowMode",1);
            m.SetFloat("_Metallic",1);
            m.SetFloat("_Smoothness",1);
            m.SetFloat("_SmoothnessTextureChannel",0);
            m.SetFloat("_OcclusionStrength",1);
            m.SetFloat("_Surface",0);
            m.SetFloat("_AlphaClip",0);
            m.SetFloat("_Cull",(float)CullMode.Back);
            BaseShaderGUI.SetMaterialKeywords(m,LitGUI.SetMaterialKeywords);    // keywords and queue, the way the inspector does it
            EditorUtility.SetDirty(m);
            return m;
        }

        // --- movement -----------------------------------------------------------------------------------------

        static AnimatorController Machine(Dictionary<string,AnimationClip> clip)
        {
            var c=AssetDatabase.LoadAssetAtPath<AnimatorController>(Moves);
            if(!c) c=AnimatorController.CreateAnimatorControllerAtPath(Moves);
            // Rebuilt inside the same file, so that it keeps its GUID. A controller is never left without a layer.
            int before=c.layers.Length;
            c.AddLayer("Body");
            for(int i=0;i<before;i++) c.RemoveLayer(0);
            while(c.parameters.Length>0) c.RemoveParameter(0);
            var body=c.layers[0].stateMachine;
            foreach(var old in AssetDatabase.LoadAllAssetsAtPath(Moves)) if(old && old!=c && old!=body) Object.DestroyImmediate(old,true);

            foreach(var (name,start) in new[]{("Phase",0f),("Speed",.53f),("Turn",0f),("Hook",0f),("Pace",1f)})
                c.AddParameter(new AnimatorControllerParameter {name=name,type=AnimatorControllerParameterType.Float,defaultFloat=start});

            AnimatorState State(string name,Motion motion,float x,float y,string clock=null)
            {
                var s=body.AddState(name,new Vector3(x,y));
                s.motion=motion;
                if(clock!=null) { s.timeParameter=clock; s.timeParameterActive=true; }
                else { s.speedParameter="Pace"; s.speedParameterActive=true; }
                return s;
            }
            BlendTree Mix(string name,string by,params (Motion motion,float at)[] parts)
            {
                var t=new BlendTree {name=name,blendType=BlendTreeType.Simple1D,blendParameter=by,useAutomaticThresholds=false,hideFlags=HideFlags.HideInHierarchy};
                AssetDatabase.AddObjectToAsset(t,c);
                foreach(var p in parts) t.AddChild(p.motion,p.at);
                return t;
            }

            // No arrows between them: the code says when, and how long one runs into the other.
            body.defaultState=State("Sit",clip["Sit"],300,0);
            State("Feed",clip["Feed"],300,60);
            State("Lie",clip["Lie"],300,120);
            State("Thump",clip["Thump"],300,180);
            State("Up",clip["Up"],560,0);
            State("Alert",clip["Alert"],560,60);
            State("Down",clip["Down"],560,120);
            State("Move",Mix("Gait","Speed",(clip["Hop"],.53f),(clip["Bound"],4.2f),
                (Mix("Gallop","Turn",(clip["RunLeft"],-1),(clip["Run"],0),(clip["RunRight"],1)),9)),820,0,"Phase");
            State("HookLeft",clip["HookLeft"],820,60,"Hook");
            State("HookRight",clip["HookRight"],820,120,"Hook");
            EditorUtility.SetDirty(c);
            return c;
        }

        // --- prefab ---------------------------------------------------------------------------------------------

        static void Build(GameObject model,Material skin,RuntimeAnimatorController controller,Dictionary<string,AnimationClip> clip)
        {
            if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Shelf,"People");
            var stage=EditorSceneManager.NewPreviewScene();     // an open scene does not get dirty
            try
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(model,stage);
                PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                go.name="Hare";
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                if(!go.TryGetComponent<Animator>(out var a)) a=go.AddComponent<Animator>();
                a.avatar=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().First();
                a.runtimeAnimatorController=controller;
                a.applyRootMotion=false;
                a.updateMode=AnimatorUpdateMode.Normal;
                a.cullingMode=AnimatorCullingMode.CullCompletely;
                a.keepAnimatorStateOnDisable=true;              // far away it is switched off, and it goes on where it was

                // Unity makes a group of its own from names that end with _LOD0.
                foreach(var g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
                // Sitting, not standing with straight legs, even before its animator runs.
                clip["Sit"].SampleAnimation(go,0);
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                var hips=Find(go,"Hips");
                var levels=new LOD[until.Length];
                for(int i=0;i<levels.Length;i++)
                {
                    var r=Find(go,"Hare_LOD"+i).GetComponent<SkinnedMeshRenderer>();
                    r.sharedMaterial=skin;
                    r.rootBone=hips;
                    // Upright and stretched in the gallop. The size of the group below is the hare as it sits.
                    r.localBounds=new Bounds(hips.InverseTransformPoint(new Vector3(0,.26f,.02f)),Vector3.one*1.1f);
                    r.updateWhenOffscreen=false;
                    r.shadowCastingMode=i<levels.Length-1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.skinnedMotionVectors=false;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                    levels[i]=new LOD(until[i],new Renderer[]{r});
                }
                var group=go.AddComponent<LODGroup>();
                group.fadeMode=LODFadeMode.None;
                group.SetLODs(levels);
                group.localReferencePoint=new Vector3(0,.22f,0);
                group.size=.55f;

                PrefabUtility.SaveAsPrefabAsset(go,Prefab,out bool saved);
                if(!saved) throw new IOException("Could not save "+Prefab);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        static Transform Find(GameObject go,string name) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name)
            ?? throw new InvalidDataException($"{go.name} has no {name}");

        // Size, direction and parts, measured on the finished prefab.
        static void Check()
        {
            var p=AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
            Vector3 At(string bone) => p.transform.InverseTransformPoint(Find(p,bone).position);
            var wrong=new List<string>();
            void Need(bool fine,string what) { if(!fine) wrong.Add(what); }
            Need(p.transform.localRotation==Quaternion.identity && p.transform.localScale==Vector3.one,"the root is turned or scaled");
            Need(At("Head").z>At("Hips").z+.1f && At("Tail").z<At("Hips").z,"it does not look along +Z: head "+At("Head")+", tail "+At("Tail"));
            Need(At("Arm_L").x<0 && At("Arm_R").x>0,"left and right are swapped");
            Need(At("Head").y is >.2f and <.42f,"head at "+At("Head").y+" m");
            Need(At("Toes_L").y is >-.01f and <.03f && At("Toes_R").y is >-.01f and <.03f,"the feet are not on the ground: "+At("Toes_L").y);
            var skins=p.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Need(skins.Length==until.Length && skins.All(s=>s.sharedMesh && s.sharedMaterial && s.sharedMaterials.Length==1),"levels: "+skins.Length);
            Need(skins.All(s=>s.sharedMesh.normals.Length>0 && s.sharedMesh.tangents.Length>0),"normals or tangents are missing");
            var skin=skins.Length>0 ? skins[0].sharedMaterial : null;
            foreach(string map in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"}) Need(skin && skin.GetTexture(map),"the material has no "+map);
            foreach(string key in new[]{"_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP"}) Need(skin && skin.IsKeywordEnabled(key),"the material lacks "+key);
            Need(p.TryGetComponent<Animator>(out var a) && a.runtimeAnimatorController && a.avatar && a.avatar.isValid,"animator, controller or avatar");
            Need(skins.All(s=>s.bones.Length<=30 && s.bones.All(b=>b)),"bones");
            Need(p.GetComponentsInChildren<Collider>(true).Length==0 && p.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"colliders or scripts");
            if(wrong.Count>0) throw new InvalidDataException(string.Join("; ",wrong));
            Debug.Log($"[hare] {Prefab}: {string.Join(" / ",skins.Select(s=>s.sharedMesh.GetIndexCount(0)/3))} triangles, "+
                $"{skins.Max(s=>s.bones.Length)} bones, {clips.Length} movements, head at {At("Head").y:0.00} m");
        }
    }
}
