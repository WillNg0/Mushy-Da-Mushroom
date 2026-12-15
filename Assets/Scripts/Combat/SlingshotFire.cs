using UnityEngine;

// Resolve the shot after the aim camera and the animated band have updated.
[DefaultExecutionOrder(110)]
[RequireComponent(typeof(SlingshotBandDraw))]
public sealed class SlingshotFire : MonoBehaviour
{
    private enum ShotMode { None, Normal, Aimed }

    [SerializeField] private Camera shootingCamera;
    [SerializeField] private SeedProjectile seedPrefab;
    [SerializeField, Min(0.01f)] private float shotCooldown = 0.35f;
    [SerializeField, Min(0.1f)] private float seedSpeed = 20f;
    [SerializeField, Min(1f)] private float aimRange = 45f;

    private SlingshotBandDraw band;
    private Camera normalCamera;
    private ShotMode queuedShot;
    private float nextShotTime;

    private void Awake()
    {
        band = GetComponent<SlingshotBandDraw>();
        normalCamera = GetComponent<PlayerLook>()?.cam;
    }

    public void UpdateShotInput(bool aiming, bool pressed)
    {
        if (!isActiveAndEnabled)
        {
            CancelShot();
            return;
        }
        if (!aiming && queuedShot == ShotMode.Aimed)
        {
            CancelShot();
        }
        if (pressed && queuedShot == ShotMode.None && Time.time >= nextShotTime
            && (aiming || band.TryStartNormalDraw()))
        {
            queuedShot = aiming ? ShotMode.Aimed : ShotMode.Normal;
        }
    }

    public void CancelShot()
    {
        if (queuedShot == ShotMode.Normal)
        {
            band.CancelNormalDraw();
        }
        queuedShot = ShotMode.None;
    }

    private void LateUpdate()
    {
        if (queuedShot == ShotMode.None)
        {
            return;
        }

        bool aimed = queuedShot == ShotMode.Aimed;
        Camera view = aimed || (shootingCamera != null && shootingCamera.isActiveAndEnabled)
            ? shootingCamera : normalCamera;
        if (view == null || !view.isActiveAndEnabled || seedPrefab == null || !band.isActiveAndEnabled)
        {
            CancelShot();
            return;
        }

        if (!band.TryGetLaunchPosition(out _))
        {
            CancelShot();
            return;
        }
        if (!band.TryReleaseShot(out Vector3 origin))
        {
            return;
        }

        CancelShot();
        nextShotTime = Time.time + shotCooldown;
        Vector3 direction = AimDirection(view, origin);
        SeedProjectile seed = Instantiate(seedPrefab, origin, Quaternion.LookRotation(direction));
        seed.Launch(transform, direction * seedSpeed);
    }

    private Vector3 AimDirection(Camera view, Vector3 origin)
    {
        Ray ray = view.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float nearest = aimRange;
        float muzzleDepth = Vector3.Dot(origin - ray.origin, ray.direction);
        foreach (RaycastHit hit in Physics.RaycastAll(ray, aimRange, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance > muzzleDepth && hit.distance < nearest
                && !hit.collider.transform.IsChildOf(transform)
                && hit.collider.GetComponentInParent<SeedProjectile>() == null)
            {
                nearest = hit.distance;
            }
        }

        Vector3 toTarget = ray.GetPoint(nearest) - origin;
        return Vector3.Dot(toTarget, ray.direction) > 0f ? toTarget.normalized : ray.direction;
    }

    private void OnDisable()
    {
        CancelShot();
    }
}
