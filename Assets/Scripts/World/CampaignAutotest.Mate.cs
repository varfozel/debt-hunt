using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mirror;
using UnityEngine;
using Craft=DebtHunt.World.CampaignRules.Craft;
using Kind=DebtHunt.World.WorldPoi.Kind;

namespace DebtHunt.World
{
    // Two games: one carries, loads, lays down, bolts, mends and saws, the other stands beside him and counts what he sees of the thing. Then the other way round.
    // `net --with "-dhonly mate"`; with --card he takes a picture every eighth of a second as well.
    internal sealed partial class CampaignAutotest
    {
        static readonly (string scene,string thing)[] mateScenes={("ground","Loot_Generator"),("cart","Loot_Generator"),("bench","Loot_Generator"),("bust","Loot_Bust"),("bolt","Loot_DrillPress"),("mend","Loot_Television"),("saw","Canister")};

        IEnumerator Mate(bool host)
        {
            friendGuarded=guarded=State.Owner;
            CampaignBodies.Watched=true;
            yield return Mates(host,"h");
            yield return Mates(!host,"g");
            Flag("mate-both");
            yield return Meet("mate-both",60);
            CampaignBodies.Watched=false;
            CampaignKeys.On=false;
            if(State.Owner)
            {
                Bare(); EmptyPockets(); Strip(Friend);
                State.TestLevel(State.Key(Kind.Sawmill,"saw"),0);
            }
            Yard(State.Owner ? 3 : 5);
            friendGuarded=guarded=false;
            yield return Rest(1);
            Flag("mate-home");
            yield return Meet("mate-home",60);
        }

        IEnumerator Mates(bool works,string who)
        {
            foreach(var (scene,thing) in mateScenes)
            {
                string flag=$"mate-{who}-{scene}-";
                if(works) Flag(flag+"wants"); else yield return Meet(flag+"wants",90);
                if(State.Owner) { Lays(works ? Body : Friend,scene,thing); yield return Rest(.5f); Flag(flag+"laid"); }
                else yield return Meet(flag+"laid",60);
                yield return Rest(1.5f);
                if(works) yield return Works_(flag,scene,thing); else yield return Watches(flag,scene,thing);
            }
        }

        // What he needs for it, out of the hands of the one who owns the campaign.
        void Lays(PlayerHealth who,string scene,string thing)
        {
            Bare();
            Outfit();
            State.TestLay("");
            EmptyPockets();
            Strip(Friend);
            foreach(var p in new[]{Bag,Friend.GetComponent<PlayerInventory>()}) if(p.Carried) p.ServerConsume(PlayerInventory.Arms);
            if(scene=="bolt") State.TestLevel(CampaignState.MachineId(Craft.Metal),0);
            if(scene=="bench") State.TestLevel(CampaignState.Power,0); // without current E takes it back
            if(scene=="mend") { State.TestLay(thing); return; }
            Need(thing+" for him",State.TestHand(who.GetComponent<PlayerController>(),thing));
        }

        IEnumerator Works_(string flag,string scene,string thing)
        {
            var home=State.Home.transform;
            Component target=scene switch {"ground" or "bust" => null,"cart" => Barrow_,"saw" => Device(State.Key(Kind.Sawmill,"saw")),_ => Anvil};
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            Vector3 aim;
            if(target)
            {
                Need(scene+": it can be reached",Reach(target,out var spot,3)>0,Why(target));
                Warp(spot.foot); aim=spot.aim;
            }
            else
            {
                var p=home.TransformPoint(1.5f,0,-6.5f);
                Warp(State.Ground(p,out var floor) ? floor : p); aim=Feet+home.forward*-1.6f+Vector3.up*.2f;
            }
            if(scene=="saw") Pick(thing);
            Look(aim);
            yield return Rest(1.2f);
            Look(aim);
            yield return Rest(.2f);
            Flag(flag+"at",Put(Feet)+" "+Put(aim));
            yield return Meet(flag+"looks",60);
            switch(scene)
            {
                case "ground": case "bust":
                    CampaignKeys.Strike(KeyCode.G);
                    yield return Rest(1.5f);
                    var item=Lying(thing,Feet,4);
                    Check(scene+": he has laid it down",item && !Bag.Carried);
                    if(item && Reach(item,out var by)>0) { Warp(by.foot); Look(by.aim); }
                    yield return Rest(.6f);
                    CampaignKeys.Strike(KeyCode.E);
                    yield return Rest(1.6f);
                    Check(scene+": he has it again",Bag.Carried);
                    break;
                case "cart": case "bench":
                    CampaignKeys.Strike(KeyCode.E);
                    yield return Rest(1.6f);
                    Check(scene+": it lies there",!Bag.Carried);
                    Look(aim);
                    yield return Rest(.3f);
                    CampaignKeys.Strike(scene=="cart" ? KeyCode.R : KeyCode.E);
                    yield return Rest(1.6f);
                    Check(scene+": he has it again",Bag.Carried);
                    break;
                case "bolt":
                    CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E);
                    yield return Rest(CampaignRules.WorkFor(thing)+1);
                    CampaignKeys.Hold(KeyCode.E,false);
                    Check("bolt: the machine is on the bench",State.Machine(Craft.Metal));
                    yield return Rest(1);
                    break;
                case "mend":
                    CampaignKeys.Strike(KeyCode.E);
                    yield return Push(2.5f,60);
                    yield return LetGo();
                    yield return Rest(.8f);
                    break;
                default:
                    CampaignKeys.Strike(KeyCode.E);
                    yield return Rest(3);
                    break;
            }
            CampaignKeys.Rest();
            Flag(flag+"over");
            yield return Meet(flag+"seen",60);
        }

        IEnumerator Watches(string flag,string scene,string thing)
        {
            Vector3 foot=default,aim=default;
            yield return Meet(flag+"at",90,t=>{ foot=Point(t); aim=Point(string.Join(" ",t.Split(' ').Skip(3))); });
            // Beside him, from where the thing and his hands are seen.
            var chest=foot+Vector3.up*1.2f;
            var middle=Vector3.Lerp(chest,aim,.5f);
            var ahead=Vector3.ProjectOnPlane(aim-foot,Vector3.up).normalized;
            bool stands=false;
            foreach(float far in new[]{2.4f,1.9f,3.1f,1.5f,4})
            {
                foreach(float turn in new[]{75f,-75f,50f,-50f,100f,-100f,130f,-130f,25f,-25f,160f})
                {
                    var p=foot+Quaternion.Euler(0,turn,0)*ahead*far;
                    if(!State.Ground(p+Vector3.up*.3f,out var floor) || Mathf.Abs(floor.y-foot.y)>.5f || !CampaignState.Clear(floor,.35f)) continue;
                    var eye=floor+Vector3.up*1.65f;
                    if(!Sees_(eye,chest) || !Sees_(eye,aim+Vector3.up*.3f)) continue;
                    Warp(floor); stands=true;
                    break;
                }
                if(stands) break;
            }
            if(!stands) { Note($"{scene}: no clear place beside him"); Warp(foot-ahead*1.6f); }
            CampaignKeys.On=true;
            CampaignKeys.Rest();
            for(int i=0;i<30;i++) { Look(middle); yield return null; }
            var mesh=Biggest(thing,out int parts);
            string over=Path.Combine(Shared,$"{Other}.{flag}over.flag"),gone=Path.Combine(Shared,$"{Other}.over.flag");
            var seen=new SortedDictionary<int,int>();
            int frames=0,last=-1; string story="";
            double begun=Real,shot=0,looked=0;
            // Without a window nobody is drawn before the picture is taken, and Unity would then lay the bare clip over the finished pose.
            foreach(var a in FindObjectsByType<Animator>(FindObjectsSortMode.None)) if(Flat(a.transform.position,foot)<4) a.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            Flag(flag+"looks");
            void Counts()
            {
                Look(middle);
                int n=Copies(mesh,foot,parts);
                frames++;
                seen[n]=seen.TryGetValue(n,out int had) ? had+1 : 1;
                if(n!=last && story.Length<400) story+=FormattableString.Invariant($" {Real-begun:0.00}s:{n}");
                if(n!=1 && n!=last && scene is not ("bolt" or "saw")) Note($"{flag} frame {frames}: "+Told(mesh,foot)+$"; he shows {(Friend.TryGetComponent<NetworkPlayerSetup>(out var his) ? (his.Shown ? his.Shown.name : "nothing")+", sets down "+his.SetDown : "-")}");
                last=n;
                if(!Blind && Real>shot) { shot=Real+.125; Photo_(FormattableString.Invariant($"{flag}{Real-begun:00.00}_{n}")); }
            }
            var end=gameObject.AddComponent<FrameEnd>();
            end.Does=Counts;
            while(Real<begun+40)
            {
                if(Real>looked) { looked=Real+.1; if(File.Exists(over) || File.Exists(gone)) break; }
                yield return null;
            }
            Destroy(end);
            end.Does=null;
            string all=$"{frames} frames; "+string.Join(", ",seen.Select(p=>$"{p.Key} drawn: {p.Value}"))+";"+story;
            Note($"{flag} {thing}: {all}");
            if(scene is not ("bolt" or "saw")) Check($"{scene}: whoever stands beside him sees one of it, never two and never none",frames>20 && seen.Keys.All(k=>k==1),all);
            Flag(flag+"seen");
        }

        // After everything that moves, hides and shows. WaitForEndOfFrame comes earlier than that in a game without a window.
        [DefaultExecutionOrder(5000)]
        sealed class FrameEnd : MonoBehaviour
        {
            internal Action Does;
            void LateUpdate() => Does?.Invoke();
        }

        bool Sees_(Vector3 from,Vector3 to)
        {
            var ray=to-from;
            foreach(var h in Physics.RaycastAll(from,ray.normalized,ray.magnitude-.25f,~0,QueryTriggerInteraction.Ignore))
                if(!Mine(h.collider) && !h.collider.GetComponentInParent<PlayerHealth>() && !h.collider.GetComponentInParent<LootItem>()) return false;
            return true;
        }

        // Counted by its biggest mesh, wherever the copy comes from: the thing itself, the one in somebody's arms, on the bench or on the cart.
        Mesh Biggest(string thing,out int parts)
        {
            parts=1;
            var look=State.Look(thing);
            var all=look ? look.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.sharedMesh && f.GetComponent<MeshRenderer>()).ToArray() : Array.Empty<MeshFilter>();
            Need(thing+" has a shape",all.Length>0);
            var mesh=all.OrderByDescending(f=>f.sharedMesh.vertexCount).First().sharedMesh;
            parts=all.Count(f=>f.sharedMesh==mesh);
            return mesh;
        }
        static string Told(Mesh mesh,Vector3 near) => string.Join(" | ",FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(f=>f.sharedMesh==mesh && Flat(f.transform.position,near)<7)
            .Select(f=>f.GetComponent<MeshRenderer>() is var r && r ? $"{f.transform.root.name}/{(f.transform.parent ? f.transform.parent.name : "")}/{f.name} active {f.gameObject.activeInHierarchy} on {r.enabled} {!r.forceRenderingOff}, {(f.GetComponentInParent<LootItem>() is var i && i ? "real, carried "+i.IsInInventory : "copy")}" : f.name));
        static int Copies(Mesh mesh,Vector3 near,int parts)
        {
            int n=0;
            foreach(var f in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if(f.sharedMesh==mesh && Flat(f.transform.position,near)<7 && f.TryGetComponent<MeshRenderer>(out var r) && r.enabled && !r.forceRenderingOff &&
                    r.shadowCastingMode!=UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) n++;
            return n/parts;
        }

        void Photo_(string name)
        {
            var small=RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var (target,old)=(Eye.targetTexture,RenderTexture.active);
            var copy=new Texture2D(640,360,TextureFormat.RGB24,false);
            Eye.targetTexture=small;
            Eye.Render();
            RenderTexture.active=small;
            copy.ReadPixels(new Rect(0,0,640,360),0,0,false);
            copy.Apply(false);
            File.WriteAllBytes(Path.Combine(Pictures,name+".jpg"),copy.EncodeToJPG(88));
            Eye.targetTexture=target;
            RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(small);
            Destroy(copy);
        }
    }
}
