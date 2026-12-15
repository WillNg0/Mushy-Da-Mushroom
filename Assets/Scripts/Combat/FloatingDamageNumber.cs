using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(120)]
internal sealed class FloatingDamageNumber : MonoBehaviour
{
    private const float Lifetime = 0.7f;
    private const float RiseDistance = 0.45f;
    private static Font numberFont;

    private Vector3 startPosition;
    private float startTime;
    private CanvasGroup opacity;
    private PlayerLook playerLook;

    public static void Show(int damage, Vector3 barAnchor, PlayerLook playerLook)
    {
        var number = new GameObject("Floating Damage Number", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasGroup), typeof(FloatingDamageNumber));
        var rect = (RectTransform)number.transform;
        rect.sizeDelta = new Vector2(180f, 44f);
        rect.localScale = Vector3.one * 0.01f;
        number.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

        var label = new GameObject("Damage", typeof(RectTransform), typeof(Text), typeof(Outline));
        var labelRect = (RectTransform)label.transform;
        labelRect.SetParent(rect, false);
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;

        if (numberFont == null)
            numberFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        var text = label.GetComponent<Text>();
        text.font = numberFont;
        text.fontStyle = FontStyle.Bold;
        text.fontSize = 32;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = new Color32(255, 224, 133, 255);
        text.raycastTarget = false;
        text.text = damage.ToString();

        var outline = label.GetComponent<Outline>();
        outline.effectColor = new Color32(22, 18, 24, 255);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        // The number outlives the hit target if the enemy is defeated.
        var effect = number.GetComponent<FloatingDamageNumber>();
        effect.startPosition = barAnchor + Vector3.up * 0.3f;
        effect.startTime = Time.time;
        effect.opacity = number.GetComponent<CanvasGroup>();
        effect.playerLook = playerLook;
        rect.position = effect.startPosition;
    }

    private void LateUpdate()
    {
        float progress = Mathf.Clamp01((Time.time - startTime) / Lifetime);
        if (progress >= 1f)
        {
            opacity.alpha = 0f;
            Destroy(gameObject);
            return;
        }

        opacity.alpha = 1f - progress;
        transform.position = startPosition + Vector3.up * (RiseDistance * progress);

        Camera view = playerLook != null ? playerLook.ActiveCamera : Camera.main;
        if (view != null)
            transform.rotation = view.transform.rotation;
    }
}
