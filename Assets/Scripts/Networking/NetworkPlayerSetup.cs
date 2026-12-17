using Mirror;
using UnityEngine;

/// <summary>
/// Configures local player vs remote teammate representation on PlayerNetworked.prefab in Mirror.
/// Ensures Camera, AudioListener, HUD, and local input only run for isLocalPlayer.
/// </summary>
public class NetworkPlayerSetup : NetworkBehaviour
{
    [Header("Local vs Remote Visuals")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private AudioListener audioListener;
    [SerializeField] private GameObject remoteBodyVisual;

    [SyncVar] private uint heldItemId;
    private PlayerInventory inventory;
    private PlayerHealth health;
    private Transform socket;
    private LootItem displayed;
    private GameObject model;

    public static Transform EnsureItemSocket(Transform visual)
    {
        var point = visual.Find("ThirdPersonItemSocket");
        if (point) return point;
        point = new GameObject("ThirdPersonItemSocket").transform;
        point.SetParent(visual,false);
        point.localPosition = new Vector3(.33f,.86f,.06f);
        return point;
    }

    public override void OnStartServer()
    {
        base.OnStartServer();
        inventory = GetComponent<PlayerInventory>();
        health = GetComponent<PlayerHealth>();
        inventory.OnInventoryChanged += PublishItem;
        inventory.OnSelectedSlotChanged += SelectionChanged;
        PublishItem();
    }

    public override void OnStopServer()
    {
        if (inventory)
        {
            inventory.OnInventoryChanged -= PublishItem;
            inventory.OnSelectedSlotChanged -= SelectionChanged;
        }
        base.OnStopServer();
    }

    private void SelectionChanged(int _) => PublishItem();

    private void PublishItem()
    {
        var item = inventory.SelectedItem;
        heldItemId = item && !health.IsDead ? item.netId : 0;
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        health = GetComponent<PlayerHealth>();
        if (remoteBodyVisual) socket = EnsureItemSocket(remoteBodyVisual.transform);
        ApplyOwnershipVisuals();
    }

    public override void OnStopClient()
    {
        ClearModel();
        base.OnStopClient();
    }

    private void ClearModel()
    {
        if (model)
        {
            model.SetActive(false);
            Destroy(model);
        }
        model = null;
        displayed = null;
    }

    private void LateUpdate()
    {
        if (!isClient || isLocalPlayer || !socket) return;
        if (heldItemId == 0 || health.IsDead)
        {
            if (model) ClearModel();
            return;
        }
        if (displayed && displayed.netId == heldItemId && displayed.IsInInventory) return;
        if (model) ClearModel();
        // A late join may receive the public ID before the corresponding loot spawn.
        if (!NetworkClient.spawned.TryGetValue(heldItemId,out var identity) || !identity ||
            !identity.TryGetComponent<LootItem>(out var item) || !item.IsInInventory) return;
        displayed = item;
        model = BuildModel(item,socket);
    }

    private static GameObject BuildModel(LootItem item, Transform point)
    {
        var visual = item.transform.Find("Visual");
        if (!visual) return null;
        var grip = new GameObject("Held geometry").transform;
        grip.SetParent(point,false);
        var bounds = new Bounds();
        bool first = true;
        // Rebuild transforms and render components only. Never instantiate the loot behaviour.
        void Copy(Transform source, Transform parent)
        {
            var part = new GameObject(source.name).transform;
            part.SetParent(parent,false);
            part.localPosition = source.localPosition;
            part.localRotation = source.localRotation;
            part.localScale = source.localScale;
            if (source.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                source.TryGetComponent<MeshRenderer>(out var original))
            {
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var renderer = part.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = original.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var box = filter.sharedMesh.bounds;
                var matrix = grip.worldToLocalMatrix * part.localToWorldMatrix;
                for (int i=0;i<8;i++)
                {
                    var signs = new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1);
                    var corner = matrix.MultiplyPoint3x4(box.center + Vector3.Scale(box.extents,signs));
                    if (first) bounds = new Bounds(corner,Vector3.zero);
                    else bounds.Encapsulate(corner);
                    first = false;
                }
            }
            foreach (Transform child in source)
                if (child.gameObject.activeSelf) Copy(child,part);
        }
        Copy(visual,grip);
        bool longWeapon = item is HuntingWeaponItem;
        bool carried = item is MedkitItem || item is DefibrillatorItem || bounds.size.x > .3f;
        float length = longWeapon ? 1.15f : item is FlareItem ? .28f : carried ? .34f : .17f;
        float scale = length / Mathf.Max(.001f,bounds.size.x,bounds.size.y,bounds.size.z);
        grip.localScale = Vector3.one * scale;
        grip.localRotation = longWeapon ? Quaternion.Euler(-18,0,0) :
            carried ? Quaternion.Euler(0,90,0) : Quaternion.Euler(18,0,-8);
        var offset = longWeapon ? new Vector3(.03f,0,.22f) :
            carried ? new Vector3(.055f,-bounds.extents.y*scale,.025f) : Vector3.zero;
        grip.localPosition = offset - grip.localRotation * (bounds.center * scale);
        return grip.gameObject;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        ApplyOwnershipVisuals();
        BindLocalPlayerToSceneUI();
    }

    private void ApplyOwnershipVisuals()
    {
        if (playerCamera == null)
            playerCamera = GetComponentInChildren<Camera>(true);

        if (audioListener == null)
            audioListener = GetComponentInChildren<AudioListener>(true);

        name = isLocalPlayer
            ? (isServer ? $"Player_{netId} (Host)" : $"Player_{netId} (Local)")
            : $"Player_{netId} (Remote)";

        if (playerCamera != null)
            playerCamera.enabled = isLocalPlayer;

        if (audioListener != null)
            audioListener.enabled = isLocalPlayer;

        if (remoteBodyVisual != null)
            remoteBodyVisual.SetActive(!isLocalPlayer);
    }

    private void BindLocalPlayerToSceneUI()
    {
        GameHUD hud = FindFirstObjectByType<GameHUD>();
        if (hud != null)
        {
            hud.BindLocalPlayer(
                GetComponent<PlayerController>(),
                GetComponent<PlayerInventory>(),
                GetComponent<PlayerHealth>(),
                GetComponent<PlayerFlashlight>());
        }

        InteractionUI interactionUI = FindFirstObjectByType<InteractionUI>();
        PlayerInteraction interaction = GetComponent<PlayerInteraction>();
        if (interaction != null && interactionUI != null)
            interaction.SetInteractionUI(interactionUI);

        PlayerController controller = GetComponent<PlayerController>();
        if (controller != null)
            controller.SetCursorLocked(true);
    }
}
