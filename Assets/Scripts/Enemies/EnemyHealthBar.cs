using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Health))]
[DefaultExecutionOrder(120)]
public sealed class EnemyHealthBar : MonoBehaviour
{
    private const float FillWidth = 80f;
    private static readonly Color BorderColor = new Color32(22, 18, 24, 255);
    private static readonly Color FillColor = new Color32(135, 220, 107, 255);

    [SerializeField] private Collider bodyCollider;
    [SerializeField, Min(0f)] private float heightOffset = 0.25f;
    [SerializeField, Min(0.1f)] private float visibleDuration = 3f;

    private Health health;
    private PlayerLook playerLook;
    private Canvas canvas;
    private RectTransform fill;
    private float hideAt;

    private void Awake()
    {
        health = GetComponent<Health>();
        playerLook = FindFirstObjectByType<PlayerLook>();

        var bar = new GameObject("Health Bar", typeof(RectTransform), typeof(Canvas));
        var rect = (RectTransform)bar.transform;
        rect.SetParent(transform, false);
        rect.sizeDelta = new Vector2(84f, 12f);
        rect.localScale = Vector3.one * 0.01f;
        canvas = bar.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.enabled = false;

        AddBarImage("Background", BorderColor, rect.sizeDelta);
        fill = AddBarImage("Fill", FillColor, new Vector2(FillWidth, 8f), leftInset: 2f);
    }

    private void OnEnable()
    {
        health.Damaged += Refresh;
    }

    private void OnDisable()
    {
        health.Damaged -= Refresh;
        canvas.enabled = false;
    }

    public void ShowAfterSeedHit()
    {
        if (!isActiveAndEnabled || bodyCollider == null || health.IsDead)
            return;

        hideAt = Time.time + visibleDuration;
        canvas.enabled = true;
    }

    internal bool TryGetAnchorPosition(out Vector3 position)
    {
        position = default;
        if (bodyCollider == null || !bodyCollider.enabled)
            return false;

        Bounds body = bodyCollider.bounds;
        position = new Vector3(body.center.x, body.max.y + heightOffset, body.center.z);
        return true;
    }

    private void LateUpdate()
    {
        if (!canvas.enabled)
            return;

        if (Time.time >= hideAt)
        {
            canvas.enabled = false;
            return;
        }

        Camera view = playerLook != null ? playerLook.ActiveCamera : Camera.main;
        if (view == null || !TryGetAnchorPosition(out Vector3 position))
            return;

        canvas.transform.SetPositionAndRotation(position, view.transform.rotation);
    }

    private void Refresh(Health source)
    {
        if (source.IsDead)
            canvas.enabled = false;

        float fraction = source.maxHealth > 0 ? Mathf.Clamp01((float)source.CurrentHealth / source.maxHealth) : 0f;
        fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, FillWidth * fraction);
    }

    private RectTransform AddBarImage(string name, Color color, Vector2 size, float leftInset = 0f)
    {
        var imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)imageObject.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(leftInset, 0f);
        rect.sizeDelta = size;

        var image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}
