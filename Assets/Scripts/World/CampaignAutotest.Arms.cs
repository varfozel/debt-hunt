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
        readonly Dictionary<string,int> openIn=new(),turnedIn=new();

        void Sleeve(PrototypeHands hands)
        {
            var eye=Eye;
            if(!eye || !hands || motion.Length==0) return;
            posed++;
            Day.SetPaused(true);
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

        IEnumerator Sleeves()
        {
            Outfit();
            State.TestLay("");
            State.TestLoad();
            EmptyPockets();
            float view=CampaignProfile.Fov;
            posed=opened=turned=fetched=0;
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
                        motion="given "+prefab;
                        State.TestHand(Me,prefab);
                        yield return Wait(1);
                        motion="looks about with "+prefab;
                        yield return Looks();
                        motion="walks with "+prefab;
                        CampaignKeys.Stick=new Vector2(.4f,1); CampaignKeys.Mouse=new Vector2(4,0);
                        yield return Wait(.7f);
                        CampaignKeys.Mouse=new Vector2(-9,2);
                        yield return Wait(.3f);
                        CampaignKeys.Stick=default; CampaignKeys.Mouse=default;
                        motion="crouches with "+prefab;
                        CampaignKeys.Hold(KeyCode.C); yield return Wait(.4f); CampaignKeys.Hold(KeyCode.C,false); yield return Wait(.3f);
                        if(prefab==heavy[0]) { motion="is bitten with "+prefab; Body.TakeDamage(1); yield return Wait(.6f); Body.RestoreHearts(Body.MaxHearts); }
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
                            CampaignKeys.Mouse=new Vector2(turn,0);
                            yield return Wait(.4f);
                            CampaignKeys.Mouse=default;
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
                            CampaignKeys.Mouse=new Vector2(turn,turn*.4f);
                            yield return Wait(.4f);
                            CampaignKeys.Mouse=default;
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
                        motion="onto the bench "+prefab;
                        State.TestLevel(CampaignState.Power,0);
                        CampaignKeys.Strike(KeyCode.E); CampaignKeys.Hold(KeyCode.E);
                        yield return Wait(CampaignRules.MachineFor(prefab)!=CampaignRules.Craft.None ? CampaignRules.WorkFor(prefab)+1 : .9f);
                        CampaignKeys.Hold(KeyCode.E,false);
                        motion="off the bench "+prefab;
                        yield return Rest(.15f);
                        CampaignKeys.Strike(KeyCode.E);
                        yield return Wait(.9f);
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
                motion="";
                CampaignProfile.Fov=view;
                CampaignKeys.Rest();
            }
            State.TestLay(""); State.TestLoad();
            string Most(Dictionary<string,int> of) => string.Join(", ",of.OrderByDescending(p=>p.Value).Take(14).Select(p=>p.Key+" "+p.Value));
            Note($"{posed} frames with arms in {(heavy.Length+small.Length)} things, {fetched} lifts from further away");
            Check("no open end of a sleeve is ever in the picture",posed>3000 && opened==0,$"{opened} times in {posed} frames: {Most(openIn)}{worst}");
            Check("no arm stands on its head",turned==0,$"{turned} times: {Most(turnedIn)}{head}");
            Day.SetPaused(false);
            Lamp(false);
            EmptyPockets();
        }
    }
}
