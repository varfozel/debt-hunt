using System;
using DebtHunt.World;
using Mirror;
using UnityEngine;

/// <summary>
/// Configures local player vs remote teammate representation on PlayerNetworked.prefab in Mirror.
/// Ensures Camera, AudioListener, HUD, and local input only run for isLocalPlayer.
/// Carries the few things others need to draw this player: which debtor, where he looks, what he holds, where his raven is.
/// </summary>
public class NetworkPlayerSetup : NetworkBehaviour
{
    internal const byte Use = 1, Throw = 2, Chop = 3, Caw = 4, Vault = 5;

    [Header("Local vs Remote Visuals")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private AudioListener audioListener;
    [SerializeField] private GameObject remoteBodyVisual;

    [SyncVar] private uint heldItemId;
    [SyncVar] private byte person;
    [SyncVar] private sbyte look;
    [SyncVar] private Vector3 raven;
    [SyncVar] private short ravenHeading;
    // What his hands work on, see CampaignLabor.
    [SyncVar] private byte labor, laborStrain;
    [SyncVar] private Vector3 laborAt, laborHand;
    private PlayerInventory inventory;
    private PlayerHealth health;
    private PlayerFlashlight torch;
    private Transform socket;
    private LootItem displayed;
    private Transform model;
    private HeldPose pose;
    private float nextLook, refreshLook, nextGesture, serverGesture, vanish;
    private sbyte sentLook;
    private bool lit;
    private float nextLabor, setDown;
    private MeshRenderer[] hidden;

    // One of the four debtors, the same on every machine. Solo has no server to choose, he is always the first.
    internal int Person => person > 0 ? person : 1;
    internal Vector3 Raven => raven;
    internal float RavenHeading => ravenHeading;
    internal event Action<byte> Gestured;

    // Degrees, down is positive. A lit torch already replicates its aim finer than the slow value here.
    internal float LookPitch
    {
        get
        {
            if (!isClient || isLocalPlayer) return playerCamera ? Pitch(playerCamera.transform.forward) : 0;
            return torch && torch.IsOn ? Pitch(torch.LightDirection) : look;
        }
    }

    private static float Pitch(Vector3 aim) => -Mathf.Asin(Mathf.Clamp(aim.y,-1f,1f)) * Mathf.Rad2Deg;

    // What the others see in his hand. Null while the hand is empty or the loot has not spawned here yet.
    internal Transform Model => model;
    internal LootItem Shown => model ? displayed : null;
    internal HeldPose Pose => pose;

    // A heavy thing is set down, it does not jump out of his arms: 0 he has it, 1 it stands on the ground.
    internal const float SetDownTime = .5f;
    internal float SetDown => setDown > 0 ? Mathf.Clamp01(1 - (setDown - Time.time) / SetDownTime) : 0;
    internal bool Leaves => setDown > 0;

    internal Labor Labor => isLocalPlayer || !isClient ? CampaignLabor.Now : (Labor)labor;
    internal Vector3 LaborAt => isLocalPlayer || !isClient ? CampaignLabor.At : laborAt;
    internal Vector3 LaborHand => isLocalPlayer || !isClient ? CampaignLabor.Hand : laborHand;
    internal float LaborStrain => isLocalPlayer || !isClient ? CampaignLabor.Strain : laborStrain / 255f;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        health = GetComponent<PlayerHealth>();
        torch = GetComponent<PlayerFlashlight>();
    }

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
        person = FreePerson();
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

    // The lowest debtor nobody plays. He keeps him for the whole session, whoever else leaves or comes back.
    private byte FreePerson()
    {
        int taken = 0;
        foreach (var other in PlayerHealth.AllPlayers)
            if (other && other != health && other.TryGetComponent<NetworkPlayerSetup>(out var setup))
                taken |= 1 << setup.person;
        for (byte i = 1; i <= 4; i++)
            if ((taken & (1 << i)) == 0) return i;
        return (byte)(1 + netId % 4);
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
        if (remoteBodyVisual && !socket) socket = EnsureItemSocket(remoteBodyVisual.transform);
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
            model.gameObject.SetActive(false);
            Destroy(model.gameObject);
        }
        model = null;
        displayed = null;
        vanish = setDown = 0;
        if (hidden == null) return;
        foreach (var r in hidden) if (r) r.forceRenderingOff = false;
        hidden = null;
    }

    // A real body has a real fist. The model moves there from the belt of the old figure.
    internal void Carry(Transform hand)
    {
        if (!hand || socket == hand) return;
        socket = hand;
        ClearModel();
    }

    private void LateUpdate()
    {
        if (isServer && raven != Vector3.zero && !health.IsDead) raven = Vector3.zero;
        if (isLocalPlayer)
        {
            SendLook();
            SendLabor();
        }
        else if (isClient && socket) ShowItem();
    }

    // The real thing already stands where it belongs. It is seen there when his arms have brought it down.
    private bool SettingDown()
    {
        if (!model || pose.grip != Grip.Arms || health.IsDead) return false;
        if (setDown <= 0)
        {
            if (displayed && displayed.IsInInventory && heldItemId == displayed.netId) return false;
            setDown = Time.time + SetDownTime;
            if (displayed)
            {
                hidden = displayed.GetComponentsInChildren<MeshRenderer>();
                foreach (var r in hidden) r.forceRenderingOff = true;
            }
        }
        if (Time.time < setDown) return true;
        ClearModel();
        return false;
    }

    private void ShowItem()
    {
        if (SettingDown()) return;
        if (heldItemId == 0 || health.IsDead)
        {
            if (!model) return;
            // What was used up is seen until the hand has done its work. What was thrown or dropped already lies elsewhere.
            if (displayed || health.IsDead) vanish = 0;
            else if (vanish <= 0) vanish = Time.time + .35f;
            if (Time.time >= vanish) ClearModel();
            return;
        }
        if (model && displayed && displayed.netId == heldItemId && displayed.IsInInventory) return;
        // A late join may receive the public ID before the corresponding loot spawn.
        LootItem item = null;
        bool here = NetworkClient.spawned.TryGetValue(heldItemId,out var identity) && identity &&
            identity.TryGetComponent(out item) && item.IsInInventory;
        // Gone together with its ID: the empty hand is announced a moment later.
        if (model && (here || displayed)) ClearModel();
        if (!here || model) return;
        displayed = item;
        model = HeldPose.Copy(item,socket,null,out pose);
    }

    // The yaw travels with the transform. The head needs the pitch too, a few times per second and only when it moved.
    private void SendLook()
    {
        if (!playerCamera || !torch || health.IsDead) return;
        if (lit != torch.IsOn)
        {
            lit = torch.IsOn;
            nextLook = 0;
        }
        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + (lit ? .5f : .1f);
        var pitch = (sbyte)Mathf.RoundToInt(Mathf.Clamp(Pitch(playerCamera.transform.forward),-89f,89f));
        if (Mathf.Abs(pitch-sentLook) < 3 && Time.unscaledTime < refreshLook) return;
        sentLook = pitch;
        refreshLook = Time.unscaledTime + 1f;
        if (isServer) look = pitch;
        else CmdLook(pitch);
    }

    // A few numbers when he begins and ends, and while it goes on only when they have changed enough to be seen.
    private void SendLabor()
    {
        var kind = health.IsDead ? Labor.None : CampaignLabor.Now;
        var strain = (byte)Mathf.RoundToInt(CampaignLabor.Strain * 255);
        bool same = labor == (byte)kind;
        if (same && (kind == Labor.None || Time.unscaledTime < nextLabor)) return;
        if (!same && Time.unscaledTime < nextLabor - .1f) return;
        Vector3 at = CampaignLabor.At, hand = CampaignLabor.Hand;
        if (same && Mathf.Abs(strain - laborStrain) < 20 && (at - laborAt).sqrMagnitude < .001f) return;
        nextLabor = Time.unscaledTime + .2f;
        if (isServer) SetLabor((byte)kind, at, hand, strain);
        else CmdLabor((byte)kind, at, hand, strain);
    }

    [Command]
    private void CmdLabor(byte kind, Vector3 at, Vector3 hand, byte strain) => SetLabor(kind, at, hand, strain);

    private void SetLabor(byte kind, Vector3 at, Vector3 hand, byte strain)
    {
        // Written so that a position that is not a number never passes.
        if (kind > (byte)Labor.Steady || kind != 0 && !((at - transform.position).sqrMagnitude < 36)) kind = 0;
        if (!((hand - at).sqrMagnitude < 4)) hand = Vector3.zero;
        labor = health.IsDead ? (byte)0 : kind;
        if (kind == 0) return;
        laborAt = at;
        laborHand = hand;
        laborStrain = strain;
    }

    [Command(channel = Channels.Unreliable)]
    private void CmdLook(sbyte pitch)
    {
        if (!health.IsDead) look = (sbyte)Mathf.Clamp((int)pitch,-89,89);
    }

    // Short movements of the hands that nothing else on the network tells the others about.
    internal void Show(byte kind)
    {
        Gestured?.Invoke(kind);
        if (!isLocalPlayer || Time.unscaledTime < nextGesture) return;
        nextGesture = Time.unscaledTime + .3f;
        if (isServer) RpcShow(kind);
        else CmdShow(kind);
    }

    [Command]
    private void CmdShow(byte kind)
    {
        // The living use their hands, the dead call.
        if (health.IsDead != (kind == Caw) || Time.unscaledTime < serverGesture) return;
        serverGesture = Time.unscaledTime + .2f;
        RpcShow(kind);
    }

    [ClientRpc(includeOwner = false)]
    private void RpcShow(byte kind) => Gestured?.Invoke(kind);

    // Only the dead fly. The server checks it, everyone else just draws the bird.
    internal void Fly(Vector3 at, float heading)
    {
        if (!isLocalPlayer) return;
        var turn = (short)Mathf.RoundToInt(Mathf.Repeat(heading,360f));
        if (isServer) SetRaven(at,turn);
        else CmdFly(at,turn);
    }

    [Command(channel = Channels.Unreliable)]
    private void CmdFly(Vector3 at, short heading) => SetRaven(at,heading);

    private void SetRaven(Vector3 at, short heading)
    {
        // Written so that a position that is not a number never passes.
        if (!health.IsDead || !(Mathf.Abs(at.x) < 520f && Mathf.Abs(at.z) < 520f && Mathf.Abs(at.y) < 500f)) return;
        raven = at;
        ravenHeading = heading;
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
