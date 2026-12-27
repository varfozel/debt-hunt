using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DebtHunt.Art;
using UnityEngine;

namespace DebtHunt.World
{
    // The own arms: in no frame of any movement may the open end of a sleeve come into the picture, and no arm may stand on its head.
    internal sealed partial class CampaignAutotest
    {
        readonly Vector3[] cut=new Vector3[24];
        int posed,opened,turned,fetched;
        string motion="",worst="",head="";
        readonly Dictionary<string,int> openIn=new(),turnedIn=new(),wrongIn=new();
        LootItem followed;
        int counted,wrong;
        string counts="";

        void Sleeve(PrototypeHands hands)
        {
            var eye=Eye;
            if(!eye || !hands || motion.Length==0) return;
            posed++;
            Day.SetPaused(true);
            foreach(int side in new[]{-1,1})
            {
                if(!hands.Rests(side,out string kind,out bool known,out float off,out float along,out float turned)) continue;
                string key=(kind??"?")+(side<0 ? " left" : " right");
                // Straight ahead at least the fingers of both hands are in the picture, or the thing flies by itself.
                if(Mathf.Abs(Mathf.DeltaAngle(0,eye.transform.eulerAngles.x))<4)
                {
                    var had=fingers.TryGetValue(key,out var c) ? c : (0,0);
                    fingers[key]=(had.Item1+1,had.Item2+(hands.Shows(side) ? 0 : 1));
                }
                var was=palms.TryGetValue(key,out var w) ? w : (0,0f,0f,0f,0f,true);
                palms[key]=(was.Item1+1,Mathf.Max(was.Item2,off),Mathf.Min(was.Item3,off),Mathf.Max(was.Item4,along),Mathf.Max(was.Item5,turned),was.Item6 && known);
            }
            One(hands);
            float tall=Mathf.Tan(eye.fieldOfView*.5f*Mathf.Deg2Rad),wide=tall*16/9;
            bool In(Vector3 world,out Vector2 at)
            {
                var p=eye.transform.InverseTransformPoint(world);
                at=p.z>.001f ? new Vector2(p.x/p.z/wide,p.y/p.z/tall) : default;
                return p.z>eye.nearClipPlane && Mathf.Abs(at.x)<1 && Mathf.Abs(at.y)<1;
            }
            foreach(int side in new[]{-1,1})
            {
                if(!hands.Rim(side,cut,out var elbow,out var wrist)) continue;
                if(cut.Any(c=>In(c,out _)))
                {
                    opened++;
                    openIn[motion]=openIn.TryGetValue(motion,out int n) ? n+1 : 1;
                    if(worst.Length<1500) worst+=$"\n      open: {motion}, side {side}, view {eye.fieldOfView:0}, pitch {Mathf.DeltaAngle(0,eye.transform.eulerAngles.x):0}, {hands.Doing}";
                }
                // Something of the arm is seen above its own hand, or the forearm comes back towards the eye.
                Vector3 h=eye.transform.InverseTransformPoint(wrist),b=eye.transform.InverseTransformPoint(elbow),c=default;
                for(int i=0;i<cut.Length/2;i++) c+=eye.transform.InverseTransformPoint(cut[i])/(cut.Length/2);
                float High(Vector3 p) => p.y/Mathf.Max(p.z,.02f)/tall;
                bool wristIn=In(wrist,out _),elbowIn=In(elbow,out _),cutIn=In(eye.transform.TransformPoint(c),out _);
                if(elbowIn && High(b)>High(h)+.08f || cutIn && High(c)>High(h)+.08f || (wristIn || elbowIn) && h.z<b.z-.03f)
                {
                    turned++;
                    turnedIn[motion]=turnedIn.TryGetValue(motion,out int n) ? n+1 : 1;
                    if(head.Length<1500) head+=$"\n      head: {motion}, side {side}, view {eye.fieldOfView:0}, hand {h:0.00}, elbow {b:0.00}, {hands.Doing}";
                }
            }
        }

        // Thing and hand: frames, farthest off, deepest in, farthest along, most turned, measured at all.
        readonly SortedDictionary<string,(int,float,float,float,float,bool)> palms=new();
        // Frames he looks straight ahead, and those without a finger in the picture.
        readonly SortedDictionary<string,(int,int)> fingers=new();
        // While it goes from one place to the other there is one of it to be seen: in his hands, on the ground, on the bench or on the cart.
        void One(PrototypeHands hands)
        {
            if(Bag.Carried) followed=Bag.Carried;
            string thing=passes;
            if(thing.Length==0) return;
            if(followed && CampaignState.Clean(followed)!=thing) { strays++; return; } // he has picked up another one
            int own=hands.Draws ? 1 : 0,real=0,placed=State.Scenery.Drawn(thing);
            if(followed && CampaignState.Clean(followed)==thing && followed.gameObject.activeInHierarchy &&
                followed.GetComponentsInChildren<Renderer>().Any(r=>r.enabled && !r.forceRenderingOff)) real=1;
            counted++;
            if(own+real+placed==1) return;
            wrong++;
            wrongIn[motion]=wrongIn.TryGetValue(motion,out int n) ? n+1 : 1;
            if(counts.Length<1500) counts+=$"\n      {own} in the hands, {real} on the ground, {placed} on bench or cart: {motion}, {(followed ? $"it is {followed.name}, active {followed.gameObject.activeInHierarchy}, carried {followed.IsInInventory}, {Flat(followed.transform.position,Feet):0.0} m away, {followed.transform.position.y-Feet.y:0.0} m high, drawn {string.Join("/",followed.GetComponentsInChildren<Renderer>(true).Select(r=>$"{r.enabled}{!r.forceRenderingOff}").Distinct())}" : "it is gone")}, {hands.Doing}";
        }
        string passes="";
        int strays;

        IEnumerator Sleeves()
        {
            Outfit();
            State.TestLay("");
            State.TestLoad();
            EmptyPockets();
            float view=CampaignProfile.Fov;
            palms.Clear();
            fingers.Clear();
            posed=opened=turned=fetched=counted=wrong=0;
            wrongIn.Clear(); strays=0; counts=passes=""; followed=null;
            openIn.Clear(); turnedIn.Clear(); worst=head="";
            var home=State.Home.transform;
            Vector3 yard=home.TransformPoint(1.5f,0,-6.5f);
            if(Physics.Raycast(yard+Vector3.up*3,Vector3.down,out var ground,9,~0,QueryTriggerInteraction.Ignore)) yard=ground.point;
            var legs=Me;
            var heavy=State.TestPrefabs.Keys.Where(CampaignRules.Heavy).OrderBy(k=>k).ToArray();
            var small=State.TestPrefabs.Keys.Where(k=>!CampaignRules.Heavy(k)).OrderBy(k=>k).ToArray();
            CampaignKeys.On=true;
            PrototypeHands.Posed+=Sleeve;
            IEnumerator Glance(float down,float seconds)
            {
                float from=(float)pitchField.GetValue(Eye.GetComponent<PlayerCamera>());
                for(float t=0;t<seconds;t+=Time.deltaTime) { pitchField.SetValue(Eye.GetComponent<PlayerCamera>(),Mathf.Lerp(from,down,t/seconds)); yield return null; }
            }
            // Without a window the mouse is not his: the view is turned directly. Degrees in a second.
            IEnumerator Turns(float aside,float down,float seconds)
            {
                var eyes=Eye.GetComponent<PlayerCamera>();
                for(float t=0;t<seconds;t+=Time.deltaTime)
                {
                    legs.transform.Rotate(0,aside*Time.deltaTime,0);
                    pitchField.SetValue(eyes,Mathf.Clamp((float)pitchField.GetValue(eyes)-down*Time.deltaTime,-80,80));
                    yield return null;
                }
            }
            IEnumerator Looks() { yield return Glance(78,.35f); yield return Glance(-78,.5f); yield return Glance(5,.3f); }
            try
            {
                foreach(float fov in new[]{60f,80f,100f})
                {
                    CampaignProfile.Fov=fov;
                    Eye.fieldOfView=fov;
                    foreach(string prefab in heavy)
                    {
                        Warp(yard);
                        Look(yard+home.forward*-4+Vector3.up*.6f);
                        foreach(var item in LootItem.All.Where(i=>i && !i.IsInInventory && CampaignRules.Heavy(i.Prefab) && Flat(i.transform.position,yard)<12).ToArray()) item.OnSold();
                        motion="given "+prefab;
                        State.TestHand(Me,prefab);
                        yield return Wait(1);
                        motion="looks about with "+prefab;
                        yield return Looks();
                        motion="walks with "+prefab;
                        CampaignKeys.Stick=new Vector2(.4f,1);
                        yield return Turns(120,0,.7f);
                        yield return Turns(-270,60,.3f);
                        CampaignKeys.Stick=default;
                        motion="crouches with "+prefab;
                        CampaignKeys.Hold(KeyCode.C); yield return Wait(.4f); CampaignKeys.Hold(KeyCode.C,false); yield return Wait(.3f);
                        if(prefab==heavy[0]) { motion="is bitten with "+prefab; Body.TakeDamage(1); yield return Wait(.6f); Body.RestoreHearts(Body.MaxHearts); if(!Bag.Carried) { State.TestHand(Me,prefab); yield return Wait(.9f); } }
                        passes=prefab;
                        foreach(float down in new[]{5f,45f,-30f})
                        {
                            motion=$"sets down {prefab} looking {down:0}";
                            yield return Glance(down,.1f);
                            var it=Bag.Carried;
                            CampaignKeys.Strike(KeyCode.G);
                            yield return Wait(.8f);
                            if(!it || it.IsInInventory) { if(!Bag.Carried) State.TestHand(Me,prefab); yield return Wait(.8f); continue; }
                            motion="lifts "+prefab;
                            for(int i=0;i<3 && it && !Bag.Carried;i++)
                            {
                                if(Reach(it,out var spot)>0) { Warp(spot.foot); Look(spot.aim); }
                                yield return Rest(.15f);
                                CampaignKeys.Strike(KeyCode.E);
                                yield return Wait(.9f);
                            }
                        }
                        // From further away, a little aside, and with the view already turning elsewhere.
                        foreach(var (away,aside,turn) in new[]{(1.3f,.5f,0f),(1.9f,-.4f,0f),(2.4f,0f,0f),(1.9f,.3f,7f),(2.3f,-.3f,-7f)})
                        {
                            if(!Bag.Carried) { State.TestHand(Me,prefab); yield return Wait(.8f); }
                            Warp(yard);
                            Look(yard+home.forward*-4+Vector3.up*.6f);
                            motion=$"sets down {prefab} and turns";
                            var it=Bag.Carried;
                            CampaignKeys.Strike(KeyCode.G);
                            yield return Turns(turn*30,0,.4f);
                            yield return Wait(.5f);
                            if(!it || it.IsInInventory) continue;
                            var there=it.transform.position+home.forward*away+home.right*aside;
                            if(Physics.Raycast(there+Vector3.up*2,Vector3.down,out var under,5,~0,QueryTriggerInteraction.Ignore)) there=under.point;
                            Warp(there);
                            Look(it.transform.position+Vector3.up*.25f);
                            yield return Rest(.15f);
                            motion=$"lifts {prefab} from {away:0.0} m";
                            CampaignKeys.Strike(KeyCode.E);
                            yield return Frames(2);
                            yield return Turns(turn*30,turn*12,.4f);
                            yield return Wait(.6f);
                            if(Bag.Carried) fetched++;
                        }
                        if(!Bag.Carried) State.TestHand(Me,prefab);
                        yield return Wait(.9f);
                        if(Reach(Barrow_,out var by)>0)
                        {
                            Warp(by.foot); Look(by.aim);
                            yield return Rest(.15f);
                            motion="onto the cart "+prefab;
                            CampaignKeys.Strike(KeyCode.E);
                            yield return Wait(.9f);
                            motion="off the cart "+prefab;
                            yield return Rest(.15f);
                            CampaignKeys.Strike(KeyCode.R);
                            yield return Wait(.9f);
                        }
                        if(!Bag.Carried) State.TestHand(Me,prefab);
                        motion="to the bench "+prefab;
                        if(CampaignRules.MachineFor(prefab)!=CampaignRules.Craft.None) State.TestLevel(CampaignState.MachineId(CampaignRules.MachineFor(prefab)),0);
                        yield return AtAnvil();
                        yield return Wait(.9f);
                        // A machine becomes part of the bench.
                        if(CampaignRules.MachineFor(prefab)!=CampaignRules.Craft.None) passes="";
                        motion="onto the bench "+prefab;
                        State.TestLevel(CampaignState.Power,0);
                        CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E);
                        yield return Wait(CampaignRules.MachineFor(prefab)!=CampaignRules.Craft.None ? CampaignRules.WorkFor(prefab)+1 : .9f);
                        CampaignKeys.Hold(KeyCode.E,false);
                        motion="off the bench "+prefab;
                        yield return Rest(.15f);
                        CampaignKeys.Strike(KeyCode.E);
                        yield return Wait(.9f);
                        passes="";
                        State.TestLevel(CampaignState.Power,1);
                        State.TestLay(""); State.TestLoad();
                        if(Bag.Carried) Bag.ServerConsume(PlayerInventory.Arms);
                        motion="empty after "+prefab;
                        yield return Wait(.5f);
                        Outfit();
                    }
                    Warp(yard);
                    Look(yard+home.forward*-4+Vector3.up*.6f);
                    foreach(bool light in new[]{false,true})
                    {
                        Lamp(light);
                        foreach(string prefab in small)
                        {
                            motion=(light ? "with the lamp and " : "holds ")+prefab;
                            State.TestHand(Me,prefab);
                            yield return Wait(.5f);
                            if(!light || fov==80) yield return Looks();
                            motion=(light ? "with the lamp uses " : "uses ")+prefab;
                            if(prefab is not ("Trap" or "Canister")) { CampaignKeys.Strike(KeyCode.Mouse0); yield return Wait(.8f); }
                            EmptyPockets();
                        }
                        motion=light ? "runs with the lamp" : "runs";
                        CampaignKeys.Stick=new Vector2(0,1); CampaignKeys.Hold(KeyCode.LeftShift);
                        yield return Wait(1.2f);
                        motion=light ? "jumps with the lamp" : "jumps";
                        CampaignKeys.Strike(KeyCode.Space);
                        yield return Wait(1);
                        CampaignKeys.Rest();
                        yield return Looks();
                        Warp(yard);
                    }
                    Lamp(false);
                    // Work of the hands, near and far, high and low, wherever he looks.
                    foreach(var kind in new[]{Labor.Crank,Labor.Tool,Labor.Mend,Labor.Door,Labor.Surge,Labor.Push,Labor.Steady})
                        foreach(float far in new[]{.7f,1.2f,1.8f})
                            foreach(float high in new[]{.4f,1.1f})
                            {
                                motion=$"{kind} at {far:0.0} m";
                                var at=Feet+Me.transform.forward*far+Vector3.up*high;
                                var pitch=new[]{0f,35f,65f,-35f};
                                for(float t=0;t<1.6f;t+=Time.deltaTime)
                                {
                                    if(t<1.2f) CampaignLabor.Show(kind,at,.5f);
                                    pitchField.SetValue(Eye.GetComponent<PlayerCamera>(),pitch[Mathf.Min(3,(int)(t/.3f))]);
                                    yield return null;
                                }
                            }
                }
            }
            finally
            {
                PrototypeHands.Posed-=Sleeve;
                motion=passes="";
                CampaignProfile.Fov=view;
                CampaignKeys.Rest();
            }
            State.TestLay(""); State.TestLoad();
            string Most(Dictionary<string,int> of) => string.Join(", ",of.OrderByDescending(p=>p.Value).Take(14).Select(p=>p.Key+" "+p.Value));
            Note($"{posed} frames with arms in {(heavy.Length+small.Length)} things, {fetched} lifts from further away");
            Check("no open end of a sleeve is ever in the picture",posed>3000 && opened==0,$"{opened} times in {posed} frames: {Most(openIn)}{worst}");
            foreach(var p in palms) Note(FormattableString.Invariant($"palm {p.Key,-22} off {p.Value.Item2*100:0.0} cm, in {-p.Value.Item3*100:0.0} cm, along {p.Value.Item4*100:0.0} cm, turned {p.Value.Item5:0} degrees, {p.Value.Item1} frames{(p.Value.Item6 ? "" : ", NOT MEASURED: it needs a row in CampaignGrips")}"));
            Check("every heavy thing lies in both palms",palms.Count==2*heavy.Length && palms.All(p=>p.Value.Item6 && p.Value.Item2<.02f && p.Value.Item3>-.01f && p.Value.Item4<.03f),
                $"{palms.Count} of {2*heavy.Length} hands, wrong: "+string.Join(", ",palms.Where(p=>!p.Value.Item6 || p.Value.Item2>=.02f || p.Value.Item3<=-.01f || p.Value.Item4>=.03f).Select(p=>p.Key)));
            Check("straight ahead he sees the fingers of both hands",fingers.Count==2*heavy.Length && fingers.All(f=>f.Value.Item2==0),
                $"{fingers.Count} of {2*heavy.Length} hands, {fingers.Sum(f=>f.Value.Item1)} frames, without: "+string.Join(", ",fingers.Where(f=>f.Value.Item2>0).Select(f=>$"{f.Key} {f.Value.Item2} of {f.Value.Item1}")));
            Check("one of it is seen, never two and never none",counted>1000 && wrong==0 && strays<counted/50,$"{wrong} times in {counted} frames, {strays} with another thing: {Most(wrongIn)}{counts}");
            Check("no arm stands on its head",turned==0,$"{turned} times: {Most(turnedIn)}{head}");
            Day.SetPaused(false);
            Lamp(false);
            EmptyPockets();
        }
    }
}
