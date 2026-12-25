using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LobbyUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private NetworkSessionManager sessionManager;
    [SerializeField] private GameObject lobbyPanelRoot;
    [SerializeField] private TMP_InputField ipInputField;
    [SerializeField] private TMP_InputField portInputField;
    [SerializeField] private Button hostButton;
    [SerializeField] private Button joinButton;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private TextMeshProUGUI hudSessionBadgeText;

    private void Start()
    {
        ResolveReferences();

        if (ipInputField != null && string.IsNullOrWhiteSpace(ipInputField.text))
            ipInputField.text = "localhost";

        if (portInputField != null && string.IsNullOrWhiteSpace(portInputField.text))
            portInputField.text = sessionManager != null ? sessionManager.DefaultPort.ToString() : "7777";

        if (hostButton != null)
            hostButton.onClick.AddListener(OnHostClicked);

        if (joinButton != null)
            joinButton.onClick.AddListener(OnJoinClicked);

        if (sessionManager != null)
            sessionManager.OnSessionStateChanged += RefreshUI;

        bool alreadyConnected = sessionManager != null && sessionManager.IsConnected;
        if (lobbyPanelRoot != null)
            lobbyPanelRoot.SetActive(!alreadyConnected);

        if (!alreadyConnected)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        RefreshUI();
    }

    private void OnDestroy()
    {
        if (sessionManager != null)
            sessionManager.OnSessionStateChanged -= RefreshUI;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F9) && lobbyPanelRoot != null)
        {
            bool show = !lobbyPanelRoot.activeSelf;
            lobbyPanelRoot.SetActive(show);
            Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = show;
        }

        UpdateSessionBadge();
    }

    private void OnHostClicked()
    {
        ResolveReferences();
        if (sessionManager == null)
            return;

        ushort port = ParsePort();
        if (sessionManager.StartHost(port))
        {
            if (lobbyPanelRoot != null)
                lobbyPanelRoot.SetActive(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        RefreshUI();
    }

    private void OnJoinClicked()
    {
        ResolveReferences();
        if (sessionManager == null)
            return;

        string ip = ipInputField != null ? ipInputField.text : "localhost";
        ushort port = ParsePort();

        if (sessionManager.StartClient(ip, port))
        {
            if (lobbyPanelRoot != null)
                lobbyPanelRoot.SetActive(false);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        RefreshUI();
    }

    private ushort ParsePort()
    {
        if (portInputField != null && ushort.TryParse(portInputField.text, out ushort parsed) && parsed > 0)
            return parsed;

        return sessionManager != null ? sessionManager.DefaultPort : (ushort)7777;
    }

    private void RefreshUI()
    {
        ResolveReferences();
        string summary = sessionManager != null ? sessionManager.GetStatusSummary() : "NetworkSessionManager is missing.";

        if (statusText != null)
            statusText.text = summary;

        UpdateSessionBadge();
    }

    private void UpdateSessionBadge()
    {
        if (hudSessionBadgeText == null || sessionManager == null)
            return;

        bool connected = NetworkServer.active || NetworkClient.active;
        hudSessionBadgeText.gameObject.SetActive(connected);
        if (connected)
            hudSessionBadgeText.text = sessionManager.GetStatusSummary();
    }

    private void ResolveReferences()
    {
        if (sessionManager == null)
            sessionManager = NetworkSessionManager.Instance != null
                ? NetworkSessionManager.Instance
                : FindFirstObjectByType<NetworkSessionManager>();
    }
}
