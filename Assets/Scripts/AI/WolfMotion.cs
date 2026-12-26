using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What no clip can know: the ground under his soles, the curve he runs, the weight that wants to go on when he stops.
/// It needs nothing but the place of his body from frame to frame and the state everybody knows. So a guest sees the same animal as the host.
/// WerewolfAI calls Before() ahead of the Animator and After() when the Animator has written the bones.
/// </summary>
internal sealed class WolfMotion
{
    internal static bool Everywhere;                       // Tests film him with cameras of their own.
    internal static bool Stepwise;                         // ... and look at him as a guest does.
    internal static int Rays;                              // Rays of the last frame, for the tests.
    private static int early;                              // ... of them those for the body, ahead of the Animator

    private const float Sight = 60f, Blend = 0.15f, Up = 0.6f, Down = 0.9f, Astray = 0.8f, Missed = 1.5f;

    private sealed class Limb
    {
        internal Transform upper, lower, hock, end;        // An arm has no hock.
        internal float first, second, third, middle, flesh;
        internal int pads;
        internal readonly Transform[] bone = new Transform[4];
        internal readonly Vector3[] local = new Vector3[4], now = new Vector3[4], was = new Vector3[4];
        internal readonly float[] load = new float[4], loadWas = new float[4], height = new float[4];
        internal bool known;
        internal float held, heldWas, heading, headingWas;  // held: 0 in the air, 1 it carries
        internal Vector3 drift, slide;                      // drift: where it really stands, seen from where the clip has it. slide: how fast the clip drags it over the ground
        internal float twist, swivel;
        internal Vector3 flies;                             // m/s over the ground, in the air
        internal Vector3 centre, rawCentre, toe, back;      // raw: as the clip has it
        internal float centreHeight, clear;                 // clear: of its lowest point
        internal float step = -1f, takes;                   // a step of its own, when the clip and the ground have come too far apart
        internal Vector3 from, to;
        internal float fromTwist, toTwist, lift, high, hop; // hop: the ground pulls it along faster than it can stand there, so it comes off it
        internal float floor;
        internal Vector3 normal = Vector3.up;
        internal bool floorKnown;
        internal float stood, stance = 0.17f;               // s: how long it has carried now, and the last time
        internal Vector3 rawEnd, goal;
        internal Quaternion rawTurn, turn;
        internal float weight;                              // an arm follows the body until its hand comes near the ground
        internal float raised;                              // ... and is lifted when it would go into it
        internal bool printed, own;                         // a creeping hand: it stands somewhere; it takes a step that the clip knows nothing of
        internal Vector3 print, printFrom, printNormal;     // where
        internal float printYaw, printYawFrom, goes = -1f, under; // goes: 0..1 on its way to the next place. under: how far ahead its shoulder is
        internal float Over => drift.magnitude / 0.17f + Mathf.Abs(twist) / 30f;
    }

    private struct Spring
    {
        internal float at, speed;
        internal void Go(float to, float beats, float damping, float dt)
        {
            float w = beats * 2f * Mathf.PI;
            int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 12);
            for (dt /= n; n > 0; n--)
            {
                speed += (w * w * (to - at) - 2f * damping * w * speed) * dt;
                at += speed * dt;
            }
        }
    }

    private readonly Transform root, model;
    private readonly Animator animator;
    private readonly Limb[] legs = { new Limb(), new Limb() }, arms = { new Limb(), new Limb() };
    private readonly Transform[] spine = new Transform[3], neck = new Transform[3], tail = new Transform[6];
    private readonly Transform pelvis, flanks;
    private readonly bool ready;
    private readonly Renderer[] hair;
    private readonly Transform[] joints, fingers;           // all but the face
    private readonly Quaternion[] pose, fingerPose, fingerStand, limbPose;
    private readonly int[] fingerSide;
    private readonly Transform[] limbJoints;
    private Vector3 hipsAt;
    private bool poseKnown;
    private float fell; // seconds since he died
    private const float Falls = 0.32f;
    private readonly MaterialPropertyBlock hairForce = new MaterialPropertyBlock();
    private static readonly int FurForce = Shader.PropertyToID("_FurForce");
    private static readonly int MoveHash = Animator.StringToHash("Move"), RetreatHash = Animator.StringToHash("Retreat"), SpeedHash = Animator.StringToHash("Speed");

    // over the ground, from frame to frame
    private Vector3 last, velocity, accel;
    private float climb;                                    // metres up per metre of way
    private float lastYaw, turning, swing;                  // degrees per second, and how fast that changes
    private bool fresh = true;
    private float shown, stride = 1f, gallop, flees, launched = 9f;
    private WerewolfState before = WerewolfState.Inactive;
    private readonly float seed;

    // the stalk: close to the ground, on all fours, and a statue when he stops
    private float low, creeping, crawl, quiet;               // 0..1: how deep he crouches, as told and as it comes out, how much his hands carry, how still he is
    private float beatAt, beats, cadence;                    // where the clip is in his stride, 0..1, how far it has gone since the last frame, and in a second
    private bool still, beatKnown;

    // the body
    private float weight, hold, ground = 1f, fours, level, rise, tip, drop, spent;
    private bool planeKnown;
    private float shade;
    private float raised;
    private Vector3 aside;                                   // m/s: how he drifts across his own heading
    private Vector3 planeAt, fall;                           // fall: how much the ground rises per metre to the east and to the north
    private Spring pitch, roll, sink, bend, jolt, twistJolt;
    private Quaternion mark;
    private bool marked;
    private readonly Vector3[] tailAt = new Vector3[6], tailSpeed = new Vector3[6], tailRest = new Vector3[6];
    private readonly Quaternion[] tailTurn = new Quaternion[6], tailPose = new Quaternion[6];
    private Vector3 tailEnd;
    private bool tailKnown;
    private Vector3 furAt, furSpeed, furRest;

    internal float Speed { get; private set; }              // m/s over the ground, uphill too
    internal float Ahead { get; private set; }              // below zero he walks backwards
    internal float Turning => turning;
    internal float Above;                                  // 0..1: whom he wants stands on a rock above him
    internal float Claws;                                  // ... and he strikes up there now
    internal float Beyond;                                 // m: whom he strikes at stands so much farther away than his claws reach
    internal float? Table;                                 // what he takes lies so high in the world: he stoops no deeper than that
    private float table;
    internal bool Shade;                                   // a lamp in his eyes: he turns his head away and holds a paw before them
    internal bool Waits;                                   // he stands before somebody and does not get at him yet
    internal bool Walls;                                   // he is near the cabin, where his nose is sooner at the wall than his feet
    internal bool Housed, Lintel;                          // in the room, where the tail has to hang; in the doorway, which is lower than he is
    internal Vector3 Post;                                 // ... and there stands a pipe that no ray finds
    internal bool Ready => ready;

    internal WolfMotion(Transform body, Animator source)
    {
        root = body;
        animator = source;
        model = source.transform;
        seed = body.GetInstanceID() * 0.137f % 100f;
        var all = new Dictionary<string, Transform>();
        foreach (Transform t in source.GetComponentsInChildren<Transform>(true))
            all[t.name] = t;
        Transform B(string name) => all.TryGetValue(name, out Transform t) ? t : null;

        pelvis = B("Pelvis");
        flanks = B("Breath");
        for (int i = 0; i < 3; i++)
            spine[i] = B("Spine_0" + (i + 1));
        neck[0] = B("Neck_01");
        neck[1] = B("Neck_02");
        neck[2] = B("Head");
        for (int i = 0; i < 6; i++)
            tail[i] = B("Tail_0" + (i + 1));
        ready = pelvis && spine[0] && spine[1] && spine[2] && neck[0] && neck[1] && neck[2] && tail[0] && tail[5];
        var some = new List<Transform>();
        var small = new List<Transform>();
        if (pelvis)
            foreach (Transform t in pelvis.GetComponentsInChildren<Transform>(true))
                if (!t.name.StartsWith("Tail") && !t.name.StartsWith("Jaw") && !t.name.StartsWith("Tongue") && !t.name.StartsWith("Lid") && !t.name.StartsWith("Brow") &&
                    !t.name.StartsWith("Lip") && !t.name.StartsWith("Eye") && !t.name.StartsWith("Ear") && all.TryGetValue(t.name, out Transform same) && same == t)
                    (t.name.StartsWith("Index") || t.name.StartsWith("Middle") || t.name.StartsWith("Ring") || t.name.StartsWith("Pinky") || t.name.StartsWith("Thumb") ? small : some).Add(t);
        joints = some.ToArray();
        pose = new Quaternion[joints.Length];
        fingers = small.ToArray();
        fingerPose = new Quaternion[fingers.Length];
        fingerStand = new Quaternion[fingers.Length];
        fingerSide = new int[fingers.Length];
        if (!ready)
            return;

        SkinnedMeshRenderer skin = null;
        var coat = new List<Renderer>();
        foreach (SkinnedMeshRenderer s in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin == null || s.bones.Length > skin.bones.Length)
                skin = s;
            if (s.name.StartsWith("Fur_") || s.name.StartsWith("Locks_"))
                coat.Add(s);
        }
        hair = coat.ToArray();
        Matrix4x4[] poses = skin != null && skin.sharedMesh != null ? skin.sharedMesh.bindposes : null;
        Transform[] bones = skin != null ? skin.bones : null;
        if (poses == null || poses.Length != bones.Length)
        {
            ready = false;
            return;
        }
        Matrix4x4 mesh = (model.worldToLocalMatrix * skin.transform.localToWorldMatrix).inverse;
        // The fingers of a hand that carries: straight and a little bent back, as in his gallop.
        for (int i = 0; i < fingers.Length; i++)
        {
            string name = fingers[i].name;
            int b = System.Array.IndexOf(bones, fingers[i]), p = System.Array.IndexOf(bones, fingers[i].parent);
            Quaternion rest = b < 0 || p < 0 ? fingers[i].localRotation : (poses[p] * poses[b].inverse).rotation;
            fingerStand[i] = rest * Quaternion.AngleAxis(name.StartsWith("Thumb") ? -20f : name.Contains("_01") ? -47f : -37f, Vector3.right);
            fingerSide[i] = name.EndsWith("_L") ? 1 : 0;
        }

        for (int side = 0; side < 2; side++)
        {
            string s = side == 0 ? "_R" : "_L";
            float x = side == 0 ? 1f : -1f;
            Limb leg = legs[side], arm = arms[side];
            leg.upper = B("Thigh" + s);
            leg.lower = B("Calf" + s);
            leg.hock = B("Hock" + s);
            leg.end = B("Paw" + s);
            arm.upper = B("UpperArm" + s);
            arm.lower = B("Forearm" + s);
            arm.end = B("Hand" + s);
            // The skin that touches the ground, with the model at rest: two points under the toes, two under the ball.
            Pad(leg, "Toe_2" + s, new Vector3(0.300f * x, 0f, 0.140f));
            Pad(leg, "Toe_3" + s, new Vector3(0.300f * x, 0f, 0.095f));
            Pad(leg, "Paw" + s, new Vector3(0.283f * x, 0f, -0.020f));
            Pad(leg, "Paw" + s, new Vector3(0.283f * x, 0.010f, -0.075f));
            // Of a hand the joints are enough. The flesh under them is two centimetres thick.
            foreach (string name in new[] { "Middle_02", "Middle_03", "Hand" })
            {
                arm.bone[arm.pads] = B(name + s);
                arm.local[arm.pads++] = Vector3.zero;
            }
            leg.middle = 0.05f;
            arm.middle = 0.62f;
            arm.flesh = 0.018f;
            if (leg.upper == null || leg.lower == null || leg.hock == null || leg.end == null || arm.upper == null || arm.lower == null || arm.end == null)
                ready = false;
        }
        if (!ready)
            return;
        foreach (Limb l in legs)
        {
            l.first = Vector3.Distance(l.upper.position, l.lower.position);
            l.second = Vector3.Distance(l.lower.position, l.hock.position);
            l.third = Vector3.Distance(l.hock.position, l.end.position);
        }
        foreach (Limb l in arms)
        {
            l.first = Vector3.Distance(l.upper.position, l.lower.position);
            l.second = Vector3.Distance(l.lower.position, l.end.position);
        }
        limbJoints = new[] { legs[0].upper, legs[0].lower, legs[0].hock, legs[0].end, legs[1].upper, legs[1].lower, legs[1].hock, legs[1].end,
            arms[0].upper, arms[0].lower, arms[0].end, arms[1].upper, arms[1].lower, arms[1].end };
        limbPose = new Quaternion[limbJoints.Length];
        tailEnd = tail[5].InverseTransformPoint(tail[5].position + (tail[5].position - tail[4].position));

        void Pad(Limb l, string name, Vector3 at)
        {
            int i = System.Array.FindIndex(bones, b => b != null && b.name == name);
            if (i < 0)
                return;
            l.bone[l.pads] = bones[i];
            l.local[l.pads++] = poses[i].MultiplyPoint3x4(mesh.MultiplyPoint3x4(at));
        }
    }

    // --- ahead of the Animator: which gait, and how fast it is played ------------------------------------------------------

    /// <summary>Counts the way since the last frame and tells the Animator about it. "exact": the body moves here, it does not arrive in steps from a server.</summary>
    internal void Before(float dt, WerewolfState state, bool alive, bool exact, bool strikes)
    {
        exact &= !Stepwise;
        Vector3 at = root.position, moved = at - last;
        float yaw = root.eulerAngles.y, turned = Mathf.DeltaAngle(lastYaw, yaw);
        last = at;
        lastYaw = yaw;
        if (dt < 1e-5f)
            return;
        if (fresh || moved.sqrMagnitude > Mathf.Max(4f, 400f * dt * dt))
        {
            Forget();
            moved = Vector3.zero;
            turned = 0f;
        }

        // Uphill his way is longer than the map shows. But a stone that lifts him within one frame makes him no faster.
        float flat = new Vector2(moved.x, moved.z).magnitude;
        if (flat > 0.3f * dt)
            climb += (Mathf.Clamp(moved.y / flat, -0.7f, 0.7f) - climb) * (1f - Mathf.Exp(-dt / 0.1f));
        moved.y = flat * climb;

        Vector3 old = velocity;
        velocity += (moved / dt - velocity) * (exact ? 1f : 1f - Mathf.Exp(-dt / 0.07f));
        accel += (Vector3.ClampMagnitude((velocity - old) / dt, 40f) - accel) * (1f - Mathf.Exp(-dt / (exact ? 0.045f : 0.08f)));
        float was = turning;
        turning += (Mathf.Clamp(turned / dt, -720f, 720f) - turning) * (1f - Mathf.Exp(-dt / (exact ? 0.03f : 0.07f)));
        swing += ((turning - was) / dt - swing) * (1f - Mathf.Exp(-dt / 0.05f));
        Speed = velocity.magnitude;
        Ahead = Vector3.Dot(velocity, root.forward);

        // A chase begins on all fours, from the first leap on. Everything else grows out of the walk.
        fell = alive ? 0f : fell + dt;
        launched += dt;
        if (state != before)
        {
            if (state == WerewolfState.Chase && before != WerewolfState.Chase)
            {
                launched = 0f;
                if (alive && Speed < 2.5f)
                    animator.CrossFadeInFixedTime(MoveHash, 0.09f, 0, 0.09f);
            }
            before = state;
        }
        // Stalking he keeps close to the ground. From cover to cover he leaps on all fours, else he creeps. Out of it he comes at once when he charges.
        bool stalks = alive && state == WerewolfState.Stalking;
        low = Mathf.MoveTowards(low, stalks ? 1f : 0f, dt * (stalks ? 1.7f : state == WerewolfState.Chase ? 6f : state == WerewolfState.Alert ? 3f : 2f));
        still = low > 0.6f && Speed < (still ? 0.25f : 0.1f) && Mathf.Abs(turning) < (still ? 45f : 12f);
        bool runs = (state == WerewolfState.Chase && (strikes ? Speed > 4f : Speed > 1.4f || launched < 0.45f)) || (stalks && Speed > (gallop > 0.5f ? 2.6f : 3.2f));
        gallop = Mathf.MoveTowards(gallop, runs ? 1f : 0f, dt * (runs ? 12f : 5f));
        flees = Mathf.MoveTowards(flees, state == WerewolfState.RetreatAfterHit && Speed > 0.5f ? 1f : 0f, dt * 7f);
        float creeps = stalks ? Mathf.Max(0.8f, low * 3.6f) : low * 3.6f;
        float least = Mathf.Max(Mathf.Max(flees * 5.5f, gallop * 7.4f), creeps);

        // Slower than the gait was made for: shorter strides, and a little slower ones.
        // Below 4 m/s the controller chooses the blow instead of the leap, and for that it has to know how slow he really is.
        // Turned into a statue in the middle of a leap, he needs a moment to come down from four legs to two.
        float now = strikes && Speed <= 4f ? Speed : Mathf.Max(Speed, least);
        shown = !stalks || shown < 6f || shown > 7.6f ? now : Mathf.Max(now, shown - 7f * dt);
        float share = shown > 0.01f ? Mathf.Clamp01(Speed / shown) : 1f;
        int plays = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
        if (plays != MoveHash && plays != RetreatHash)
            share = 1f; // a leap, a blow or a howl keeps its own time
        // Creeping he takes shorter ones: his arms do not reach as far as his legs.
        float creep = low * (1f - gallop), rate = share > 0.98f ? 1f : Mathf.Max(0.3f, Mathf.Pow(share, Mathf.Lerp(0.6f, 0.3f, creep)));
        if (creep < 0.5f)
            stride = share > 0.98f ? 1f : share / rate;
        else if (!still) // The paw that is in the air when he stops stays where it is.
            stride += (Mathf.Max(share / rate, 0.4f) - stride) * (1f - Mathf.Exp(-dt / 0.12f));
        if (Speed > 0.5f)
            rate *= 1f + 0.05f * (Mathf.PerlinNoise(Time.time * 0.9f, seed) - 0.5f);
        if (still)
            rate = animator.IsInTransition(0) ? 1f : 0f;
        animator.SetFloat(SpeedHash, alive ? shown : 0f);
        animator.speed = alive ? rate : 1f;

        spent = Mathf.MoveTowards(spent, alive && Speed > 6f ? 1f : 0f, dt * (Speed > 6f ? 0.2f : 0.07f));
    }

    private void Forget()
    {
        fresh = poseKnown = false;
        velocity = accel = Vector3.zero;
        turning = swing = climb = 0f;
        planeKnown = tailKnown = beatKnown = false;
        weight = crawl = creeping = 0f;
        foreach (Limb l in legs) Loose(l);
        foreach (Limb l in arms) { Loose(l); l.printed = false; }
        pitch = roll = sink = bend = jolt = twistJolt = default;
    }

    private static void Loose(Limb l)
    {
        l.known = l.floorKnown = false;
        l.drift = l.slide = l.flies = Vector3.zero;
        l.twist = l.swivel = 0f;
        l.step = -1f;
        l.lift = l.hop = l.weight = l.stood = 0f;
        l.stance = 0.17f;
    }

    /// <summary>A blow. "from": the side it came from, in the world.</summary>
    internal void Flinch(Vector3 from, float strength)
    {
        from.y = 0f;
        from = root.InverseTransformDirection(from.normalized);
        pitch.speed -= from.z * 130f * strength;            // from ahead: he is thrown back
        roll.speed += from.x * 130f * strength;
        twistJolt.speed -= from.x * 420f * strength;
        jolt.speed -= from.z * 260f * strength;
        sink.speed += 0.9f * strength;
    }

    // --- when the Animator is done -----------------------------------------------------------------------------------------

    private bool Watched(Vector3 at)
    {
        if (Everywhere)
            return true;
        Camera eye = Camera.main;
        if (eye == null)
            return false;
        Vector3 to = at + Vector3.up - eye.transform.position;
        float far = to.sqrMagnitude;
        return far < 16f || (far < Sight * Sight && Vector3.Dot(to, eye.transform.forward) > 0.35f * Mathf.Sqrt(far));
    }

    /// <summary>"own": a pose that has its place, in the trap, blinded, asleep, dead. "lies": it rests on the ground with the whole body.</summary>
    internal void After(float dt, bool own, bool lies)
    {
        Rays = early;
        early = 0;
        if (!ready || dt < 1e-5f || !model.gameObject.activeInHierarchy)
            return;
        if (!Watched(root.position))
        {
            if (weight > 0f)
                Lay();
            marked = false;
            return;
        }
        // Out of sight the Animator writes no bones. Nothing may be added twice.
        if (marked && spine[1].localRotation.Equals(mark))
            return;
        // Nobody saw him for a while, and he has walked on. What was known of the ground belongs to another place:
        // the old slope, laid along the whole way, once hung him five metres over the fence.
        Vector3 missed = root.position - planeAt;
        missed.y = 0f;
        if (planeKnown && missed.magnitude > Mathf.Max(Missed, 14f * dt))
            Lay();

        weight = Mathf.MoveTowards(weight, 1f, dt / Blend);
        hold = Mathf.MoveTowards(hold, own ? 0f : 1f, dt / Blend);
        ground = Mathf.MoveTowards(ground, lies ? 0f : 1f, dt / (fell > 0f ? Falls : Blend));

        // The pose as the clip has it, on a level ground through his feet.
        model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        float beat = Mathf.Min(dt * 60f, 3f);
        // Killed in the gallop he needs a third of a second to rear up, whatever the controller blends.
        if (poseKnown && fell > 0f && fell < Falls + dt)
        {
            float was = Mathf.SmoothStep(0f, 1f, (fell - dt) / Falls), share = (Mathf.SmoothStep(0f, 1f, fell / Falls) - was) / Mathf.Max(1e-4f, 1f - was);
            for (int i = 0; i < joints.Length; i++)
                joints[i].localRotation = Quaternion.Slerp(pose[i], joints[i].localRotation, share);
            pelvis.localPosition = Vector3.Lerp(hipsAt, pelvis.localPosition, share);
        }
        Calm(joints, pose, poseKnown, 26f * beat);
        Calm(fingers, fingerPose, poseKnown, 15f * beat);
        Vector3 hips = pelvis.localPosition;
        if (poseKnown)
            pelvis.localPosition = hips = Vector3.MoveTowards(hipsAt, hips, 0.085f * beat);
        hipsAt = hips;
        Vector3 at = root.position;
        Quaternion course = Quaternion.Euler(0f, root.eulerAngles.y, 0f);
        Vector3 ahead = course * Vector3.forward, right = course * Vector3.right;
        fours = Fours();
        float lying = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.8f, pelvis.position.y - at.y));
        float firm = hold * (1f - lying);
        float deep = Mathf.SmoothStep(0f, 1f, low) * firm;
        creeping = Mathf.MoveTowards(creeping, deep * (1f - fours), dt / 0.16f);
        crawl = Mathf.MoveTowards(crawl, deep > 0.55f && fours < 0.5f && Speed < 3f ? 1f : 0f, dt / (fours > 0.5f ? 0.12f : 0.22f));
        table = Table ?? table;
        raised = Mathf.MoveTowards(raised, Table.HasValue ? hold : 0f, dt * 2.5f);
        shade = Mathf.MoveTowards(shade, Shade ? hold : 0f, dt * (Shade ? 4.5f : 2.5f));
        quiet = Mathf.MoveTowards(quiet, still ? 1f : 0f, dt / 0.35f);

        Plane(at, ahead, right, dt);
        aside = velocity - ahead * Vector3.Dot(velocity, ahead);
        aside.y = 0f;
        if (Speed < 1f)
            aside *= Speed;
        Vector3 normal = (Vector3.up - ahead * rise - right * tip).normalized;
        Quaternion slope = Quaternion.FromToRotation(Vector3.up, normal);
        foreach (Limb l in legs) Read(l, at, ahead, slope, 0.026f, 0.052f, firm, dt);
        bool hands = fours > 0.05f;
        foreach (Limb l in arms)
        {
            if (hands) Read(l, at, ahead, slope, 0.048f, 0.080f, firm * fours, dt);
            else Loose(l);
        }
        Steps(firm, dt);

        // Where the paws have to go. They know nothing of the lean of the body.
        if (ground > 0f)
            foreach (Limb l in legs) Place(l, at, ahead, right, true, dt);
        if (hands)
            foreach (Limb l in arms) Place(l, at, ahead, right, false, dt);

        // The body: along the slope, into the curve, forward when he starts and back when he stops.
        float along = Vector3.Dot(accel, ahead), across = Vector3.Dot(accel, right);
        float stands = Mathf.Lerp(0.25f, 1f, firm);
        float part = along > 0f ? Mathf.Lerp(0.32f, 0.17f, fours) : 0.3f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 4.5f, Speed));
        pitch.Go(Mathf.Clamp(Mathf.Atan(along / 9.81f) * Mathf.Rad2Deg * part, -17f, 18f) * stands, 2.8f, 0.85f, dt);
        roll.Go(-Mathf.Clamp(Mathf.Atan(across / 9.81f) * Mathf.Rad2Deg * Mathf.Lerp(0.42f, 0.52f, fours), -27f, 27f) * stands, 2.2f, 0.65f, dt);
        sink.Go(0.06f * Mathf.Clamp01(new Vector2(along, across).magnitude / 14f), 2.4f, 0.7f, dt);
        jolt.Go(0f, 3.2f, 0.35f, dt);
        twistJolt.Go(0f, 2.8f, 0.4f, dt);
        float four = Mathf.Max(fours, crawl), up = Mathf.Lerp(Mathf.Lerp(0.45f, 1f, four), 1f, lying), over = Mathf.Lerp(Mathf.Lerp(0.25f, 0.6f, four), 1f, lying);
        Quaternion tilt = Quaternion.FromToRotation(Vector3.up, (Vector3.up - ahead * (rise * up) - right * (tip * over)).normalized);
        Quaternion body = Quaternion.Slerp(Quaternion.identity, tilt, weight) * course * Quaternion.Euler(pitch.at * weight, 0f, roll.at * weight);
        rears = Mathf.MoveTowards(rears, Above * hold, 3.2f * dt);
        lifts = Mathf.MoveTowards(lifts, Claws * hold, (Claws > 0f ? 6f : 3.2f) * dt);
        tight = Mathf.MoveTowards(tight, Walls ? Tight(at, ahead, right) * hold : 0f, 3.6f * dt);
        hangsLow = Mathf.MoveTowards(hangsLow, Housed || Lintel ? hold : 0f, 1.8f * dt);
        stoops = Mathf.MoveTowards(stoops, Lintel ? hold : 0f, 2.5f * dt);
        // From one foot to the other, and he does not take his eyes off him.
        restless = Mathf.MoveTowards(restless, Waits ? hold : 0f, 2.5f * dt);
        float sway = (Mathf.PerlinNoise(Time.time * 0.85f, seed + 31f) - 0.5f) * 0.34f * restless;
        leans = Mathf.MoveTowards(leans, Beyond * hold, (Beyond > 0f ? 2.6f : 1.4f) * dt);
        Vector3 stand = new Vector3(at.x, Mathf.Lerp(at.y, level - sink.at - creeping * Crouch - Mathf.Max(0f, deep - creeping) * 0.10f + rears * 0.13f - stoops * 0.16f, weight), at.z) + (ahead * (Forward * creeping + leans * (1f - tight) - rears * 0.10f - tight * 0.34f) + right * sway) * weight;
        model.SetPositionAndRotation(stand, body);

        // A leg that would have to be longer than it is pulls him down.
        float need = 0f;
        foreach (Limb l in legs)
        {
            Vector3 to = l.upper.position - l.goal;
            float most = (l.first + l.second + l.third) * 0.965f, flat = to.x * to.x + to.z * to.z;
            need = Mathf.Max(need, (to.y - Mathf.Sqrt(Mathf.Max(0.09f, most * most - flat))) * Mathf.Lerp(0.5f, 1f, l.held));
        }
        need = Mathf.Clamp(need, 0f, 0.45f) * ground;
        drop += (need - drop) * (1f - Mathf.Exp(-dt / (need > drop ? 0.03f : 0.12f)));
        if (drop > 0.0005f)
            model.position = stand - Vector3.up * (drop * weight);

        Bend(ahead, right, creeping, dt);
        Tail(ahead, dt);
        float w = weight * ground;
        if (w > 0f)
            foreach (Limb l in legs) Leg(l, w);
        Beat();
        for (int i = 0; i < 2; i++)
        {
            Limb l = arms[i];
            if (crawl > 0f) Creep(i, at, ahead, right, w, dt);
            else l.printed = false;
            if (hands) Arm(l, w * l.weight);
            if (crawl < 0.5f) Guard(l, at, ahead, right, hands, dt);
            else l.raised = 0f;
            if (l.raised > 0.003f) Arm(l, w);
            if (i == 0 && shade > 0f) // the right one, between the lamp and his eyes
            {
                l.goal = neck[2].position + ahead * 0.34f + right * 0.10f + Vector3.up * 0.10f;
                Arm(l, Mathf.SmoothStep(0f, 1f, shade) * w * Mathf.InverseLerp(0.8f, 0.4f, fours));
            }
        }
        Calm(limbJoints, limbPose, poseKnown, 28f * beat);
        if (w > 0.9f && (Out(legs[0], at, ahead, right) | Out(legs[1], at, ahead, right)))
            for (int i = 0; i < limbJoints.Length; i++)
                limbPose[i] = limbJoints[i].localRotation;
        poseKnown = true;
        Hair(dt);

        mark = spine[1].localRotation;
        marked = true;
    }

    // How much of him runs on four legs just now.
    private float Fours()
    {
        float Share(int state) => state == MoveHash ? Mathf.Clamp01(shown - 6.2f) : state == RetreatHash ? Mathf.Clamp01((shown - 7f) / 0.8f) : 0f;
        float now = Share(animator.GetCurrentAnimatorStateInfo(0).shortNameHash);
        return animator.IsInTransition(0)
            ? Mathf.Lerp(now, Share(animator.GetNextAnimatorStateInfo(0).shortNameHash), animator.GetAnimatorTransitionInfo(0).normalizedTime)
            : now;
    }

    // --- the ground ----------------------------------------------------------------------------------------------------------

    private static readonly RaycastHit[] hits = new RaycastHit[8];
    private static readonly Dictionary<int, bool> solids = new Dictionary<int, bool>();

    // Ground and solid things carry him. People, animals, loose things and triggers do not.
    private static bool Solid(in RaycastHit hit)
    {
        int id = hit.colliderInstanceID;
        if (solids.TryGetValue(id, out bool solid))
            return solid;
        Collider c = hit.collider;
        solid = c is TerrainCollider || (!(c is CharacterController) && (c.attachedRigidbody == null || c.attachedRigidbody.isKinematic) &&
            c.GetComponentInParent<WerewolfAI>() == null && c.GetComponentInParent<PlayerHealth>() == null && c.GetComponentInParent<LootItem>() == null);
        if (solids.Count > 2000)
            solids.Clear();
        solids[id] = solid;
        return solid;
    }

    private bool Floor(float x, float z, float near, out float y, out Vector3 normal)
    {
        Rays++;
        int n = Physics.RaycastNonAlloc(new Vector3(x, near + Up, z), Vector3.down, hits, Up + Down, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        y = float.NegativeInfinity;
        normal = Vector3.up;
        for (int i = 0; i < n; i++)
        {
            if (hits[i].point.y <= y || hits[i].normal.y < 0.4f || !Solid(hits[i]))
                continue;
            y = hits[i].point.y;
            normal = hits[i].normal;
        }
        return y > -1e9f;
    }

    /// <summary>What he would stand on at this place: a thing no higher than 90 cm above it or the earth itself, and no lower than 1.3 m under it.</summary>
    internal static bool Under(Vector3 at, out float y)
    {
        early++;
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.9f, Vector3.down, hits, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        y = float.NegativeInfinity;
        for (int i = 0; i < n; i++)
            if (hits[i].point.y > y && hits[i].normal.y > 0.4f && (hits[i].point.y < at.y + 0.9f || hits[i].collider is TerrainCollider) && Solid(hits[i]))
                y = hits[i].point.y;
        return y > -1e9f;
    }

    private float LevelAt(Vector3 at, Vector3 ahead, Vector3 right, float x, float z)
    {
        float dx = x - at.x, dz = z - at.z;
        return level + rise * (dx * ahead.x + dz * ahead.z) + tip * (dx * right.x + dz * right.z);
    }

    // As the clip has him, on his root. Everything that he knew of the ground he learns anew.
    private void Lay()
    {
        weight = crawl = creeping = 0f;
        planeKnown = tailKnown = poseKnown = beatKnown = false;
        foreach (Limb l in legs) Loose(l);
        foreach (Limb l in arms) { Loose(l); l.printed = false; }
        model.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    // The lie of the land under him, from two rays a frame, before and behind, then right and left.
    private void Plane(Vector3 at, Vector3 ahead, Vector3 right, float dt)
    {
        const float Before = 0.65f, Aside = 0.38f;
        Vector3 soon = new Vector3(velocity.x, 0f, velocity.z) * 0.07f;
        bool first = !planeKnown;
        if (first)
        {
            level = at.y;
            fall = Vector3.zero;
        }
        else
            level = Mathf.Clamp(level + Vector3.Dot(at - planeAt, fall), at.y - Astray, at.y + Astray); // The root stands on the ground, whatever the slope says.
        planeAt = at;
        rise = Vector3.Dot(fall, ahead);
        tip = Vector3.Dot(fall, right);
        float k = first ? 1f : 1f - Mathf.Exp(-dt / 0.03f), kLevel = first ? 0.5f : 1f - Mathf.Exp(-dt / 0.035f);
        for (int pair = 0; pair < 2; pair++)
        {
            if (!first && pair != (Time.frameCount & 1))
                continue;
            Vector3 way = pair == 0 ? ahead * Before : right * Aside, c = at + soon;
            float y0 = LevelAt(at, ahead, right, c.x + way.x, c.z + way.z), y1 = LevelAt(at, ahead, right, c.x - way.x, c.z - way.z);
            bool a = Floor(c.x + way.x, c.z + way.z, first ? at.y : y0, out float ya, out _), b = Floor(c.x - way.x, c.z - way.z, first ? at.y : y1, out float yb, out _);
            if (!a && !b) // The rays begin at the level. If that is wrong they find nothing, and he would never come down again.
            {
                level += (at.y - level) * kLevel;
                fall *= 1f - k;
                rise *= 1f - k;
                tip *= 1f - k;
                continue;
            }
            if (!a) ya = yb;
            if (!b) yb = ya;
            float slant = Mathf.Clamp((ya - yb) * 0.5f / way.magnitude, -0.8f, 0.8f);
            if (pair == 0) rise += (slant - rise) * k; else tip += (slant - tip) * k;
            fall = ahead * rise + right * tip;
            // Seen from here, not from where he will be.
            float here = (ya + yb) * 0.5f - rise * Vector3.Dot(soon, ahead) - tip * Vector3.Dot(soon, right);
            level += (Mathf.Clamp(here, at.y - Astray, at.y + Astray) - level) * (first && pair == 1 ? 0.5f : first ? 1f : kLevel);
        }
        planeKnown = true;
    }

    // --- the paws --------------------------------------------------------------------------------------------------------------

    // How high the paw is in the clip, whether it carries, and how far the clip would drag it over the ground in this frame.
    private void Read(Limb l, Vector3 at, Vector3 ahead, Quaternion slope, float low, float high, float firm, float dt)
    {
        float least = 9f, off = 0f;
        for (int i = 0; i < l.pads; i++)
        {
            Vector3 p = l.bone[i].TransformPoint(l.local[i]);
            l.now[i] = p;
            l.height[i] = p.y - at.y - l.flesh;
            least = Mathf.Min(least, l.height[i]);
            off += Vector3.Dot(p - at, ahead) / l.pads;
        }
        // Shorter strides, but no shorter paw: it is moved as a whole.
        Vector3 nearer = ahead * ((off - l.middle) * (stride - 1f));
        l.held = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(low, high, least + l.flesh));
        float flies = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(high, high + 0.045f, least + l.flesh)); // first it leaves the ground, then it goes where the clip wants it

        l.rawCentre = l.centre = Vector3.zero;
        float all = 0f, loads = 0f;
        Vector3 slid = Vector3.zero;
        for (int i = 0; i < l.pads; i++)
        {
            float load = Mathf.Max(0.001f, 1f - (l.height[i] - least) / 0.03f);
            l.rawCentre += l.now[i] * load;
            // Along the slope, seen from above.
            Vector3 d = l.now[i] - at;
            d.y = 0f;
            d = slope * (d + nearer);
            d.y = 0f;
            l.now[i] = new Vector3(at.x + d.x, 0f, at.z + d.z);
            l.centre += l.now[i] * load;
            all += load;
            if (l.known)
            {
                float both = Mathf.Min(load, l.loadWas[i]);
                slid += (l.now[i] - l.was[i]) * both;
                loads += both;
            }
            l.load[i] = load;
        }
        l.rawCentre /= all;
        l.centre /= all;
        l.centreHeight = Mathf.Max(0f, l.rawCentre.y - at.y - l.flesh);
        l.clear = Mathf.Max(0f, least);
        l.toe = l.pads == 4 ? (l.now[0] + l.now[1]) * 0.5f : l.now[0];
        l.back = l.pads == 4 ? (l.now[2] + l.now[3]) * 0.5f : l.now[2];
        Vector3 points = l.toe - l.back;
        l.heading = points.sqrMagnitude > 0.0004f ? Mathf.Atan2(points.x, points.z) * Mathf.Rad2Deg : l.headingWas;
        l.rawEnd = l.end.position;
        l.rawTurn = l.end.rotation;

        float tugs = 0f; // Thrown back he does not skate on his soles.
        if (l.known && loads > 0f)
        {
            slid /= loads;
            l.flies += (slid / dt - l.flies) * (1f - Mathf.Exp(-dt / 0.025f));
            float turned = Mathf.DeltaAngle(l.headingWas, l.heading);
            float carries = Mathf.Min(l.held, l.heldWas) * firm;
            if (l.step < 0f)
            {
                l.drift -= slid * carries;
                l.twist -= turned * carries;
            }
            else // On its way to the next place it does not jump with the clip either.
                l.from -= slid * carries;
            tugs = (1f - firm) * Mathf.Min(l.held, l.heldWas) * slid.magnitude / dt;
            float k = 1f - Mathf.Exp(-dt / 0.06f);
            l.slide += (slid / dt * carries - l.slide) * k;
            l.swivel += (turned / dt * carries - l.swivel) * k;
        }
        if (l.held > 0.5f)
            l.stood += dt;
        else if (l.stood > 0f)
        {
            l.stance = Mathf.Lerp(l.stance, Mathf.Clamp(l.stood, 0.06f, 0.4f), 0.6f);
            l.stood = 0f;
        }
        if (l.step < 0f)
        {
            // In the air the rest fades away. In a curve it lands where his weight will be: it stands under him in the middle of its step.
            float fade = Mathf.Exp(-dt * Mathf.Max(flies, 1f - firm) / 0.05f), half = l.stance * 0.5f * firm;
            Vector3 lead = Vector3.ClampMagnitude(aside * half, 0.2f);
            float turn = Mathf.Clamp(turning * half, -25f, 25f);
            l.drift = lead + (l.drift - lead) * fade;
            l.twist = turn + (l.twist - turn) * fade;
            Vector3 kept = Vector3.ClampMagnitude(l.drift, 0.36f);
            float drags = (l.drift - kept).magnitude / dt; // m/s that it would be dragged over the ground
            l.drift = kept;
            tugs = Mathf.Max(tugs, drags);
            l.twist = Mathf.Clamp(l.twist, -55f, 55f);
        }
        float hop = 0.09f * Mathf.InverseLerp(0.6f, 2.5f, tugs);
        l.hop += (hop - l.hop) * (1f - Mathf.Exp(-dt / (hop > l.hop ? 0.008f : 0.09f)));
        for (int i = 0; i < l.pads; i++)
        {
            l.was[i] = l.now[i];
            l.loadWas[i] = l.load[i];
        }
        l.heldWas = l.held;
        l.headingWas = l.heading;
        l.known = true;
    }

    // Clip and ground have come apart: he turns or shifts while the clip lets him stand. One paw after the other makes a step of its own.
    private void Steps(float firm, float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            Limb l = legs[i], other = legs[1 - i];
            if (l.step >= 0f)
            {
                if (still)
                    continue;
                l.step += dt / l.takes;
                float t = Mathf.Clamp01(l.step), s = t * t * (3f - 2f * t);
                l.drift = Vector3.Lerp(l.from, l.to, s);
                l.twist = Mathf.Lerp(l.fromTwist, l.toTwist, s);
                l.lift = l.high * 4f * t * (1f - t);
                if (l.step >= 1f)
                {
                    l.step = -1f;
                    l.lift = 0f;
                }
                continue;
            }
            float over = l.Over;
            if (firm < 0.5f || l.held < 0.7f || over < 1f || Speed > 4f || still)
                continue;
            if (other.step >= 0f || other.held < 0.5f)
                if (over < 2.1f || other.step < 0.35f && other.step >= 0f)
                    continue;
            if (other.step < 0f && other.held > 0.5f && other.Over > over)
                continue;
            float hurry = Mathf.Clamp01(l.slide.magnitude / 1.6f + Mathf.Abs(l.swivel) / 300f);
            l.step = 0f;
            l.takes = Mathf.Lerp(0.27f, 0.15f, hurry);
            l.from = l.drift;
            l.fromTwist = l.twist;
            // It lands ahead of where the clip has it, so that it can stand there for a while.
            l.to = Vector3.ClampMagnitude(l.slide * 0.1f, 0.14f);
            l.toTwist = Mathf.Clamp(l.swivel * 0.1f, -20f, 20f);
            l.high = Mathf.Lerp(0.05f, 0.12f, Mathf.Clamp01(over / 2f));
        }
    }

    // The place on the ground, its height and its slant, and from it the goal of the joint above the paw.
    private void Place(Limb l, Vector3 at, Vector3 ahead, Vector3 right, bool foot, float dt)
    {
        Quaternion twist = Quaternion.AngleAxis(l.twist, Vector3.up);
        Vector3 centre = l.centre + l.drift;
        Vector3 toe = centre + twist * (l.toe - l.centre), back = centre + twist * (l.back - l.centre);
        float plane = LevelAt(at, ahead, right, centre.x, centre.z), floor = plane;
        Vector3 normal = (Vector3.up - ahead * rise - right * tip).normalized;
        // In the air it looks where it will be in a moment. So it rises before the root and not inside it.
        float air = 1f - (l.step >= 0f ? 0f : l.held), looks = Mathf.InverseLerp(0.35f, 0.9f, air);
        Vector3 soon = Vector3.ClampMagnitude(l.flies * 0.05f, 0.24f) * looks;
        if (foot)
        {
            Vector3 way = toe - back;
            float length = way.magnitude;
            Vector3 point = length > 0.02f ? way / length : ahead;
            // The ball and the toes stand 18 cm apart, whatever the pose.
            toe = back + point * Mathf.Max(length, 0.16f);
            toe += soon;
            float la = LevelAt(at, ahead, right, toe.x, toe.z), lb = LevelAt(at, ahead, right, back.x, back.z);
            bool a = Floor(toe.x, toe.z, la, out float ya, out Vector3 na);
            bool b = Floor(back.x, back.z, lb, out float yb, out Vector3 nb);
            if (a || b)
            {
                if (!a) { ya = yb - lb + la; na = nb; }
                if (!b) { yb = ya - la + lb; nb = na; }
                Vector3 side = new Vector3(point.z, 0f, -point.x), mean = (na + nb).normalized;
                float slant = Mathf.Clamp((ya - yb) / Mathf.Max(length + Vector3.Dot(soon, point), 0.16f), -0.62f, 0.62f), across = Mathf.Clamp(-Vector3.Dot(mean, side) / Mathf.Max(0.3f, mean.y), -0.5f, 0.5f);
                normal = (Vector3.up - point * slant - side * across).normalized;
                float where = Mathf.Clamp01(Vector3.Dot(centre - back, point) / Mathf.Max(length, 0.16f));
                floor = plane + Mathf.Lerp(Mathf.Lerp(yb - lb, ya - la, where), Mathf.Max(yb - lb, ya - la), looks);
            }
        }
        else if ((l.weight > 0.01f || l.centreHeight < 0.34f) && Floor(centre.x + soon.x, centre.z + soon.z, LevelAt(at, ahead, right, centre.x + soon.x, centre.z + soon.z), out float y, out Vector3 n))
        {
            floor = plane + y - LevelAt(at, ahead, right, centre.x + soon.x, centre.z + soon.z);
            normal = n.y > 0.75f ? n : Vector3.Slerp(Vector3.up, n, 0.6f);
        }

        // In the air it follows the ground softly, down slower than up. On the ground it is exact. "floor": over or under the slope.
        floor = Mathf.Clamp(floor - plane, -0.45f, 0.45f);
        if (!l.floorKnown)
        {
            l.floor = floor;
            l.normal = normal;
            l.floorKnown = true;
        }
        float k = air < 0.02f ? 1f : 1f - Mathf.Exp(-dt / (air * (floor > l.floor ? 0.03f : 0.09f)));
        l.floor += (floor - l.floor) * k;
        l.normal = Vector3.Slerp(l.normal, normal, air < 0.02f ? 1f : 1f - Mathf.Exp(-dt / (air * 0.06f)));

        Quaternion lie = Quaternion.FromToRotation(Vector3.up, l.normal) * twist;
        // Creeping he hardly lifts them.
        float high = l.centreHeight - Mathf.Max(0f, l.clear - 0.05f) * 0.6f * creeping;
        Vector3 sole = new Vector3(centre.x, plane + l.floor + (high + l.flesh) + Mathf.Max(l.lift, l.hop), centre.z);
        l.goal = sole + lie * (l.rawEnd - l.rawCentre);
        l.turn = lie * l.rawTurn;
        if (!foot)
        {
            float near = fours * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.05f, 0.32f, l.centreHeight)));
            l.weight += (near - l.weight) * (1f - Mathf.Exp(-dt / 0.02f));
        }
    }

    // A hand that hangs low, bent over a prey or up a slope, does not go into the ground.
    private void Guard(Limb l, Vector3 at, Vector3 ahead, Vector3 right, bool runs, float dt)
    {
        float low = 9f;
        Vector3 where = Vector3.zero;
        for (int i = 0; i < l.pads; i++)
        {
            Vector3 p = l.bone[i].position;
            float over = p.y - l.flesh - LevelAt(at, ahead, right, p.x, p.z);
            if (over < low)
            {
                low = over;
                where = p;
            }
        }
        if (runs)
            low -= l.floor; // Place() has just looked there.
        else if (Walls)
        {
            // Table and bunk carry a hand, too. Looked for from above.
            if (Under(new Vector3(where.x, at.y, where.z), out float top))
                low = where.y - l.flesh - top;
        }
        else if ((low < 0.3f || rears > 0.4f) && Floor(where.x, where.z, where.y - l.flesh - low, out float y, out _))
            low = where.y - l.flesh - y;
        float push = low < 0.01f ? Mathf.Min(0.01f - low, 0.6f) : 0f;
        l.raised += (push - l.raised) * (1f - Mathf.Exp(-dt / (push > l.raised ? 0.015f : 0.08f)));
        l.goal = l.end.position + Vector3.up * l.raised;
        l.turn = l.end.rotation;
    }

    // From one clip to another a leg can be led through the ground. The ground counts more than an even movement.
    private bool Out(Limb l, Vector3 at, Vector3 ahead, Vector3 right)
    {
        float low = 0f;
        for (int i = 0; i < l.pads; i++)
        {
            Vector3 p = l.bone[i].TransformPoint(l.local[i]);
            low = Mathf.Min(low, p.y - l.flesh - l.floor - LevelAt(at, ahead, right, p.x, p.z));
        }
        if (low > -0.015f)
            return false;
        l.goal = l.end.position + Vector3.up * Mathf.Min(-low, 0.12f);
        l.turn = l.end.rotation;
        Leg(l, 1f);
        return true;
    }

    // --- bones -------------------------------------------------------------------------------------------------------------------

    // The distance from hip to paw for these inner angles of knee and hock.
    private static float Reach(Limb l, float knee, float hock)
    {
        float a = (180f - knee) * Mathf.Deg2Rad, b = a - (180f - hock) * Mathf.Deg2Rad;
        float x = l.first + l.second * Mathf.Cos(a) + l.third * Mathf.Cos(b), y = l.second * Mathf.Sin(a) + l.third * Mathf.Sin(b);
        return Mathf.Sqrt(x * x + y * y);
    }

    // Knee and hock open or close together until the paw is far enough away. So a longer leg keeps the look of the clip.
    private static void Leg(Limb l, float weight)
    {
        if (weight <= 0.001f)
            return;
        Vector3 hip = l.upper.position, thigh = l.lower.position - hip, shin = l.hock.position - l.lower.position, foot = l.end.position - l.hock.position;
        Quaternion q1 = l.upper.rotation, q2 = l.lower.rotation, q3 = l.hock.rotation, q4 = l.end.rotation;
        // The clip knows best where a leg goes. The ground may move the paw, but not across the body.
        Vector3 goal = l.end.position + Vector3.ClampMagnitude(l.goal - l.end.position, 0.6f), to = goal - hip;
        Quaternion turn = l.turn;
        if (weight < 0.999f)
        {
            to = Vector3.Lerp(l.end.position - hip, to, weight);
            goal = hip + to;
            turn = Quaternion.Slerp(q4, turn, weight);
        }
        float far = Mathf.Clamp(to.magnitude, 0.45f, (l.first + l.second + l.third) * 0.985f);
        Vector3 axis = Vector3.Cross(thigh, shin);
        axis = axis.sqrMagnitude > 1e-8f ? axis.normalized : q1 * Vector3.right;
        float knee = Vector3.Angle(-thigh, shin), hock = Vector3.Angle(-shin, foot);
        const float Part = 0.8f;
        float low = Mathf.Max(28f - knee, (28f - hock) / Part), high = Mathf.Min(177f - knee, (177f - hock) / Part), open = 0f;
        low = Mathf.Min(low, 0f);
        high = Mathf.Max(high, 0f);
        for (int i = 0; i < 9; i++)
        {
            float now = Reach(l, knee + open, hock + open * Part);
            if (Mathf.Abs(now - far) < 0.0004f)
                break;
            if (now < far) low = open; else high = open;
            float gain = (Reach(l, knee + open + 0.5f, hock + (open + 0.5f) * Part) - now) * 2f;
            float next = gain > 1e-4f ? open + (far - now) / gain : (low + high) * 0.5f;
            open = next > low && next < high ? next : (low + high) * 0.5f;
        }
        Quaternion a = Quaternion.AngleAxis(-open, axis), b = Quaternion.AngleAxis(open * Part, axis) * a;
        Quaternion s = Quaternion.FromToRotation(thigh + a * shin + b * foot, to);
        Vector3 ankle = goal - s * (b * foot), reach = ankle - hip, bow = s * thigh;
        float d = Mathf.Clamp(reach.magnitude, (l.first + l.second) * 0.23f, (l.first + l.second) * 0.999f); // no knee folds flat
        Vector3 dir = reach.normalized, side = (bow - dir * Vector3.Dot(bow, dir)).normalized;
        float cos = Mathf.Clamp((l.first * l.first + d * d - l.second * l.second) / (2f * l.first * d), -1f, 1f);
        Vector3 newThigh = dir * (l.first * cos) + side * (l.first * Mathf.Sqrt(1f - cos * cos)), newShin = dir * d - newThigh;
        l.upper.rotation = Quaternion.FromToRotation(bow, newThigh) * s * q1;
        l.lower.rotation = Quaternion.FromToRotation(s * (a * shin), newShin) * s * a * q2;
        l.hock.rotation = s * b * q3;
        l.end.rotation = turn;
    }

    private static void Arm(Limb l, float weight)
    {
        if (weight <= 0.001f)
            return;
        Vector3 joint = l.upper.position, bow = l.lower.position - joint, fore = l.end.position - l.lower.position;
        Quaternion q1 = l.upper.rotation, q2 = l.lower.rotation, q3 = l.end.rotation;
        Vector3 to = Vector3.Lerp(l.end.position - joint, l.goal - joint, weight);
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(l.first - l.second) + 0.05f, (l.first + l.second) * 0.995f);
        Quaternion s = Quaternion.FromToRotation(bow + fore, to);
        Vector3 dir = to.normalized, side = s * bow;
        side = (side - dir * Vector3.Dot(side, dir)).normalized;
        float cos = Mathf.Clamp((l.first * l.first + d * d - l.second * l.second) / (2f * l.first * d), -1f, 1f);
        Vector3 newBow = dir * (l.first * cos) + side * (l.first * Mathf.Sqrt(1f - cos * cos)), newFore = dir * d - newBow;
        l.upper.rotation = Quaternion.FromToRotation(s * bow, newBow) * s * q1;
        l.lower.rotation = Quaternion.FromToRotation(s * fore, newFore) * s * q2;
        l.end.rotation = Quaternion.Slerp(q3, l.turn, weight);
    }

    // A clip that jumps, a change from one clip to another, a leg that would have to flip: here it becomes a fast movement instead.
    private static void Calm(Transform[] bones, Quaternion[] last, bool known, float most)
    {
        float least = Mathf.Cos(most * 0.5f * Mathf.Deg2Rad);
        for (int i = 0; i < bones.Length; i++)
        {
            Quaternion q = bones[i].localRotation;
            if (known)
            {
                float d = Mathf.Abs(Quaternion.Dot(q, last[i]));
                if (d < least)
                {
                    q = Quaternion.Slerp(last[i], q, most / (2f * Mathf.Acos(Mathf.Min(d, 1f)) * Mathf.Rad2Deg));
                    bones[i].localRotation = q;
                }
            }
            last[i] = q;
        }
    }

    private static void Add(Transform bone, Quaternion turn) => bone.rotation = turn * bone.rotation;

    // --- the stalk -----------------------------------------------------------------------------------------------------------------
    // Close to the ground, on all fours. For the legs there is a clip, only that they fold. The hands walk by themselves:
    // each one lands a little before the paw of the other side. So they keep the beat of the clip, and stop where it stops.

    private const float Crouch = 0.23f, Forward = 0.17f;    // metres his hips come down, and forward over his hands
    private const float Swings = 0.45f;                     // of a stride a hand is in the air
    private const float Wrist = 0.235f;                     // its joint over the ground when it carries. He stands on his fingers.
    private static readonly Quaternion Palm = new Quaternion(-0.9625f, -0.023f, 0.094f, -0.254f); // the right one, as seen from the body

    // The clips have two strides in one turn. In each the right paw comes down at 0.92 and leaves at 0.44, the left one half a stride later.
    private void Beat()
    {
        AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        float at = now.shortNameHash == MoveHash ? Mathf.Repeat(now.normalizedTime * 2f, 1f) : -1f;
        beats = beatKnown && at >= 0f && beatAt >= 0f ? Mathf.Repeat(at - beatAt + 0.5f, 1f) - 0.5f : 0f;
        beatAt = at;
        beatKnown = true;
    }

    private void Creep(int i, Vector3 at, Vector3 ahead, Vector3 right, float w, float dt)
    {
        Limb l = arms[i], other = arms[1 - i];
        float side = i == 0 ? 1f : -1f, yaw = root.eulerAngles.y;
        if (i == 0)
            cadence += (Mathf.Max(0f, beats) / dt - cadence) * (1f - Mathf.Exp(-dt / 0.15f));
        Vector3 joint = l.upper.position;
        float under = Vector3.Dot(joint - at, ahead);
        l.under = l.printed ? Mathf.Lerp(under, l.under, Mathf.Exp(-dt / 0.15f)) : under;

        // Under his shoulder, and half the way ahead that he makes while it stands there.
        float half = 0.5f * (1f - Swings) / Mathf.Max(0.55f, cadence), lead = Mathf.Clamp(turning * half, -28f, 28f);
        Vector3 home = ahead * (l.under + 0.02f) + right * (side * 0.30f);
        Vector3 to = at + Quaternion.AngleAxis(lead, Vector3.up) * home + Vector3.ClampMagnitude(new Vector3(velocity.x, 0f, velocity.z) * half, 0.42f);
        float toYaw = yaw + lead;
        if (!l.printed)
        {
            // It comes down from where the clip has it.
            l.printed = true;
            l.goes = 0f;
            l.own = true;
            l.printFrom = new Vector3(l.end.position.x, 0f, l.end.position.z);
            l.printFrom.y = LevelAt(at, ahead, right, l.printFrom.x, l.printFrom.z);
            l.printYawFrom = yaw;
            l.printNormal = Vector3.up;
        }
        else if (l.goes < 0f && !still)
        {
            float since = beatAt < 0f ? 1f : Mathf.Repeat(beatAt - (i == 0 ? 0.85f : 0.35f), 1f);
            Vector3 off = l.print - at - home;
            off.y = 0f;
            float away = (l.print - joint).magnitude;
            bool beat = beats > 0f && since < Swings * 0.4f && Speed > 0.15f;
            bool must = other.goes < 0f && (off.magnitude > (beats > 0f && Speed > 0.5f ? 0.62f : 0.36f) || Mathf.Abs(Mathf.DeltaAngle(l.printYaw, yaw)) > 32f) || away > (l.first + l.second + Wrist) * 1.02f;
            if (beat || must)
            {
                l.own = !beat;
                l.goes = 0f;
                l.printFrom = l.print;
                l.printYawFrom = l.printYaw;
            }
        }

        Vector3 place = l.print, normal = l.printNormal;
        float turn = l.printYaw, lift = 0f, flex = 0f, grip = 1f;
        if (l.goes >= 0f)
        {
            if (!still)
                l.goes += l.own ? dt / 0.30f : Mathf.Max(0f, beats) / Swings;
            float t = Mathf.Clamp01(l.goes), s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.92f, t));
            float ground = LevelAt(at, ahead, right, to.x, to.z);
            if (Floor(to.x, to.z, ground, out float y, out Vector3 n))
                to.y = y;
            else
            {
                to.y = ground;
                n = Vector3.up;
            }
            place = Vector3.Lerp(l.printFrom, to, s);
            turn = Mathf.LerpAngle(l.printYawFrom, toYaw, s);
            normal = Vector3.Slerp(l.printNormal, n, s);
            // The wrist goes up first and the fingers trail. It is put down flat and softly.
            float up = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.9f))), 0.7f);
            flex = 46f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.82f));
            lift = 0.09f * up + 0.26f * Mathf.Sin(flex * Mathf.Deg2Rad) - 0.225f * (1f - Mathf.Cos(flex * Mathf.Deg2Rad));
            grip = 1f - 0.45f * up;
            if (t >= 1f)
            {
                l.goes = -1f;
                l.print = to;
                l.printYaw = toYaw;
                l.printNormal = n;
            }
        }
        Quaternion lie = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), 0.7f);
        Vector3 goal = l.goal;
        Quaternion palm = l.turn;
        l.goal = place + Vector3.up * (Wrist + lift);
        l.turn = lie * Quaternion.Euler(0f, turn, 0f) * Quaternion.AngleAxis(flex, Vector3.right) * (i == 0 ? Palm : new Quaternion(Palm.x, -Palm.y, -Palm.z, Palm.w));
        float much = Mathf.SmoothStep(0f, 1f, crawl) * w;
        Arm(l, much);
        l.goal = goal;
        l.turn = palm;
        for (int k = 0; k < fingers.Length; k++)
            if (fingerSide[k] == i)
                fingers[k].localRotation = Quaternion.Slerp(fingers[k].localRotation, fingerStand[k], much * grip);
    }

    private float rears, lifts, leans, restless, pant, tight, hangsLow, stoops;

    // How little room there is before his breast, 0..1. Then he straightens himself and draws back, and neither nose nor claws go into the wall.
    private float Tight(Vector3 at, Vector3 ahead, Vector3 right)
    {
        const float Long = 1.55f, Short = 0.8f;
        Rays++;
        float far = Long;
        int n = Physics.RaycastNonAlloc(at + Vector3.up * 1.35f - ahead * 0.1f, ahead, hits, Long + 0.1f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            if (Mathf.Abs(hits[i].normal.y) < 0.6f && Solid(hits[i]))
                far = Mathf.Min(far, hits[i].distance - 0.1f);
        Vector3 post = Post - at;
        if (Mathf.Abs(Vector3.Dot(post, right)) < 0.4f && Vector3.Dot(post, ahead) > 0f)
            far = Mathf.Min(far, Vector3.Dot(post, ahead) - 0.12f);
        return Mathf.InverseLerp(Long, Short, far);
    }

    // The head goes first, breast and hips follow. In the lean of a curve he keeps his eyes level.
    // "bow": how far he has let himself down on his hands.
    private void Bend(Vector3 ahead, Vector3 right, float bow, float dt)
    {
        float firm = hold * weight;
        bow *= weight;
        bend.Go(Mathf.Clamp(turning * 0.15f + swing * 0.012f, -40f, 40f), 3.4f, 0.8f, dt);
        float t = Time.time, wild = Mathf.Lerp(1f, 0.5f, fours) * (1f - quiet);
        float idleYaw = (Mathf.PerlinNoise(t * 0.33f, seed + 7f) - 0.5f) * 7f * wild, idlePitch = (Mathf.PerlinNoise(seed + 3f, t * 0.41f) - 0.5f) * 5f * wild;
        // His own clock: time multiplied by a changing speed would run wild in a long game.
        pant = Mathf.Repeat(pant + dt * Mathf.Lerp(3.6f, 12.5f, spent), 2f * Mathf.PI);
        float breath = Mathf.Sin(pant) * spent * Mathf.Lerp(2.6f, 0.6f, Mathf.Clamp01(Speed / 5f)) * (1f - quiet);
        idleYaw += (Mathf.PerlinNoise(t * 1.1f, seed + 21f) - 0.5f) * 30f * restless;
        idlePitch += (Mathf.PerlinNoise(seed + 17f, t * 0.95f) - 0.5f) * 26f * restless;
        float yaw = bend.at + twistJolt.at * 0.5f;
        Vector3 u = Vector3.up;
        if (bow > 0f)
        {
            // Of a statue only the flanks move.
            float air = Mathf.Sin(t * 2.1f + seed);
            flanks.localPosition += new Vector3(0f, 0.39f, 0.92f) * (0.013f * bow * air);
            Add(pelvis, Quaternion.AngleAxis(14f * bow, right));
            Add(spine[0], Quaternion.AngleAxis(6f * bow, right));
            Add(spine[1], Quaternion.AngleAxis((6f - 0.5f * air) * bow, right));
            Add(spine[2], Quaternion.AngleAxis(4f * bow, right));
        }
        if (rears > 0f)
        {
            // After somebody on a rock he rears up. The blow must not bend him into the stone, and the claws have to come over its edge.
            Vector3 back = neck[0].position - pelvis.position;
            float over = Mathf.Max(0f, Mathf.Atan2(Vector3.Dot(back, ahead), back.y) * Mathf.Rad2Deg - Mathf.Lerp(45f, 2f, rears)) * 1.25f * weight;
            Add(spine[0], Quaternion.AngleAxis(-0.30f * over, right));
            Add(spine[1], Quaternion.AngleAxis(-0.35f * over, right));
            Add(spine[2], Quaternion.AngleAxis(-0.35f * over, right));
            foreach (Limb l in arms) Add(l.upper, Quaternion.AngleAxis(-34f * lifts * weight, right));
        }
        if (tight > 0.01f)
        {
            Vector3 back = neck[0].position - pelvis.position;
            float over = Mathf.Max(0f, Mathf.Atan2(Vector3.Dot(back, ahead), back.y) * Mathf.Rad2Deg - Mathf.Lerp(50f, 12f, tight)) * weight;
            for (int i = 0; i < 3; i++) Add(spine[i], Quaternion.AngleAxis(-0.33f * over, right));
            foreach (Limb l in arms) Add(l.upper, Quaternion.AngleAxis(22f * tight * weight, right)); // The hands stay at his sides.
        }
        if (raised > 0f)
        {
            // Off a cart or a bench he does not take it with his muzzle in the ground below.
            Vector3 back = neck[2].position - pelvis.position;
            float far = new Vector2(back.x, back.z).magnitude, now = Mathf.Atan2(back.y, far);
            // His muzzle hangs a foot and a half below his skull, and the thing has to come over the side of the cart.
            float over = table + 0.2f + 0.4f * Mathf.InverseLerp(0.2f, 0.6f, table - root.position.y);
            float wants = Mathf.Asin(Mathf.Clamp((over - pelvis.position.y) / Mathf.Max(0.3f, back.magnitude), -1f, 1f));
            float up = Mathf.Clamp((wants - now) * Mathf.Rad2Deg, 0f, 60f) * Mathf.SmoothStep(0f, 1f, raised) * weight;
            for (int i = 0; i < 3; i++) Add(spine[i], Quaternion.AngleAxis(-0.36f * up, right));
        }
        // Away from the light: the head aside, the back up and away from it.
        float shies = Mathf.SmoothStep(0f, 1f, shade) * weight * Mathf.InverseLerp(0.8f, 0.4f, fours);
        if (shies > 0f)
        {
            yaw -= 75f * shies;
            for (int i = 0; i < 3; i++) Add(spine[i], Quaternion.AngleAxis(-9f * shies, right));
        }
        Add(spine[0], Quaternion.AngleAxis(yaw * 0.10f * firm, u) * Quaternion.AngleAxis(0.05f + (idlePitch * 0.12f + jolt.at * 0.15f) * firm, right));
        Add(spine[1], Quaternion.AngleAxis((yaw * 0.13f + idleYaw * 0.10f) * firm, u) * Quaternion.AngleAxis(0.05f + (breath * 0.4f + jolt.at * 0.2f) * firm, right));
        Add(spine[2], Quaternion.AngleAxis((yaw * 0.15f + idleYaw * 0.15f) * firm, u) * Quaternion.AngleAxis((breath * 0.6f + idlePitch * 0.15f + jolt.at * 0.2f) * firm, right));
        float even = -roll.at * 0.75f * firm, lift = -pitch.at * 0.55f * firm;
        if (bow > 0f) // The head hangs lower than the shoulders and looks straight ahead.
            lift -= Mathf.Clamp(-3f - Mathf.Asin(Mathf.Clamp((neck[2].rotation * Vector3.up).y, -1f, 1f)) * Mathf.Rad2Deg, -20f, 65f) * bow;
        for (int i = 0; i < 3; i++)
        {
            float part = i == 0 ? 0.28f : i == 1 ? 0.32f : 0.40f;
            Add(neck[i], Quaternion.AngleAxis((yaw * 0.62f + idleYaw * 0.75f) * part * firm, u) * Quaternion.AngleAxis(even * part, ahead) *
                Quaternion.AngleAxis((lift + (idlePitch * 0.7f - breath * 0.8f + jolt.at * 0.45f) * firm) * part, right));
        }
    }

    // A heavy thing that trails. Stiff at the root, every further joint comes a little later than the one before it.
    // In the gallop it flows behind him, no higher than the line of his back.
    private void Tail(Vector3 ahead, float dt)
    {
        int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 8);
        float h = dt / n, beat = Mathf.Min(dt * 60f, 3f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = (i < 5 ? tail[i + 1].position : tail[i].TransformPoint(tailEnd)) - tail[i].position;
            tailRest[i] = way.normalized;
            tailTurn[i] = tail[i].rotation;
        }
        Vector3 back = (pelvis.position - spine[2].position).normalized, right = Vector3.Cross(Vector3.up, ahead), before = Vector3.zero, pull = accel * -0.010f;
        float over = Mathf.Max(back.y, -0.1f) + 0.06f, firm = weight * hold;
        Quaternion hangs = Quaternion.AngleAxis(-24f * creeping - 48f * hangsLow * (1f - creeping), right);
        for (int i = 0; i < 6; i++)
        {
            Vector3 rest = hangs * tailRest[i];
            rest = (rest - right * (Vector3.Dot(rest, right) * Mathf.Min(0.15f * i, 0.5f))).normalized; // it is too heavy to wag
            Vector3 to = (rest + pull * (0.4f + 0.12f * i)).normalized, p = tailAt[i], v = tailSpeed[i];
            if (fours > 0f && to.y > over)
            {
                float flat = Mathf.Sqrt(Mathf.Max(1e-4f, to.x * to.x + to.z * to.z)), wide = Mathf.Sqrt(Mathf.Max(0f, 1f - over * over)) / flat;
                to = Vector3.Lerp(to, new Vector3(to.x * wide, over, to.z * wide), fours).normalized;
                rest = to;
            }
            if (!tailKnown)
            {
                p = to;
                v = Vector3.zero;
            }
            float w = Mathf.Lerp(4.4f, 2.1f, i / 5f) * 2f * Mathf.PI;
            for (int k = 0; k < n; k++)
            {
                v += (w * w * (to - p) - 2f * 0.9f * w * v) * h;
                p += v * h;
            }
            p = Vector3.RotateTowards(rest, p, (10f + 5f * i) * Mathf.Deg2Rad, 0f).normalized;
            if (i > 0) // never a hook
                p = Vector3.RotateTowards(before, p, 14f * Mathf.Deg2Rad, 0f).normalized;
            tailAt[i] = p;
            tailSpeed[i] = v;
            before = p;
            Transform b = tail[i];
            b.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(tailRest[i], p), firm) * tailTurn[i];
            Quaternion q = b.localRotation;
            if (tailKnown)
                b.localRotation = q = Quaternion.RotateTowards(tailPose[i], q, 7.5f * beat);
            tailPose[i] = q;
        }
        tailKnown = true;
    }

    // The long hair hangs behind and swings on when he stops.
    private void Hair(float dt)
    {
        Vector3 rest = spine[2].position;
        if (furRest == Vector3.zero || (rest - furRest).sqrMagnitude > 4f)
        {
            furAt = furSpeed = Vector3.zero;
            furRest = rest;
        }
        Vector3 goes = (rest - furRest) / dt, to = Vector3.ClampMagnitude(-goes * 0.0032f, 0.03f);
        furRest = rest;
        int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.012f), 1, 8);
        float w = 2.9f * 2f * Mathf.PI, h = dt / n;
        for (int k = 0; k < n; k++)
        {
            furSpeed += (w * w * (to - furAt) - 2f * 0.3f * w * furSpeed) * h;
            furAt += furSpeed * h;
        }
        furAt = Vector3.ClampMagnitude(furAt, 0.05f);
        hairForce.SetVector(FurForce, furAt * weight);
        foreach (Renderer r in hair)
            if (r.isVisible) r.SetPropertyBlock(hairForce);
    }
}
