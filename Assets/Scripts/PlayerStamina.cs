using UnityEngine;

public sealed class PlayerStamina : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maximum = 100f;
    [SerializeField, Min(0f)] private float rollCost = 25f;
    [SerializeField, Min(0f)] private float sprintCostPerSecond = 20f;
    [SerializeField, Min(0f)] private float minimumSprintStamina = 15f;
    [SerializeField, Min(0f)] private float regenerationDelay = 1f;
    [SerializeField, Min(0f)] private float regenerationPerSecond = 20f;

    private float current;
    private float regenerateAfter;

    public float Maximum => maximum;
    public float Current => Mathf.Clamp(current, 0f, Maximum);
    public bool CanStartSprint => Current > 0f && Current >= Mathf.Min(minimumSprintStamina, Maximum);

    private void Awake()
    {
        current = Maximum;
    }

    public bool TrySpendRoll()
    {
        if (Current < rollCost)
            return false;

        Spend(rollCost);
        return true;
    }

    public void SpendSprint(float deltaTime)
    {
        Spend(sprintCostPerSecond * deltaTime);
    }

    private void Spend(float amount)
    {
        if (amount <= 0f)
            return;

        current = Mathf.Max(0f, Current - amount);
        regenerateAfter = Time.time + regenerationDelay;
    }

    private void LateUpdate()
    {
        if (Time.time > regenerateAfter)
            current = Mathf.Min(Maximum, Current + regenerationPerSecond * Time.deltaTime);
    }
}
