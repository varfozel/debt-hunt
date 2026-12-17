using Mirror;
using UnityEngine;

namespace DebtHunt.Art
{
    // Mirror deactivates scene identities on load. Only the offline demo owns this instance.
    [DisallowMultipleComponent]
    public sealed class PrototypeLocalSession : MonoBehaviour
    {
        public PlayerController player;
        public Material sleeve, leather, trim;
        public LootItem[] starterKit;

        bool Local => player && !NetworkServer.active && !NetworkClient.active;

        void Start()
        {
            if (!Local) return;
            player.gameObject.SetActive(true);
            var camera = player.GetComponentInChildren<Camera>();
            if (!camera || !sleeve || !leather || !trim || camera.TryGetComponent<PrototypeHands>(out _)) return;
            camera.gameObject.AddComponent<PrototypeHands>().Setup(this);
        }

        void Update()
        {
            if (Local && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                player.SetCursorLocked(true);
        }
    }
}
