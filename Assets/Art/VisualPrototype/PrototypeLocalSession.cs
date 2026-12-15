using Mirror;
using UnityEngine;

namespace DebtHunt.Art
{
    // Mirror deactivates scene identities on load. Only the offline demo owns this instance.
    [DisallowMultipleComponent]
    public sealed class PrototypeLocalSession : MonoBehaviour
    {
        public PlayerController player;

        bool Local => player && !NetworkServer.active && !NetworkClient.active;

        void Start()
        {
            if (Local) player.gameObject.SetActive(true);
        }

        void Update()
        {
            if (Local && Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0))
                player.SetCursorLocked(true);
        }
    }
}
