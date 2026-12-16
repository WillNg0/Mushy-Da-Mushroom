using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(10)]
public sealed class StaminaHud : MonoBehaviour
{
    [SerializeField] private PlayerStamina stamina;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text amount;
    [SerializeField, Min(0.01f)] private float fillSpeed = 2.5f;
    [SerializeField] private Color recoveryTint = new Color32(197, 220, 131, 255);

    private Color restingTint;
    private float lastTarget;
    private float displayedFraction;
    private int lastCurrent = -1;
    private int lastMaximum = -1;

    private void Start()
    {
        restingTint = fill.color;
        lastTarget = stamina.Current / stamina.Maximum;
        displayedFraction = lastTarget;
        UpdateFillWidth();
        UpdateAmount();
    }

    private void LateUpdate()
    {
        float target = stamina.Current / stamina.Maximum;
        displayedFraction = Mathf.MoveTowards(displayedFraction, target, fillSpeed * Time.deltaTime);
        UpdateFillWidth();
        Color tint = target > lastTarget ? recoveryTint : restingTint;
        fill.color = Color.Lerp(fill.color, tint, 9f * Time.deltaTime);
        lastTarget = target;
        UpdateAmount();
    }

    private void UpdateFillWidth()
    {
        RectTransform fillRect = fill.rectTransform;
        Vector3 scale = fillRect.localScale;
        scale.x = displayedFraction;
        fillRect.localScale = scale;
    }

    private void UpdateAmount()
    {
        int current = Mathf.CeilToInt(stamina.Current);
        int maximum = Mathf.CeilToInt(stamina.Maximum);
        if (current == lastCurrent && maximum == lastMaximum)
            return;

        amount.SetText("{0} / {1}", current, maximum);
        lastCurrent = current;
        lastMaximum = maximum;
    }
}
