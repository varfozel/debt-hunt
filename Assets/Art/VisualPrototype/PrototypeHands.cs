using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DebtHunt.Art
{
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class PrototypeHands : MonoBehaviour
    {
        PlayerController motor;
        PlayerInventory inventory;
        Transform left, right, socket;
        Mesh glove;
        LootItem held;
        MeshRenderer[] originals;
        Quaternion previous;
        Vector2 sway;
        float cycle, stride, sprint, crouch, lift, landing;
        bool grounded;

        public void Setup(PrototypeLocalSession session)
        {
            motor = session.player;
            inventory = motor.GetComponent<PlayerInventory>();
            previous = transform.rotation;
            glove = FieldGlove.Build();
            var materials = new[] {session.sleeve, session.leather, session.trim};
            Transform Hand(string label, float side)
            {
                var hand = new GameObject(label).transform;
                hand.SetParent(transform, false);
                hand.localScale = new Vector3(side, 1, 1) * .53f;
                hand.gameObject.AddComponent<MeshFilter>().sharedMesh = glove;
                var renderer = hand.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                return hand;
            }
            left = Hand("Left glove", -1);
            right = Hand("Right glove", 1);
            socket = new GameObject("Grip").transform;
            socket.SetParent(right, false);
            if (inventory.HasAnyLoot || session.starterKit == null) return;
            foreach (var prefab in session.starterKit)
            {
                if (!prefab) continue;
                var item = Instantiate(prefab);
                if (!inventory.TryAddItem(item)) Destroy(item.gameObject);
            }
        }

        // Copy only visible geometry. The inventory still owns pickup, use, physics and drop.
        void Equip(LootItem item)
        {
            if (originals != null)
                foreach (var source in originals)
                    if (source) source.forceRenderingOff = false;
            foreach (Transform part in socket)
            {
                part.gameObject.SetActive(false);
                Destroy(part.gameObject);
            }
            held = item;
            lift = 1;
            if (!item) return;
            var root = item.transform;
            originals = (root.Find("Visual") ?? root).GetComponentsInChildren<MeshRenderer>();
            socket.localRotation = Quaternion.identity;
            socket.localScale = Vector3.one;
            socket.localPosition = Vector3.zero;
            var bounds = new Bounds();
            bool first = true;
            foreach (var source in originals)
            {
                if (!source.enabled || !source.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) continue;
                var part = new GameObject(source.name).transform;
                part.SetParent(socket, false);
                part.localPosition = root.InverseTransformPoint(source.transform.position);
                part.localRotation = Quaternion.Inverse(root.rotation) * source.transform.rotation;
                var scale = source.transform.lossyScale;
                var parent = root.lossyScale;
                part.localScale = new Vector3(scale.x/parent.x, scale.y/parent.y, scale.z/parent.z);
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = part.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = source.sharedMaterials;
                copy.shadowCastingMode = ShadowCastingMode.Off;
                source.forceRenderingOff = true;
                var box = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i&1)==0 ? -1:1, (i&2)==0 ? -1:1, (i&4)==0 ? -1:1);
                    var point = part.localPosition + part.localRotation * Vector3.Scale(part.localScale,
                        box.center + Vector3.Scale(box.extents, corner));
                    if (first) bounds = new Bounds(point, Vector3.zero);
                    else bounds.Encapsulate(point);
                    first = false;
                }
            }
            bool spear = item is HuntingWeaponItem;
            bool flare = item is FlareItem;
            float size = spear ? .64f : flare ? .23f : item is MedkitItem ? .19f : .12f;
            float ratio = size / Mathf.Max(.001f, bounds.size.x, bounds.size.y, bounds.size.z);
            socket.localScale = Vector3.one * ratio;
            socket.localRotation = Quaternion.Euler(spear ? -12 : flare ? 14 : -8, 0, flare ? 14 : 0);
            var center = new Vector3(-.018f, .024f + bounds.extents.y * ratio, spear ? .24f : .075f);
            socket.localPosition = center - socket.localRotation * (bounds.center * ratio);
        }

        void LateUpdate()
        {
            if (!inventory) return;
            var selected = inventory.SelectedItem;
            if (!ReferenceEquals(held, selected) || (!held && originals != null)) Equip(selected);
            if (!held) originals = null;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            float blend = 1 - Mathf.Exp(-12 * dt);
            var delta = Quaternion.Inverse(previous) * transform.rotation;
            previous = transform.rotation;
            var turn = delta.eulerAngles;
            sway = Vector2.Lerp(sway, Vector2.ClampMagnitude(new Vector2(
                -Mathf.DeltaAngle(0, turn.y), Mathf.DeltaAngle(0, turn.x)) / dt, 240), blend);
            float speed = motor.CurrentHorizontalSpeed;
            stride = Mathf.Lerp(stride, motor.IsGrounded ? Mathf.Clamp01(speed / 3) : 0, blend);
            sprint = Mathf.Lerp(sprint, motor.IsSprinting ? stride : 0, blend);
            crouch = Mathf.Lerp(crouch, motor.IsCrouching ? 1 : 0, blend);
            cycle += dt * Mathf.Clamp(speed * 2.5f, 4, 14);
            if (motor.IsGrounded && !grounded && Time.timeSinceLevelLoad > .5f) landing = 1;
            grounded = motor.IsGrounded;
            landing *= Mathf.Exp(-10 * dt);
            lift = Mathf.MoveTowards(lift, 0, dt * 4);
            Pose(left, -1);
            Pose(right, 1);
        }

        void Pose(Transform hand, int side)
        {
            float swing = side * Mathf.Sin(cycle) * stride * (1 + sprint);
            float bob = Mathf.Cos(cycle * 2) * stride;
            float equip = side > 0 ? lift * lift : 0;
            bool carrying = side > 0 && held;
            float x = side * (.116f + .008f * swing) + sway.x * .00005f;
            float y = (carrying ? -.098f : -.115f) + .003f * Mathf.Sin(Time.time * 2)
                + .005f * bob + .006f * swing + .008f * crouch + sway.y * .00004f
                - .024f * landing - .09f * equip;
            hand.localPosition = new Vector3(x, y, .218f + .015f * swing - .01f * sprint);
            hand.localRotation = Quaternion.Euler(-10 + 6 * swing + 24 * equip + 8 * landing,
                side * (-17 - 9 * sprint), side * (carrying ? -8 : -32) + 4 * swing);
        }

        void OnDisable()
        {
            if (socket) Equip(null);
            if (left) left.gameObject.SetActive(false);
            if (right) right.gameObject.SetActive(false);
        }

        void OnEnable()
        {
            if (left) left.gameObject.SetActive(true);
            if (right) right.gameObject.SetActive(true);
        }

        void OnDestroy()
        {
            if (glove) Destroy(glove);
        }
    }
}
