using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DebtHunt.EditorTools
{
    // The four debtors, their first person arms and the collector. In batch mode:
    //   -executeMethod DebtHunt.EditorTools.PeopleImport.Run
    // Repeatable: materials, controllers and prefabs keep their GUIDs. Exit code 0 done, 1 failed.
    // People whose model is not delivered yet are skipped, movements too: without them a body stands in its rest pose.
    //
    // What the game tells the animator of a debtor (all in metres and seconds, seen from the body):
    //   Speed, Side  float    velocity forward and to the right. On a ladder Speed is the climbing speed, up is positive.
    //   Crouch, Grounded, Climb, Cart, Dead   bool    Cart: walks between the shafts and pulls
    //   Light, Holding                        bool    flashlight in the left hand, a thing in the right hand
    //   Use, Throw, Hit                       trigger
    //   Carry, Spear bool, Thrust, Swing trigger      not asked for by the game yet: both arms round a load, a long weapon, two blows
    // The collector lives by himself. Count, Nod and Point (triggers) make him do one thing at once.
    public static class PeopleImport
    {
        const string Home="Assets/Art/Production/People/",Source=Home+"Source/";
        static readonly string[] debtors={"Debtor_1","Debtor_2","Debtor_3","Debtor_4"},sleeves={"Arms_1","Arms_2","Arms_3","Arms_4"};
        const string Boss="Collector",Rig="Rig";
        const float Cutoff=.5f;

        // Share of the screen height at which the next level takes over; the last one ends the person. With the PC's bias
        // of 2 and 60 degrees of view: 8, 22 and 150 m.
        static readonly float[] until={.43f,.157f,.023f};

        [MenuItem("Debt Hunt/Campaign/Import the people")]
        static void FromMenu() => Make();

        public static void Run()
        {
            int code=1;
            try { Make(); code=0; }
            catch(Exception e) { Debug.LogError("[people] "+e); }
            if(Application.isBatchMode) EditorApplication.Exit(code);
        }

        // Throws when something is wrong.
        public static void Make()
        {
            var made=new List<string>();
            var everybody=debtors.Append(Boss).Where(Here).ToArray();
            foreach(string who in everybody) Model(who,"_Body","_Head");
            foreach(string who in sleeves.Where(Here)) Model(who,"");

            var moves=Moves();
            string first=debtors.FirstOrDefault(moves.ContainsKey);
            var common=first!=null && Here(first) ? Debtor(first,moves[first]) : null;
            foreach(string who in everybody)
            {
                // The movements of another person carry his bone lengths and would stretch this one.
                if(!moves.TryGetValue(who,out var own)) { Debug.Log("[people] "+who+" waits for movements, no prefab yet"); continue; }
                RuntimeAnimatorController mind=who==Boss ? Collector(own) : who==first ? common : Own(who,common,own);
                Person(who,mind,own);
                made.Add(who);
            }
            // The first person arms have movements of their own.
            var gloves=sleeves.Where(Here).ToDictionary(who=>who,who=>Gestures(moves,who));
            string lead=sleeves.FirstOrDefault(who=>gloves.TryGetValue(who,out var g) && g.Count>0);
            var gesture=lead!=null ? Gesture(lead,gloves[lead]) : null;
            foreach(var (who,own) in gloves)
            {
                Sleeves(who,own.Count==0 || who==lead ? gesture : Own(who,gesture,own));
                made.Add(who);
            }
            AssetDatabase.SaveAssets();
            foreach(string who in made) Check(who);
            Debug.Log("[people] made: "+string.Join(", ",made)+"; movements for: "+(moves.Count>0 ? string.Join(", ",moves.Keys) : "nobody yet"));
        }

        static bool Here(string who) => File.Exists(Source+who+".fbx");

        // --- files ----------------------------------------------------------------------------------------------

        static void Settle(AssetImporter importer,Action change)
        {
            string before=EditorJsonUtility.ToJson(importer);
            change();
            if(EditorJsonUtility.ToJson(importer)!=before) importer.SaveAndReimport();
        }

        static void Texture(string path,bool cut)
        {
            if(AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
            bool colour=path.EndsWith("_Albedo.png"),normal=path.EndsWith("_Normal.png");
            Settle(t,()=>
            {
                t.textureType=normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.textureShape=TextureImporterShape.Texture2D;  // a bare .meta file makes a cube of it
                t.sRGBTexture=colour;
                t.alphaSource=normal || colour && !cut ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
                t.alphaIsTransparency=false;                    // the colour already runs on beside the hair
                t.mipmapEnabled=true;
                t.mipmapFilter=TextureImporterMipFilter.KaiserFilter;
                t.mipMapsPreserveCoverage=colour && cut;        // or the hair gets thinner with every step back
                t.alphaTestReferenceValue=Cutoff;
                t.streamingMipmaps=true;
                t.filterMode=FilterMode.Trilinear;
                t.anisoLevel=4;
                t.wrapMode=TextureWrapMode.Clamp;
                t.npotScale=TextureImporterNPOTScale.None;
                t.isReadable=false;
                t.maxTextureSize=2048;
                t.textureCompression=TextureImporterCompression.CompressedHQ;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name="Standalone",overridden=true,maxTextureSize=2048,compressionQuality=100,
                    format=normal ? TextureImporterFormat.BC5 : TextureImporterFormat.BC7,
                });
            });
        }

        // One material for a sheet: colour, normal (green up), mask with metal in red, occlusion in green, smoothness in alpha.
        static Material Surface(string who,string sheet)
        {
            string name=who+sheet;
            bool cut=sheet=="_Head";                            // hair, fringes and straps hang in this one
            foreach(string kind in new[]{"_Albedo","_Normal","_Mask"}) Texture(Source+name+kind+".png",cut);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader) throw new InvalidDataException("URP/Lit is missing");
            var m=AssetDatabase.LoadAssetAtPath<Material>(Source+name+".mat");
            if(!m) AssetDatabase.CreateAsset(m=new Material(shader),Source+name+".mat");
            m.shader=shader;
            Texture2D Map(string kind)
            {
                var t=AssetDatabase.LoadAssetAtPath<Texture2D>(Source+name+kind+".png");
                return t ? t : throw new InvalidDataException(Source+name+kind+".png is not a plain picture");
            }
            m.SetTexture("_BaseMap",Map("_Albedo"));
            m.SetTexture("_MainTex",Map("_Albedo"));
            m.SetColor("_BaseColor",Color.white);
            m.SetTexture("_BumpMap",Map("_Normal"));
            m.SetFloat("_BumpScale",1);
            m.SetTexture("_MetallicGlossMap",Map("_Mask"));
            m.SetTexture("_OcclusionMap",Map("_Mask"));
            m.SetFloat("_WorkflowMode",1);
            m.SetFloat("_Metallic",1);
            m.SetFloat("_Smoothness",1);
            m.SetFloat("_SmoothnessTextureChannel",0);
            m.SetFloat("_OcclusionStrength",1);
            m.SetFloat("_Surface",0);
            m.SetFloat("_AlphaClip",cut ? 1 : 0);
            m.SetFloat("_Cutoff",Cutoff);
            // One can look into sleeves and under a coat, so the inner sides are drawn too. Only the first person arms stay as they are:
            // the camera may come inside them.
            m.SetFloat("_Cull",(float)(sheet=="" ? CullMode.Back : CullMode.Off));
            BaseShaderGUI.SetMaterialKeywords(m,LitGUI.SetMaterialKeywords);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Rigged(ModelImporter m)
        {
            m.globalScale=1;
            m.useFileScale=m.useFileUnits=true;
            m.bakeAxisConversion=false;                         // the file is made for Unity: +Z is forward already
            m.preserveHierarchy=true;                           // the root stays straight, Blender's quarter turn sits one step below
            m.importCameras=m.importLights=m.importVisibility=m.importBlendShapes=m.importConstraints=m.addCollider=m.isReadable=false;
            m.animationType=ModelImporterAnimationType.Generic;
            m.avatarSetup=ModelImporterAvatarSetup.CreateFromThisModel;
            m.motionNodeName="";
            m.optimizeGameObjects=false;
        }

        static void Model(string who,params string[] sheets)
        {
            var skins=sheets.ToDictionary(s=>who+s,s=>Surface(who,s));
            var m=(ModelImporter)AssetImporter.GetAtPath(Source+who+".fbx");
            Settle(m,()=>
            {
                Rigged(m);
                m.importBlendShapes=sheets.Length>1;                        // the lids of a face, nothing on the arms
                m.importBlendShapeNormals=ModelImporterNormals.Import;
                m.importNormals=ModelImporterNormals.Import;
                m.importTangents=ModelImporterTangents.CalculateMikk;       // the normal maps are baked in this space
                m.meshCompression=ModelImporterMeshCompression.Off;
                m.meshOptimizationFlags=MeshOptimizationFlags.Everything;
                m.weldVertices=true;
                m.keepQuads=false;
                m.skinWeights=ModelImporterSkinWeights.Standard;            // four bones for a vertex
                m.importAnimation=false;
                m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
                m.materialLocation=ModelImporterMaterialLocation.InPrefab;
                foreach(var old in m.GetExternalObjectMap().Keys.Where(k=>!skins.ContainsKey(k.name)).ToArray()) m.RemoveRemap(old);
                foreach(var skin in skins) m.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),skin.Key),skin.Value);
            });
        }

        // --- movements --------------------------------------------------------------------------------------------

        class Clips : Dictionary<string,AnimationClip>
        {
            public readonly Dictionary<string,float> speed=new();
            public float Speed(string name,float otherwise) => speed.TryGetValue(name,out float v) && v>.01f ? v : otherwise;
        }

        // clips.json: who -> file and for every movement its name, frames, loop and the speed at which the feet stand still.
        static Dictionary<string,Clips> Moves()
        {
            var all=new Dictionary<string,Clips>();
            if(!File.Exists(Source+"clips.json")) return all;
            foreach(var who in JObject.Parse(File.ReadAllText(Source+"clips.json")).Properties())
            {
                string path=Source+(string)who.Value["file"];
                if(!File.Exists(path)) { Debug.LogWarning("[people] no movements for "+who.Name+": "+path); continue; }
                var list=who.Value["clips"].ToArray();
                var m=(ModelImporter)AssetImporter.GetAtPath(path);
                string before=EditorJsonUtility.ToJson(m);
                Rigged(m);
                m.materialImportMode=ModelImporterMaterialImportMode.None;
                m.importAnimation=true;
                m.resampleCurves=true;
                m.removeConstantScaleCurves=true;
                m.animationCompression=ModelImporterAnimationCompression.Optimal;
                m.animationRotationError=.08f;                  // more, and standing feet start to swim
                m.animationPositionError=.05f;
                var takes=m.defaultClipAnimations;
                if(takes.Length==0) { m.SaveAndReimport(); takes=m.defaultClipAnimations; }
                m.clipAnimations=list.Select(c=>
                {
                    string name=(string)c["name"];
                    var t=takes.FirstOrDefault(x=>x.takeName==name || x.takeName.EndsWith("|"+name,StringComparison.Ordinal));
                    if(t==null)
                    {
                        if(takes.Length!=1) throw new InvalidDataException($"No take {name} in {path}, only {string.Join(", ",takes.Select(x=>x.takeName))}");
                        t=new ModelImporterClipAnimation {takeName=takes[0].takeName,firstFrame=(float)c["first"],lastFrame=(float)c["last"]};
                    }
                    t.name=name;
                    t.loopTime=(bool?)c["loop"] ?? false;
                    t.loopPose=false;                           // first and last frame are the same already
                    t.wrapMode=t.loopTime ? WrapMode.Loop : WrapMode.Default;
                    return t;
                }).ToArray();
                if(EditorJsonUtility.ToJson(m)!=before) m.SaveAndReimport();

                var found=new Clips();
                foreach(var clip in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__"))) found[clip.name]=clip;
                foreach(var c in list)
                {
                    if(!found.ContainsKey((string)c["name"])) throw new InvalidDataException($"{path}: no movement {c["name"]} after the import");
                    if(c["speed"]!=null && c["speed"].Type!=JTokenType.Null) found.speed[(string)c["name"]]=(float)c["speed"];
                }
                all[who.Name]=found;
            }
            return all;
        }

        // One state machine under construction. The file and its GUID stay, the inside is new every time.
        sealed class Mind
        {
            public readonly AnimatorController c;
            public readonly Clips clip;
            readonly GameObject body;
            AnimatorStateMachine at;
            Vector3 place;

            public Mind(string path,GameObject body,Clips clip)
            {
                this.body=body;
                this.clip=clip;
                c=AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                if(!c) c=AnimatorController.CreateAnimatorControllerAtPath(path);
                int before=c.layers.Length;
                c.AddLayer("Body");
                for(int i=0;i<before;i++) c.RemoveLayer(0);
                var layers=c.layers;                            // the new one had to be called "Body 0" beside the old one
                layers[0].name="Body";
                c.layers=layers;
                while(c.parameters.Length>0) c.RemoveParameter(0);
                at=c.layers[0].stateMachine;
                foreach(var old in AssetDatabase.LoadAllAssetsAtPath(path)) if(old && old!=c && old!=at) Object.DestroyImmediate(old,true);
            }

            public AnimatorStateMachine Machine => at;

            public void Parameters(AnimatorControllerParameterType type,params string[] names)
            {
                foreach(string n in names) c.AddParameter(new AnimatorControllerParameter {name=n,type=type,defaultBool=n=="Grounded"});
            }

            // A layer that moves only the bones below the named ones.
            public void Layer(string name,params string[] bones)
            {
                var mask=new AvatarMask {name=name,hideFlags=HideFlags.HideInHierarchy};
                AssetDatabase.AddObjectToAsset(mask,c);
                mask.AddTransformPath(body.transform,true);
                for(int i=0;i<mask.transformCount;i++) mask.SetTransformActive(i,mask.GetTransformPath(i).Split('/').Intersect(bones).Any());
                c.AddLayer(name);
                var layers=c.layers;
                layers[^1].avatarMask=mask;
                layers[^1].defaultWeight=1;
                layers[^1].blendingMode=AnimatorLayerBlendingMode.Override;
                c.layers=layers;
                at=c.layers[^1].stateMachine;
                place=default;
            }

            public AnimatorState State(string name,Motion motion=null)
            {
                var s=at.AddState(name,place+=new Vector3(0,70));
                s.motion=motion;
                // On for every state, the empty ones too: tried in Unity, an empty state of an upper layer lets the layer below through
                // only this way. Without it the layer holds its last pose, and an arm stays up after the torch is put away.
                s.writeDefaultValues=true;
                return s;
            }

            public BlendTree Tree(string name,BlendTreeType type,string x,string y=null)
            {
                var t=new BlendTree {name=name,blendType=type,blendParameter=x,blendParameterY=y ?? x,useAutomaticThresholds=false,hideFlags=HideFlags.HideInHierarchy};
                AssetDatabase.AddObjectToAsset(t,c);
                return t;
            }
        }

        static void Pace(BlendTree tree,int child,float rate)
        {
            var all=tree.children;
            all[child].timeScale=rate;
            tree.children=all;
        }

        // "Crouch" is true, "!Crouch" is false, "Speed>0.3" and "Speed<0.3" compare.
        static AnimatorStateTransition When(AnimatorStateTransition t,float seconds,params string[] conditions)
        {
            t.hasFixedDuration=true;
            t.duration=seconds;
            t.hasExitTime=false;
            t.canTransitionToSelf=false;
            foreach(string c in conditions)
            {
                int cut=c.IndexOfAny(new[]{'<','>'});
                if(cut>0) t.AddCondition(c[cut]=='>' ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less,float.Parse(c[(cut+1)..],System.Globalization.CultureInfo.InvariantCulture),c[..cut]);
                else if(c[0]=='!') t.AddCondition(AnimatorConditionMode.IfNot,0,c[1..]);
                else t.AddCondition(AnimatorConditionMode.If,0,c);
            }
            return t;
        }

        static void Go(AnimatorState from,AnimatorState to,float seconds,params string[] conditions) => When(from.AddTransition(to),seconds,conditions);

        static void After(AnimatorState from,AnimatorState to,float share,float seconds,params string[] conditions)
        {
            var t=When(from.AddTransition(to),seconds,conditions);
            t.hasExitTime=true;
            t.exitTime=share;
        }

        static AnimatorController Debtor(string who,Clips clip)
        {
            const AnimatorControllerParameterType Float=AnimatorControllerParameterType.Float,Bool=AnimatorControllerParameterType.Bool,Trigger=AnimatorControllerParameterType.Trigger;
            var m=new Mind(Source+"Debtor.controller",AssetDatabase.LoadAssetAtPath<GameObject>(Source+who+".fbx"),clip);
            m.Parameters(Float,"Speed","Side");
            m.Parameters(Bool,"Crouch","Grounded","Holding","Light","Cart","Climb","Dead","Carry","Spear");
            m.Parameters(Trigger,"Use","Throw","Hit","Thrust","Swing");

            // On two legs: standing is a state of its own, so that a start does not step in slow motion.
            var move=m.Tree("Move",BlendTreeType.FreeformCartesian2D,"Side","Speed");
            foreach(var (name,side,speed) in new[]{("WalkSlow",0f,1.8f),("Walk",0f,4f),("Run",0f,7f),("WalkBack",0f,-4f),("StrafeLeft",-4f,0f),("StrafeRight",4f,0f)})
                move.AddChild(clip[name],new Vector2(side,speed));
            var sneak=m.Tree("Sneak",BlendTreeType.SimpleDirectional2D,"Side","Speed");
            foreach(var at in new[]{Vector2.up,Vector2.down,Vector2.left,Vector2.right}) sneak.AddChild(clip["CrouchWalk"],at*2);
            Pace(sneak,1,-1);
            var pull=m.Tree("Pull",BlendTreeType.Simple1D,"Speed");
            float draw=clip.Speed("PullCart",2.6f);
            pull.AddChild(clip["PullCart"],-draw);
            pull.AddChild(clip["PullCartIdle"],0);
            pull.AddChild(clip["PullCart"],draw);
            Pace(pull,0,-1);

            var stand=m.State("Stand",clip["Idle"]);
            var walk=m.State("Move",move);
            var crouch=m.State("Crouch",clip["CrouchIdle"]);
            var creep=m.State("Sneak",sneak);
            var cart=m.State("Cart",pull);
            var climb=m.State("Climb",clip["Climb"]);
            var jump=m.State("Jump",clip["Jump"]);
            var fall=m.State("Fall",clip["Fall"]);
            var land=m.State("Land",clip["Land"]);
            var death=m.State("Death",clip["Death"]);
            var dead=m.State("LieDead",clip["LieDead"]);
            var rise=m.State("GetUp",clip["GetUp"]);
            climb.speedParameter="Speed";                       // hangs still when nobody climbs, goes backwards on the way down
            climb.speedParameterActive=true;
            climb.speed=1/clip.Speed("Climb",.93f);
            m.Machine.defaultState=stand;
            // Who joins late finds the dead on the ground, not falling.
            m.Machine.AddEntryTransition(dead).AddCondition(AnimatorConditionMode.If,0,"Dead");

            foreach(var s in new[]{stand,walk,crouch,creep,cart,climb,jump,fall,land,rise}) Go(s,death,.12f,"Dead");
            foreach(var s in new[]{stand,walk,crouch,creep,cart,jump,fall,land}) Go(s,climb,.2f,"Climb");
            foreach(var s in new[]{stand,walk,crouch,creep,land}) Go(s,cart,.25f,"Cart");
            foreach(var s in new[]{stand,walk,crouch,creep}) Go(s,jump,.08f,"!Grounded");
            foreach(string way in new[]{"Speed>0.35","Speed<-0.35","Side>0.35","Side<-0.35"})
            {
                Go(crouch,creep,.18f,"Crouch",way);
                Go(stand,walk,.18f,"!Crouch",way);
                After(land,walk,.3f,.18f,way);
            }
            var still=new[]{"Speed<0.25","Speed>-0.25","Side<0.25","Side>-0.25"};
            Go(walk,stand,.22f,still.Append("!Crouch").ToArray());
            Go(creep,crouch,.22f,still.Append("Crouch").ToArray());
            Go(stand,crouch,.2f,"Crouch");
            Go(walk,creep,.2f,"Crouch");
            Go(crouch,stand,.2f,"!Crouch");
            Go(creep,walk,.2f,"!Crouch");
            Go(cart,stand,.25f,"!Cart");
            Go(climb,fall,.2f,"!Climb","!Grounded");
            Go(climb,stand,.2f,"!Climb");
            Go(jump,land,.06f,"Grounded");
            After(jump,fall,.9f,.12f);
            Go(fall,land,.06f,"Grounded");
            Go(land,jump,.08f,"!Grounded");
            After(land,stand,.8f,.2f);
            Go(death,rise,.3f,"!Dead");
            After(death,dead,.98f,.05f);
            Go(dead,rise,.2f,"!Dead");
            After(rise,stand,.95f,.15f);

            // Over a rail or a log. Nothing leads in: CampaignBodies fades to the state "Vault" itself when somebody's feet leave the ground
            // for it, and sets the speed. It ends on the right foot, there the run goes on. "VaultLight" is the same the other way round:
            // the right hand carries, the torch stays in the left one, and it ends on the left foot.
            foreach(var (name,step) in new[]{("Vault",.39f),("VaultLight",.52f)}) if(clip.TryGetValue(name,out var over))
            {
                var vault=m.State(name,over);
                After(vault,walk,1,.1f);
                vault.transitions[0].offset=step;
                Go(vault,death,.12f,"Dead");
                Go(vault,climb,.2f,"Climb");
            }

            // One arm holds something out while the legs do what they want. `both`: when that arm is needed for a bigger thing.
            void Hand(string layer,string bone,string flag,string standing,string crouching,params string[] both)
            {
                m.Layer(layer,bone);
                var off=m.State("Off");
                var on=m.State(standing,clip[standing]);
                var low=m.State(crouching,clip[crouching]);
                m.Machine.defaultState=off;
                var busy=new[]{"Climb","Cart","Dead"}.Concat(both).ToArray();
                var free=busy.Select(b=>"!"+b).Prepend(flag).ToArray();
                Go(off,low,.2f,free.Append("Crouch").ToArray());
                Go(off,on,.2f,free);
                foreach(var s in new[]{on,low}) foreach(string end in busy.Prepend("!"+flag)) Go(s,off,.2f,end);
                Go(on,low,.2f,"Crouch");
                Go(low,on,.2f,"!Crouch");
            }
            Hand("Item","RightShoulder","Holding","HoldItem","HoldItemCrouch");

            // Both arms and the chest, over everything the legs do.
            m.Layer("Upper","Chest");
            var none=m.State("Off");
            m.Machine.defaultState=none;
            foreach(var (name,flag) in new[]{("Carry","Carry"),("HoldSpear","Spear")})
            {
                if(!clip.ContainsKey(name)) continue;
                var s=m.State(name,clip[name]);
                Go(none,s,.2f,flag,"!Climb","!Cart","!Dead");
                foreach(string end in new[]{"!"+flag,"Climb","Cart","Dead"}) Go(s,none,.2f,end);
            }
            m.Layer("Act","Chest");
            var quiet=m.State("Off");
            m.Machine.defaultState=quiet;
            foreach(string name in new[]{"Use","Throw","Thrust","Swing","Hit"})
            {
                if(!clip.ContainsKey(name)) continue;
                var s=m.State(name,clip[name]);
                When(m.Machine.AddAnyStateTransition(s),name=="Hit" ? .05f : .1f,name,"!Dead").canTransitionToSelf=true;
                After(s,quiet,.85f,.18f);
                Go(s,quiet,.1f,"Dead");
            }
            // On top of all that: the left arm keeps the torch up while the right one throws or takes a blow.
            Hand("Light","LeftShoulder","Light","HoldLight","HoldLightCrouch","Carry","Spear");
            EditorUtility.SetDirty(m.c);
            return m.c;
        }

        static Clips Gestures(Dictionary<string,Clips> moves,string who)
        {
            var own=new Clips();
            foreach(string from in new[]{who,who.Replace("Arms_","Debtor_")})
                if(own.Count==0 && moves.TryGetValue(from,out var all)) foreach(var (name,clip) in all) if(name.StartsWith("Arms")) own[name]=clip;
            return own;
        }

        // The arms before the camera listen to the same words as the body, so that one piece of code can speak to both.
        // Today the game bends them itself and leaves this animator asleep. A movement that is not delivered is left out.
        static AnimatorController Gesture(string who,Clips clip)
        {
            const AnimatorControllerParameterType Float=AnimatorControllerParameterType.Float,Bool=AnimatorControllerParameterType.Bool,Trigger=AnimatorControllerParameterType.Trigger;
            const string L="LeftShoulder",R="RightShoulder";
            var m=new Mind(Source+"Arms.controller",AssetDatabase.LoadAssetAtPath<GameObject>(Source+who+".fbx"),clip);
            m.Parameters(Float,"Speed","Side");
            m.Parameters(Bool,"Holding","Axe","Spear","Light","Cart","Climb");
            m.Parameters(Trigger,"Use","Throw","Thrust","Swing");

            var stand=m.State("Stand",clip["ArmsIdle"]);
            m.Machine.defaultState=stand;
            if(clip.ContainsKey("ArmsWalk") && clip.ContainsKey("ArmsRun"))
            {
                var pace=m.Tree("Move",BlendTreeType.Simple1D,"Speed");
                pace.AddChild(clip["ArmsWalk"],4);
                pace.AddChild(clip["ArmsRun"],7);
                var walk=m.State("Move",pace);
                foreach(string way in new[]{"Speed>0.35","Speed<-0.35","Side>0.35","Side<-0.35"}) Go(stand,walk,.18f,way);
                Go(walk,stand,.22f,"Speed<0.25","Speed>-0.25","Side<0.25","Side>-0.25");
            }
            foreach(var (name,flag) in new[]{("ArmsCart","Cart"),("ArmsClimb","Climb")})
            {
                if(!clip.ContainsKey(name)) continue;
                var s=m.State(flag,clip[name]);
                When(m.Machine.AddAnyStateTransition(s),.2f,flag);
                Go(s,stand,.25f,"!"+flag);
                s.speedParameter="Speed";                       // still while nobody moves
                s.speedParameterActive=true;
                s.speed=1/clip.Speed(name,flag=="Cart" ? 2.6f : .93f);
            }

            void Grip(string layer,string[] bones,(string name,string flag)[] holds,string[] acts,params string[] busy)
            {
                m.Layer(layer,bones);
                var off=m.State("Off");
                m.Machine.defaultState=off;
                foreach(var (name,flag) in holds)
                {
                    if(!clip.ContainsKey(name)) continue;
                    var s=m.State(name,clip[name]);
                    Go(off,s,.15f,busy.Select(b=>"!"+b).Prepend(flag).ToArray());
                    foreach(string end in busy.Prepend("!"+flag)) Go(s,off,.15f,end);
                }
                foreach(string act in acts)
                {
                    if(!clip.ContainsKey("Arms"+act)) continue;
                    var s=m.State("Arms"+act,clip["Arms"+act]);
                    When(m.Machine.AddAnyStateTransition(s),.1f,act).canTransitionToSelf=true;
                    After(s,off,.85f,.15f);
                }
            }
            Grip("Right",new[]{R},new[]{("ArmsHoldAxe","Axe"),("ArmsHoldItem","Holding")},new[]{"Use","Throw","Swing"},"Cart","Climb","Spear");
            Grip("Left",new[]{L},new[]{("ArmsHoldLight","Light")},Array.Empty<string>(),"Cart","Climb","Spear");
            Grip("Both",new[]{L,R},new[]{("ArmsHoldSpear","Spear")},new[]{"Thrust"},"Cart","Climb");
            EditorUtility.SetDirty(m.c);
            return m.c;
        }

        // The same machine with the movements of another body.
        static RuntimeAnimatorController Own(string who,AnimatorController common,Clips clip)
        {
            string path=Source+who+".overrideController";
            var o=AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if(!o) AssetDatabase.CreateAsset(o=new AnimatorOverrideController(common),path);
            o.runtimeAnimatorController=common;
            var pairs=new List<KeyValuePair<AnimationClip,AnimationClip>>();
            o.GetOverrides(pairs);
            for(int i=0;i<pairs.Count;i++)
            {
                if(!clip.TryGetValue(pairs[i].Key.name,out var mine)) throw new InvalidDataException($"{who} has no movement {pairs[i].Key.name}");
                pairs[i]=new(pairs[i].Key,mine);
            }
            o.ApplyOverrides(pairs);
            EditorUtility.SetDirty(o);
            return o;
        }

        // Left alone he waits, looks into the ledger, looks about and counts. The game may ask for every single movement by its name without
        // "Collector" (a trigger each: Count, Nod, Point, Ledger, Turn, ...) and lets him walk with Speed.
        static AnimatorController Collector(Clips clip)
        {
            var m=new Mind(Source+"Collector.controller",AssetDatabase.LoadAssetAtPath<GameObject>(Source+Boss+".fbx"),clip);
            var once=clip.Where(c=>c.Key.StartsWith(Boss,StringComparison.Ordinal) && !c.Value.isLooping).Select(c=>c.Key[Boss.Length..]).OrderBy(n=>n,StringComparer.Ordinal).ToArray();
            m.Parameters(AnimatorControllerParameterType.Trigger,once);
            m.Parameters(AnimatorControllerParameterType.Float,"Speed");
            var wait=m.State("Idle",clip["CollectorIdle"]);
            var more=m.State("IdleMore",clip["CollectorIdle"]);
            var look=clip.TryGetValue("CollectorWait",out var about) ? m.State("Wait",about) : more;
            m.Machine.defaultState=wait;
            var walk=clip.TryGetValue("CollectorWalk",out var stride) ? m.State("Walk",stride) : wait;
            var still=new[]{wait,more,look}.Distinct().ToArray();
            var acts=once.ToDictionary(n=>n,n=>m.State(n,clip[Boss+n]));
            foreach(var (name,s) in acts)
            {
                foreach(var from in still) Go(from,s,.25f,name);
                // "Leave" ends in the first frame of the walk; whoever plays it sets Speed to 1.3 meanwhile.
                if(name=="Leave" && walk!=wait) After(s,walk,1,.1f);
                else After(s,name=="Ledger" ? look : name=="Count" ? wait : more,.92f,.25f);
            }
            if(walk!=wait)
            {
                foreach(var from in still) Go(from,walk,.3f,"Speed>0.2");
                Go(walk,wait,.3f,"Speed<0.1");
            }
            After(wait,acts.TryGetValue("Ledger",out var book) ? book : acts["Count"],2,.25f);
            if(look!=more) After(look,more,1,.4f);
            After(more,acts["Count"],2,.25f);
            EditorUtility.SetDirty(m.c);
            return m.c;
        }

        // --- prefabs --------------------------------------------------------------------------------------------------

        static Transform Find(GameObject go,string name) =>
            go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name) ?? throw new InvalidDataException($"{go.name}: no {name}");

        static void Prefab(string who,Action<GameObject> finish)
        {
            var stage=EditorSceneManager.NewPreviewScene();     // an open scene does not get dirty
            try
            {
                var go=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source+who+".fbx"),stage);
                PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
                go.name=who;
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                foreach(var g in go.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(g);       // Unity makes one from _LOD0
                foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    r.quality=r.name.EndsWith("_LOD2") ? SkinQuality.Bone2 : SkinQuality.Bone4;
                    r.updateWhenOffscreen=false;
                    r.shadowCastingMode=ShadowCastingMode.On;
                    r.receiveShadows=true;
                    r.skinnedMotionVectors=false;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
                }
                finish(go);
                go.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                PrefabUtility.SaveAsPrefabAsset(go,Home+who+".prefab",out bool saved);
                if(!saved) throw new IOException("Could not save "+who);
            }
            finally { EditorSceneManager.ClosePreviewScene(stage); }
        }

        static Animator Animate(GameObject go,string who,RuntimeAnimatorController mind)
        {
            if(!go.TryGetComponent<Animator>(out var a)) a=go.AddComponent<Animator>();
            a.avatar=AssetDatabase.LoadAllAssetsAtPath(Source+who+".fbx").OfType<Avatar>().First();
            a.runtimeAnimatorController=mind;
            a.applyRootMotion=false;
            a.updateMode=AnimatorUpdateMode.Normal;
            a.cullingMode=AnimatorCullingMode.CullUpdateTransforms;
            return a;
        }

        static void Person(string who,RuntimeAnimatorController mind,Clips clip) => Prefab(who,go=>
        {
            Animate(go,who,mind);
            var hips=Find(go,"Hips");
            var levels=new LOD[until.Length];
            for(int i=0;i<levels.Length;i++)
            {
                var r=Find(go,who+"_LOD"+i).GetComponent<SkinnedMeshRenderer>();
                r.rootBone=hips;
                r.localBounds=new Bounds(Vector3.zero,Vector3.one*2.5f);       // standing, running and lying on the ground
                levels[i]=new LOD(until[i],new Renderer[]{r});
            }
            var group=go.AddComponent<LODGroup>();
            group.fadeMode=LODFadeMode.None;
            group.SetLODs(levels);
            group.localReferencePoint=new Vector3(0,.95f,0);
            group.size=2;
            // Nobody stands with spread arms before his animator has run.
            string rest=who==Boss ? "CollectorIdle" : "Idle";
            if(clip!=null && clip.TryGetValue(rest,out var idle)) idle.SampleAnimation(go,0);
        });

        // Placed under the camera by the game, which bends the bones itself as long as the animator sleeps.
        static void Sleeves(string who,RuntimeAnimatorController mind) => Prefab(who,go=>
        {
            Animate(go,who,mind).enabled=false;
            foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                r.rootBone=Find(go,"UpperChest");
                r.localBounds=new Bounds(Vector3.zero,Vector3.one*3);
            }
        });

        // --- check ----------------------------------------------------------------------------------------------------

        static readonly string[] wanted=
        {
            "Hips","Spine","Chest","UpperChest","Neck","Head","Jaw","Hand_L","Hand_R",
            "LeftUpperArm","LeftLowerArm","LeftHand","RightUpperArm","RightLowerArm","RightHand",
            "LeftUpperLeg","LeftLowerLeg","LeftFoot","RightUpperLeg","RightLowerLeg","RightFoot",
        };

        static void Check(string who)
        {
            var go=AssetDatabase.LoadAssetAtPath<GameObject>(Home+who+".prefab");
            if(!go) throw new InvalidDataException("No prefab "+who);
            var wrong=new List<string>();
            var bones=go.GetComponentsInChildren<Transform>(true).Select(t=>t.name).ToHashSet();
            foreach(string b in wanted) if(!bones.Contains(b)) wrong.Add("no bone "+b);
            foreach(string side in new[]{"Left","Right"}) foreach(string f in new[]{"Thumb","Index","Middle","Ring","Little"}) foreach(string p in new[]{"Proximal","Intermediate","Distal"})
                if(!bones.Contains(side+f+p)) wrong.Add("no bone "+side+f+p);
            var counts=new List<string>();
            foreach(var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh=r.sharedMesh;
                long triangles=Enumerable.Range(0,mesh.subMeshCount).Sum(i=>(long)mesh.GetIndexCount(i)/3);
                counts.Add($"{r.name} {triangles}");
                if(r.sharedMaterials.Any(x=>!x || !x.name.StartsWith(who))) wrong.Add(r.name+": materials "+string.Join(", ",r.sharedMaterials.Select(x=>x ? x.name : "none")));
                foreach(var m in r.sharedMaterials.Where(x=>x)) foreach(string map in new[]{"_BaseMap","_BumpMap","_MetallicGlossMap","_OcclusionMap"})
                    if(m.GetTexture(map) is not Texture2D t || t.width<1024) wrong.Add($"{m.name}: nothing usable in {map}");
                if(r.bones.Any(b=>!b)) wrong.Add(r.name+": lost bones");
                if(mesh.bounds.size.y<.2f || mesh.bounds.size.y>2.3f) wrong.Add($"{r.name}: size {mesh.bounds.size}");
            }
            // Looks along +Z, the left hand is on the left.
            Vector3 At(string n) => go.GetComponentsInChildren<Transform>(true).First(t=>t.name==n).position;
            if(At("LeftHand").x>=At("RightHand").x) wrong.Add("left and right are swapped");
            if(At("Head").y<1.2f || At("Head").y>2) wrong.Add("the head is at "+At("Head"));
            if(wrong.Count>0) throw new InvalidDataException(who+": "+string.Join("; ",wrong));
            Debug.Log($"[people] {who}: {string.Join(", ",counts)}");
        }
    }
}
