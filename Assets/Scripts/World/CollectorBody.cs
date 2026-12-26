using System.Collections.Generic;
using UnityEngine;

namespace DebtHunt.World
{
    // The collector on his feet. CampaignScenery says where he is and which way he looks. Here he gets the boots that carry him: they
    // stay where they stand, and he turns, sets off and stops with steps. His hands and his face stay with the clips.
    [DefaultExecutionOrder(205)]
    internal sealed class CollectorBody : MonoBehaviour
    {
        static readonly int SpeedId=Animator.StringToHash("Speed");

        CampaignSteps steps;
        CampaignEyes sight;
        Animator animator;
        Transform hips,spine,chest,ribs,neck,head;
        Renderer[] skins;
        Camera eye;
        readonly List<CampaignBodies.Joint> joints=new();
        Vector3 place,hipsSource,hipsWritten;
        float yaw,looks,looksSpeed,turned,turnedSpeed;
        bool fresh=true;

        // He is still on his way round.
        internal bool Turns => steps!=null && Mathf.Abs(Mathf.DeltaAngle(steps.Facing,yaw))>12;
        internal float Looks => yaw;
        internal Vector3 Place => place;

        void Awake()
        {
            animator=GetComponentInChildren<Animator>();
            skins=GetComponentsInChildren<Renderer>(true);
            var bones=CampaignBodies.Bones(transform);
            Transform Take(string name)
            {
                var t=CampaignBodies.Bone(bones,name);
                if(t) joints.Add(new CampaignBodies.Joint(t));
                return t;
            }
            hips=Take("Hips"); spine=Take("Spine"); chest=Take("Chest"); ribs=Take("UpperChest"); neck=Take("Neck"); head=Take("Head");
            foreach(string side in new[]{"Left","Right"})
            {
                Take(side+"UpperLeg"); Take(side+"LowerLeg"); Take(side+"Foot"); Take(side+"Toes");
                Take("SkirtFront_"+side[0]); Take("SkirtBack_"+side[0]);
            }
            sight=new CampaignEyes(head,CampaignBodies.Bone(bones,"LeftEye"),CampaignBodies.Bone(bones,"RightEye"),
                transform.rotation,transform,CampaignSteps.Collector);
            if(!sight.Whole) sight=null;
            steps=new CampaignSteps(transform,Quaternion.identity,bones,animator,CampaignSteps.Collector,CampaignBodies.Floor);
            if(!steps.Whole) steps=null;
        }

        void OnEnable() => fresh=true;

        internal void Go(Vector3 at,Vector3 look)
        {
            place=at;
            if(look.x*look.x+look.z*look.z>1e-6f) yaw=Mathf.Atan2(look.x,look.z)*Mathf.Rad2Deg;
            if(steps==null) transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
        }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            if(dt<=0 || steps==null) return;
            if(!eye || !eye.isActiveAndEnabled) eye=Camera.main;
            bool seen=CampaignBodies.Watched;
            foreach(var r in skins) if(r && r.isVisible) { seen=true; break; }
            steps.Near=seen && eye && (eye.transform.position-place).sqrMagnitude<45*45;
            steps.Follow(place,place.y,yaw,true,false,false,false,dt,fresh);
            transform.SetPositionAndRotation(steps.At,Quaternion.Euler(0,steps.Facing,0));
            animator.SetFloat(SpeedId,steps.Speed);
            animator.speed=steps.Beat;
            if(fresh || !seen) turned=looks=yaw;
            fresh=false;
            if(!seen) return;

            for(int i=0;i<joints.Count;i++) joints[i].Fresh();
            if(hips.localPosition.Equals(hipsWritten)) hips.localPosition=hipsSource;
            else hipsSource=hips.localPosition;
            steps.Pose(transform.position,dt);
            steps.Cloth(1,dt);
            // The head first, then the shoulders, then the hips, then the boots.
            looks=Mathf.SmoothDampAngle(looks,yaw,ref looksSpeed,.13f,420,dt);
            turned=Mathf.SmoothDampAngle(turned,looks,ref turnedSpeed,.16f,400,dt);
            float back=Mathf.Clamp(Mathf.DeltaAngle(steps.Facing,turned),-50,50);
            float nape=Mathf.Clamp(Mathf.DeltaAngle(steps.Facing,looks)-back,-60,60);
            Bend(spine,back*.3f);
            Bend(chest,back*.35f);
            Bend(ribs,back*.35f);
            Bend(neck,nape*.45f);
            Bend(head,nape*.55f);
            if(spine) spine.rotation=Quaternion.AngleAxis(-.9f*steps.Roll,Quaternion.Euler(0,steps.Facing,0)*Vector3.forward)*spine.rotation;
            // Whatever his head does, his eyes stay on whoever is there.
            if(sight!=null && steps.Near)
            {
                var to=eye.transform.position-sight.Middle;
                bool holds=to.sqrMagnitude<14*14 && Vector3.Angle(sight.Ahead,to)<45;
                if(to.sqrMagnitude<16*16) sight.Look(holds ? eye.transform.position : (Vector3?)null,0,dt);
            }
            for(int i=0;i<joints.Count;i++) joints[i].Done();
            hipsWritten=hips.localPosition;
        }

        static void Bend(Transform b,float turn)
        {
            if(b) b.rotation=Quaternion.AngleAxis(turn,Vector3.up)*b.rotation;
        }
    }
}
