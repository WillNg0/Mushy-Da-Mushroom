using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class PlayerHealthHud : MonoBehaviour
{
    [SerializeField] private Health health;
    [SerializeField] private Image fill;
    [SerializeField] private TMP_Text amount;

    private int displayedHealth = -1;
    private int displayedMaximum = -1;

    private void LateUpdate()
    {
        int current = health.CurrentHealth;
        int maximum = health.maxHealth;
        if (current == displayedHealth && maximum == displayedMaximum)
            return;

        displayedHealth = current;
        displayedMaximum = maximum;

        RectTransform fillRect = fill.rectTransform;
        Vector3 scale = fillRect.localScale;
        scale.x = maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f;
        fillRect.localScale = scale;
        amount.SetText("{0} / {1}", current, maximum);
    }
}
