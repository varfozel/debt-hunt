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
        const float Size = .4f, Glass = .7f, Support = .26f;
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
        Vector2 sway;
        int stack;
        float cycle, pace, sprint, crouch, lift, fell, landing, air, stow, lit, support, leaning;
        float kick, toss, use, chop, reach, grasp, clicked = -9, dropped = -9, touched = -9;
        bool vaults, charged, throws, free, struck;

        // One side. The place of the fist, the way its thumb points and how far the elbow swings out: 0 hangs, 90 aside.
        // Metres, directions and degrees of the eye.
        sealed class Hand
        {
            public readonly int side;
            public Transform glove;
            public Arm arm;
            public Vector3 at, axis;
            public float elbow, curl, empty = 1, rest, light, touch, brace, shaft;

            public Hand(int side)
            {
                this.side = side;
                Rest(out at, out axis, out curl);
            }

            public Vector3 LightAt => new Vector3(side * .21f, -.2f, .4f);
            public Vector3 TouchAt => new Vector3(side * .1f, -.16f, .56f);
            public Vector3 TouchAxis => new Vector3(side * -.85f, .3f, .4f).normalized;
            public Vector3 LeanAxis => new Vector3(side * -.92f, .12f, .36f).normalized;

            // A real arm knows where its elbow is comfortable. The poses that never change are thought through once.
            public void Learn()
            {
                Rest(out var place, out var thumb, out _);
                elbow = rest = arm.Ease(place, thumb, 1);
                light = arm.Ease(LightAt, Vector3.forward, 0);
                touch = arm.Ease(TouchAt, TouchAxis, 1);
                brace = arm.Ease(new Vector3(side * .19f, -.36f, .55f), LeanAxis, 1);
            }

            // Empty hands swing below the picture. They come up in a run or a fall.
            public void Rest(out Vector3 place, out Vector3 thumb, out float fingers)
            {
                place = new Vector3(side * .25f, -.475f, .36f);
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
            grasp = right.arm.Ease(pose.fist, pose.axis, 0);
            if (held is HuntingWeaponItem) left.shaft = left.arm.Ease(pose.fist + pose.axis * Support, pose.axis, 0);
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
            chop = 0;
            struck = false;
            if (!item) return;
            held = item;
            stack = item.StackCount;
            thing = HeldPose.Copy(item, space, originals, out pose);
            foreach (var source in originals) source.forceRenderingOff = true;
            throws = item is FlareItem || CampaignState.Is(item, "Loot_") && !CampaignState.Is(item, "Loot_MilitaryCase");
            charged = item is HuntingWeaponItem spear && spear.Ready;
            Grasp();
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
            bool away = stow >= 1;
            if (space.gameObject.activeSelf == away) space.gameObject.SetActive(!away);
            if (!away) Pose(dt);
        }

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
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(new Vector2(
                -Mathf.DeltaAngle(0, turn.y), Mathf.DeltaAngle(0, turn.x)) / dt, 240), blend);
            var step = motor.transform.position - feet;
            feet = motor.transform.position;
            float sink = -step.y / dt;
            step.y = 0;
            float speed = step.magnitude / dt;
            if (speed > 14) speed = sink = 0;
            if (!motor.IsVaulting) course = speed > 1 ? step / (speed * dt) : motor.transform.forward;
            pace = Mathf.Lerp(pace, motor.IsGrounded && !motor.IsVaulting ? Mathf.Clamp01(speed / 3) : 0, blend);
            sprint = Mathf.Lerp(sprint, motor.IsSprinting ? pace : 0, blend);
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

        // Steps, breath and the turn of the head. The same for both hands, one step apart: an arm is furthest back when the
        // foot of its side comes down.
        void Drift(int side, out Vector3 move, out Quaternion turn)
        {
            float calm = eyes && !eyes.EnableHeadBob ? .35f : 1;
            float swing = side * -Mathf.Cos(cycle) * pace * (1 + sprint) * calm;
            float bob = Mathf.Cos(cycle * 2 - .5f) * pace * calm;
            move = new Vector3(
                side * .015f * swing + sway.x * .0001f,
                .0057f * Mathf.Sin(Time.time * 2 + side * .6f) + .0095f * bob + .0115f * swing + .015f * crouch
                    + sway.y * .00008f - .075f * landing - .5f * stow * stow,
                .028f * swing - .019f * sprint);
            turn = Quaternion.Euler(6 * swing + 13 * landing + sway.y * .018f + 25 * stow,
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
                    at.y += .205f * sprint + .185f * air;
                }
                right.at = Vector3.Lerp(right.at, at, follow);
                right.axis = Vector3.Slerp(right.axis, axis, follow);
                right.elbow = Mathf.Lerp(right.elbow, elbow, follow);
                right.curl = Mathf.Lerp(right.curl, curl, follow);
                right.empty = Mathf.Lerp(right.empty, full ? 0 : 1, follow);
            }
            Drift(1, out var move, out var turn);
            if (full) Carry(ref move, ref turn);
            at = right.at;
            axis = right.axis;
            elbow = right.elbow;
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
            if (reach > 0 && !other) Touch(right, full, touch, ref at, ref axis, ref elbow, ref curl, ref empty, ref move);
            float brace = Ease(leaning);
            if (brace > 0) Brace(right, full, brace, ref at, ref axis, ref elbow, ref curl, ref empty, ref move);
            var fist = at + move;
            Place(right, fist, turn * axis, elbow, curl, empty, full || toss > 0 ? 1 : brace, move, turn);
            if (full) Hold(fist, turn);

            // Left hand: the torch, the shaft of the spear or nothing.
            left.Rest(out at, out axis, out curl);
            elbow = left.rest;
            at.y += .205f * sprint + .185f * air;
            float up = Ease(lit);
            if (lit > 0)
            {
                at = Vector3.Lerp(at, left.LightAt, up);
                axis = Vector3.Slerp(axis, Beam(), up);
                elbow = Mathf.Lerp(elbow, left.light, up);
                curl = Mathf.Lerp(curl, .74f, up);
            }
            left.at = Vector3.Lerp(left.at, at, follow * 1.4f);
            left.axis = Vector3.Slerp(left.axis, axis, follow * 1.4f);
            left.elbow = Mathf.Lerp(left.elbow, elbow, follow * 1.4f);
            left.curl = Mathf.Lerp(left.curl, curl, follow);
            left.empty = Mathf.Lerp(left.empty, 1 - up, follow * 1.4f);
            Drift(-1, out var other2, out var turn2);
            at = left.at;
            axis = left.axis;
            elbow = left.elbow;
            curl = left.curl;
            empty = left.empty;
            if (reach > 0 && other) Touch(left, false, touch, ref at, ref axis, ref elbow, ref curl, ref empty, ref other2);
            // The hand with the torch stays up, or he would climb in the dark.
            brace *= 1 - up;
            if (brace > 0) Brace(left, false, brace, ref at, ref axis, ref elbow, ref curl, ref empty, ref other2);
            var grip = at + other2;
            var thumb = turn2 * axis;
            if (support > 0)
            {
                float on = Ease(support);
                var shaft = turn * right.axis;
                grip = Vector3.Lerp(grip, fist + shaft * Support, on);
                thumb = Vector3.Slerp(thumb, shaft, on);
                elbow = Mathf.Lerp(elbow, left.shaft, on);
                curl = Mathf.Lerp(curl, .88f, on);
                empty *= 1 - on;
            }
            Place(left, grip, thumb, elbow, curl, empty, Mathf.Max(Mathf.Max(lit, support), brace), other2, turn2);
            Light(grip, thumb, burns);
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

        // Rising from the pocket, the kick of the spear, the last look at something used up.
        void Carry(ref Vector3 move, ref Quaternion turn)
        {
            float hidden = lift * lift;
            move += new Vector3(0, -.44f * hidden + .026f * kick, -.1f * kick);
            float pitch = 26 * hidden - 9 * kick - 14 * sprint, yaw = -10 * sprint;
            if (use > 0)
            {
                float t = 1 - use, s = Ease(t);
                move += new Vector3(-.1f * s, .06f * Mathf.Sin(Mathf.PI * t) - .42f * s * s, -.1f * s);
                yaw -= 26 * s;
            }
            turn = Quaternion.Euler(pitch, yaw, 0) * turn;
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
                    Quaternion.Euler(3 * Mathf.Sin(cycle) * pace, 0, 2.5f * Mathf.Cos(cycle) * pace - sway.x * .03f) * way;
            }
            thing.localScale = Vector3.one * pose.near;
            thing.localRotation = way;
            // The old glove cannot open its fingers, so what lies on the palm lies a little further back.
            if (pose.grip == Grip.Palm && !right.arm.Real()) fist += turn * new Vector3(0, .012f, -.05f);
            thing.localPosition = fist - way * (pose.at * pose.near);
        }

        // Middle of the closed fingers of the glove, its thumb side and the way back to its sleeve.
        static readonly Vector3 GloveFist = new Vector3(0, -.042f, .106f);

        void Place(Hand hand, Vector3 fist, Vector3 thumb, float elbow, float curl, float empty, float holds, Vector3 move, Quaternion turn)
        {
            if (hand.arm.Real()) { hand.arm.Pose(fist, thumb, empty, elbow, curl); return; }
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
            toss = use = chop = reach = kick = leaning = 0;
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

    // One arm of flesh: shoulder, elbow, wrist and fingers, all in the space of the eye. It keeps the pose of the model as its
    // measure and never reads world positions again, so far from the centre of the map nothing trembles in front of the eye.
    internal sealed class Arm
    {
        static readonly string[] Fingers = {"Thumb", "Index", "Middle", "Ring", "Little"}, Parts = {"Proximal", "Intermediate", "Distal"};
        static readonly float[] Fold = {78, 88, 52}, ThumbFold = {19, 27, 37};

        readonly Transform upper, lower, palm;
        readonly Quaternion chest, upperRest, lowerRest, palmRest, socketTurn;
        readonly Vector3 shoulder, socketAt, home, palmSide;
        readonly float thick, thin, grow, along, across;
        readonly int side;
        readonly List<(Transform bone, Quaternion open, float fold)> joints = new List<(Transform, Quaternion, float)>();
        readonly Vector3 hinge = Vector3.left;
        float curled = -1, turned;

        internal static bool Fits(Dictionary<string, Transform> bones, string side, string letter) =>
            bones.ContainsKey(side + "UpperArm") && bones.ContainsKey(side + "LowerArm") && bones.ContainsKey(side + "Hand") &&
            bones.ContainsKey("Hand_" + letter);

        internal Arm(Transform space, Dictionary<string, Transform> bones, string side, string letter, int sign)
        {
            this.side = sign;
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
            var back = Quaternion.Inverse(inside * palm.rotation);
            socketTurn = back * (inside * socket.rotation);
            socketAt = back * (space.InverseTransformPoint(socket.position) - wrist);
            palmSide = socketTurn * Vector3.right;
            // A handle lies obliquely in a fist: this far from the line of the forearm.
            float oblique = Vector3.Angle(inside * socket.forward, wrist - elbow) * Mathf.Deg2Rad;
            along = Mathf.Cos(oblique);
            across = Mathf.Sin(oblique);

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
                        joints.Add((bone, bone.localRotation, f == 0 ? ThumbFold[p] : Fold[p]));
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

        internal void Pose(Vector3 fist, Vector3 thumb, float empty, float swing, float curl)
        {
            var hand = Settle(fist, thumb, empty, swing);
            Solve(fist, hand, swing, out var lean, out var first, out var second, out var bone, out var line, out float twist, out _, out _);
            // The whole forearm turns with the hand, so nothing is wrung at the cuff. What is left meets at the elbow, outside
            // the picture, and the upper arm takes half of that.
            turned += Mathf.DeltaAngle(turned, twist);
            if (Mathf.Abs(turned) > 270) turned = twist;
            second = Quaternion.AngleAxis(turned, line) * second;
            first = Quaternion.AngleAxis(turned * .5f, bone) * first;

            upper.localPosition = home + Quaternion.Inverse(chest) * lean / grow;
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
