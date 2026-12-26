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
    // The raven: a flock beside the road, a dead friend over the forest, a single bird on a post. In batch mode:
    //   tools/unityrun.py NAME -- -projectPath PROJECT -executeMethod DebtHunt.EditorTools.RavenImport.Run
    // Repeatable. Exit code 0 done, 1 failed. Afterwards tools/kit.py puts the prefab into the CampaignKit.
    //
    // What the game can tell the animator:
    //   Fly    bool     off: looks about, pecks, preens. On: takes off, then beats its wings. Off again: lands.
    //   Glide  bool     on: holds its wings still after the next beat. Off: beats them again.
    //   Beat   float    how quick the wings beat, 1 is three beats a second
    //   Power  float    0 the shallow beat of level flight, 1 the hard one of a climb
    //   Bank   float    -1 left, 0 straight, 1 right. The movement leans the body by 30 degrees itself, 36 in a glide, none in a hard climb.
    //   Caw    trigger  one call, on the ground with the whole body, in the air with neck and head only
    //   Perch  bool     sits on a branch or a post instead of feeding
    //   Seed   float    0 to 1, where in the 22 s on the ground this bird begins. Without it a flock pecks in step.
    //   Pace   float    1 is normal. A few percent more or less and a flock never beats its wings in step.
    // The states Walk and Hop are not connected, play them by name while something moves the bird: Walk with 0.31 m/s,
    // Hop by about 20 cm in 0.6 s, 16 of them while it is in the air, from 0.18 to 0.42 s.
    // TakeOff takes 1.06 s with five beats, the feet leave the ground at 0.2 s. Land takes 1.2 s, the feet stand at 0.72 s.
    // In flight the body hangs 17 cm above the pivot, on the ground the pivot lies between the feet. CampaignRaven.cs plays all of this.
    public static class RavenImport
    {
        // Outside Assets/Art/Production: what ProductionSource sets there is meant for props, not for something with bones.
        const string Home="Assets/Art/Wildlife/Raven/";
        const string Model=Home+"Raven.fbx",Skin=Home+"Raven.mat",Moves=Home+"Raven.controller";
        const string Shelf="Assets/Art/Production",Folder=Shelf+"/People",Prefab=Folder+"/Raven.prefab";
        const float Cutoff=.45f;

        static readonly (string name,int frames,bool loop)[] clips=
        {
            ("IdleGround",180,true),("Peck",90,true),("Preen",120,true),("Hop",18,true),("Walk",22,true),("Caw",36,false),("TakeOff",51,false),
            ("Fly",10,true),("Glide",60,true),("BankLeft",60,true),("BankRight",60,true),("Land",54,false),("PerchIdle",180,true),
            // Beyond the list of the task: beating wings in a curve, a call in flight, and everything done on the ground in one piece.
            ("FlyLeft",10,true),("FlyRight",10,true),("Climb",10,true),("CawFly",36,false),("GroundLoop",660,true),
        };
        // Share of the screen height at which the next level takes over; the last one ends the bird. With the PC's bias of 2
        // and 60 degrees of view: 6, 18, 45 and 200 m.
        static readonly float[] until={.2f,.067f,.027f,.006f};

        [MenuItem("Debt Hunt/Campaign/Import the raven")]
        static void FromMenu() => Make();

        public static void Run()
        {
            int code=1;
            try { Make(); code=0; }
            catch(Exception e) { Debug.LogError("[raven] "+e); }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        // Throws when something is wrong. For an import of several creatures in one go.
        public static void Make()
        {
            Textures();
            var movement=Rig();
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            var controller=Machine(model,movement);
            Build(model,Surface(),controller,movement);
            AssetDatabase.SaveAssets();
            Check();
        }

        static void Textures()
        {
            foreach(string kind in new[]{"BaseColor","Normal","Mask"})
            {
                string path=Home+"Raven_"+kind+".png";
                if(AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
                bool color=kind=="BaseColor",normal=kind=="Normal";
                t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.textureShape=TextureImporterShape.Texture2D;  // a .meta with nothing but a GUID makes Unity think of a cube map
                t.npotScale=TextureImporterNPOTScale.None;
                t.sRGBTexture=color;
                t.alphaSource=normal ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                t.alphaIsTransparency=false;                    // the colour already runs on under the cut edges
                t.mipmapEnabled=true;
                t.mipmapFilter=TextureImporterMipFilter.KaiserFilter;
                t.mipMapsPreserveCoverage=color;                // or the feathers get thinner with every step back
                t.alphaTestReferenceValue=Cutoff;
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
            m.animationRotationError=m.animationPositionError=.1f;
            m.clipAnimations=Array.Empty<ModelImporterClipAnimation>();
            m.materialLocation=ModelImporterMaterialLocation.InPrefab;
            m.SaveAndReimport();
            // Unity's own first import, before it knew these settings, may have left a material of its own here.
            if(AssetDatabase.IsValidFolder(Home+"Materials")) AssetDatabase.DeleteAsset(Home+"Materials");

            // The file calls its takes "Rig|Fly".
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
                if(Mathf.Abs(clip.length-c.frames/30f)>.004f || loops!=c.loop)
                    throw new InvalidDataException($"{c.name}: {clip.length} s, loops {loops}; expected {c.frames/30f} s, {c.loop}");
            }
            return found;
        }

        // Upper and under side of a wing are two sheets with normals of their own, so nothing has to be drawn from both sides.
        static Material Surface()
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader) throw new InvalidDataException("URP/Lit is missing");
            var m=AssetDatabase.LoadAssetAtPath<Material>(Skin);
            if(!m) AssetDatabase.CreateAsset(m=new Material(shader),Skin);
            m.shader=shader;
            Texture2D Map(string kind) => AssetDatabase.LoadAssetAtPath<Texture2D>(Home+"Raven_"+kind+".png")
                ?? throw new InvalidDataException("Raven_"+kind+".png is no 2D texture");
            m.SetTexture("_BaseMap",Map("BaseColor"));
            m.SetColor("_BaseColor",new Color(.906f,.931f,1));
            m.SetTexture("_BumpMap",Map("Normal"));
            m.SetFloat("_BumpScale",1);
            m.SetTexture("_MetallicGlossMap",Map("Mask"));      // R metal: tints the sheen; A smoothness
            m.SetTexture("_OcclusionMap",Map("Mask"));          // G
            m.SetFloat("_WorkflowMode",1);
            m.SetFloat("_Metallic",1);
            // Black in every light: with full gloss the wings mirrored the sun and turned silver, at flat angles the sky made them grey.
            // The other half of the cure is in the mask: more metal (tints the sheen instead of a white one), less light from the sky.
            m.SetFloat("_Smoothness",.6f);
            m.SetFloat("_SmoothnessTextureChannel",0);
            m.SetFloat("_OcclusionStrength",1);
            m.SetFloat("_Surface",0);
            m.SetFloat("_AlphaClip",1);
            m.SetFloat("_Cutoff",Cutoff);
            m.SetFloat("_Cull",(float)CullMode.Back);
            BaseShaderGUI.SetMaterialKeywords(m,LitGUI.SetMaterialKeywords);    // keywords and queue, the way the inspector does it
            EditorUtility.SetDirty(m);
            return m;
        }

        // --- movement -----------------------------------------------------------------------------------------

        static AnimatorController Machine(GameObject model,Dictionary<string,AnimationClip> clip)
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

            void Parameter(string name,AnimatorControllerParameterType type,float start=0) =>
                c.AddParameter(new AnimatorControllerParameter {name=name,type=type,defaultFloat=start});
            Parameter("Fly",AnimatorControllerParameterType.Bool);
            Parameter("Bank",AnimatorControllerParameterType.Float);
            Parameter("Caw",AnimatorControllerParameterType.Trigger);
            Parameter("Perch",AnimatorControllerParameterType.Bool);
            Parameter("Seed",AnimatorControllerParameterType.Float);
            Parameter("Pace",AnimatorControllerParameterType.Float,1);
            Parameter("Glide",AnimatorControllerParameterType.Bool);
            Parameter("Beat",AnimatorControllerParameterType.Float,1.15f);
            Parameter("Power",AnimatorControllerParameterType.Float,.3f);

            AnimatorState State(string name,Motion motion,float x,float y,bool seeded=false)
            {
                var s=body.AddState(name,new Vector3(x,y));
                s.motion=motion;
                s.speedParameter="Pace";
                s.speedParameterActive=true;
                s.cycleOffsetParameter="Seed";
                s.cycleOffsetParameterActive=seeded;
                return s;
            }
            BlendTree Curve(string name,string left,string straight,string right)
            {
                var t=new BlendTree {name=name,blendType=BlendTreeType.Simple1D,blendParameter="Bank",useAutomaticThresholds=false,hideFlags=HideFlags.HideInHierarchy};
                AssetDatabase.AddObjectToAsset(t,c);
                t.AddChild(clip[left],-1);
                t.AddChild(clip[straight],0);
                t.AddChild(clip[right],1);
                return t;
            }
            // Between the easy beat, which can lean into a curve, and the hard one. All of them last as long, so they never fall out of step.
            BlendTree Strength(Motion easy,Motion hard)
            {
                var t=new BlendTree {name="Strength",blendType=BlendTreeType.Simple1D,blendParameter="Power",useAutomaticThresholds=false,hideFlags=HideFlags.HideInHierarchy};
                AssetDatabase.AddObjectToAsset(t,c);
                t.AddChild(easy,0);
                t.AddChild(hard,1);
                return t;
            }
            static AnimatorStateTransition Go(AnimatorState from,AnimatorState to,float seconds,string when=null,bool on=true,float after=-1)
            {
                var t=from.AddTransition(to);
                t.hasFixedDuration=true;
                t.duration=seconds;
                t.hasExitTime=after>=0;
                t.exitTime=Mathf.Max(0,after);
                if(when!=null) t.AddCondition(on ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot,0,when);
                return t;
            }

            var ground=State("Ground",clip["GroundLoop"],300,0,true);
            var perch=State("Perch",clip["PerchIdle"],300,120,true);
            var caw=State("Caw",clip["Caw"],60,60);
            var takeoff=State("TakeOff",clip["TakeOff"],560,0);
            // Written slower than they are played, thirty pictures a second would not hold five beats.
            takeoff.speed=1.6f;
            var flap=State("Flap",Strength(Curve("Flap","FlyLeft","Fly","FlyRight"),clip["Climb"]),820,0);
            flap.speedParameter="Beat";
            var glide=State("Glide",Curve("Glide","BankLeft","Glide","BankRight"),820,120);
            var land=State("Land",clip["Land"],560,120);
            land.speed=1.5f;
            var walk=State("Walk",clip["Walk"],60,180);
            var hop=State("Hop",clip["Hop"],60,240);
            body.defaultState=ground;
            // A dead friend is in the air from the first moment on.
            body.AddEntryTransition(flap).AddCondition(AnimatorConditionMode.If,0,"Fly");

            foreach(var s in new[]{ground,perch,caw,walk,hop}) Go(s,takeoff,.05f,"Fly");
            Go(ground,perch,.35f,"Perch");
            Go(perch,ground,.35f,"Perch",false);
            Go(ground,caw,.12f,"Caw");
            Go(perch,caw,.12f,"Caw");
            Go(caw,perch,.2f,"Perch",true,.85f);
            Go(caw,ground,.2f,null,true,.85f);
            // The last beat of the take-off runs into the first one of the flight.
            Go(takeoff,flap,.05f,null,true,.96f);
            Go(flap,land,.12f,"Fly",false);
            Go(glide,land,.12f,"Fly",false);
            // The last beat ends below, then the wings come up and stay. Out of a glide they first go up.
            Go(flap,glide,.24f,"Glide",true,.5f);
            Go(glide,flap,.16f,"Glide",false).offset=.76f;
            Go(land,takeoff,.1f,"Fly");
            Go(land,perch,.2f,"Perch",true,.9f);
            Go(land,ground,.2f,null,true,.9f);

            // A call in flight: neck and head on top of whatever the wings do.
            var mask=new AvatarMask {name="Head",hideFlags=HideFlags.HideInHierarchy};
            AssetDatabase.AddObjectToAsset(mask,c);
            mask.AddTransformPath(model.transform,true);
            for(int i=0;i<mask.transformCount;i++) mask.SetTransformActive(i,mask.GetTransformPath(i).Contains("/Neck1"));
            c.AddLayer("Voice");
            var layers=c.layers;
            layers[1].avatarMask=mask;
            layers[1].defaultWeight=1;
            layers[1].blendingMode=AnimatorLayerBlendingMode.Override;
            c.layers=layers;
            var voice=c.layers[1].stateMachine;
            var quiet=voice.AddState("Quiet",new Vector3(300,0));
            var call=voice.AddState("CawFly",new Vector3(560,0));
            call.motion=clip["CawFly"];
            quiet.writeDefaultValues=call.writeDefaultValues=true;      // only so an empty state lets the layer below through, tried in Unity
            voice.defaultState=quiet;
            Go(quiet,call,.1f,"Caw").AddCondition(AnimatorConditionMode.If,0,"Fly");
            Go(call,quiet,.15f,null,true,.85f);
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
                go.name="Raven";
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                if(!go.TryGetComponent<Animator>(out var a)) a=go.AddComponent<Animator>();
                a.avatar=AssetDatabase.LoadAllAssetsAtPath(Model).OfType<Avatar>().First();
                a.runtimeAnimatorController=controller;
                a.applyRootMotion=false;
                a.updateMode=AnimatorUpdateMode.Normal;
                a.cullingMode=AnimatorCullingMode.CullCompletely;
                a.keepAnimatorStateOnDisable=true;              // the scenery switches far birds off and on, Seed and Pace have to survive

                // Unity makes a group of its own from names that end with _LOD0.
                foreach(var g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);
                var bone=Find(go,"Body");
                var levels=new LOD[until.Length];
                for(int i=0;i<levels.Length;i++)
                {
                    var r=Find(go,"Raven_LOD"+i).GetComponent<SkinnedMeshRenderer>();
                    r.sharedMaterial=skin;
                    r.rootBone=bone;
                    // Spread wings in every position. The size of the group below is the bird itself.
                    r.localBounds=new Bounds(bone.InverseTransformPoint(new Vector3(0,.19f,-.03f)),Vector3.one*1.3f);
                    r.updateWhenOffscreen=false;
                    r.shadowCastingMode=i<levels.Length-1 ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    r.skinnedMotionVectors=false;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                    levels[i]=new LOD(until[i],new Renderer[]{r});
                }
                var group=go.AddComponent<LODGroup>();
                group.fadeMode=LODFadeMode.None;
                group.SetLODs(levels);
                group.localReferencePoint=new Vector3(0,.18f,0);
                group.size=.7f;

                // The model is made with open wings. The prefab stands with folded ones even before its animator runs.
                clip["IdleGround"].SampleAnimation(go,0);
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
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
            Need(At("Head").z>At("Body").z+.05f && At("Tail").z<At("Body").z,"it does not look along +Z: head "+At("Head")+", tail "+At("Tail"));
            Need(At("Humerus_L").x<0 && At("Humerus_R").x>0,"left and right are swapped");
            Need(At("Head").y is >.25f and <.42f,"head at "+At("Head").y+" m");
            Need(Mathf.Abs(At("Toes_L").y)<.03f && Mathf.Abs(At("Toes_R").y)<.03f,"the feet are not on the ground: "+At("Toes_L").y);
            var skins=p.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Need(skins.Length==until.Length && skins.All(s=>s.sharedMesh && s.sharedMaterial && s.sharedMaterials.Length==1),"levels: "+skins.Length);
            Need(skins.All(s=>s.sharedMesh.normals.Length>0 && s.sharedMesh.tangents.Length>0),"normals or tangents are missing");
            var skin=skins.Length>0 ? skins[0].sharedMaterial : null;
            foreach(string map in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"}) Need(skin && skin.GetTexture(map),"the material has no "+map);
            foreach(string key in new[]{"_ALPHATEST_ON","_NORMALMAP","_METALLICSPECGLOSSMAP","_OCCLUSIONMAP"}) Need(skin && skin.IsKeywordEnabled(key),"the material lacks "+key);
            Need(p.TryGetComponent<Animator>(out var a) && a.runtimeAnimatorController && a.avatar && a.avatar.isValid,"animator, controller or avatar");
            Need(skins.All(s=>s.bones.Length<=45 && s.bones.All(b=>b)),"bones");
            Need(p.GetComponentsInChildren<Collider>(true).Length==0 && p.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"colliders or scripts");
            if(wrong.Count>0) throw new InvalidDataException(string.Join("; ",wrong));
            // Open 41 cm apart, folded 6 to 7.
            float hands=Vector3.Distance(At("Hand_L"),At("Hand_R"));
            if(hands>.25f) Debug.LogWarning($"[raven] The prefab was saved with open wings ({hands:0.00} m), the animator folds them at its first step.");
            Debug.Log($"[raven] {Prefab}: {string.Join(" / ",skins.Select(s=>s.sharedMesh.GetIndexCount(0)/3))} triangles, "+
                $"{skins.Max(s=>s.bones.Length)} bones, {clips.Length} movements, head at {At("Head").y:0.00} m, hands {hands:0.00} m apart");
        }
    }
}
