using Mirror;
using UnityEngine;

public class PlayerCamera : MonoBehaviour
{
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float minVerticalAngle = -80f;
    [SerializeField] private float maxVerticalAngle = 80f;

    private float verticalRotation = 0f;
    private NetworkIdentity ownerIdentity;

    private void Awake()
    {
        ownerIdentity = GetComponentInParent<NetworkIdentity>();
    }

    private void Update()
    {
        if (ownerIdentity != null && (NetworkServer.active || NetworkClient.active) && !ownerIdentity.isLocalPlayer)
            return;

        if (Cursor.lockState != CursorLockMode.Locked)
            return;

        float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity;
        verticalRotation -= mouseY;
        verticalRotation = Mathf.Clamp(verticalRotation, minVerticalAngle, maxVerticalAngle);

        transform.localRotation = Quaternion.Euler(verticalRotation, 0f, 0f);
    }
}
