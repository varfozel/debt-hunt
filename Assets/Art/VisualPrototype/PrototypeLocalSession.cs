using Mirror;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DebtHunt.Art
{
    // Mirror deactivates scene identities on load. Only the offline demo owns this instance.
    [DisallowMultipleComponent]
    public sealed class PrototypeLocalSession : MonoBehaviour
    {
        public PlayerController player;
        public Material sleeve, leather, trim;
        [System.Serializable]
        public struct Pickup
        {
            public LootItem prefab;
            public Vector2 point;
        }
        public Terrain terrain;
        public WerewolfAI predator;
        public Material rainMaterial;
        public int weatherSeed;
        public Pickup[] pickups;

        enum Mode { Menu, Connecting, Playing, Leaving }
        Mode mode;
        Camera review;
        AudioListener listener;
        PrototypeNetworkManager manager;
        NetworkSessionManager network;
        string address = "127.0.0.1", port = "7777";
        float deadline;

        void Awake()
        {
            if (!player) { enabled = false; return; }
            player.gameObject.SetActive(false);
            review = transform.Find("VisualPrototype_ReviewCamera").GetComponent<Camera>();
            listener = review.GetComponent<AudioListener>();
            review.enabled = listener.enabled = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Play(PlayerController local)
        {
            mode = Mode.Playing;
            review.enabled = listener.enabled = false;
            player = local;
            player.gameObject.SetActive(true);
            var camera = player.GetComponentInChildren<Camera>();
            camera.fieldOfView = review.fieldOfView;
            camera.nearClipPlane = review.nearClipPlane;
            camera.farClipPlane = review.farClipPlane;
            camera.allowHDR = review.allowHDR;
            var urp = camera.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            urp.antialiasingQuality = AntialiasingQuality.High;
            GetComponentInChildren<DebtHunt.Sound.AudioManager>().Bind(player,camera.GetComponent<AudioListener>());
            player.SetCursorLocked(true);
            if (terrain && pickups != null && pickups.Length > 0)
                PrototypeExpedition.Begin(this);
            if (!camera || !sleeve || !leather || !trim || camera.TryGetComponent<PrototypeHands>(out _)) return;
            camera.gameObject.AddComponent<PrototypeHands>().Setup(this);
        }

        System.Collections.IEnumerator Connect(bool host, ushort udp)
        {
            mode = Mode.Connecting;
            deadline = Time.realtimeSinceStartup + 20;
            var origin = player.transform.position;
            var rotation = player.transform.rotation;
            // Remove the scene identity before Mirror scans scene objects.
            Destroy(player.gameObject);
            yield return null;
            var go = new GameObject("Boreal KCP");
            go.SetActive(false);
            var transport = go.AddComponent<kcp2k.KcpTransport>();
            manager = go.AddComponent<PrototypeNetworkManager>();
            manager.transport = transport;
            manager.Configure(this,origin,rotation);
            network = go.AddComponent<NetworkSessionManager>();
            go.SetActive(true);
            listener.enabled = false;
            if (host) network.StartHost(udp);
            else network.StartClient(address.Trim(),udp);
        }

        System.Collections.IEnumerator Leave()
        {
            mode = Mode.Leaving;
            if (network && network.IsConnected) network.Disconnect();
            yield return null;
            var path = gameObject.scene.path;
#if UNITY_EDITOR
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(path,
                new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#else
            UnityEngine.SceneManagement.SceneManager.LoadScene(path);
#endif
        }

        void Update()
        {
            if (mode == Mode.Leaving) return;
            if (mode == Mode.Connecting && NetworkClient.localPlayer && GameManager.Instance)
                Play(NetworkClient.localPlayer.GetComponent<PlayerController>());
            if ((manager && manager.disconnected) || (mode == Mode.Connecting && Time.realtimeSinceStartup > deadline)
                || (mode != Mode.Menu && Input.GetKeyDown(KeyCode.F10)))
            {
                StartCoroutine(Leave());
                return;
            }
            if (mode == Mode.Playing && player && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                player.SetCursorLocked(true);
        }

        void OnGUI()
        {
            if (mode == Mode.Leaving) return;
            if (mode == Mode.Playing)
            {
                if (network) GUI.Box(new Rect(12,12,210,28),
                    $"{(NetworkServer.active ? "Хост" : "Клієнт")}   {network.ConnectedPlayerCount}/4    F10 · Вихід");
                return;
            }
            GUILayout.BeginArea(new Rect(Screen.width/2-180,Screen.height/2-134,360,268),GUI.skin.box);
            GUILayout.Label("DEBT HUNT   /   Лісова експедиція");
            if (mode == Mode.Menu)
            {
                if (GUILayout.Button("Грати соло",GUILayout.Height(36))) Play(player);
                GUILayout.Label("Адреса хоста та порт UDP");
                GUILayout.BeginHorizontal();
                address = GUILayout.TextField(address,128);
                port = GUILayout.TextField(port,5,GUILayout.Width(75));
                GUILayout.EndHorizontal();
                GUI.enabled = ushort.TryParse(port,out var udp) && udp > 0;
                if (GUILayout.Button("Створити гру   ·   до 4 гравців",GUILayout.Height(38))) StartCoroutine(Connect(true,udp));
                GUI.enabled &= !string.IsNullOrWhiteSpace(address);
                if (GUILayout.Button("Приєднатися",GUILayout.Height(38))) StartCoroutine(Connect(false,udp));
                GUI.enabled = true;
            }
            else GUILayout.Label("Підключення...    F10 · Скасувати");
            GUILayout.EndArea();
        }
    }
}
