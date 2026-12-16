using UnityEngine;

[DefaultExecutionOrder(10)]
public class PlayerLook : MonoBehaviour
{
    [Header("Camera")]
    public Camera cam;
    [SerializeField] private Camera shootingCamera;

    public Camera ActiveCamera => cam;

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
    private Vector2 shootingShoulderOffset = new Vector2(0.85f, 0.25f);
    [SerializeField, Min(0.1f)] private float shootingDistance = 1.8f;
    [SerializeField, Min(0.01f)] private float shootingOffsetSmoothTime = 0.18f;
    [SerializeField, Range(1f, 179f)] private float shootingFieldOfView = 40f;

    [Header("ADS Transition")]

    [SerializeField, Min(0.01f)]
    private float adsTransitionTime = 0.25f;

    [SerializeField, Range(1f, 179f)]
    private float normalFieldOfView = 60f;

    private bool isAiming;
    private float adsBlend;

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
        isAiming = held;

        if (cam != null)
        {
            cam.enabled = true;
        }

        if (shootingCamera != null &&
            shootingCamera != cam)
        {
            shootingCamera.enabled = false;
        }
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

        Vector3 targetPosition =
            transform.position + Vector3.up * height;

        // Blend toward ADS or normal gameplay.
        adsBlend = Mathf.MoveTowards(
            adsBlend,
            isAiming ? 1f : 0f,
            Time.deltaTime / adsTransitionTime
        );

        // Smooth acceleration and deceleration.
        float blend = Mathf.SmoothStep(
            0f,
            1f,
            adsBlend
        );

        Vector3 normalOffset = new Vector3(
            normalShoulderOffset.x,
            normalShoulderOffset.y,
            -distance
        );

        Vector3 aimOffset = new Vector3(
            shootingShoulderOffset.x,
            shootingShoulderOffset.y,
            -shootingDistance
        );

        Vector3 blendedOffset = Vector3.Lerp(
            normalOffset,
            aimOffset,
            blend
        );

        Vector3 desiredPosition =
            targetPosition + rotation * blendedOffset;

        cam.transform.position = Vector3.Lerp(
            cam.transform.position,
            desiredPosition,
            1f - Mathf.Exp(-followSpeed * Time.deltaTime)
        );

        cam.transform.rotation = rotation;

        cam.usePhysicalProperties = false;

        cam.fieldOfView = Mathf.Lerp(
            normalFieldOfView,
            shootingFieldOfView,
            blend
        );
    }
}
