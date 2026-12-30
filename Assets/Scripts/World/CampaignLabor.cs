using UnityEngine;

namespace DebtHunt.World
{
    // Work somebody does with both hands and that takes a while.
    internal enum Labor : byte
    {
        None,
        Crank,  // the left hand on the piece, the right one turns a crank: the drill press
        Tool,   // the left hand on the piece, a small tool in the right one: soldering, clockwork
        Mend,   // something that is torn, low or high: a gate, a line, a door; also searching and digging
        Door,   // the shoulder against it
        Surge,  // pulls the starter of the generator again and again
        Push,   // both palms on the back of the cart
        Steady  // both palms on the piece, a friend works on it
    }

    // What the hands of the player on this machine are doing. The bench, the work of the siege, the door and the cart are known here (Sense).
    // Other work calls Show every frame while it goes on, that is all: NetworkPlayerSetup tells the others, CampaignBodies and
    // PrototypeHands draw it. It ends by itself when nobody calls any more.
    internal static class CampaignLabor
    {
        static Labor kind;
        static Vector3 at,hand;
        static float strain;
        static int frame=-9;

        // where: the middle of the piece, the spot on the door, the grip of the starter. tension: 0 calm, 1 about to crack.
        // tool: where the right hand works, when the thing has a handle of its own there.
        internal static void Show(Labor what,Vector3 where,float tension=0,Vector3 tool=default)
        {
            kind=what;
            at=where;
            hand=tool;
            strain=Mathf.Clamp01(tension);
            frame=Time.frameCount;
        }

        internal static Labor Now { get { Sense(); return Time.frameCount<=frame+1 ? kind : Labor.None; } }
        internal static Vector3 At => at;
        internal static Vector3 Hand => hand;
        internal static float Strain => strain;

        static int sensed=-9;
        static void Sense()
        {
            if(sensed==Time.frameCount) return;
            sensed=Time.frameCount;
            var state=CampaignState.Active;
            if(!state) return;
            if(CampaignToil.On)
            {
                var middle=CampaignToil.At;
                if(!CampaignToil.Bench) Show(CampaignToil.Surges ? Labor.Surge : Labor.Mend,middle);
                // The piece stands on the bench, his hands are on it even while he waits. Only then they are still.
                else
                {
                    var job=CampaignToil.Job;
                    bool cranks=job!=null && job.step.chore is CampaignRules.Chore.Bolts or CampaignRules.Chore.Pull or CampaignRules.Chore.Dial;
                    Show(CampaignToil.Steadies ? Labor.Steady : cranks ? Labor.Crank : Labor.Tool,middle+Vector3.up*.2f,CampaignToil.Pushes ? .35f : 0,
                        job!=null ? CampaignToil.Stage.Board.TransformPoint(job.pointer) : default);
                }
            }
            else if(state.Shoulders(out var spot)) Show(Labor.Door,spot,.5f);
            else if(state.Tailboard(kind==Labor.Push && frame>=Time.frameCount-2,out spot)) Show(Labor.Push,spot);
        }

        // --- where the hands go ---------------------------------------------------------------------------

        // One hand: the middle of the closed fingers, where the thumb side points, where the fingers go on from the forearm.
        internal struct Palm
        {
            internal Vector3 at,thumb,fingers;
            internal float curl;
            internal Quaternion Fist => Quaternion.LookRotation(thumb,-fingers);
            // A flat hand that lies on something. into: from the palm into the thing.
            internal static Palm Flat(Vector3 on,Vector3 into,Vector3 fingers,int side,float curl=.12f)
            {
                into.Normalize();
                fingers=Vector3.ProjectOnPlane(fingers,into).normalized;
                return new Palm {at=on+into*.012f,thumb=side*Vector3.Cross(into,fingers),fingers=fingers,curl=curl};
            }
        }

        // How fast the work goes round: full turns a second.
        internal static float Pace(Labor what,float strain) => what switch {
            Labor.Crank or Labor.Tool when strain<.01f => 0, Labor.Crank => 1.05f+.65f*strain, Labor.Tool => .8f+.5f*strain, Labor.Mend => 1.1f, Labor.Surge => .95f, _ => 0 };

        // How far the back bends for it, degrees: low work, low back.
        internal static float Stoop(Labor what,float high) => what switch {
            Labor.Push => 24, Labor.Door => 8, Labor.Mend => Mathf.Clamp((1.22f-high)*50,4,34), _ => Mathf.Clamp((1.22f-high)*62,4,58) };

        // And how far the hips go down: he kneels to low work, his head stays before the thing and not in it.
        internal static float Sink(Labor what,float high) => what==Labor.Mend ? Mathf.Clamp((.98f-high)*.8f,0,.46f) : 0;

        // feet: where he stands. chest: the middle between his shoulders. phase: turns so far.
        internal static void Hands(Labor what,Vector3 at,Vector3 tool,Vector3 feet,Vector3 chest,float phase,float strain,bool eye,
            out Palm left,out Palm right)
        {
            var ahead=Vector3.ProjectOnPlane(at-feet,Vector3.up);
            float far=ahead.magnitude;
            ahead=far>.05f ? ahead/far : Vector3.forward;
            Vector3 up=Vector3.up,aside=Vector3.Cross(up,ahead);
            float turn=phase*2*Mathf.PI;
            // Near the crack the piece shivers under his hand.
            float wild=Mathf.Clamp01((strain-.6f)/.4f);
            wild*=wild*.007f;
            var shiver=new Vector3(Mathf.PerlinNoise(Time.time*31,.3f)-.5f,Mathf.PerlinNoise(.7f,Time.time*34)-.5f,
                Mathf.PerlinNoise(Time.time*29,.9f)-.5f)*(2*wild);
            // What stands further back than he can reach he works on from the side that is his.
            var near=at-ahead*Mathf.Max(0,far-(what==Labor.Door || what==Labor.Push ? .72f : .6f));
            // The own eye sees whether the hands are on the piece or in the air before it. at: its middle.
            // Low at its front corners: there they leave the ring in the middle of the picture free, and little arm is seen below them.
            float wide=0;
            if(eye && what is (Labor.Crank or Labor.Tool or Labor.Steady))
            {
                near=at-ahead*Mathf.Max(.22f,far-1.3f)-up*.19f;
                wide=.07f;
            }
            // Before his own eye low work comes up a little, or whoever looks straight ahead would see nothing of it.
            float least=chest.y-.29f;
            if(eye && what is (Labor.Mend or Labor.Surge))
            {
                near.y=Mathf.Max(near.y,least);
                if(tool!=Vector3.zero) tool.y=Mathf.Max(tool.y,least);
            }
            switch(what)
            {
                case Labor.Crank:
                {
                    var hub=tool!=Vector3.zero ? tool : near+aside*(.2f+wide*.5f)+up*.08f;
                    left=Palm.Flat(near-aside*(.15f+wide)+up*.05f+shiver,aside*.7f-up*.6f+ahead*.2f,ahead*.8f+aside*.35f-up*.25f,-1,.3f);
                    right=new Palm {at=hub+(ahead*Mathf.Cos(turn)+up*Mathf.Sin(turn))*Crank+shiver*.6f,thumb=-aside,fingers=ahead*.85f-up*.3f,curl=.86f};
                    break;
                }
                case Labor.Tool:
                {
                    // The tip stays on its spot, the fist rocks round it.
                    var way=(ahead*.45f-up*.62f-aside*.5f+(aside*Mathf.Cos(turn)+ahead*Mathf.Sin(turn))*.09f).normalized;
                    var tip=(tool!=Vector3.zero ? tool : near+aside*(.03f+wide*1.3f)+up*.09f)+shiver;
                    left=Palm.Flat(near-aside*(.15f+wide)+up*.05f+shiver,aside*.7f-up*.6f+ahead*.2f,ahead*.8f+aside*.35f-up*.25f,-1,.3f);
                    right=new Palm {at=tip-way*(Blade-.012f*Mathf.Abs(Mathf.Sin(turn))),thumb=way,fingers=ahead*.6f-aside*.55f+up*.35f,curl=.84f};
                    break;
                }
                case Labor.Mend:
                {
                    // He pulls it together with the left hand and works on it with the right one, to and fro.
                    float beat=Mathf.Sin(turn);
                    left=new Palm {at=near-aside*.13f-ahead*.02f,thumb=(up*.8f+aside*.4f).normalized,fingers=ahead*.8f+aside*.4f,curl=.72f};
                    right=new Palm {at=near+aside*(.1f+.035f*beat)+up*.05f*Mathf.Cos(turn*.5f)-ahead*(.03f-.02f*beat),
                        thumb=(up*.75f-aside*.5f).normalized,fingers=ahead*.85f-aside*.3f,curl=.8f};
                    break;
                }
                case Labor.Surge:
                {
                    // A long quick pull from the machine to the hip, slowly back.
                    float pull=Pull(phase);
                    var grip=tool!=Vector3.zero ? tool : near;
                    var home=feet+up*Mathf.Max(.95f,grip.y-feet.y+.12f)+ahead*.12f+aside*.27f;
                    right=new Palm {at=Vector3.Lerp(grip-ahead*.05f,home,pull*.85f),thumb=(up*.35f-aside*.94f).normalized,fingers=ahead*.9f-up*.3f,curl=.92f};
                    left=Palm.Flat(near-aside*.3f+up*.1f,ahead*.35f-up*.9f,ahead*.8f+aside*.3f,-1,.2f);
                    break;
                }
                case Labor.Steady:
                    left=Palm.Flat(near-aside*(.2f+wide*.5f)+up*.02f+shiver,aside*.95f-up*.3f,ahead*.95f-up*.1f+aside*.1f,-1,.15f);
                    right=Palm.Flat(near+aside*(.2f+wide*.5f)+up*.02f+shiver,aside*-.95f-up*.3f,ahead*.95f-up*.1f-aside*.1f,1,.15f);
                    break;
                case Labor.Push:
                {
                    float give=.012f*Mathf.Sin(Time.time*7);
                    left=Palm.Flat(near-aside*.24f+up*give,ahead,up*.85f+aside*.25f,-1,.18f);
                    right=Palm.Flat(near+aside*.24f-up*give,ahead,up*.85f-aside*.25f,1,.18f);
                    break;
                }
                default:
                {
                    var tremble=shiver+up*(.004f*Mathf.Sin(Time.time*19)*strain);
                    float high=chest.y-near.y;
                    if(eye)
                    {
                        left=Palm.Flat(near+up*high-aside*.21f-up*.1f+tremble,ahead,up*.9f+aside*.22f,-1);
                        right=Palm.Flat(near+up*high+aside*.21f-up*.16f+tremble,ahead,up*.9f-aside*.22f,1);
                        break;
                    }
                    // The right shoulder is on the wood, both hands are beside it on the side he looks to.
                    left=Palm.Flat(near+up*high-aside*.42f-up*.02f+tremble,ahead,up*.7f+aside*.6f,-1);
                    right=Palm.Flat(near+up*high-aside*.17f-up*.2f+tremble,ahead,up*.8f-aside*.5f,1);
                    break;
                }
            }
        }

        internal const float Crank=.085f; // from its axle to the grip
        internal const float Blade=.17f;  // from the fist to the tip of the tool
        internal static float Pull(float phase)
        {
            float u=Mathf.Repeat(phase,1);
            return u<.3f ? Mathf.SmoothStep(0,1,u/.3f) : 1-Mathf.SmoothStep(0,1,(u-.36f)/.6f);
        }

        // --- what he holds while he works -------------------------------------------------------------------

        // A crank, a screwdriver, the cord of the starter: only drawn, and only as long as he works with it. It hangs under the hands, so in
        // front of the eye it is as small as they are.
        internal sealed class Prop
        {
            readonly Transform root,grip,shaft,arm;
            Labor shown;
            internal Prop(Transform parent,int layer)
            {
                root=new GameObject("Tool").transform;
                root.SetParent(parent,false);
                root.gameObject.layer=layer;
                grip=Rod("Grip");
                shaft=Rod("Shaft");
                arm=Rod("Arm");
                root.gameObject.SetActive(false);
            }

            Transform Rod(string name)
            {
                var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.Destroy(go.GetComponent<Collider>());
                go.name=name;
                go.layer=root.gameObject.layer;
                go.transform.SetParent(root,false);
                var r=go.GetComponent<MeshRenderer>();
                if(CampaignKit.Active.metal) r.sharedMaterial=CampaignKit.Active.metal;
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                return go.transform;
            }

            static void Lay(Transform rod,Vector3 a,Vector3 b,float radius)
            {
                var way=b-a;
                rod.localPosition=(a+b)*.5f;
                rod.localRotation=Quaternion.FromToRotation(Vector3.up,way);
                rod.localScale=new Vector3(radius*2,way.magnitude*.5f,radius*2);
            }

            // Everything in the space of the parent. at: the fist, thumb: where its thumb points, hub: axle of the crank or mouth of the cord.
            internal void Draw(Labor what,Vector3 at,Vector3 thumb,Vector3 hub,bool on)
            {
                on&=what is Labor.Crank or Labor.Tool or Labor.Surge;
                if(root.gameObject.activeSelf!=on) root.gameObject.SetActive(on);
                if(!on) return;
                if(shown!=what)
                {
                    shown=what;
                    arm.gameObject.SetActive(what!=Labor.Tool);
                }
                thumb.Normalize();
                if(what==Labor.Tool)
                {
                    Lay(grip,at-thumb*.055f,at+thumb*.05f,.0125f);
                    Lay(shaft,at+thumb*.05f,at+thumb*Blade,.0035f);
                    return;
                }
                Lay(grip,at-thumb*.055f,at+thumb*.055f,.0125f);
                if(what==Labor.Crank)
                {
                    // The arm of the crank runs beside the fist, on the side of the thumb, and so does the axle into the machine.
                    var beside=thumb*.06f;
                    Lay(arm,at+beside,hub+beside,.007f);
                    Lay(shaft,hub+beside,hub+thumb*.12f,.009f);
                }
                else
                {
                    Lay(arm,at,hub,.0028f);
                    Lay(shaft,at-thumb*.02f,at+thumb*.02f,.014f);
                }
            }
        }
    }
}
