using UnityEngine;

public class DamageGlowcap : MonoBehaviour
{
    public Transform appearance;
    [Min(1f)] public float lifetime = 20f;
    [Min(0f)] public float blinkSeconds = 5f;
    [Min(0f)] public float bobHeight = .08f;

    public float SecondsLeft => Mathf.Max(0f, lifetime - age);

    private Health player;
    private SlingshotUpgrades upgrades;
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

    public bool TryCollect(Health collector)
    {
        if (collected || collector == null || collector != player || collector.IsDead
            || upgrades == null || !upgrades.TryActivateDamageBoost())
        {
            return false;
        }

        collected = true;
        GetComponent<Collider>().enabled = false;
        appearance.gameObject.SetActive(false);
        Destroy(gameObject);
        return true;
    }
}
