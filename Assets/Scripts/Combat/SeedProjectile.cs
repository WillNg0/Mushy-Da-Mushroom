using UnityEngine;

[RequireComponent(typeof(Rigidbody), typeof(Collider))]
public class SeedProjectile : MonoBehaviour
{
    [SerializeField, Min(1)] private int damage = 20;
    [SerializeField, Min(0.1f)] private float lifetime = 3f;
    [SerializeField, Min(0f)] private float trailTime = 0.12f;

    private TrailRenderer trail;
    private PlayerLook playerLook;
    private bool spent;
    private int shotDamage;

    public void Launch(Transform owner, Vector3 velocity, float chargeMultiplier = 1f)
    {
        playerLook = owner.GetComponent<PlayerLook>();
        SlingshotUpgrades upgrades = FindAnyObjectByType<SlingshotUpgrades>();
        shotDamage = upgrades != null && upgrades.gameObject.scene == owner.gameObject.scene
            ? upgrades.GetShotDamage(damage) : damage;
        shotDamage = (int)System.Math.Min(int.MaxValue,
            System.Math.Round((double)shotDamage * Mathf.Max(1f, chargeMultiplier)));
        Collider seedCollider = GetComponent<Collider>();
        foreach (Collider ownerCollider in owner.GetComponentsInChildren<Collider>())
        {
            if (ownerCollider.enabled)
            {
                Physics.IgnoreCollision(seedCollider, ownerCollider);
            }
        }

        Rigidbody rb = GetComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.linearVelocity = velocity;

        if (trailTime > 0f && TryGetComponent(out MeshRenderer seedRenderer))
        {
            trail = gameObject.AddComponent<TrailRenderer>();
            trail.sharedMaterial = seedRenderer.sharedMaterial;
            trail.time = trailTime;
            trail.startWidth = 0.065f;
            trail.endWidth = 0.005f;
            trail.minVertexDistance = 0.035f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }
        Destroy(gameObject, lifetime);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (spent)
        {
            return;
        }
        spent = true;

        if (collision.contactCount > 0)
        {
            Vector3 impact = collision.GetContact(0).point;

            Debug.DrawLine(
                impact - Vector3.right * 0.15f,
                impact + Vector3.right * 0.15f,
                Color.red,
                10f
            );

            Debug.DrawLine(
                impact - Vector3.up * 0.15f,
                impact + Vector3.up * 0.15f,
                Color.red,
                10f
            );

            Debug.DrawLine(
                impact - Vector3.forward * 0.15f,
                impact + Vector3.forward * 0.15f,
                Color.red,
                10f
            );

            Debug.Log(
                $"Seed impacted {collision.collider.name} at {impact}"
            );
        }

        // Hide the seed on impact but let its last bit of trail fade out.
        GetComponent<Collider>().enabled = false;
        GetComponent<Rigidbody>().isKinematic = true;
        if (TryGetComponent(out MeshRenderer seedRenderer))
        {
            seedRenderer.enabled = false;
        }
        if (trail != null)
        {
            trail.emitting = false;
        }
        Destroy(gameObject, trail != null ? trail.time : 0f);
        DamageEnemy(collision.collider);
    }

    private void DamageEnemy(Collider hitCollider)
    {
        Health health = hitCollider.GetComponentInParent<Health>();
        if (health != null && (health.TryGetComponent<SlimeEnemy>(out _)
            || health.TryGetComponent<FlyingEnemy>(out _)
            || health.TryGetComponent<ChargingMushroom>(out _)
            || health.TryGetComponent<RockGolem>(out _)))
        {
            // A lethal hit can disable the body collider before TakeDamage returns.
            health.TryGetComponent<EnemyHealthBar>(out var bar);
            Bounds hitBounds = hitCollider.bounds;
            Vector3 anchor = hitBounds.center + Vector3.up * (hitBounds.extents.y + 0.25f);
            if (bar != null && bar.TryGetAnchorPosition(out Vector3 barAnchor))
            {
                anchor = barAnchor;
            }

            int priorHealth = health.CurrentHealth;
            health.TakeDamage(shotDamage);
            int damageDealt = priorHealth - health.CurrentHealth;
            if (damageDealt > 0)
            {
                if (bar != null)
                {
                    bar.ShowAfterSeedHit();
                }
                FloatingDamageNumber.Show(damageDealt, anchor, playerLook);
            }
        }
    }
}
