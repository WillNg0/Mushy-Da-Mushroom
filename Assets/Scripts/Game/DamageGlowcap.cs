using UnityEngine;

public class DamageGlowcap : MonoBehaviour
{
    public enum PickupType { Damage, DoublePoints, FullHeal, SporeBurst }
    public PickupType pickupType;
    public Transform appearance;
    public ParticleSystem burstEffect;
    [Min(1f)] public float lifetime = 20f;
    [Min(0f)] public float blinkSeconds = 5f;
    [Min(0f)] public float bobHeight = .08f;

    public float SecondsLeft => Mathf.Max(0f, lifetime - age);

    private Health player;
    private SlingshotUpgrades upgrades;
    private PointsBank pointsBank;
    private RoundManager rounds;
    private DamageGlowcapDropper dropper;
    private Vector3 originalPosition;
    private float age;
    private bool collected;

    private void Awake()
    {
        originalPosition = appearance.localPosition;
    }

    public void Initialize(Health target, SlingshotUpgrades damageUpgrades)
    {
        player = target;
        upgrades = damageUpgrades;
        pointsBank = damageUpgrades != null ? damageUpgrades.GetComponent<PointsBank>() : null;
        rounds = damageUpgrades != null ? damageUpgrades.GetComponent<RoundManager>() : null;
        dropper = damageUpgrades != null ? damageUpgrades.GetComponent<DamageGlowcapDropper>() : null;
    }

    private void Update()
    {
        age += Time.deltaTime;
        appearance.localPosition = originalPosition + Vector3.up * (Mathf.Sin(age * 3f) * bobHeight);
        appearance.Rotate(Vector3.up, 35f * Time.deltaTime);
        appearance.gameObject.SetActive(SecondsLeft > blinkSeconds || Mathf.FloorToInt(age * 8f) % 2 == 0);
        if (age >= lifetime)
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryCollect(other.GetComponentInParent<Health>());
    }

    private void OnTriggerStay(Collider other)
    {
        if (pickupType == PickupType.FullHeal || pickupType == PickupType.SporeBurst)
            TryCollect(other.GetComponentInParent<Health>());
    }

    public bool TryCollect(Health collector)
    {
        if (collected || collector == null || collector != player || collector.IsDead)
        {
            return false;
        }

        bool activated;
        switch (pickupType)
        {
            case PickupType.SporeBurst:
                if (rounds == null || rounds.AliveCount == 0) return false;
                rounds.SporeBurst();
                rounds.GetComponent<GameHud>()?.ShowBanner("Spore Burst!");
                if (burstEffect != null)
                {
                    ParticleSystem effect = Instantiate(burstEffect, transform.position + Vector3.up * .6f, Quaternion.identity);
                    effect.gameObject.SetActive(true);
                    effect.Play();
                }
                activated = true;
                break;
            case PickupType.FullHeal:
                if (collector.CurrentHealth >= collector.maxHealth) return false;
                collector.ResetHealth();
                if (upgrades != null) upgrades.GetComponent<GameHud>()?.ShowBanner("Full Heal!");
                activated = true;
                break;
            case PickupType.DoublePoints:
                activated = pointsBank != null && pointsBank.TryActivateDoublePoints();
                break;
            default:
                activated = upgrades != null && upgrades.TryActivateDamageBoost();
                break;
        }
        if (!activated) return false;

        collected = true;
        GetComponent<Collider>().enabled = false;
        appearance.gameObject.SetActive(false);
        if (dropper != null)
            dropper.PlayPickupSound(pickupType);
        Destroy(gameObject);
        return true;
    }
}
