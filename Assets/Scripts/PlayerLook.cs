using UnityEngine;

[DefaultExecutionOrder(10)]
public class PlayerLook : MonoBehaviour
{
    [Header("Camera")]
    public Camera cam;
    [SerializeField] private Camera shootingCamera;

    public Camera ActiveCamera => shootingCamera != null && shootingCamera.isActiveAndEnabled ? shootingCamera : cam;

    [SerializeField] private float distance = 5f;
    [SerializeField] private float height = 1.5f;
    [SerializeField, Tooltip("Horizontal and vertical offset relative to the normal camera. Positive X moves right.")]
    private Vector2 normalShoulderOffset = new Vector2(0.65f, 0f);

    [Header("Camera Rotation")]
    [SerializeField] private float sensitivity = 0.15f;
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 60f;

    [Header("Camera Follow")]
    [SerializeField] private float followSpeed = 15f;

    [Header("Embedded Aim View")]
    [SerializeField, Tooltip("Horizontal and vertical offset relative to the aim camera. Positive X moves right.")]
    private Vector2 shootingShoulderOffset = new Vector2(0.70f, 0.25f);
    [SerializeField, Min(0.1f)] private float shootingDistance = 3.4f;
    [SerializeField, Min(0.01f)] private float shootingOffsetSmoothTime = 0.18f;
    [SerializeField, Range(1f, 179f)] private float shootingFieldOfView = 55f;

    private float yaw;
    private float pitch = 15f;
    private bool startShootingTransition;
    private Vector3 currentShootingOffset;
    private Vector3 shootingOffsetVelocity;

    private void Start()
    {
        // Lock and hide cursor
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Start camera facing the same direction as player
        yaw = transform.eulerAngles.y;
    }

    public void ProcessLook(Vector2 input)
    {
        // Trackpad / mouse movement
        yaw += input.x * sensitivity;
        pitch -= input.y * sensitivity;

        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    public void SetShootingView(bool held)
    {
        bool useEmbedded = held && isActiveAndEnabled && cam != null && shootingCamera != null
            && shootingCamera != cam && shootingCamera.gameObject.activeInHierarchy;
        if (cam == null || shootingCamera == null || shootingCamera == cam)
        {
            return;
        }

        if (cam.enabled == !useEmbedded && shootingCamera.enabled == useEmbedded)
        {
            return;
        }

        // Switch only the Camera components so Main Camera keeps its Audio Listener.
        cam.enabled = !useEmbedded;
        shootingCamera.enabled = useEmbedded;
        startShootingTransition = useEmbedded;
        Debug.Log(useEmbedded
            ? "[Aim Camera] Switched to Mushy's embedded camera."
            : "[Aim Camera] Restored Main Camera.", this);
    }

    private void OnDisable()
    {
        SetShootingView(false);
    }

    private void LateUpdate()
    {
        if (cam == null)
            return;

        Quaternion rotation =
            Quaternion.Euler(pitch, yaw, 0f);

        // Orbit around a point above Mushy's feet
        Vector3 targetPosition =
            transform.position + Vector3.up * height;

        Vector3 normalOffset = new Vector3(normalShoulderOffset.x, normalShoulderOffset.y, -distance);
        Vector3 desiredPosition = targetPosition + rotation * normalOffset;

        cam.transform.position = Vector3.Lerp(
            cam.transform.position,
            desiredPosition,
            followSpeed * Time.deltaTime
        );

        cam.transform.rotation = rotation;

        if (shootingCamera != null && shootingCamera.isActiveAndEnabled)
        {
            if (startShootingTransition)
            {
                currentShootingOffset = Quaternion.Inverse(rotation) * (cam.transform.position - targetPosition);
                shootingOffsetVelocity = Vector3.zero;
                startShootingTransition = false;
            }

            Vector3 desiredShootingOffset = new Vector3(shootingShoulderOffset.x, shootingShoulderOffset.y, -shootingDistance);
            currentShootingOffset = Vector3.SmoothDamp(
                currentShootingOffset, desiredShootingOffset, ref shootingOffsetVelocity, shootingOffsetSmoothTime);

            // The imported camera faces Mushy. Use the live look direction only while it renders gameplay.
            shootingCamera.usePhysicalProperties = false;
            shootingCamera.fieldOfView = shootingFieldOfView;
            shootingCamera.transform.SetPositionAndRotation(targetPosition + rotation * currentShootingOffset, rotation);
        }
    }
}
