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

    public override void OnStartClient()
    {
        base.OnStartClient();
        ApplyOwnershipVisuals();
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
