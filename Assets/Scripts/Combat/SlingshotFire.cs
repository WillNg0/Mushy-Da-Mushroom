using UnityEngine;

[DefaultExecutionOrder(110)]
[RequireComponent(typeof(SlingshotBandDraw))]
public sealed class SlingshotFire : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera shootingCamera;
    [SerializeField] private SeedProjectile seedPrefab;

    [Header("Shooting Settings")]
    [SerializeField, Min(0.01f)]
    private float shotCooldown = 0.35f;

    [SerializeField, Min(1f)]
    private float aimRange = 45f;

    [Header("Charge Settings")]
    [SerializeField, Min(0.1f)]
    private float minLaunchSpeed = 5f;

    [SerializeField, Min(0.1f)]
    private float maxLaunchSpeed = 30f;

    [SerializeField, Min(0.1f)]
    private float maxChargeTime = 1.5f;

    [SerializeField, Min(1f)]
    private float fullChargeDamageMultiplier = 2f;

    [Header("Shot Audio")]
    [SerializeField] private AudioClip shotClip;
    [SerializeField, Range(0f, 1f)] private float shotVolume = 0.04f;
    [SerializeField, Range(0.5f, 2f)] private float shotPitch = 1f;

    private SlingshotBandDraw band;

    private PlayerLook playerLook;
    private AudioSource shotAudio;

    private bool isCharging;

    private float chargeTime;
    private float? queuedCharge;
    private float? bufferedCharge;
    private float nextShotTime;

    public bool IsCharging => isCharging;

    public float ChargePercent =>
        Mathf.Clamp01(chargeTime / maxChargeTime);

    public bool IsShotQueued => queuedCharge.HasValue;
    internal float BandChargePercent => queuedCharge ?? ChargePercent;

    private void Awake()
    {
        band = GetComponent<SlingshotBandDraw>();
        playerLook = GetComponent<PlayerLook>();

        if (shotClip != null)
        {
            shotClip.LoadAudioData();
            shotAudio = gameObject.AddComponent<AudioSource>();
            shotAudio.playOnAwake = false;
        }
    }

    public void UpdateShotInput(
        bool aiming,
        bool firePressed,
        bool fireHeld,
        bool fireReleased)
    {
        // Shooting is only allowed while aiming.
        if (!isActiveAndEnabled || !aiming)
        {
            CancelShot();
            return;
        }

        // The next draw can begin while the previous seed is still being released.
        if (!isCharging && !bufferedCharge.HasValue && (firePressed || fireHeld))
        {
            isCharging = true;
            chargeTime = 0f;
        }

        // Accumulate charge while LMB is held.
        if (isCharging && fireHeld && !firePressed)
        {
            chargeTime = Mathf.Min(
                chargeTime + Time.deltaTime,
                maxChargeTime
            );
        }

        // Release LMB to fire.
        if (isCharging && fireReleased)
        {
            if (queuedCharge.HasValue)
                bufferedCharge = ChargePercent;
            else
                queuedCharge = ChargePercent;

            isCharging = false;
            chargeTime = 0f;
        }
    }

    private void LateUpdate()
    {
        if (!queuedCharge.HasValue || Time.time < nextShotTime)
        {
            return;
        }

        Camera view = playerLook != null
            ? playerLook.ActiveCamera
            : shootingCamera;

        if (view == null ||
            !view.isActiveAndEnabled ||
            seedPrefab == null ||
            band == null ||
            !band.isActiveAndEnabled)
        {
            CancelShot();
            return;
        }

        if (!band.TryGetLaunchPosition(out _))
        {
            CancelShot();
            return;
        }

        // Wait until the existing band animation
        // is ready to release the seed.
        if (!band.TryReleaseShot(out Vector3 origin))
        {
            return;
        }

        float charge = queuedCharge.Value;
        float launchSpeed = Mathf.Lerp(minLaunchSpeed, maxLaunchSpeed, charge);
        float damageMultiplier = Mathf.Lerp(1f, fullChargeDamageMultiplier, charge);
        Vector3 direction = AimDirection(
            view,
            origin
        );

        SeedProjectile seed = Instantiate(
            seedPrefab,
            origin,
            Quaternion.LookRotation(direction)
        );

        DrawPredictedTrajectory(
            origin,
            direction * launchSpeed
        );

        seed.Launch(
            transform,
            direction * launchSpeed,
            damageMultiplier
        );

        if (shotAudio != null)
        {
            shotAudio.pitch = shotPitch;
            shotAudio.PlayOneShot(shotClip, shotVolume);
        }

        nextShotTime = Time.time + shotCooldown;
        queuedCharge = bufferedCharge;
        bufferedCharge = null;
    }

    public void CancelShot()
    {
        isCharging = false;
        chargeTime = 0f;
        queuedCharge = null;
        bufferedCharge = null;
    }

    private Vector3 AimDirection(Camera view, Vector3 origin)
    {
        Ray ray = view.ViewportPointToRay(
            new Vector3(0.5f, 0.5f, 0f)
        );

        float nearest = aimRange;

        Collider targetCollider = null;

        float muzzleDepth = Vector3.Dot(
            origin - ray.origin,
            ray.direction
        );

        // Find the intended target beneath the crosshair.
        foreach (RaycastHit hit in Physics.RaycastAll(
            ray,
            aimRange,
            ~0,
            QueryTriggerInteraction.Ignore))
        {
            if (hit.distance > muzzleDepth &&
                hit.distance < nearest &&
                !hit.collider.transform.IsChildOf(transform) &&
                hit.collider.GetComponentInParent<SeedProjectile>() == null)
            {
                nearest = hit.distance;
                targetCollider = hit.collider;
            }
        }

        Debug.Log(
            targetCollider != null
                ? $"Aiming at: {targetCollider.name} | Distance: {nearest:F2}"
                : $"No target hit. Using aim range: {aimRange}"
        );

        Vector3 target = ray.GetPoint(nearest);
        Vector3 toTarget = target - origin;

        Debug.DrawLine(
            target - Vector3.right * 0.25f,
            target + Vector3.right * 0.25f,
            Color.magenta,
            10f
        );

        Debug.DrawLine(
            target - Vector3.up * 0.25f,
            target + Vector3.up * 0.25f,
            Color.magenta,
            10f
        );

        Debug.DrawLine(
            target - Vector3.forward * 0.25f,
            target + Vector3.forward * 0.25f,
            Color.magenta,
            10f
        );

        Debug.DrawLine(
            ray.origin,
            target,
            Color.green,
            3f
        );

        Debug.DrawLine(
            origin,
            target,
            Color.cyan,
            3f
        );

        // Prevent shooting backward toward the camera.
        if (Vector3.Dot(toTarget, ray.direction) <= 0f)
        {
            return ray.direction;
        }

        if (TryCalculateBallisticDirection(
            origin,
            target,
            maxLaunchSpeed,
            out Vector3 direction))
        {
            Debug.DrawRay(
                origin,
                direction * 10f,
                Color.yellow,
                3f
            );

            return direction;
        }

        // Fall back to direct aiming if the target
        // cannot be reached at maximum launch speed.
        return toTarget.normalized;
    }

    private bool TryCalculateBallisticDirection(
    Vector3 origin,
    Vector3 target,
    float speed,
    out Vector3 direction)
    {
        direction = Vector3.zero;

        Vector3 displacement = target - origin;

        float gravity = Mathf.Abs(Physics.gravity.y);

        Vector3 horizontal = new Vector3(
            displacement.x,
            0f,
            displacement.z
        );

        float distance = horizontal.magnitude;
        float height = displacement.y;

        if (distance < 0.001f ||
            gravity < 0.001f ||
            speed <= 0f)
        {
            direction = displacement.normalized;
            return true;
        }

        float speedSquared = speed * speed;

        float discriminant =
            speedSquared * speedSquared -
            gravity *
            (
                gravity * distance * distance +
                2f * height * speedSquared
            );

        // The target is outside the projectile's
        // physically achievable range.
        if (discriminant < 0f)
        {
            return false;
        }

        // Choose the lower, faster trajectory.
        float angle = Mathf.Atan2(
            speedSquared - Mathf.Sqrt(discriminant),
            gravity * distance
        );

        direction =
            horizontal.normalized * Mathf.Cos(angle) +
            Vector3.up * Mathf.Sin(angle);

        direction.Normalize();

        return true;
    }

    private void OnDisable()
    {
        CancelShot();
    }

    private void DrawPredictedTrajectory(
    Vector3 origin,
    Vector3 velocity)
    {
        Vector3 previousPoint = origin;

        const float step = 0.05f;
        const int steps = 60;

        for (int i = 1; i <= steps; i++)
        {
            float t = i * step;

            Vector3 point =
                origin +
                velocity * t +
                0.5f * Physics.gravity * t * t;

            Debug.DrawLine(
                previousPoint,
                point,
                Color.yellow,
                5f
            );

            previousPoint = point;
        }
    }
}
