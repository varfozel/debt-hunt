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
        const float ThrowTime = .42f, UseTime = .4f, ChopTime = .62f, ReachTime = .42f;

        PlayerController motor;
        PlayerInventory inventory;
        PlayerFlashlight torch;
        PlayerHealth health;
        NetworkPlayerSetup setup;
        PlayerCamera eyes;
        Transform space, thing, lamp, glass, arms;
        Hand left, right;
        Mesh glove;
        LootItem held;
        HeldPose pose;
        readonly List<MeshRenderer> originals = new List<MeshRenderer>();
        Quaternion previous;
        Vector3 feet;
        Vector2 sway;
        int stack;
        float cycle, stride, sprint, crouch, lift, landing, air, stow, lit, support;
        float kick, toss, use, chop, reach, clicked = -9, dropped = -9;
        bool grounded, charged, throws, free;

        // One side. The place of the fist and the way its thumb points, in metres and directions of the eye.
        sealed class Hand
        {
            public readonly int side;
            public Transform glove;
            public Arm arm;
            public Vector3 at, axis;
            public float curl;

            public Hand(int side)
            {
                this.side = side;
                Rest(out at, out axis, out curl);
            }

            // Empty hands swing below the picture. They come up in a run or a fall.
            public void Rest(out Vector3 place, out Vector3 thumb, out float fingers)
            {
                place = new Vector3(side * .25f, -.42f, .36f);
                thumb = new Vector3(side * -.55f, .62f, .55f).normalized;
                fingers = .38f;
            }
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
            string label = "Arms_" + person;
            if (arms || !space || !CampaignKit.Has(label)) return;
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
        }

        // Copy only visible geometry. The inventory still owns pickup, use, physics and drop.
        void Equip(LootItem item)
        {
            Uncover();
            if (thing)
            {
                thing.gameObject.SetActive(false);
                Destroy(thing.gameObject);
                thing = null;
            }
            held = null;
            lift = 1;
            if (!item) return;
            held = item;
            stack = item.StackCount;
            thing = HeldPose.Copy(item, space, originals, out pose);
            foreach (var source in originals) source.forceRenderingOff = true;
            throws = item is FlareItem || item is AxeItem || CampaignState.Is(item, "Loot_SwampArtifact");
            charged = item is HuntingWeaponItem spear && spear.Ready;
            right.at = pose.fist;
            right.axis = pose.axis;
            right.curl = pose.curl;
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
            var selected = inventory.SelectedItem;
            if (ReferenceEquals(held, selected))
            {
                if (!selected) return;
                bool less = selected.StackCount < stack && Time.time - clicked < .8f;
                stack = selected.StackCount;
                if (!less) return;
                use = 1;
                Tell(NetworkPlayerSetup.Use);
                return;
            }
            bool lost = !ReferenceEquals(held, null) && (!held || !held.IsInInventory);
            if (!lost || clicked < dropped || Time.time - clicked > .8f)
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
            // Dead hands and hands on the cart are out of the picture.
            bool away = stow >= 1;
            if (space.gameObject.activeSelf == away) space.gameObject.SetActive(!away);
            if (!away) Pose(dt);
        }

        void Clicks()
        {
            var state = CampaignState.Active;
            bool busy = (health && health.IsDead) || (state && state.CartPuller == motor.transform);
            stow = Mathf.MoveTowards(stow, busy ? 1 : 0, Time.deltaTime * 3.4f);
            // The click that only catches the cursor again is not a blow.
            bool now = !busy && Cursor.lockState == CursorLockMode.Locked && !CampaignMenu.Open;
            if (now && free)
            {
                if (Input.GetKeyDown(KeyCode.G)) dropped = Time.time;
                if (Input.GetMouseButtonDown(0))
                {
                    clicked = Time.time;
                    if (held is AxeItem && chop <= .2f)
                    {
                        chop = 1;
                        Tell(NetworkPlayerSetup.Use);
                    }
                }
                if (Input.GetKeyDown(KeyCode.E) && reach <= 0 && Touches())
                {
                    reach = 1;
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
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(new Vector2(
                -Mathf.DeltaAngle(0, turn.y), Mathf.DeltaAngle(0, turn.x)) / dt, 240), blend);
            // Measured, because the controller moves twice per frame and remembers only the second step, the one down.
            var step = motor.transform.position - feet;
            feet = motor.transform.position;
            step.y = 0;
            float speed = step.magnitude / dt;
            if (speed > 14) speed = 0;
            stride = Mathf.Lerp(stride, motor.IsGrounded ? Mathf.Clamp01(speed / 3) : 0, blend);
            sprint = Mathf.Lerp(sprint, motor.IsSprinting ? stride : 0, blend);
            crouch = Mathf.Lerp(crouch, motor.IsCrouching ? 1 : 0, blend);
            air = Mathf.MoveTowards(air, motor.IsGrounded ? 0 : 1, dt * (motor.IsGrounded ? 6 : 2.5f));
            cycle += dt * Mathf.Clamp(speed * 2.5f, 4, 14);
            if (motor.IsGrounded && !grounded && Time.timeSinceLevelLoad > .5f) landing = 1;
            grounded = motor.IsGrounded;
            landing *= Mathf.Exp(-10 * dt);
            if (toss <= 0 && use <= 0) lift = Mathf.MoveTowards(lift, 0, dt * 4);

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
            if (use <= 0) Equip(null);
        }

        // Steps, breath and the turn of the head. The same for both hands, half a step apart.
        void Drift(int side, out Vector3 move, out Quaternion turn)
        {
            float calm = eyes && !eyes.EnableHeadBob ? .35f : 1;
            float swing = side * Mathf.Sin(cycle) * stride * (1 + sprint) * calm;
            float bob = Mathf.Cos(cycle * 2) * stride * calm;
            move = new Vector3(
                side * .015f * swing + sway.x * .0001f,
                .0057f * Mathf.Sin(Time.time * 2 + side * .6f) + .0095f * bob + .0115f * swing + .015f * crouch
                    + sway.y * .00008f - .046f * landing - .5f * stow * stow,
                .028f * swing - .019f * sprint);
            turn = Quaternion.Euler(6 * swing + 8 * landing + sway.y * .018f + 25 * stow,
                side * -9 * sprint - sway.x * .014f, 4 * swing + sway.x * .02f);
        }

        static float Ease(float t) => Mathf.SmoothStep(0, 1, t);

        void Pose(float dt)
        {
            float follow = 1 - Mathf.Exp(-11 * dt);
            bool burns = torch && torch.IsOn;
            bool full = thing;
            lit = Mathf.MoveTowards(lit, burns && stow < .5f ? 1 : 0, dt * 4.5f);
            support = Mathf.MoveTowards(support, full && lift < .4f && !burns && held is HuntingWeaponItem ? 1 : 0, dt * 4);

            // Right hand: the thing decides where it is.
            Vector3 at, axis;
            float curl;
            if (full || toss > 0) { at = pose.fist; axis = pose.axis; curl = pose.curl; }
            else
            {
                right.Rest(out at, out axis, out curl);
                at.y += .15f * sprint + .13f * air;
            }
            right.at = Vector3.Lerp(right.at, at, follow);
            right.axis = Vector3.Slerp(right.axis, axis, follow);
            right.curl = Mathf.Lerp(right.curl, curl, follow);
            Drift(1, out var move, out var turn);
            if (full) Carry(ref move, ref turn);
            at = right.at;
            axis = right.axis;
            curl = right.curl;
            if (toss > 0)
            {
                // The thing already flies. The arm follows it and opens.
                float t = 1 - toss, way = Mathf.Sin(Mathf.PI * Mathf.Min(1, t * 1.1f));
                move += new Vector3(-.06f, .16f, .2f) * way;
                turn = Quaternion.Euler(Mathf.Lerp(-42, 58, Ease(t * 1.7f)), -10 * way, 0) * turn;
                curl = Mathf.Lerp(curl, .06f, Ease(t * 3));
            }
            float touch = Mathf.Sin(Mathf.PI * (1 - reach));
            bool other = full && lit < .5f && support < .5f;
            if (reach > 0 && !other) Touch(right, full, touch, ref at, ref axis, ref curl, ref move);
            var fist = at + move;
            Place(right, fist, turn * axis, curl, full || toss > 0 ? 1 : 0, move, turn);
            if (full) Hold(fist, turn);

            // Left hand: the torch, the shaft of the spear or nothing.
            left.Rest(out at, out axis, out curl);
            at.y += .15f * sprint + .13f * air;
            if (lit > 0)
            {
                float up = Ease(lit);
                at = Vector3.Lerp(at, new Vector3(-.21f, -.2f, .4f), up);
                axis = Vector3.Slerp(axis, Beam(), up);
                curl = Mathf.Lerp(curl, .74f, up);
            }
            left.at = Vector3.Lerp(left.at, at, follow * 1.4f);
            left.axis = Vector3.Slerp(left.axis, axis, follow * 1.4f);
            left.curl = Mathf.Lerp(left.curl, curl, follow);
            Drift(-1, out var other2, out var turn2);
            at = left.at;
            axis = left.axis;
            curl = left.curl;
            if (reach > 0 && other) Touch(left, false, touch, ref at, ref axis, ref curl, ref other2);
            var grip = at + other2;
            var thumb = turn2 * axis;
            if (support > 0)
            {
                float on = Ease(support);
                var shaft = turn * right.axis;
                grip = Vector3.Lerp(grip, fist + shaft * .26f, on);
                thumb = Vector3.Slerp(thumb, shaft, on);
                curl = Mathf.Lerp(curl, .88f, on);
            }
            Place(left, grip, thumb, curl, Mathf.Max(lit, support), other2, turn2);
            Light(grip, thumb, burns);
        }

        // The beam lags a little behind the view. A third of that is enough for the hand to agree with it.
        Vector3 Beam()
        {
            var view = new Vector3(.035f, .033f, 1);
            return Vector3.Slerp(view.normalized, transform.InverseTransformDirection(torch.LightDirection), .33f);
        }

        void Light(Vector3 fist, Vector3 along, bool burns)
        {
            if (!lamp) return;
            bool shows = lit > .02f;
            if (lamp.gameObject.activeSelf != shows) lamp.gameObject.SetActive(shows);
            lamp.localRotation = Quaternion.LookRotation(along);
            lamp.localPosition = fist + along * Torch.Reach;
            glass.localPosition = lamp.localPosition * (Glass / Size);
            glass.localRotation = lamp.localRotation;
            // With both hands on the cart it hangs on the chest, where the light started before there were hands.
            var grip = burns && stow < .5f ? glass : null;
            if (torch.Grip != grip) torch.Grip = grip;
        }

        // Rising from the pocket, the kick of the spear, the blow of the axe, the last look at something used up.
        void Carry(ref Vector3 move, ref Quaternion turn)
        {
            float hidden = lift * lift;
            move += new Vector3(0, -.44f * hidden + .026f * kick, -.1f * kick);
            float pitch = 26 * hidden - 9 * kick - 14 * sprint, yaw = -10 * sprint, roll = 0;
            if (use > 0)
            {
                float t = 1 - use, s = Ease(t);
                move += new Vector3(-.1f * s, .06f * Mathf.Sin(Mathf.PI * t) - .42f * s * s, -.1f * s);
                yaw -= 26 * s;
            }
            if (chop > 0)
            {
                // Up and back, down across the view, slowly home.
                float t = 1 - chop;
                float back = t < .3f ? Ease(t / .3f) : t < .46f ? 1 - Ease((t - .3f) / .16f) : 0;
                float down = t < .3f ? 0 : t < .46f ? Ease((t - .3f) / .16f) : 1 - Ease((t - .46f) / .54f);
                move += new Vector3(.03f, .13f, -.07f) * back + new Vector3(-.15f, .03f, .15f) * down;
                pitch += -36 * back + 64 * down;
                yaw += 8 * back - 26 * down;
                roll += -10 * back + 20 * down;
            }
            turn = Quaternion.Euler(pitch, yaw, roll) * turn;
        }

        void Touch(Hand hand, bool full, float way, ref Vector3 at, ref Vector3 axis, ref float curl, ref Vector3 move)
        {
            if (full || !hand.arm.Real()) { move += new Vector3(hand.side * -.05f, .03f, .12f) * way; return; }
            at = Vector3.Lerp(at, new Vector3(hand.side * .1f, -.16f, .56f), way);
            axis = Vector3.Slerp(axis, new Vector3(hand.side * -.85f, .3f, .4f).normalized, way);
            curl = Mathf.Lerp(curl, .12f, way);
        }

        void Hold(Vector3 fist, Quaternion turn)
        {
            var way = turn * pose.seen;
            if (pose.grip == Grip.Handle)
            {
                // What hangs from the fingers keeps its weight when he looks up or down, and swings with the steps.
                var up = Vector3.Slerp(Vector3.up, Quaternion.Inverse(transform.rotation) * Vector3.up, .55f);
                way = Quaternion.FromToRotation(Vector3.up, up) *
                    Quaternion.Euler(3 * Mathf.Sin(cycle) * stride, 0, 2.5f * Mathf.Cos(cycle) * stride - sway.x * .03f) * way;
            }
            thing.localScale = Vector3.one * pose.near;
            thing.localRotation = way;
            // The old glove cannot open its fingers, so what lies on the palm lies a little further back.
            if (pose.grip == Grip.Palm && !right.arm.Real()) fist += turn * new Vector3(0, .012f, -.05f);
            thing.localPosition = fist - way * (pose.at * pose.near);
        }

        // Middle of the closed fingers of the glove, its thumb side and the way back to its sleeve.
        static readonly Vector3 GloveFist = new Vector3(0, -.042f, .106f);

        void Place(Hand hand, Vector3 fist, Vector3 thumb, float curl, float holds, Vector3 move, Quaternion turn)
        {
            // Of all ways to turn a fist around a shaft the one that bends the wrist least: its top looks to the elbow.
            var grip = Quaternion.LookRotation(thumb, new Vector3(hand.side * .3f, -.46f, .06f) - fist);
            if (hand.arm.Real()) { hand.arm.Pose(fist, grip, curl); return; }
            float side = hand.side;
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
            toss = use = chop = reach = kick = 0;
            if (torch && torch.Grip == glass) torch.Grip = null;
            space.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (!space) return;
            previous = transform.rotation;
            feet = motor.transform.position;
            sway = Vector2.zero;
            grounded = true;
            free = false;
            space.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (glove) Destroy(glove);
        }
    }

    // One arm of flesh: shoulder, elbow, wrist and fingers, all in the space of the eye. It keeps the pose of the model as its
    // measure and never reads world positions again, so far from the centre of the map nothing trembles in front of the eye.
    internal sealed class Arm
    {
        static readonly string[] Fingers = {"Thumb", "Index", "Middle", "Ring", "Little"}, Parts = {"Proximal", "Intermediate", "Distal"};
        static readonly float[] Fold = {78, 88, 52}, ThumbFold = {19, 27, 37};

        readonly Transform upper, lower, palm;
        readonly Quaternion chest, upperRest, lowerRest, palmRest, socketTurn;
        readonly Vector3 shoulder, socketAt, pole, home;
        readonly float thick, thin, grow;
        readonly List<(Transform bone, Quaternion open, float fold)> joints = new List<(Transform, Quaternion, float)>();
        readonly Vector3 hinge = Vector3.left;
        float curled = -1;

        internal static bool Fits(Dictionary<string, Transform> bones, string side, string letter) =>
            bones.ContainsKey(side + "UpperArm") && bones.ContainsKey(side + "LowerArm") && bones.ContainsKey(side + "Hand") &&
            bones.ContainsKey("Hand_" + letter);

        internal Arm(Transform space, Dictionary<string, Transform> bones, string side, string letter, int sign)
        {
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
            pole = new Vector3(sign * .42f, -1, -.1f);
            // Bones are remembered against the line they follow and the hinge of the elbow, which is a little bent in the model.
            var bend = Vector3.Cross(elbow - shoulder, wrist - elbow);
            chest = inside * upper.parent.rotation;
            upperRest = Quaternion.Inverse(Quaternion.LookRotation(elbow - shoulder, bend)) * (inside * upper.rotation);
            lowerRest = Quaternion.Inverse(Quaternion.LookRotation(wrist - elbow, bend)) * (inside * lower.rotation);
            palmRest = Quaternion.Inverse(lower.rotation) * palm.rotation;
            var back = Quaternion.Inverse(inside * palm.rotation);
            socketTurn = back * (inside * socket.rotation);
            socketAt = back * (space.InverseTransformPoint(socket.position) - wrist);

            // Which way a finger closes depends on the exporter. The right way brings its tip into the fist.
            if (bones.TryGetValue(side + "MiddleProximal", out var knuckle) && bones.TryGetValue(side + "MiddleDistal", out var tip))
            {
                var open = knuckle.localRotation;
                float best = float.MaxValue;
                foreach (var way in new[] {Vector3.left, Vector3.right, Vector3.back, Vector3.forward})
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
                        joints.Add((bone, bone.localRotation, f == 0 ? ThumbFold[p] : Fold[p]));
        }

        internal void Pose(Vector3 fist, Quaternion grip, float curl)
        {
            var hand = grip * Quaternion.Inverse(socketTurn);
            var way = fist - hand * socketAt - shoulder;
            // What is further away than the arm is long takes the shoulder with it, as in life.
            float far = way.magnitude, most = (thick + thin) * .965f;
            way.Normalize();
            upper.localPosition = home + Quaternion.Inverse(chest) * way * (Mathf.Max(0, far - most) / grow);
            far = Mathf.Clamp(far, Mathf.Abs(thick - thin) * 1.02f + .001f, most);
            float along = (thick * thick + far * far - thin * thin) / (2 * far);
            var elbow = way * along + Vector3.ProjectOnPlane(pole, way).normalized * Mathf.Sqrt(Mathf.Max(0, thick * thick - along * along));
            var fore = way * far - elbow;
            var bend = Vector3.Cross(elbow, fore);
            var first = Quaternion.LookRotation(elbow, bend) * upperRest;
            var second = Quaternion.LookRotation(fore, bend) * lowerRest;

            // Half of the turn of the hand happens in the forearm, otherwise the cuff is wrung out.
            var line = fore.normalized;
            var rest = hand * Quaternion.Inverse(second * palmRest);
            float twist = 2 * Mathf.Atan2(rest.x * line.x + rest.y * line.y + rest.z * line.z, rest.w) * Mathf.Rad2Deg;
            second = Quaternion.AngleAxis(Mathf.DeltaAngle(0, twist) * .5f, line) * second;

            upper.localRotation = Quaternion.Inverse(chest) * first;
            lower.localRotation = Quaternion.Inverse(first) * second;
            palm.localRotation = Quaternion.Inverse(second) * hand;
            if (Mathf.Abs(curl - curled) < .002f) return;
            curled = curl;
            foreach (var joint in joints) joint.bone.localRotation = joint.open * Quaternion.AngleAxis(joint.fold * curl, hinge);
        }
    }

    internal static class ArmCheck
    {
        // Gloves have no arm. Written as a question so that the calls read the same for both.
        internal static bool Real(this Arm arm) => arm != null;
    }
}
