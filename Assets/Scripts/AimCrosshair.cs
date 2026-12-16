using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Canvas))]
public sealed class AimCrosshair : MonoBehaviour
{
    [SerializeField, Range(12f, 64f)] private float size = 24f;
    [SerializeField] private Color color = Color.white;
    [SerializeField] private Color outlineColor = new Color(0.04f, 0.04f, 0.04f, 0.95f);
    [SerializeField, Range(0f, 1f)] private float opacity = 1f;

    [Header("Player Reference")]
    [SerializeField] private PlayerMovement playerMovement;

    private bool isVisible;

    private static readonly Vector2[] Directions = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };
    private readonly Image[] outlines = new Image[4];
    private readonly Image[] marks = new Image[4];
    private bool styleDirty;

    private void Awake()
    {
        for (int i = 0; i < Directions.Length; ++i)
        {
            outlines[i] = CreateBar("Crosshair outline");
        }
        for (int i = 0; i < Directions.Length; ++i)
        {
            marks[i] = CreateBar("Crosshair mark");
        }
        ApplyStyle();

        SetCrosshairVisible(false);
    }

    private void OnValidate()
    {
        styleDirty = true;
    }

    private void LateUpdate()
    {
        if (styleDirty)
        {
            ApplyStyle();
        }

        bool shouldShow =
            playerMovement != null &&
            playerMovement.isActiveAndEnabled &&
            playerMovement.IsAiming;

        if (isVisible != shouldShow)
        {
            SetCrosshairVisible(shouldShow);
        }
    }

    private void SetCrosshairVisible(bool visible)
    {
        isVisible = visible;

        for (int i = 0; i < Directions.Length; ++i)
        {
            if (outlines[i] != null)
                outlines[i].enabled = visible;

            if (marks[i] != null)
                marks[i].enabled = visible;
        }
    }

    private void OnDisable()
    {
        SetCrosshairVisible(false);
    }

    private Image CreateBar(string objectName)
    {
        var bar = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        bar.layer = gameObject.layer;
        var image = bar.GetComponent<Image>();
        image.raycastTarget = false;
        image.rectTransform.SetParent(transform, false);
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        return image;
    }

    private void ApplyStyle()
    {
        float outer = size * 0.5f;
        float inner = size * 0.16f;
        float border = Mathf.Max(1f, size * 0.06f);
        float stroke = Mathf.Max(1f, size * 0.08f);
        Color lineTint = color;
        Color outlineTint = outlineColor;
        lineTint.a *= opacity;
        outlineTint.a *= opacity;
        for (int i = 0; i < Directions.Length; ++i)
        {
            LayoutBar(outlines[i], Directions[i], inner, outer, stroke + 2f * border, outlineTint);
            LayoutBar(marks[i], Directions[i], inner + border, outer - border, stroke, lineTint);
        }
        styleDirty = false;
    }

    private static void LayoutBar(Image image, Vector2 direction, float inner, float outer, float width, Color tint)
    {
        RectTransform rect = image.rectTransform;
        rect.anchoredPosition = direction * ((inner + outer) * 0.5f);
        float length = outer - inner;
        rect.sizeDelta = direction.x != 0f ? new Vector2(length, width) : new Vector2(width, length);
        image.color = tint;
    }
}
