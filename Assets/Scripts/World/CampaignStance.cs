using UnityEngine;

namespace DebtHunt.World
{
    // Whoever begins to work is led to the place where the work is done, and his view with him: from there the hands look right, wherever he
    // stood when he pressed the key. He may still look around. Only on the machine of the one who works; the others see where he stands.
    internal static class CampaignStance
    {
        internal const float Most=.7f;             // meters he is led at most
        internal const float Wide=35,High=20;      // degrees he may look away from it, sideways, up and down
        const float Lead=.25f,Loose=.5f;           // seconds until he stands there; seconds after the key has come up until he is free

        internal static bool On { get; private set; }
        internal static bool Taken { get; private set; }    // for the work that goes on now, also when he is free again
        internal static Vector3 Goal { get; private set; }

        static Vector3 asked,before;
        static float yaw,pitch,way,kept=-9,freed=-9;
        static bool turns,refused,alarm;
        static int hearts;

        // The work is over, or another one begins.
        internal static void Forget()
        {
            if(On) Stay();
            On=Taken=refused=false;
        }

        // The place shows his arms well, but the middle of the picture may lie on the book or on the wall behind the piece. As long as he
        // has neither walked nor turned since he worked, E goes on with it.
        static bool still;
        static PlayerController who;
        static Vector3 stood;
        static Quaternion looked;
        static void Stay()
        {
            still=who && who.Eyes;
            if(!still) return;
            stood=who.transform.position;
            looked=Quaternion.Euler(who.Eyes.Pitch,who.transform.eulerAngles.y,0);
        }
        internal static bool Still()
        {
            if(!still || On || !who || !who.Eyes) return false;
            return still=(who.transform.position-stood).sqrMagnitude<.03f &&
                Quaternion.Angle(looked,Quaternion.Euler(who.Eyes.Pitch,who.transform.eulerAngles.y,0))<3;
        }

        // Every frame while he works with the key down. foot: where one stands for it, aim: what he looks at.
        internal static void Ask(PlayerController legs,Vector3 foot,Vector3 aim,float steepest=32)
        {
            if(refused || !legs) return;
            kept=Time.time;
            var at=legs.transform.position;
            bool moved=(foot-asked).sqrMagnitude>.01f;
            if(On && !moved || !On && (legs.Steers || !legs.Stands)) return;
            var eyes=legs.Eyes;
            if(!eyes) return;
            asked=foot;
            Goal=at+Vector3.ClampMagnitude(Vector3.ProjectOnPlane(foot-at,Vector3.up),Most);
            var flat=Vector3.ProjectOnPlane(aim-Goal,Vector3.up);
            if(flat.sqrMagnitude<.01f) flat=legs.transform.forward;
            yaw=Quaternion.LookRotation(flat).eulerAngles.y;
            pitch=Mathf.Clamp(Mathf.Atan2(eyes.transform.position.y-aim.y,flat.magnitude)*Mathf.Rad2Deg,-10,steepest);
            // Whoever only let go for a moment keeps the view he has chosen, as long as he has not walked and sees his work.
            turns=!Taken || !On && (Time.time>freed+3 || (at-before).sqrMagnitude>.02f) || Mathf.Abs(Aside(legs))>Wide || Mathf.Abs(Down(eyes))>High;
            who=legs;
            if(!On) alarm=Alarm;
            On=Taken=true;
            way=0;
            before=at;
            hearts=PlayerHealth.LocalPlayer ? PlayerHealth.LocalPlayer.CurrentHearts : 0;
        }
        // The key is up. The next time it goes down counts again.
        internal static void Release() => refused=false;

        static float Aside(PlayerController legs) => Mathf.DeltaAngle(yaw,legs.transform.eulerAngles.y);
        static float Down(PlayerCamera eyes) => eyes.Pitch-pitch;
        static bool Alarm => CampaignState.Active && CampaignState.Active.DoorUnderAttack;

        static void Free(bool until)
        {
            Stay();
            On=false;
            refused=until;
            freed=Time.time;
        }

        // Every frame, after the mouse and before the steps. Nothing turns back when he becomes free: only the bounds are gone.
        internal static void Step(PlayerController legs,CharacterController hull,float dt)
        {
            if(!On) return;
            var me=PlayerHealth.LocalPlayer;
            var eyes=legs.Eyes;
            var at=legs.transform.position;
            bool hit=me && me.CurrentHearts<hearts,wolf=Alarm && !alarm;
            alarm=Alarm;
            // Somebody has put him elsewhere.
            bool gone=(at-before).sqrMagnitude>.5f;
            if(!me || !eyes || hit || wolf || gone || legs.Steers || legs.Held || CampaignMenu.Open) { Free(true); return; }
            if(Time.time>kept+Loose) { Free(false); return; }
            var rest=Vector3.ProjectOnPlane(Goal-at,Vector3.up);
            if(way<1)
            {
                float open=1-Mathf.SmoothStep(0,1,way);
                way=Mathf.Min(1,way+dt/Lead);
                float left=open>.0001f ? (1-Mathf.SmoothStep(0,1,way))/open : 0;
                rest*=1-left;
                if(turns)
                {
                    legs.transform.Rotate(0,Aside(legs)*(left-1),0);
                    eyes.Pitch=pitch+Down(eyes)*left;
                }
            }
            else
            {
                // A friend stood in the way and makes room only now.
                rest=Vector3.ClampMagnitude(rest,.8f*dt);
                if(!alarm)
                {
                    float aside=Aside(legs),down=Down(eyes);
                    if(Mathf.Abs(aside)>Wide) legs.transform.Rotate(0,Mathf.Clamp(aside,-Wide,Wide)-aside,0);
                    if(Mathf.Abs(down)>High) eyes.Pitch=pitch+Mathf.Clamp(down,-High,High);
                }
            }
            // Walls and friends stop him as they do when he walks.
            if(rest.sqrMagnitude>1e-8f && hull.enabled) hull.Move(rest+Vector3.down*.02f); // and he keeps the ground under his feet
            before=legs.transform.position;
        }

        // The view for which the arms are drawn. They stay at the work while he looks around, and only when he turns far away they come along.
        internal static Quaternion Frame(Transform eye)
        {
            var now=eye.eulerAngles;
            float aside=Mathf.Clamp(Mathf.DeltaAngle(yaw,now.y),-Wide-6,Wide+6),down=Mathf.Clamp(Mathf.DeltaAngle(pitch,now.x),-High-4,High+4);
            return Quaternion.Euler(now.x-down,now.y-aside,0);
        }
    }
}
