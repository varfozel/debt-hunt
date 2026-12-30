using System.Collections.Generic;
using DebtHunt.World;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.Art
{
    // The own hands, the thing in them and the torch. Everything is posed in real metres of the eye and drawn at two fifths
    // of that around it: the picture stays the same, but nothing leaves the capsule of the player, so no wall can cut it.
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class PrototypeHands : MonoBehaviour
    {
        const float Size = .4f, Glass = .7f;
        const float ThrowTime = .42f, UseTime = .4f, ChopTime = .58f, ReachTime = .42f, Hit = .5f;

        // Fist and haft in a blow of the axe: up and back, down across the view, slowly home.
        static readonly float[] BlowAt = {0, .15f, .275f, .375f, Hit, .62f, .78f, 1};
        static readonly Vector3[] BlowFist = {
            new Vector3(.235f, -.25f, .42f), new Vector3(.29f, -.15f, .36f), new Vector3(.335f, .01f, .3f),
            new Vector3(.28f, .02f, .4f), new Vector3(.075f, -.25f, .55f), new Vector3(-.005f, -.36f, .5f),
            new Vector3(.12f, -.34f, .45f), new Vector3(.235f, -.25f, .42f)};
        static readonly Vector3[] BlowHaft = {
            new Vector3(.1f, .84f, .54f), new Vector3(.12f, .98f, .1f), new Vector3(.12f, .84f, -.53f),
            new Vector3(.05f, .97f, -.1f), new Vector3(-.16f, .56f, .81f), new Vector3(-.3f, .1f, .95f),
            new Vector3(-.1f, .52f, .84f), new Vector3(.1f, .84f, .54f)};
        // Fist and thumb behind something that already flies.
        static readonly float[] ThrowAt = {0, .18f, .38f, .66f, 1};
        static readonly Vector3[] ThrowFist = {
            new Vector3(.2f, -.22f, .42f), new Vector3(.17f, -.07f, .54f), new Vector3(.1f, -.07f, .62f), new Vector3(.03f, -.25f, .57f),
            new Vector3(.13f, -.45f, .43f)};
        static readonly Vector3[] ThrowThumb = {
            new Vector3(-.16f, .86f, .48f), new Vector3(-.75f, .6f, .2f), new Vector3(-.96f, .25f, .05f), new Vector3(-.9f, .35f, .2f),
            new Vector3(-.6f, .6f, .5f)};

        PlayerController motor;
        PlayerInventory inventory;
        PlayerFlashlight torch;
        PlayerHealth health;
        NetworkPlayerSetup setup;
        PlayerCamera eyes;
        Transform space, thing, lamp, glass, arms;
        Hand left, right;
        Mesh glove;
        Material[] worn = System.Array.Empty<Material>();
        LootItem held;
        HeldPose pose;
        readonly List<MeshRenderer> originals = new List<MeshRenderer>();
        Quaternion previous;
        Vector3 feet, course, rail;
        Vector3 speed, drag, dragSpeed; // the arms are a weight on springs: they stay behind when he starts, stops, jumps
        Vector2 sway, swaySpeed;        // or turns, and come a little too far when he is done
        float[] spearhead; // fingers of the left hand on the shaft
        int stack;
        float cycle, pace, sprint, run, spent, crouch, lift, fell, landing, air, stow, lit, support, leaning;
        Vector3 hurry; // degrees by which the thing turns when he runs with it
        float kick, toss, use, chop, reach, grasp, graspRun, clicked = -9, dropped = -9, touched = -9;
        bool vaults, charged, throws, free, struck;

        // A heavy thing in both arms: how much of it is there, how far up it is, how long it still goes down.
        float load, hoist, leave, sought;
        string heldName = "";
        CampaignScenery.Passing passing; // where what he lays down will stand
        Vector3 loadRest, layAt;
        Quaternion layTurn = Quaternion.identity;
        // Work with both hands. Put: what he had in the right hand is out of the way.
        float task, put, workPhase, workStrain;
        Labor work;
        Vector3 workAt, workHand;
        Quaternion facing = Quaternion.identity; // of the arms at work, against the view
        CampaignLabor.Prop prop;
        Camera view;
        bool Loaded => thing && pose.grip == Grip.Arms;

        // One side. The place of the fist, the way its thumb points and how far the elbow swings out: 0 hangs, 90 aside.
        // Metres, directions and degrees of the eye.
        sealed class Hand
        {
            public readonly int side;
            public Transform glove;
            public Arm arm;
            public Vector3 at, axis;
            public float elbow, curl, empty = 1, free = 1, rest, light, touch, brace, shaft;
            public float[] round; // how far every finger is closed around the thing it holds

            public Hand(int side)
            {
                this.side = side;
                Rest(out at, out axis, out curl);
            }

            public Vector3 LightAt => new Vector3(side * Torchlight.Fist.x, Torchlight.Fist.y, Torchlight.Fist.z);
            // Along the tube of the torch. It stands upright, a little towards the middle.
            public Vector3 LightAxis => new Vector3(-side * Mathf.Sin(Torchlight.Lean * Mathf.Deg2Rad), Mathf.Cos(Torchlight.Lean * Mathf.Deg2Rad), 0);
            public Vector3 TouchAt => new Vector3(side * .1f, -.16f, .56f);
            public Vector3 TouchAxis => new Vector3(side * -.85f, .3f, .4f).normalized;
            public Vector3 LeanAxis => new Vector3(side * -.92f, .12f, .36f).normalized;

            // A real arm knows where its elbow is comfortable. The poses that never change are thought through once.
            public void Learn()
            {
                if (side < 0) round = arm.Around(Torch.Radius, Torchlight.Thumb);
                Rest(out var place, out var thumb, out _);
                elbow = rest = arm.Ease(place, thumb, 1);
                light = arm.Ease(LightAt, LightAxis, 0);
                touch = arm.Ease(TouchAt, TouchAxis, 1);
                brace = arm.Ease(new Vector3(side * .19f, -.36f, .55f), LeanAxis, 1);
            }

            // Empty hands hang and swing below the picture, the thumb in front, the palm to the thigh.
            public void Rest(out Vector3 place, out Vector3 thumb, out float fingers)
            {
                place = new Vector3(side * .25f, -.74f, .2f);
                thumb = new Vector3(side * -.3f, .35f, .89f).normalized;
                fingers = .38f;
            }

            // In a jump or a fall both arms come up.
            public Vector3 Raised => new Vector3(side * .25f, -.29f, .36f);
            public Vector3 RaisedAxis => new Vector3(side * -.35f, .85f, .4f).normalized;
        }

        public void Setup(PrototypeLocalSession session) =>
            Setup(session.player, session.sleeve, session.leather, session.trim);

        public void Setup(PlayerController player, Material sleeve, Material leather, Material trim, MeshRenderer production=null)
        {
            motor = player;
            inventory = motor.GetComponent<PlayerInventory>();
            torch = motor.GetComponent<PlayerFlashlight>();
            health = motor.GetComponent<PlayerHealth>();
            setup = motor.GetComponent<NetworkPlayerSetup>();
            eyes = GetComponent<PlayerCamera>();
            previous = transform.rotation;
            feet = motor.transform.position;
            space = new GameObject("Hands").transform;
            space.SetParent(transform, false);
            space.localScale = Vector3.one * Size;
            if (!production) glove = FieldGlove.Build();
            var mesh = production ? production.GetComponent<MeshFilter>().sharedMesh : glove;
            var materials = production ? production.sharedMaterials : new[] {sleeve, leather, trim};
            if (production)
            {
                // In daylight it looks like a machine. Until there are real arms it is old dark leather that shines nowhere.
                worn = new Material[materials.Length];
                for (int i = 0; i < worn.Length; i++)
                {
                    if (!materials[i]) continue;
                    worn[i] = new Material(materials[i]) {name = "Worn glove"};
                    worn[i].SetColor("_BaseColor", new Color(.3f, .27f, .25f));
                    worn[i].SetFloat("_Smoothness", .28f);
                }
                materials = worn;
            }
            Hand Side(string label, int side)
            {
                var hand = new Hand(side) {glove = new GameObject(label).transform};
                hand.glove.SetParent(space, false);
                hand.glove.localScale = new Vector3(side, 1, 1);
                hand.glove.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = hand.glove.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return hand;
            }
            left = Side("Left glove", -1);
            right = Side("Right glove", 1);
            if (!torch) return;
            lamp = Torch.Build(space);
            lamp.gameObject.SetActive(false);
            // Seen from the eye it is exactly behind the drawn glass, but as far aside as a real torch, so shadows stay deep.
            glass = new GameObject("Glass").transform;
            glass.SetParent(space, false);
        }

        // Real arms instead of the gloves as soon as the kit has them. Asked once, by the bodies.
        internal void Wear(int person)
        {
            string label = CampaignBodies.Kind("Arms_", person);
            if (arms || !space || label == null) return;
            arms = CampaignKit.Place(label, space, space.position, space.rotation);
            foreach (var box in arms.GetComponentsInChildren<Collider>(true)) Destroy(box);
            foreach (var anim in arms.GetComponentsInChildren<Animator>(true)) anim.enabled = false;
            var bones = CampaignBodies.Bones(arms);
            if (!Arm.Fits(bones, "Left", "L") || !Arm.Fits(bones, "Right", "R"))
            {
                Debug.LogWarning(label + " has other bones than the bodies. The gloves stay.");
                arms.gameObject.SetActive(false);
                return;
            }
            Vector3 l = bones["LeftUpperArm"].position, r = bones["RightUpperArm"].position;
            arms.localRotation = CampaignBodies.Upright(arms, l + r - bones["LeftHand"].position - bones["RightHand"].position, r - l);
            l = space.InverseTransformPoint(bones["LeftUpperArm"].position);
            r = space.InverseTransformPoint(bones["RightUpperArm"].position);
            arms.localPosition += new Vector3(0, -.23f, -.05f) - (l + r) * .5f;
            left.arm = new Arm(space, bones, "Left", "L", -1);
            right.arm = new Arm(space, bones, "Right", "R", 1);
            foreach (var skin in arms.GetComponentsInChildren<Renderer>(true))
            {
                skin.shadowCastingMode = ShadowCastingMode.Off;
                // The bones move far away from the pose the mesh was measured in.
                if (skin is SkinnedMeshRenderer s) s.localBounds = new Bounds(Vector3.zero, Vector3.one * 6);
            }
            var group = arms.GetComponentInChildren<LODGroup>();
            if (group) group.ForceLOD(0);
            left.glove.gameObject.SetActive(false);
            right.glove.gameObject.SetActive(false);
            left.Learn();
            right.Learn();
            if (thing) Grasp();
        }

        // Asked once per thing: how both hands lie on it.
        void Grasp()
        {
            if (!right.arm.Real()) return;
            right.round = null;
            if (pose.grip == Grip.Arms) { grasp = right.rest; hurry = Vector3.zero; return; }
            grasp = right.arm.Ease(pose.fist, pose.axis, 0);
            // What he runs with he takes to the body, the elbow down beside the ribs. A handle turns with the forearm.
            hurry = pose.grip == Grip.Handle ? Runner.Handle : pose.grip == Grip.Shaft ? Runner.Haft : Vector3.zero;
            graspRun = right.arm.Ease(pose.fist + Runner.Closer, Quaternion.Euler(hurry) * pose.axis, 0);
            right.round = null;
            if (pose.grip == Grip.Palm)
            {
                // It lies on the hand, however the hand lies.
                var palm = right.arm.Palm(pose.fist, pose.axis, grasp);
                pose.seen = palm * pose.seen;
                right.round = right.arm.Under(pose, grasp);
            }
            else if (pose.round > 0) right.round = right.arm.Around(pose.round, pose.grip == Grip.Handle ? pose.thumb : pose.curl);
            if (Second == 0) return;
            bool blow = pose.reach <= 0;
            var haft = blow ? BlowHaft[4].normalized : pose.axis;
            left.shaft = left.arm.Ease((blow ? BlowFist[4] : pose.fist) + haft * Second, haft, 0);
            spearhead = left.arm.Around(pose.round, .8f);
        }

        // Where the other hand takes hold: further along the shaft of the spear, or below the first one when the axe comes down.
        float Second => pose.reach > 0 ? pose.reach : held is AxeItem && pose.round > 0 ? -.098f : 0;

        // Copy only visible geometry. The inventory still owns pickup, use, physics and drop.
        void Equip(LootItem item)
        {
            Uncover();
            leave = 0;
            var places = CampaignState.Active ? CampaignState.Active.Scenery : null;
            // It has come to its place: from here on that one is seen.
            if (places && heldName.Length > 0) places.Arrive(passing ?? places.Claim(heldName, motor.transform.position));
            passing = null;
            heldName = "";
            if (thing)
            {
                thing.gameObject.SetActive(false);
                Destroy(thing.gameObject);
                thing = null;
            }
            held = null;
            lift = 1;
            chop = 0;
            struck = false;
            if (!item) return;
            held = item;
            heldName = CampaignState.Clean(item);
            stack = item.StackCount;
            thing = HeldPose.Copy(item, space, originals, out pose);
            foreach (var source in originals) source.forceRenderingOff = true;
            throws = item is FlareItem || CampaignState.Is(item, "Loot_") && !CampaignState.Is(item, "Loot_MilitaryCase");
            charged = item is HuntingWeaponItem spear && spear.Ready;
            Grasp();
            if (Loaded) { Lifts(); return; }
            if (places) places.Take(heldName, motor.transform.position, pose, out _, out _);
            right.at = pose.fist;
            right.axis = pose.axis;
            right.elbow = grasp;
            right.curl = pose.curl;
            right.empty = 0;
        }

        void Uncover()
        {
            foreach (var source in originals)
                if (source) source.forceRenderingOff = false;
            originals.Clear();
        }

        void Change()
        {
            if (toss > 0 || use > 0) return;
            bool lost = !ReferenceEquals(held, null) && (!held || !held.IsInInventory);
            if (leave > 0) return;
            if (Loaded && (lost || !ReferenceEquals(held, inventory.SelectedItem)))
            {
                leave = 1;
                return;
            }
            if (chop > 0 && !(lost && dropped > clicked))
            {
                // The axe that hit is not his any more, but it is seen until it lands.
                if (lost && thing && 1 - chop > Hit) thing.gameObject.SetActive(false);
                return;
            }
            var selected = inventory.SelectedItem;
            if (ReferenceEquals(held, selected))
            {
                struck = false;
                if (!selected) return;
                bool less = selected.StackCount < stack && Time.time - clicked < .8f;
                stack = selected.StackCount;
                if (!less) return;
                use = 1;
                Tell(NetworkPlayerSetup.Use);
                return;
            }
            // A seal is broken with E. The blow that did it has to be seen too.
            if (lost && held is AxeItem && !struck && Time.time - touched < .8f)
            {
                Strike();
                return;
            }
            if (!lost || held is AxeItem || clicked < dropped || Time.time - clicked > .8f)
            {
                Equip(selected);
                return;
            }
            // It left the hand right after a click: thrown or used up. The hand finishes its movement first.
            if (throws)
            {
                Equip(null);
                toss = 1;
                Tell(NetworkPlayerSetup.Throw);
            }
            else
            {
                Uncover();
                held = null;
                use = 1;
                Tell(NetworkPlayerSetup.Use);
            }
        }

        void Strike()
        {
            chop = 1;
            struck = true;
            Tell(NetworkPlayerSetup.Chop);
        }

        void Tell(byte gesture)
        {
            if (setup) setup.Show(gesture);
        }

        void LateUpdate()
        {
            if (!inventory) return;
            float dt = Time.deltaTime;
            Clicks();
            Change();
            if (dt <= 0) return;
            Motion(dt);
            Climb(dt);
            // Dead hands, hands on the cart, on the binoculars and under the blanket are out of the picture.
            bool away = stow >= 1 || CampaignToil.Close;
            if (space.gameObject.activeSelf == away) space.gameObject.SetActive(!away);
            if (!away) Pose(dt);
            if (!away) Ends();
            if (!away) Posed?.Invoke(this);
        }

        // The last word on every pose: where a sleeve is cut is never seen.
        void Ends()
        {
            if (!view) view = GetComponent<Camera>();
            float tall = 1.05f * Mathf.Tan((view ? view.fieldOfView : 60) * .5f * Mathf.Deg2Rad), wide = tall * Mathf.Max(1.78f, view ? view.aspect : 1.78f);
            float near = (view ? view.nearClipPlane : .03f) / Size;
            left.arm?.Hide(space.localRotation, wide, tall, near);
            right.arm?.Hide(space.localRotation, wide, tall, near);
        }

        // For the tests: after every frame in which the arms were drawn.
        internal static System.Action<PrototypeHands> Posed;
        internal bool Rim(int side, Vector3[] cut, out Vector3 elbow, out Vector3 wrist)
        {
            elbow = wrist = default;
            var arm = side < 0 ? left.arm : right.arm;
            if (!arm.Real()) return false;
            arm.Rim(cut, out elbow, out wrist);
            return true;
        }
        // For the tests: how far the skin of the palm is from where it should lie on the heavy thing, metres: off it (less than nothing: in it) and
        // along it, and how many degrees the hand is turned against it.
        internal bool Rests(int side, out string kind, out bool known, out float off, out float along, out float turned)
        {
            off = along = turned = 0;
            kind = pose.kind;
            known = CampaignGrips.Fits(kind, pose.Half);
            var arm = side < 0 ? left.arm : right.arm;
            if (!thing || !Loaded || leave > 0 || hoist < 1 || load < 1 || !arm.Real()) return false;
            if (!known) return true;
            var palm = CampaignGrips.Palm(kind, side, true, pose.near);
            var way = thing.localRotation * Quaternion.Inverse(pose.turn);
            var middle = thing.localPosition + thing.localRotation * (pose.box.center * thing.localScale.x);
            arm.Fist(out var fist, out var hand);
            var gap = fist - (middle + way * palm.at);
            var into = way * CampaignGrips.Into(kind, side, true);
            off = -Vector3.Dot(gap, into);
            along = (gap + into * off).magnitude;
            turned = Quaternion.Angle(hand, way * palm.Fist);
            return true;
        }
        // For the tests: is a finger of this hand inside the picture?
        internal bool Shows(int side) => (side < 0 ? left.arm : right.arm).Seen(view ? view : GetComponent<Camera>());
        internal bool Draws => thing && thing.gameObject.activeInHierarchy;
        internal string Doing => $"load {load:0.00} hoist {hoist:0.00} leave {leave:0.00} task {task:0.00} {work} reach {reach:0.00} toss {toss:0.00} use {use:0.00} chop {chop:0.00} run {run:0.00} air {air:0.00} lean {leaning:0.00} lit {lit:0.00} stow {stow:0.00} thing {(held ? held.name : "-")}";

        void Clicks()
        {
            var state = CampaignState.Active;
            bool busy = (health && health.IsDead) || (eyes && eyes.Glass.HasValue) || (state && state.CartPuller == motor.transform) ||
                CampaignBodies.Resting;
            stow = Mathf.MoveTowards(stow, busy ? 1 : 0, Time.deltaTime * 3.4f);
            // The click that only catches the cursor again is not a blow.
            bool now = !busy && Cursor.lockState == CursorLockMode.Locked && !CampaignMenu.Open;
            if (now && free)
            {
                if (Input.GetKeyDown(KeyCode.G)) dropped = Time.time;
                if (Input.GetMouseButtonDown(0))
                {
                    clicked = Time.time;
                    if (held is AxeItem && chop <= .2f) Strike();
                }
                if (Input.GetKeyDown(KeyCode.E) && reach <= 0 && Touches())
                {
                    reach = 1;
                    touched = Time.time;
                    Tell(NetworkPlayerSetup.Use);
                }
            }
            free = now;
        }

        bool Touches() => Physics.Raycast(transform.position, transform.forward, out var hit, 2.5f) &&
            hit.collider.GetComponentInParent<IInteractable>() != null;

        void Motion(float dt)
        {
            float blend = 1 - Mathf.Exp(-12 * dt);
            var turn = (Quaternion.Inverse(previous) * transform.rotation).eulerAngles;
            previous = transform.rotation;
            var step = motor.transform.position - feet;
            feet = motor.transform.position;
            float sink = -step.y / dt;
            step.y = 0;
            float fast = step.magnitude / dt;
            bool jumped = fast > 14;
            if (jumped) fast = sink = 0;
            Lag(dt, new Vector2(-Mathf.DeltaAngle(0, turn.y), Mathf.DeltaAngle(0, turn.x)) / dt,
                jumped ? speed : step / dt + (motor.IsGrounded || motor.IsVaulting ? Vector3.zero : Vector3.down * sink));
            if (!motor.IsVaulting) course = fast > 1 ? step / (fast * dt) : motor.transform.forward;
            pace = Mathf.Lerp(pace, motor.IsGrounded && !motor.IsVaulting ? Mathf.Clamp01(fast / 3) : 0, blend);
            sprint = Mathf.Lerp(sprint, motor.IsSprinting ? pace : 0, blend);
            // The arms begin to pump with the first two steps and take a little longer to sink. In a jump out of a run they stay up.
            bool runs = motor.IsSprinting && !motor.IsVaulting && (motor.IsGrounded ? pace > .3f : run > 0);
            run = Mathf.MoveTowards(run, runs ? 1 : 0, dt / (runs ? Runner.Begins : Runner.Ends));
            spent = Mathf.Lerp(spent, Mathf.InverseLerp(.45f, .08f, motor.StaminaNormalized), 1 - Mathf.Exp(-2 * dt));
            crouch = Mathf.Lerp(crouch, motor.IsCrouching ? 1 : 0, blend);
            air = Mathf.MoveTowards(air, motor.IsGrounded ? 0 : 1, dt * (motor.IsGrounded ? 6 : 2.5f));
            // The count of the steps. Head and sound follow it too, so nothing beats against anything.
            cycle = motor.Stride * Mathf.PI;
            // The harder he comes down, the lower the hands go. A step down is no landing.
            if (!motor.IsGrounded) fell = Mathf.Max(fell, sink);
            else
            {
                if (fell > 3.2f) landing = Mathf.Clamp01((fell - 1.5f) / 7);
                fell = 0;
            }
            landing *= Mathf.Exp(-10 * dt);
            if (toss <= 0 && use <= 0) lift = Mathf.MoveTowards(lift, 0, dt * 4);
            Works(dt);
            load = Mathf.MoveTowards(load, Loaded && (leave <= 0 || leave > .2f) ? 1 : 0, dt * 5);
            if (leave > 0 && (leave = Mathf.MoveTowards(leave, 0, dt / NetworkPlayerSetup.SetDownTime)) <= 0) Equip(inventory.SelectedItem);

            if (held is HuntingWeaponItem spear)
            {
                bool ready = spear.Ready;
                if (charged && !ready) kick = 1;
                charged = ready;
            }
            kick *= Mathf.Exp(-8.5f * dt);
            toss = Mathf.MoveTowards(toss, 0, dt / ThrowTime);
            chop = Mathf.MoveTowards(chop, 0, dt / ChopTime);
            reach = Mathf.MoveTowards(reach, 0, dt / ReachTime);
            if (use <= 0) return;
            use = Mathf.MoveTowards(use, 0, dt / UseTime);
            if (use > 0) return;
            Equip(null);
            // It went down out of the picture with the thing, and that is where it stays.
            right.Rest(out right.at, out right.axis, out right.curl);
            right.elbow = right.rest;
            right.empty = 1;
        }

        // What he carries is as slow as it is heavy.
        void Lag(float dt, Vector2 turning, Vector3 now)
        {
            float heavy = thing ? pose.weight : 0;
            float quick = Mathf.Lerp(15, 9.5f, heavy), damp = 2 * Mathf.Lerp(.62f, .5f, heavy) * quick;
            var pushed = Quaternion.Inverse(motor.transform.rotation) * (now - speed);
            speed = now;
            dragSpeed -= Vector3.ClampMagnitude(pushed, 9) * Mathf.Lerp(.075f, .12f, heavy);
            turning = Vector2.ClampMagnitude(turning, 240) * Mathf.Lerp(1, 1.35f, heavy);
            for (float left = Mathf.Min(dt, .12f); left > 0; left -= .012f)
            {
                float t = Mathf.Min(left, .012f);
                swaySpeed += ((turning - sway) * (quick * quick) - swaySpeed * damp) * t;
                sway += swaySpeed * t;
                dragSpeed += (drag * -(quick * quick) - dragSpeed * damp) * t;
                drag += dragSpeed * t;
            }
            drag = Vector3.ClampMagnitude(drag, .07f);
        }

        // Over a rail or a log. It is felt once, then both hands stay on it until he is past.
        void Climb(float dt)
        {
            if (motor.IsVaulting && !vaults)
            {
                rail = CampaignBodies.Rail(motor.transform.position, course);
                Tell(NetworkPlayerSetup.Vault);
            }
            vaults = motor.IsVaulting;
            bool ahead = vaults && transform.InverseTransformPoint(rail).z > .1f;
            leaning = Mathf.MoveTowards(leaning, ahead ? 1 : 0, dt * (ahead ? 9 : 5));
        }

        // Who does not want his head to bob does not want arms that pump before his eyes either.
        float Calm => eyes && !eyes.EnableHeadBob ? .45f : 1;

        // Steps, breath and the turn of the head. The same for both hands, one step apart: an arm is furthest back when the
        // foot of its side comes down.
        // An arm that runs has the steps already (pumps). One that carries something holds it still in a run.
        void Drift(int side, float pumps, out Vector3 move, out Quaternion turn)
        {
            float calm = eyes && !eyes.EnableHeadBob ? .35f : 1, own2 = 1 - pumps;
            float swing = side * -Mathf.Cos(cycle) * pace * (1 - Runner.Still * sprint) * calm * own2;
            float bob = Mathf.Cos(cycle * 2 - .5f) * pace * calm * (1 + Runner.Jolt * sprint);
            // The two arms are not one piece.
            float own = eyes && !eyes.EnableHeadBob ? .4f : 1 + side * .12f;
            var behind = drag * own;
            move = new Vector3(
                side * .015f * swing + sway.x * .0001f * own,
                .0057f * Mathf.Sin(Time.time * 2 + side * .6f) + .0095f * bob + .0115f * swing + .015f * crouch
                    + sway.y * .00008f * own - .05f * landing - .5f * stow * stow,
                .028f * swing) + behind;
            turn = Quaternion.Euler(6 * swing + 9 * landing + sway.y * .018f * own + 25 * stow - 210 * behind.y - 110 * behind.z,
                side * -4 * sprint * own2 - sway.x * .014f * own + 90 * behind.x, 4 * swing + sway.x * .02f * own - 160 * behind.x);
        }

        static float Ease(float t) => Mathf.SmoothStep(0, 1, t);

        void Pose(float dt)
        {
            float follow = 1 - Mathf.Exp(-11 * dt);
            // With both hands full it hangs on the chest.
            bool burns = torch && torch.IsOn && !Loaded && task <= 0;
            bool full = thing && !Loaded;
            lit = Mathf.MoveTowards(lit, burns && stow < .5f ? 1 : 0, dt * 4.5f);
            bool both = full && lift < .4f && !burns && (pose.reach > 0 || chop > .2f && Second != 0);
            support = Mathf.MoveTowards(support, both ? 1 : 0, dt * (both && pose.reach <= 0 ? 8 : 4));

            // Right hand: the thing decides where it is.
            Vector3 at, axis;
            float elbow, curl, empty;
            if (toss > 0)
            {
                // The thing already flies. The arm follows it, opens and sinks.
                float t = 1 - toss;
                right.at = Path(ThrowAt, ThrowFist, t) + (pose.fist - ThrowFist[0]) * (1 - t);
                right.axis = Path(ThrowAt, ThrowThumb, t).normalized;
                right.elbow = Mathf.Lerp(grasp, right.rest, t);
                right.empty = Ease(t * 5);
                right.curl = Mathf.Lerp(Mathf.Lerp(pose.curl, .06f, Ease(t * 4)), .38f, Ease(t * 2 - 1));
            }
            else
            {
                if (full) { at = pose.fist; axis = pose.axis; elbow = grasp; curl = pose.curl; }
                else
                {
                    right.Rest(out at, out axis, out curl);
                    elbow = right.rest;
                    at = Vector3.Lerp(at, right.Raised, air);
                    axis = Vector3.Slerp(axis, right.RaisedAxis, air);
                }
                right.at = Vector3.Lerp(right.at, at, follow);
                right.axis = Vector3.Slerp(right.axis, axis, follow);
                right.elbow = Mathf.Lerp(right.elbow, elbow, follow);
                right.curl = Mathf.Lerp(right.curl, curl, follow);
                right.empty = Mathf.Lerp(right.empty, full ? 0 : 1, follow);
            }
            // A hand that has just let go of something needs a moment before it runs, one that takes something is there at once.
            bool idle = !full && toss <= 0;
            right.free = Mathf.MoveTowards(right.free, idle ? 1 : 0, dt * (idle ? 4 : 10));
            float jog = Ease(run), pumps = right.arm.Real() ? jog * Ease(right.free) : 0;
            Drift(1, pumps, out var move, out var turn);
            var jogs = pumps > 0 ? right.arm.Run(cycle, spent, Calm, move, turn) : default;
            if (full) Carry(jog, ref move, ref turn);
            at = right.at;
            axis = right.axis;
            elbow = full && pose.reach <= 0 ? Mathf.Lerp(right.elbow, graspRun, jog) : right.elbow;
            curl = right.curl;
            empty = right.empty;
            if (chop > 0)
            {
                float t = 1 - chop;
                at = Path(BlowAt, BlowFist, t);
                // The edge leads, whichever way the haft points.
                var edge = Vector3.Lerp(HeldPose.Edge, new Vector3(0, -.35f, .94f), Ease(5 * Mathf.Min(t, 1 - t)));
                turn = turn * Quaternion.LookRotation(Path(BlowAt, BlowHaft, t), edge) *
                    Quaternion.Inverse(Quaternion.LookRotation(pose.axis, HeldPose.Edge));
            }
            float touch = Mathf.Sin(Mathf.PI * (1 - reach));
            bool other = full && lit < .5f && support < .5f;
            if (reach > 0 && !other)
            {
                Touch(right, full, touch, ref at, ref axis, ref elbow, ref curl, ref empty, ref move);
                pumps *= 1 - touch;
            }
            float brace = Ease(leaning);
            if (brace > 0) Brace(right, full, brace, ref at, ref axis, ref elbow, ref curl, ref empty, ref move);
            pumps *= 1 - brace;
            var fist = at + move;
            if (full && pose.behind != Vector3.zero && right.arm.Real())
                right.arm.Pose(fist, turn * axis, empty, elbow, curl,
                    right.arm.Behind(fist, turn * axis, turn * new Vector3(-.94f, .34f, 0), 20, turn * pose.behind), 1 - empty, right.round, 1 - empty);
            else Place(right, fist, turn * axis, elbow, curl, empty, full || toss > 0 ? 1 : brace, move, turn, full ? 1 - empty : 0, pumps, jogs);
            if (full) Hold(fist, turn);

            // Left hand: the torch, the shaft of the spear or nothing.
            left.Rest(out at, out axis, out curl);
            elbow = left.rest;
            at = Vector3.Lerp(at, left.Raised, air);
            axis = Vector3.Slerp(axis, left.RaisedAxis, air);
            float up = Ease(lit);
            var beam = Beam();
            if (lit > 0)
            {
                at = Vector3.Lerp(at, left.LightAt, up);
                axis = Vector3.Slerp(axis, Vector3.ProjectOnPlane(left.LightAxis, beam).normalized, up);
                elbow = Mathf.Lerp(elbow, left.light, up);
                curl = Mathf.Lerp(curl, .8f, up);
            }
            left.at = Vector3.Lerp(left.at, at, follow * 1.4f);
            left.axis = Vector3.Slerp(left.axis, axis, follow * 1.4f);
            left.elbow = Mathf.Lerp(left.elbow, elbow, follow * 1.4f);
            left.curl = Mathf.Lerp(left.curl, curl, follow);
            left.empty = Mathf.Lerp(left.empty, 1 - up, follow * 1.4f);
            pumps = left.arm.Real() ? jog * (1 - up) : 0;
            Drift(-1, pumps, out var other2, out var turn2);
            jogs = pumps > 0 ? left.arm.Run(cycle, spent, Calm, other2, turn2) : default;
            at = left.at;
            axis = left.axis;
            elbow = left.elbow;
            curl = left.curl;
            empty = left.empty;
            if (reach > 0 && other)
            {
                Touch(left, false, touch, ref at, ref axis, ref elbow, ref curl, ref empty, ref other2);
                pumps *= 1 - touch;
            }
            // The hand with the torch stays up, or he would climb in the dark.
            brace *= 1 - up;
            if (brace > 0) Brace(left, false, brace, ref at, ref axis, ref elbow, ref curl, ref empty, ref other2);
            pumps *= (1 - brace) * (1 - Ease(support));
            var grip = at + other2;
            var thumb = turn2 * axis;
            if (support > 0)
            {
                float on = Ease(support);
                var shaft = turn * right.axis;
                grip = Vector3.Lerp(grip, fist + shaft * Second, on);
                thumb = Vector3.Slerp(thumb, shaft, on);
                elbow = Mathf.Lerp(elbow, left.shaft, on);
                curl = Mathf.Lerp(curl, .88f, on);
                empty *= 1 - on;
            }
            var fingers = left.round;
            if (support > 0 && spearhead != null) left.round = spearhead;
            Place(left, grip, thumb, elbow, curl, empty, Mathf.Max(Mathf.Max(lit, support), brace), other2, turn2, Mathf.Max(up, Ease(support)), pumps, jogs);
            left.round = fingers;
            Light(grip, thumb, turn2 * beam, burns);
            if (load > 0 || Loaded) Bear(dt);
            if (task > 0) Labors();
            else
            {
                below = 0;
                prop?.Draw(Labor.None, default, Vector3.up, default, false);
                if (space.localRotation != Quaternion.identity) space.localRotation = facing = Quaternion.identity;
            }
        }

        // --- a heavy thing ------------------------------------------------------------------------------

        // Where it stays before the eye: as high as it may be without hiding more than a good quarter of the picture.
        void Lifts()
        {
            if (!view) view = GetComponent<Camera>();
            var h = pose.Half * (pose.near / pose.scale);
            const float Front = .4f;
            float tan = Mathf.Tan((view ? view.fieldOfView : 60) * .5f * Mathf.Deg2Rad), wide = view ? view.aspect : 1.78f;
            float part = Mathf.Clamp01(h.x / (Front * tan * wide)), high = Mathf.Clamp(.27f / Mathf.Max(.01f, part), .1f, .6f);
            float edge = tan * (2 * high - 1), top = Mathf.Min(-.11f, edge * (edge < 0 ? Front + 2 * h.z : Front));
            loadRest = new Vector3(0, top - h.y, Front + h.z);
            // In a narrow view the lower hand would hang below the picture, and the thing would fly by itself: then it is held a little higher.
            pose.Palms(true, 0, out var l, out var r);
            float lift = 0;
            foreach (var palm in new[] {l, r})
            {
                var tips = loadRest + palm.at + palm.fingers * .06f;
                lift = Mathf.Max(lift, -.75f * tan * tips.z - tips.y);
            }
            loadRest.y += Mathf.Min(lift, .09f);
            hoist = 0;
            load = 0;
            var body = motor.transform;
            sought = 0;
            if (Found() || pose.Lay(held, body.position, out layAt, out layTurn)) return;
            sought = .3f;
            layAt = body.position + body.forward * (.42f + pose.Half.z) + Vector3.up * pose.Half.y;
            layTurn = body.rotation;
        }

        // Off the bench or off the cart: it stands there until the hands have it.
        bool Found() => CampaignState.Active && CampaignState.Active.Scenery &&
            CampaignState.Active.Scenery.Take(heldName, motor.transform.position, pose, out layAt, out layTurn);

        // It comes up from the ground, sways with every step like something that weighs forty kilos, and goes down to where it then stands.
        void Bear(float dt)
        {
            if (!thing || !Loaded) return;
            float calm = eyes && !eyes.EnableHeadBob ? .4f : 1, step = pace * calm;
            var at = loadRest;
            at += drag * 1.1f + new Vector3(.012f * Mathf.Cos(cycle) * step + sway.x * .00008f,
                .012f * Mathf.Cos(2 * cycle - .8f) * step + .0035f * Mathf.Sin(Time.time * 1.9f) + sway.y * .00006f - .07f * landing + .012f * crouch, 0);
            // It hangs on the body, not on the eye: who looks up sees less of it.
            float looks = -Mathf.DeltaAngle(0, transform.eulerAngles.x);
            at.y -= .0035f * Mathf.Clamp(looks, -12, 45);
            var turn = Quaternion.Euler(-5 + 7 * landing + sway.y * .012f - 90 * drag.z, -sway.x * .012f + 70 * drag.x,
                1.5f * Mathf.Cos(cycle) * step + sway.x * .016f - 90 * drag.x);
            // As a guest he may hear of it a moment before the bench or the cart does.
            if (sought > 0 && leave <= 0)
            {
                var (wasAt, wasTurn) = (layAt, layTurn);
                if (Found()) { sought = 0; hoist = 0; load = Mathf.Min(load, .2f); }
                else { sought -= dt; (layAt, layTurn) = (wasAt, wasTurn); }
            }
            if (leave > 0)
            {
                bool stands = held && !held.IsInInventory;
                var body = motor.transform;
                var places = CampaignState.Active ? CampaignState.Active.Scenery : null;
                if (!stands && places) passing ??= places.Claim(heldName, body.position);
                layTurn = stands ? held.transform.rotation * Quaternion.Inverse(pose.turn) : body.rotation;
                layAt = stands ? held.transform.position + layTurn * (pose.turn * pose.box.center) :
                    body.position + body.forward * (.75f + pose.Half.z) + Vector3.up * (.85f + pose.Half.y);
                if (!stands && places && places.Where(passing, pose, out var there, out var that)) (layAt, layTurn) = (there, that);
                hoist = leave;
            }
            else if (load >= 1 || hoist > 0) hoist = Mathf.MoveTowards(hoist, 1, dt / .6f);
            float up = Ease(hoist);
            var low = transform.InverseTransformPoint(layAt);
            var place = Vector3.Lerp(low, at, up);
            place.z += .1f * Mathf.Sin(up * Mathf.PI);
            var way = Quaternion.Slerp(Quaternion.Inverse(transform.rotation) * layTurn, turn, up);
            float size = Mathf.Lerp(pose.scale, pose.near, up);
            thing.localScale = Vector3.one * size;
            thing.localRotation = way * pose.turn;
            thing.localPosition = place - thing.localRotation * (pose.box.center * size);
            if (!left.arm.Real() || !right.arm.Real()) return;
            pose.Palms(true, Ease((.62f - hoist) / .4f), out var l, out var r);
            Over(left, l);
            Over(right, r);

            void Over(Hand hand, CampaignLabor.Palm p) =>
                hand.arm.Bear(place + way * p.at, Near(place + way * p.at), way * p.Fist, p.curl,
                    Ease(load) * (1 - Mathf.InverseLerp(1.5f, 2.1f, (place + way * p.at).magnitude)));
        }

        // --- work -----------------------------------------------------------------------------------------

        void Works(float dt)
        {
            var now = stow > 0 || Loaded || motor.IsVaulting || health && health.IsDead ? Labor.None : CampaignLabor.Now;
            if (now != Labor.None)
            {
                if (now != work && task <= 0) { work = now; workPhase = 0; }
                if (now == work) { workAt = CampaignLabor.At; workHand = CampaignLabor.Hand; }
                workStrain = Mathf.Lerp(workStrain, CampaignLabor.Strain, 1 - Mathf.Exp(-9 * dt));
            }
            bool on = now != Labor.None && now == work;
            // First the thing goes away, then the hands come, and the other way round.
            put = Mathf.MoveTowards(put, on || task > .3f ? 1 : 0, dt * 5);
            task = Mathf.MoveTowards(task, on && (put > .6f || !thing) ? 1 : 0, dt * 3.6f);
            workPhase += dt * CampaignLabor.Pace(work, workStrain);
            if (thing && !Loaded && thing.gameObject.activeSelf != put < 1) thing.gameObject.SetActive(put < 1);
        }

        // On the line from the eye to its place, but never so far that the arm would end inside the picture: from the hand it goes on
        // for 42 cm down and 30 cm back, and there it has to be below the lower edge.
        float below; // degrees he looks further down than the arms are drawn for
        Vector3 Near(Vector3 at)
        {
            if (!view) view = GetComponent<Camera>();
            float edge = 1.15f * Mathf.Tan(((view ? view.fieldOfView : 60) * .5f + Mathf.Max(0, below)) * Mathf.Deg2Rad), down = edge * at.z + at.y;
            return down > .01f ? at * Mathf.Min(1, (.42f + .3f * edge) / down) : at;
        }

        void Labors()
        {
            if (!left.arm.Real() || !right.arm.Real() || work == Labor.None) return;
            Vector3 feet0 = motor.transform.position, chest = transform.position + Vector3.down * .27f;
            CampaignLabor.Hands(work, workAt, workHand, feet0, chest, workPhase, workStrain, true, out var l, out var r);
            float way = Ease(task);
            // He may look around at his work, and the arms stay there.
            if (CampaignStance.Taken) facing = Quaternion.Inverse(transform.rotation) * CampaignStance.Frame(transform);
            var frame = transform.rotation * facing;
            below = Mathf.DeltaAngle(frame.eulerAngles.x, transform.eulerAngles.x);
            space.localRotation = Quaternion.Slerp(Quaternion.identity, facing, way);
            Vector3 Seen(Vector3 world) => Quaternion.Inverse(frame) * (world - transform.position);
            Do(left, l);
            var fist = Do(right, r);
            prop ??= new CampaignLabor.Prop(space, space.gameObject.layer);
            float turn = workPhase * 2 * Mathf.PI;
            var ahead = Vector3.ProjectOnPlane(workAt - feet0, Vector3.up).normalized;
            var hub = work == Labor.Crank ? r.at - (ahead * Mathf.Cos(turn) + Vector3.up * Mathf.Sin(turn)) * CampaignLabor.Crank :
                workHand != Vector3.zero ? workHand : workAt;
            prop.Draw(work, fist, Quaternion.Inverse(frame) * r.thumb, Seen(hub) * (fist.magnitude / Mathf.Max(.01f, Seen(r.at).magnitude)),
                task > .85f);

            Vector3 Do(Hand hand, CampaignLabor.Palm p)
            {
                var at = Near(Seen(p.at));
                hand.arm.Rise(at, Quaternion.Inverse(frame) * p.Fist, new Vector3(-hand.side * .16f, .68f, .7f),
                    new Vector3(-hand.side * .05f, .85f, .5f), p.curl, way);
                return at;
            }
        }

        // A smooth line through a few places, at rest at both ends.
        static Vector3 Path(float[] when, Vector3[] where, float t)
        {
            int i = 0;
            while (i < when.Length - 2 && t > when[i + 1]) i++;
            Vector3 Speed(int k) => k == 0 || k == when.Length - 1 ? Vector3.zero :
                (where[k + 1] - where[k - 1]) / (when[k + 1] - when[k - 1]);
            float span = when[i + 1] - when[i], x = Mathf.Clamp01((t - when[i]) / span), y = 1 - x;
            return where[i] * (y * y * (1 + 2 * x)) + where[i + 1] * (x * x * (1 + 2 * y)) +
                Speed(i) * (span * x * y * y) - Speed(i + 1) * (span * x * x * y);
        }

        // The beam lags a little behind the view. A third of that is enough for the hand to agree with it.
        Vector3 Beam()
        {
            var view = new Vector3(.035f, .033f, 1);
            return Vector3.Slerp(view.normalized, transform.InverseTransformDirection(torch.LightDirection), .33f);
        }

        void Light(Vector3 fist, Vector3 up, Vector3 beam, bool burns)
        {
            if (!lamp) return;
            bool shows = lit > .02f;
            if (lamp.gameObject.activeSelf != shows)
            {
                lamp.gameObject.SetActive(shows);
                if (shows) Torch.Glow(lamp, torch.Colour);
            }
            var way = Quaternion.LookRotation(beam, up);
            lamp.localRotation = way;
            lamp.localPosition = fist - way * Torch.Hold;
            glass.localPosition = lamp.localPosition * (Glass / Size);
            glass.localRotation = lamp.localRotation;
            // With both hands on the cart it hangs on the chest, where the light started before there were hands.
            var grip = burns && stow < .5f ? glass : null;
            if (torch.Grip != grip) torch.Grip = grip;
        }

        // Rising from the pocket, the kick of the spear, the last look at something used up.
        void Carry(float jog, ref Vector3 move, ref Quaternion turn)
        {
            float hidden = Mathf.Max(lift, put);
            hidden *= hidden;
            move += new Vector3(0, -.44f * hidden + .034f * kick, -.13f * kick) + Runner.Closer * (pose.reach > 0 ? .4f * jog : jog);
            float pitch = 26 * hidden - 12 * kick + hurry.x * jog, yaw = hurry.y * jog;
            if (use > 0)
            {
                float t = 1 - use, s = Ease(t);
                move += new Vector3(-.1f * s, .06f * Mathf.Sin(Mathf.PI * t) - .42f * s * s, -.1f * s);
                yaw -= 26 * s;
            }
            turn = Quaternion.Euler(pitch, yaw, hurry.z * jog) * turn;
        }

        void Touch(Hand hand, bool full, float way, ref Vector3 at, ref Vector3 axis, ref float elbow, ref float curl, ref float empty,
            ref Vector3 move)
        {
            if (full || !hand.arm.Real()) { move += new Vector3(hand.side * -.05f, .03f, .12f) * way; return; }
            at = Vector3.Lerp(at, hand.TouchAt, way);
            axis = Vector3.Slerp(axis, hand.TouchAxis, way);
            elbow = Mathf.Lerp(elbow, hand.touch, way);
            curl = Mathf.Lerp(curl, .12f, way);
            empty = Mathf.Lerp(empty, 1, way);
        }

        // On the rail, but never lower than the edge of the picture: he should see what carries him over.
        void Brace(Hand hand, bool full, float way, ref Vector3 at, ref Vector3 axis, ref float elbow, ref float curl, ref float empty,
            ref Vector3 move)
        {
            var on = transform.InverseTransformPoint(rail + Vector3.Cross(Vector3.up, course) * (.19f * hand.side));
            on.z = Mathf.Max(on.z, .32f);
            on.y = Mathf.Max(on.y + .04f, -.62f * on.z);
            at = Vector3.Lerp(at, Vector3.ClampMagnitude(on, .72f), way);
            move *= 1 - way;
            if (full) return;
            axis = Vector3.Slerp(axis, hand.LeanAxis, way);
            elbow = Mathf.Lerp(elbow, hand.brace, way);
            curl = Mathf.Lerp(curl, .45f, way);
            empty = Mathf.Lerp(empty, 1, way);
        }

        void Hold(Vector3 fist, Quaternion turn)
        {
            var way = turn * pose.seen;
            if (pose.grip == Grip.Handle)
            {
                // What hangs from the fingers keeps its weight when he looks up or down, and swings with the steps.
                var up = Vector3.Slerp(Vector3.up, Quaternion.Inverse(transform.rotation) * Vector3.up, .55f);
                way = Quaternion.FromToRotation(Vector3.up, up) *
                    Quaternion.Euler(3 * Mathf.Sin(cycle) * pace + 4 * Mathf.Sin(cycle * 2 - 1.2f) * sprint, 0, 2.5f * Mathf.Cos(cycle) * pace - sway.x * .03f) * way;
            }
            thing.localScale = Vector3.one * pose.near;
            thing.localRotation = way;
            // The old glove cannot open its fingers, so what lies on the palm lies a little further back.
            if (pose.grip == Grip.Palm && !right.arm.Real()) fist += turn * new Vector3(0, .012f, -.05f);
            thing.localPosition = fist - way * (pose.point * pose.near);
        }

        // Middle of the closed fingers of the glove, its thumb side and the way back to its sleeve.
        static readonly Vector3 GloveFist = new Vector3(0, -.042f, .106f);

        void Place(Hand hand, Vector3 fist, Vector3 thumb, float elbow, float curl, float empty, float holds, Vector3 move, Quaternion turn,
            float closed, float pumps, Arm.Stance jogs)
        {
            if (pumps > 0) { hand.arm.Pose(fist, thumb, empty, elbow, curl, jogs, pumps, hand.round, closed, pumps); return; }
            if (hand.arm.Real()) { hand.arm.Pose(fist, thumb, empty, elbow, curl, hand.round, closed); return; }
            float side = hand.side;
            // A glove has no elbow, but it comes from where one would be.
            var grip = Quaternion.LookRotation(thumb, new Vector3(side * .3f, -.46f, .06f) - fist);
            var socket = Quaternion.LookRotation(new Vector3(side * -.906f, 0, .423f), new Vector3(side * -.423f, 0, -.906f));
            var way = grip * Quaternion.Inverse(socket);
            // Empty gloves stay in the picture as they always did.
            var open = turn * Quaternion.Euler(-10, side * -17, side * -32);
            var at = new Vector3(side * .219f, -.217f, .411f) + move;
            holds = Ease(holds);
            hand.glove.localRotation = Quaternion.Slerp(open, way, holds);
            hand.glove.localPosition = Vector3.Lerp(at, fist - way * GloveFist, holds);
        }

        void OnDisable()
        {
            if (!space) return;
            Equip(null);
            load = leave = task = put = 0;
            toss = use = chop = reach = kick = leaning = run = 0;
            if (torch && torch.Grip == glass) torch.Grip = null;
            space.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (!space) return;
            previous = transform.rotation;
            feet = motor.transform.position;
            sway = Vector2.zero;
            fell = 0;
            free = false;
            space.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (glove) Destroy(glove);
            foreach (var m in worn) if (m) Destroy(m);
        }
    }

    // How he runs, in degrees and metres. It is the carriage his body has for the others (CampaignArms), but he should see his own
    // fists, so everything is a little further ahead: in front they are in the lowest quarter of the picture, at the hip they are gone.
    internal static class Runner
    {
        internal const float Ahead = 36, Swing = 18, Fall = 4;  // the upper arm: in front, and how far from there down to the hip
        internal const float Wide = 9;                    // how far the elbow stays away from the ribs
        internal const float Bend = 88, More = 4;         // the elbow, and how much more when the fist is in front
        internal const float Inward = 8, Across = 8;      // the forearm: towards the middle of the chest, never across it
        internal const float Lift = .03f, Forth = .05f;   // the shoulders come along
        internal const float Roll = 6;                    // the thumb on top, a little towards the middle
        internal const float Cock = 8, Flop = 5;          // the wrist: a little back, and it comes after the forearm
        internal const float Late = .13f, Later = .5f;    // of a step, times pi: the upper arm after the foot, the elbow after that
        internal const float Begins = .3f, Ends = .4f;    // seconds
        internal const float Still = .5f, Jolt = .5f;     // what a hand that carries something loses of its swing, and how much harder it gives
        internal static readonly Vector3 Closer = new Vector3(-.005f, -.045f, -.055f);                          // and how far it comes to the body
        internal static readonly Vector3 Handle = new Vector3(4, 20, 0), Haft = new Vector3(-10, 8, 0);         // the thing turns by so much
        internal const float ThumbIn = 20, ThumbUp = 20;  // the thumb goes over to the index finger
        internal static readonly float[] Fist = {0, 35, 40, 56, 78, 38, 62, 83, 42, 66, 86, 44, 68, 86, 44};
    }

    // How the torch is held in front of the eye: metres and degrees.
    internal static class Torchlight
    {
        internal static Vector3 Fist = new Vector3(.2f, -.218f, .42f); // of the right side, the left is its mirror
        internal static float Lean = 7;                               // the top of the tube towards the middle
        internal static float Thumb = .85f;
    }

    // One arm of flesh: shoulder, elbow, wrist and fingers, all in the space of the eye. It keeps the pose of the model as its
    // measure and never reads world positions again, so far from the centre of the map nothing trembles in front of the eye.
    internal sealed class Arm
    {
        static readonly string[] Fingers = {"Thumb", "Index", "Middle", "Ring", "Little"}, Parts = {"Proximal", "Intermediate", "Distal"};
        static readonly float[] Fold = {78, 88, 52}, ThumbFold = {19, 27, 37};

        // Everything that is needed to put an arm somewhere.
        internal struct Stance
        {
            internal Vector3 lean, bone, line;         // the shoulder gives way, directions of upper arm and forearm
            internal Quaternion first, second, hand;
        }

        readonly Transform space, upper, lower, palm;
        readonly Transform sleeve;                           // the upper arm hangs in it and can become longer
        readonly Quaternion chest, upperRest, lowerRest, palmRest, socketTurn;
        readonly Vector3 shoulder, socketAt, home, palmSide, straight, toThumb, slants;
        readonly float thick, thin, grow, along, across;
        readonly int side;
        readonly Transform[] joints = new Transform[15];     // thumb to little finger, three each
        readonly Quaternion[] open = new Quaternion[15];
        readonly Vector3 hinge = Vector3.left;
        float curled = -1, around = -1, fist, turned;
        float[] around15;
        Stance now;

        internal static bool Fits(Dictionary<string, Transform> bones, string side, string letter) =>
            bones.ContainsKey(side + "UpperArm") && bones.ContainsKey(side + "LowerArm") && bones.ContainsKey(side + "Hand") &&
            bones.ContainsKey("Hand_" + letter);

        internal Arm(Transform space, Dictionary<string, Transform> bones, string side, string letter, int sign)
        {
            this.side = sign;
            this.space = space;
            upper = bones[side + "UpperArm"];
            lower = bones[side + "LowerArm"];
            palm = bones[side + "Hand"];
            var socket = bones["Hand_" + letter];
            var inside = Quaternion.Inverse(space.rotation);
            shoulder = space.InverseTransformPoint(upper.position);
            var elbow = space.InverseTransformPoint(lower.position);
            var wrist = space.InverseTransformPoint(palm.position);
            home = upper.localPosition;
            grow = Mathf.Max(.001f, upper.parent.lossyScale.x / space.lossyScale.x);
            thick = Vector3.Distance(shoulder, elbow);
            thin = Vector3.Distance(elbow, wrist);
            // Bones are remembered against the line they follow and the hinge of the elbow, which is a little bent in the model.
            var bend = Vector3.Cross(elbow - shoulder, wrist - elbow);
            // Modelled straight? Then it is the forearm that comes forward.
            if (bend.magnitude < .03f * thick * thin) bend = Vector3.Cross(elbow - shoulder, Vector3.forward);
            chest = inside * upper.parent.rotation;
            upperRest = Quaternion.Inverse(Quaternion.LookRotation(elbow - shoulder, bend)) * (inside * upper.rotation);
            lowerRest = Quaternion.Inverse(Quaternion.LookRotation(wrist - elbow, bend)) * (inside * lower.rotation);
            palmRest = Quaternion.Inverse(lower.rotation) * palm.rotation;
            boneLine = Quaternion.Inverse(inside * upper.rotation) * (elbow - shoulder).normalized;
            boneAside = Vector3.Cross(boneLine, Mathf.Abs(boneLine.x) < .7f ? Vector3.right : Vector3.up).normalized;
            boneUp = Vector3.Cross(boneLine, boneAside);
            var back = Quaternion.Inverse(inside * palm.rotation);
            socketTurn = back * (inside * socket.rotation);
            socketAt = back * (space.InverseTransformPoint(socket.position) - wrist);
            palmSide = socketTurn * Vector3.right;
            // The line of the hand itself, its thumb side, and the axis about which a thing slants in the fist.
            straight = (back * (wrist - elbow)).normalized;
            toThumb = Vector3.ProjectOnPlane(socketTurn * Vector3.forward, straight).normalized;
            slants = Vector3.Cross(toThumb, straight);
            // A handle lies obliquely in a fist: this far from the line of the forearm.
            float oblique = Vector3.Angle(inside * socket.forward, wrist - elbow) * Mathf.Deg2Rad;
            along = Mathf.Cos(oblique);
            across = Mathf.Sin(oblique);

            // The forearm leaves the upper arm, so that this one can be drawn out of the picture without changing anything in it.
            sleeve = new GameObject(side + " sleeve").transform;
            sleeve.SetParent(upper.parent, false);
            lower.SetParent(upper.parent, true);
            upper.SetParent(sleeve, true);
            upper.localPosition = Vector3.zero;

            // Which way a finger closes depends on the exporter. The right way brings its tip into the fist.
            if (bones.TryGetValue(side + "MiddleProximal", out var knuckle) && bones.TryGetValue(side + "MiddleDistal", out var tip))
            {
                var open = knuckle.localRotation;
                float best = float.MaxValue;
                foreach (var way in new[] {Vector3.left, Vector3.right, Vector3.back, Vector3.forward, Vector3.up, Vector3.down})
                {
                    knuckle.localRotation = open * Quaternion.AngleAxis(50, way);
                    float far = (tip.position - socket.position).sqrMagnitude;
                    if (far < best) { best = far; hinge = way; }
                }
                knuckle.localRotation = open;
            }
            for (int f = 0; f < Fingers.Length; f++)
                for (int p = 0; p < Parts.Length; p++)
                    if (bones.TryGetValue(side + Fingers[f] + Parts[p], out var bone))
                    {
                        joints[f * 3 + p] = bone;
                        open[f * 3 + p] = bone.localRotation;
                    }
        }

        // Where shoulder, elbow and forearm go when the fist is there. What is left for the wrist: a turn about the forearm
        // (0 with the thumb up), a tilt towards the thumb or the little finger, a nod.
        void Solve(Vector3 fist, Quaternion hand, float swing, out Vector3 lean, out Quaternion first, out Quaternion second,
            out Vector3 bone, out Vector3 line, out float twist, out float tilt, out float nod)
        {
            var way = fist - hand * socketAt - shoulder;
            float far = way.magnitude, most = (thick + thin) * .965f;
            way.Normalize();
            // What is further away than the arm is long takes the shoulder with it, as in life.
            lean = way * Mathf.Max(0, far - most);
            far = Mathf.Clamp(far, Mathf.Abs(thick - thin) * 1.02f + .001f, most);
            float part = (thick * thick + far * far - thin * thin) / (2 * far);
            swing *= Mathf.Deg2Rad;
            var pole = new Vector3(side * Mathf.Sin(swing), -Mathf.Cos(swing), -.1f);
            var elbow = way * part + Vector3.ProjectOnPlane(pole, way).normalized * Mathf.Sqrt(Mathf.Max(0, thick * thick - part * part));
            var fore = way * far - elbow;
            var joint = Vector3.Cross(elbow, fore);
            first = Quaternion.LookRotation(elbow, joint) * upperRest;
            second = Quaternion.LookRotation(fore, joint) * lowerRest;
            bone = elbow.normalized;
            line = fore.normalized;
            var rest = hand * Quaternion.Inverse(second * palmRest);
            twist = Mathf.DeltaAngle(0, 2 * Mathf.Atan2(rest.x * line.x + rest.y * line.y + rest.z * line.z, rest.w) * Mathf.Rad2Deg);
            rest *= Quaternion.AngleAxis(-twist, line);
            if (rest.w < 0) rest = new Quaternion(-rest.x, -rest.y, -rest.z, -rest.w);
            var bend = new Vector3(rest.x, rest.y, rest.z);
            float size = bend.magnitude;
            bend *= size > .0001f ? 2 * Mathf.Atan2(size, rest.w) * Mathf.Rad2Deg / size : 0;
            tilt = Vector3.Dot(bend, hand * palmSide);
            nod = Mathf.Sqrt(Mathf.Max(0, bend.sqrMagnitude - tilt * tilt));
        }

        // How the hand lies. On a handle its wrist goes to the side of the elbow, that bends it least. An empty hand goes on in the
        // line of the forearm, only its thumb still points where it should.
        Quaternion Settle(Vector3 fist, Vector3 thumb, float empty, float swing)
        {
            // The forearm depends on the hand and the hand on the forearm. From a fair guess three rounds are enough.
            var line = (fist - shoulder - new Vector3(side * .1f, -.27f, .06f)).normalized;
            var hand = Quaternion.identity;
            for (int i = 0; i < 3; i++)
            {
                var axis = thumb;
                if (empty > 0) axis = Vector3.Slerp(thumb, line * along + Vector3.ProjectOnPlane(thumb, line).normalized * across, empty);
                hand = Quaternion.LookRotation(axis, -line) * Quaternion.Inverse(socketTurn);
                Solve(fist, hand, swing, out _, out _, out _, out _, out line, out _, out _, out _);
            }
            return hand;
        }

        // Where a body would keep the elbow: so that the wrist is nearly straight, hanging, below the picture, and with the forearm
        // turned less than a good quarter from the thumb up. The last rule is the weakest, because nobody sees it here: no real arm
        // can hold a torch up in front of the face and point it away. Asked once per thing, not per frame.
        internal float Ease(Vector3 fist, Vector3 thumb, float empty)
        {
            float best = 25, least = float.MaxValue;
            for (int swing = -10; swing <= 100; swing += 5)
            {
                Solve(fist, Settle(fist, thumb, empty, swing), swing, out var lean, out _, out _, out var bone, out _,
                    out float twist, out float tilt, out float nod);
                var elbow = shoulder + lean + bone * thick;
                float over = Mathf.Max(0, Mathf.Abs(twist) - 70) / 90, lifted = (swing - 25) / 60f;
                float seen = Mathf.Abs(elbow.x) < 1.3f * elbow.z ? Mathf.Clamp01((elbow.y + .8f * elbow.z + .06f) / .1f) : 0;
                float cost = tilt * tilt / 600 + nod * nod / 1600 + over * over + lifted * lifted + 2 * seen;
                if (cost < least) { least = cost; best = swing; }
            }
            return best;
        }

        // The elbow below, the hand where it should be: how he reaches, carries and swings.
        Stance Bent(Vector3 fist, Vector3 thumb, float empty, float swing)
        {
            var s = new Stance {hand = Settle(fist, thumb, empty, swing)};
            Solve(fist, s.hand, swing, out s.lean, out s.first, out s.second, out s.bone, out s.line, out float twist, out _, out _);
            // The whole forearm turns with the hand, so nothing is wrung at the cuff. What is left meets at the elbow, outside
            // the picture, and the upper arm takes half of that.
            turned += Mathf.DeltaAngle(turned, twist);
            if (Mathf.Abs(turned) > 270) turned = twist;
            Wring(ref s, turned);
            return s;
        }

        static void Wring(ref Stance s, float twist)
        {
            s.second = Quaternion.AngleAxis(twist, s.line) * s.second;
            s.first = Quaternion.AngleAxis(twist * .5f, s.bone) * s.first;
        }

        // Something long that points away from him: a torch, a spear. With the elbow below it the thumb could only be in front if
        // the hand stood on its head. So hand and forearm come first, and the shoulder gives way, which nobody sees.
        // Slant: how much further than a handle the thing lies along the hand.
        internal Stance Behind(Vector3 fist, Vector3 along, Vector3 top, float slant, Vector3 line)
        {
            var s = new Stance {hand = Quaternion.LookRotation(along, top) * Quaternion.Inverse(Lies(slant)), line = line};
            var elbow = fist - s.hand * socketAt - s.line * thin;
            s.bone = (elbow - shoulder).normalized;
            s.lean = elbow - s.bone * thick - shoulder;
            return Whole(s);
        }

        // The arm of a runner. It swings from the shoulder against the leg of its side, with the elbow at a right angle, and the fist goes on
        // in the line of the forearm like a hammer: the thumb on top, the palm to the body, the back of the hand outside. Whoever is out of
        // breath lets them hang and swings less.
        internal Stance Run(float cycle, float spent, float calm, Vector3 move, Quaternion turn)
        {
            // An arm is furthest back when the foot of its side comes down.
            float front = -side * Mathf.Cos(cycle - Runner.Late) * calm, late = -side * Mathf.Cos(cycle - Runner.Later) * calm;
            float rises = side * Mathf.Sin(cycle - Runner.Late) * calm;
            // It stays in front for a moment and falls quickly to the hip.
            float back = 1 - front;
            float ahead = Runner.Ahead - 5 * spent - (Runner.Swing + Runner.Fall * back) * back * (1 - .15f * spent);
            float bend = Runner.Bend - 8 * spent + Runner.More * late;
            var q = turn * Quaternion.AngleAxis(side * Runner.Wide, Vector3.forward) * Quaternion.AngleAxis(-ahead, Vector3.right) *
                Quaternion.AngleAxis(-side * (Runner.Inward + Runner.Across * front), Vector3.up);
            var s = new Stance {
                lean = move + new Vector3(0, Runner.Lift - .02f * spent, Runner.Forth),
                bone = q * Vector3.down, line = q * (Quaternion.AngleAxis(-bend, Vector3.right) * Vector3.down)};
            var thumb = Quaternion.AngleAxis(side * Runner.Roll, s.line) * Vector3.ProjectOnPlane(Vector3.up, s.line).normalized;
            s.hand = Quaternion.AngleAxis(side * Runner.Cock, thumb) * Quaternion.AngleAxis(Runner.Flop * rises, Vector3.Cross(thumb, s.line)) *
                Quaternion.LookRotation(s.line * along + thumb * across, -s.line) * Quaternion.Inverse(socketTurn);
            return Whole(s);
        }

        // Upper arm and forearm along their lines, both turned as far as the hand asks for it.
        Stance Whole(Stance s)
        {
            var joint = Vector3.Cross(s.bone, s.line);
            s.first = Quaternion.LookRotation(s.bone, joint) * upperRest;
            s.second = Quaternion.LookRotation(s.line, joint) * lowerRest;
            var rest = s.hand * Quaternion.Inverse(s.second * palmRest);
            Wring(ref s, Mathf.DeltaAngle(0, 2 * Mathf.Atan2(Vector3.Dot(new Vector3(rest.x, rest.y, rest.z), s.line), rest.w) * Mathf.Rad2Deg));
            return s;
        }

        Quaternion Lies(float slant) => Quaternion.AngleAxis(slant, slants) * socketTurn;

        // Where the thing is that this hand holds, after everything has moved.
        internal void Held(float slant, out Vector3 fist, out Vector3 along)
        {
            fist = shoulder + now.lean + now.bone * thick + now.line * thin + now.hand * socketAt;
            along = now.hand * Lies(slant) * Vector3.forward;
        }

        internal void Pose(Vector3 fist, Vector3 thumb, float empty, float swing, float curl, float[] round = null, float closed = 0)
        {
            Show(Bent(fist, thumb, empty, swing));
            Close(curl, round, closed);
        }

        // Both arms around something heavy. What stands on the ground or over there is further away than an arm is long: then the arm comes up
        // from below, to a place nearer to the eye on the same line of sight.
        internal void Bear(Vector3 fist, Vector3 near, Quaternion grip, float curl, float way)
        {
            if (way <= 0) return;
            var into = new Stance {hand = grip * Quaternion.Inverse(socketTurn)};
            Solve(fist, into.hand, 32, out into.lean, out into.first, out into.second, out into.bone, out into.line, out float twist, out _, out _);
            Wring(ref into, twist);
            float far = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.03f, .16f, into.lean.magnitude));
            if (far > 0) into = Between(into, Risen(near, grip, new Vector3(-side * .16f, .68f, .7f), new Vector3(-side * .05f, .85f, .5f)), far, far);
            Goes(into, curl, way);
        }

        // Meters its shoulder has gone forward, because the arm is too short.

        // The same, but the arm comes up from below the picture: the forearm along line, the elbow straight under the hand and not
        // before the eye, where it would be as thick as a leg. The shoulder gives way, and that nobody sees.
        internal void Rise(Vector3 fist, Quaternion grip, Vector3 line, Vector3 bone, float curl, float way)
        {
            if (way > 0) Goes(Risen(fist, grip, line, bone), curl, way);
        }

        Stance Risen(Vector3 fist, Quaternion grip, Vector3 line, Vector3 bone)
        {
            // The wrist takes only a part of the angle between hand and forearm, the hand turns by the rest.
            var fingers = grip * Vector3.down;
            grip = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(fingers, line), .4f) * grip;
            var into = new Stance {hand = grip * Quaternion.Inverse(socketTurn), line = line.normalized, bone = bone.normalized};
            var elbow = fist - into.hand * socketAt - into.line * thin;
            into.lean = elbow - into.bone * thick - shoulder;
            return Whole(into);
        }

        void Goes(Stance into, float curl, float way)
        {
            // The arm turns while the hand is still below the picture: no hand comes in upside down.
            if (way < 1) into = Between(now, into, way, Mathf.SmoothStep(0, 1, way * 4));
            Show(into);
            Close(Mathf.Lerp(curled < 0 ? curl : curled, curl, way), null, 0);
        }

        // The hand goes straight from the one place to the other, turn: how far the arm has turned by then.
        Stance Between(Stance a, Stance b, float way, float turn)
        {
            Vector3 Fist(Stance s) => shoulder + s.lean + s.bone * thick + s.line * thin + s.hand * socketAt;
            var fist = Vector3.Lerp(Fist(a), Fist(b), way);
            var s = new Stance {bone = Vector3.Slerp(a.bone, b.bone, turn), line = Vector3.Slerp(a.line, b.line, turn), hand = Quaternion.Slerp(a.hand, b.hand, turn)};
            s.first = Along(Quaternion.Slerp(a.first, b.first, turn), upperRest, s.bone);
            s.second = Along(Quaternion.Slerp(a.second, b.second, turn), lowerRest, s.line);
            s.lean = fist - s.hand * socketAt - s.line * thin - s.bone * thick - shoulder;
            return s;
        }

        // From the one into the other.
        internal void Pose(Vector3 fist, Vector3 thumb, float empty, float swing, float curl, Stance into, float way, float[] round, float closed,
            float balled = 0)
        {
            if (way < 1)
            {
                var from = Bent(fist, thumb, empty, swing);
                into.lean = Vector3.Lerp(from.lean, into.lean, way);
                into.bone = Vector3.Slerp(from.bone, into.bone, way);
                into.line = Vector3.Slerp(from.line, into.line, way);
                into.first = Along(Quaternion.Slerp(from.first, into.first, way), upperRest, into.bone);
                into.second = Along(Quaternion.Slerp(from.second, into.second, way), lowerRest, into.line);
                into.hand = Quaternion.Slerp(from.hand, into.hand, way);
            }
            Show(into);
            Close(curl, round, closed, balled);
        }

        // A bone between two poses still has to point along its own line.
        static Quaternion Along(Quaternion bone, Quaternion rest, Vector3 line) =>
            Quaternion.FromToRotation(bone * Quaternion.Inverse(rest) * Vector3.forward, line) * bone;

        void Show(Stance s)
        {
            now = s;
            Upper(s.lean, s.bone, s.first, 1);
            var back = Quaternion.Inverse(chest);
            lower.localPosition = home + back * (s.lean + s.bone * thick) / grow;
            lower.localRotation = back * s.second;
            palm.localRotation = Quaternion.Inverse(s.second) * s.hand;
        }

        void Upper(Vector3 lean, Vector3 bone, Quaternion turn, float longer)
        {
            var back = Quaternion.Inverse(chest);
            var along = Quaternion.LookRotation(bone, Mathf.Abs(bone.y) < .9f ? Vector3.up : Vector3.forward);
            sleeve.localPosition = home + back * lean / grow;
            sleeve.localRotation = back * along;
            sleeve.localScale = new Vector3(1, 1, longer);
            upper.localRotation = Quaternion.Inverse(along) * turn;
        }

        // The sleeve is cut this far from the shoulder, as a part of the upper arm. In the picture nobody may look into it. Where a pose brings
        // that place into the picture, the upper arm goes from the elbow, which stays, down and back past the edge, as long as it has to be.
        const float Cut = .42f, Round = .1f;
        internal void Hide(Quaternion look, float wide, float tall, float near)
        {
            float part = thick * (1 - Cut);
            Vector3 joint = shoulder + now.lean + now.bone * thick, elbow = look * joint;
            Vector3 from = elbow - look * now.bone * part, to = new Vector3(side * .24f, -.42f, -.2f);
            float acrossX = Mathf.Sqrt(1 + wide * wide), acrossY = Mathf.Sqrt(1 + tall * tall);
            bool Beyond(Vector3 p) => near - p.z > Round || (Mathf.Abs(p.x) - wide * p.z) / acrossX > Round || (Mathf.Abs(p.y) - tall * p.z) / acrossY > Round;
            bool Hidden(float t)
            {
                var cut = Vector3.Lerp(from, to, t);
                return Beyond(cut) && Beyond(cut + (cut - elbow) * (Cut * .5f / (1 - Cut))) && Beyond(cut + (cut - elbow) * (Cut / (1 - Cut)));
            }
            if (Hidden(0)) return;
            float a = 0, b = 1;
            for (int i = 1; i <= 24; i++)
            {
                if (!Hidden(i / 24f)) continue;
                a = (i - 1) / 24f;
                b = i / 24f;
                break;
            }
            for (int i = 0; i < 6; i++)
            {
                float m = (a + b) * .5f;
                if (Hidden(m)) b = m;
                else a = m;
            }
            var arm = elbow - Vector3.Lerp(from, to, b);
            float longer = Mathf.Max(1, arm.magnitude / part);
            var bone = Quaternion.Inverse(look) * arm.normalized;
            Upper(joint - bone * (thick * longer) - shoulder, bone, Quaternion.FromToRotation(now.bone, bone) * now.first, longer);
        }

        // The open end of the sleeve in the world, as the bones have it now: two rings, where the cloth of all four persons is cut.
        internal bool Seen(Camera eye)
        {
            foreach (var joint in joints)
            {
                if (!joint) continue;
                var p = eye.transform.InverseTransformPoint(joint.position);
                float tall = p.z * Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad);
                if (p.z > 0 && Mathf.Abs(p.y) < tall && Mathf.Abs(p.x) < tall * 1.6f) return true;
            }
            return false;
        }

        internal void Fist(out Vector3 at, out Quaternion grip)
        {
            at = shoulder + now.lean + now.bone * thick + now.line * thin + now.hand * socketAt;
            grip = now.hand * socketTurn;
        }

        internal void Rim(Vector3[] cut, out Vector3 elbow, out Vector3 wrist)
        {
            int half = cut.Length / 2;
            for (int i = 0; i < cut.Length; i++)
            {
                float turn = 2 * Mathf.PI * i / half;
                cut[i] = upper.TransformPoint((boneLine * (thick * (i < half ? .42f : .05f)) + (boneAside * Mathf.Cos(turn) + boneUp * Mathf.Sin(turn)) * Wide) / grow);
            }
            elbow = lower.position;
            wrist = palm.position;
        }
        const float Wide = .09f;
        readonly Vector3 boneLine, boneAside, boneUp;

        // Loosely by one number, as the loose fist of a runner, or around a thing as Around() has found it.
        void Close(float curl, float[] round, float closed, float balled = 0)
        {
            if (round == null) closed = 0;
            if (Mathf.Abs(curl - curled) < .002f && Mathf.Abs(closed - around) < .002f && Mathf.Abs(balled - fist) < .002f && round == around15) return;
            curled = curl;
            around = closed;
            around15 = round;
            fist = balled;
            for (int i = 0; i < joints.Length; i++)
            {
                if (!joints[i]) continue;
                float angle = Mathf.Lerp((i < 3 ? ThumbFold[i] : Fold[i % 3]) * curl, Runner.Fist[i], balled);
                Bow(i, closed > 0 ? Mathf.Lerp(angle, round[i], closed) : angle);
            }
            // The thumb lies on the index finger, and that is not on the way it closes around things.
            if (joints[0]) joints[0].localRotation *= Quaternion.AngleAxis(side * Runner.ThumbIn * balled * (1 - closed), Vector3.forward) *
                Quaternion.AngleAxis(side * Runner.ThumbUp * balled * (1 - closed), Vector3.up);
        }

        void Bow(int i, float angle) => joints[i].localRotation = open[i] * Quaternion.AngleAxis(angle, hinge);

        // The palm as a floor: +Y up out of it, +Z where the fingers point.
        internal Quaternion Palm(Vector3 fist, Vector3 thumb, float swing)
        {
            var hand = Settle(fist, thumb, 0, swing);
            return Quaternion.LookRotation(hand * straight, hand * palmSide * -side);
        }

        internal float[] Around(float radius, float thumb, float slant = 0)
        {
            var axis = Lies(slant) * Vector3.forward;
            return Shut(p => Vector3.ProjectOnPlane(p - socketAt, axis).magnitude - radius, thumb);
        }

        // Something that lies on the palm, as a box.
        internal float[] Under(HeldPose pose, float swing)
        {
            var hand = Settle(pose.fist, pose.axis, 0, swing);
            var into = Quaternion.Inverse(pose.seen);
            return Shut(p =>
            {
                var q = into * (hand * (p - socketAt)) / pose.near + pose.point - pose.box.center;
                q = new Vector3(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) - pose.box.extents;
                return Vector3.Max(q, Vector3.zero).magnitude * pose.near;
            }, pose.curl);
        }

        // Shuts every finger until it touches the thing: first all three joints together, then only those in front of the part that
        // already lies on it. Off: how far a point of the hand is from the thing. Asked once per thing.
        float[] Shut(System.Func<Vector3, float> off, float thumb)
        {
            const float Skin = .0105f;
            var round = new float[15];
            for (int p = 0; p < 3; p++) round[p] = ThumbFold[p] * thumb;
            Vector3 At(Vector3 world) => Quaternion.Inverse(palm.rotation) * (world - palm.position) / space.lossyScale.x;
            bool Touches(Vector3 a, Vector3 b)
            {
                for (int k = 0; k <= 4; k++) if (off(Vector3.Lerp(a, b, k / 4f)) < Skin) return true;
                return false;
            }
            for (int f = 1; f < 5; f++)
            {
                Transform first = joints[f * 3], second = joints[f * 3 + 1], third = joints[f * 3 + 2];
                if (!first || !second || !third) continue;
                for (int p = 0; p < 3; p++) Bow(f * 3 + p, 0);
                var tip = Quaternion.Inverse(third.rotation) * (third.position - second.position) * .85f;
                int free = 0;
                for (float c = 0; c <= 1.2f && free < 3; c += .02f)
                {
                    for (int p = free; p < 3; p++) round[f * 3 + p] = Mathf.Min(Fold[p] * c, Most[p]);
                    for (int p = 0; p < 3; p++) Bow(f * 3 + p, round[f * 3 + p]);
                    Vector3 a = At(first.position), b = At(second.position), d = At(third.position), e = At(third.position + third.rotation * tip);
                    if (Touches(d, e)) free = 3;
                    else if (Touches(b, d)) free = Mathf.Max(free, 2);
                    else if (Touches(Vector3.Lerp(a, b, .35f), b)) free = Mathf.Max(free, 1);
                }
            }
            curled = -1;
            return round;
        }
        static readonly float[] Most = {92, 104, 72};

        internal string Wrist()
        {
            var f = Quaternion.Inverse(now.hand) * now.line;
            float aside = Mathf.Atan2(Vector3.Dot(f, toThumb), Vector3.Dot(f, straight)) * Mathf.Rad2Deg;
            float bent = -side * Mathf.Asin(Vector3.Dot(f, palmSide)) * Mathf.Rad2Deg;
            return $"to the little finger {aside:0}, into the palm {bent:0}, shoulder {now.lean.magnitude * 100:0} cm";
        }

        internal string Strain(Vector3 fist, Vector3 thumb, float empty, float swing)
        {
            Solve(fist, Settle(fist, thumb, empty, swing), swing, out var lean, out _, out _, out _, out _, out float twist, out float tilt, out float nod);
            return $"twist {twist:0}, tilt {tilt:0}, nod {nod:0}, shoulder {lean.magnitude * 100:0} cm";
        }
    }

    internal static class ArmCheck
    {
        // Gloves have no arm. Written as a question so that the calls read the same for both.
        internal static bool Real(this Arm arm) => arm != null;
    }
}
