using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RoundManager), typeof(PointsBank))]
public class GameHud : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Color textColor = new Color32(255, 244, 214, 255);
    [SerializeField] private Color outlineColor = new Color32(40, 28, 36, 255);
    [SerializeField] private Color bannerColor = new Color32(255, 214, 120, 255);
    [SerializeField, Min(0.5f)] private float bannerDuration = 2.5f;

    private const float PointsPopupDuration = 1f;

    private RoundManager rounds;
    private PointsBank pointsBank;
    private SlingshotUpgrades upgrades;
    private TextMeshProUGUI damageLabel;
    private TextMeshProUGUI boostLabel;
    private TextMeshProUGUI doublePointsLabel;
    private TextMeshProUGUI pointsLabel;
    private TextMeshProUGUI pointsPopup;
    private int displayedPoints;
    private float pointsShownAt = -100f;
    private TextMeshProUGUI roundLabel;
    private TextMeshProUGUI statusLabel;
    private TextMeshProUGUI banner;
    private float bannerShownAt = -100f;

    private void Awake()
    {
        rounds = GetComponent<RoundManager>();
        pointsBank = GetComponent<PointsBank>();
        upgrades = GetComponent<SlingshotUpgrades>();
        displayedPoints = pointsBank.Points;

        GameObject canvasObject = new GameObject("Game HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        roundLabel = CreateText(canvasObject.transform, "Round", 56f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(600f, 80f));
        pointsLabel = CreateText(canvasObject.transform, "Points", 34f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(42f, -95f), new Vector2(260f, 50f));
        pointsPopup = CreateText(canvasObject.transform, "Points Gained", 30f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(310f, -95f), new Vector2(240f, 50f));
        pointsPopup.color = bannerColor;
        pointsPopup.alpha = 0f;
        statusLabel = CreateText(canvasObject.transform, "Status", 30f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(42f, -145f), new Vector2(600f, 50f));
        damageLabel = CreateText(canvasObject.transform, "Slingshot Damage", 28f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(42f, -195f), new Vector2(600f, 50f));
        RefreshDamageLabel();
        boostLabel = CreateText(canvasObject.transform, "Damage Boost", 30f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(42f, -240f), new Vector2(600f, 50f));
        boostLabel.color = new Color32(130, 245, 235, 255);
        doublePointsLabel = CreateText(canvasObject.transform, "Double Points", 30f, TextAlignmentOptions.TopLeft,
            new Vector2(0f, 1f), new Vector2(42f, -285f), new Vector2(600f, 50f));
        doublePointsLabel.color = bannerColor;
        banner = CreateText(canvasObject.transform, "Banner", 96f, TextAlignmentOptions.Center,
            new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), new Vector2(1400f, 140f));
        banner.color = bannerColor;
        banner.alpha = 0f;
    }

    private void OnEnable()
    {
        rounds.RoundStarted += OnRoundStarted;
        if (upgrades != null)
        {
            upgrades.Changed += OnUpgradePurchased;
            upgrades.BoostStarted += OnBoostStarted;
            displayedTier = upgrades.Tier;
            RefreshDamageLabel();
        }
        pointsBank.Changed += OnPointsChanged;
        pointsBank.DoublePointsStarted += OnDoublePointsStarted;
        OnPointsChanged(pointsBank.Points);
        rounds.RoundCompleted += OnRoundCompleted;
    }

    private void OnDisable()
    {
        rounds.RoundStarted -= OnRoundStarted;
        if (upgrades != null)
        {
            upgrades.Changed -= OnUpgradePurchased;
            upgrades.BoostStarted -= OnBoostStarted;
        }
        pointsBank.Changed -= OnPointsChanged;
        pointsBank.DoublePointsStarted -= OnDoublePointsStarted;
        rounds.RoundCompleted -= OnRoundCompleted;
    }

    private void RefreshDamageLabel()
    {
        damageLabel.text = upgrades != null
            ? "Slingshot " + upgrades.Tier + " - " + upgrades.CurrentDamage + " damage" : "";
    }

    private int displayedTier;

    private void OnBoostStarted()
    {
        ShowBanner("Damage x" + upgrades.ActiveBoostMultiplier.ToString("0.#") + "!");
        banner.color = new Color32(130, 245, 235, 255);
    }

    private void OnDoublePointsStarted()
    {
        ShowBanner("Points x" + pointsBank.ActivePointsMultiplier + "!");
    }

    private void OnUpgradePurchased()
    {
        RefreshDamageLabel();
        if (displayedTier != upgrades.Tier)
        {
            ShowBanner("Slingshot upgraded! " + upgrades.CurrentDamage + " damage");
            displayedTier = upgrades.Tier;
        }
    }

    private void OnPointsChanged(int total)
    {
        int gained = total - displayedPoints;
        displayedPoints = total;
        pointsLabel.text = "Points: " + total;

        if (gained > 0)
        {
            pointsPopup.text = "+" + gained;
            pointsShownAt = Time.time;
        }
        else if (gained < 0)
        {
            pointsShownAt = -100f;
        }
    }

    private void OnRoundStarted(int round)
    {
        ShowBanner("Round " + round + (rounds.IsSpecialRound ? " - " + rounds.SpecialRoundTitle + "!" : ""));
        if (rounds.IsSpecialRound) banner.color = new Color32(255, 160, 210, 255);
    }

    private void OnRoundCompleted(int round)
    {
        ShowBanner(rounds.IsSpecialRound ? rounds.SpecialRoundTitle + " Complete" : "Round Complete");
    }

    public void ShowBanner(string message)
    {
        banner.color = bannerColor;
        banner.text = message;
        bannerShownAt = Time.time;
    }

    private void Update()
    {
        doublePointsLabel.text = pointsBank.DoublePointsActive
            ? "Points x" + pointsBank.ActivePointsMultiplier + "  " + Mathf.CeilToInt(pointsBank.DoublePointsSecondsLeft) + "s" : "";
        boostLabel.text = upgrades != null && upgrades.BoostActive
            ? "Damage x" + upgrades.ActiveBoostMultiplier.ToString("0.#") + "  " + Mathf.CeilToInt(upgrades.BoostSecondsLeft) + "s" : "";
        roundLabel.text = rounds.Round > 0 ? "Round " + rounds.Round : "";
        if (DemoModeSettings.IsDemoMode && rounds.Round > 0) roundLabel.text = "Demo - " + roundLabel.text;
        if (rounds.IsSpecialRound) roundLabel.text += " - " + rounds.SpecialRoundTitle;
        if (rounds.State == RoundManager.RoundState.Intermission)
        {
            statusLabel.text = "Next round in " + Mathf.CeilToInt(rounds.BreakTimeLeft);
        }
        else
        {
            statusLabel.text = "Enemies left: " + rounds.EnemiesRemaining;
        }

        float pointsAge = Mathf.Clamp01((Time.time - pointsShownAt) / PointsPopupDuration);
        pointsPopup.alpha = 1f - pointsAge;
        pointsPopup.rectTransform.anchoredPosition = new Vector2(310f, -95f + pointsAge * 14f);

        // Fade in quickly, hold, then fade out.
        float age = Time.time - bannerShownAt;
        float fadeIn = Mathf.Clamp01(age / 0.25f);
        float fadeOut = Mathf.Clamp01((bannerDuration - age) / 0.5f);
        banner.alpha = Mathf.Min(fadeIn, fadeOut);
    }

    private TextMeshProUGUI CreateText(Transform parent, string objectName, float size,
        TextAlignmentOptions alignment, Vector2 anchor, Vector2 position, Vector2 boxSize)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rect = (RectTransform)textObject.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = boxSize;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        if (font != null)
        {
            text.font = font;
        }
        text.fontSize = size;
        text.alignment = alignment;
        text.color = textColor;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.outlineColor = outlineColor;
        text.outlineWidth = 0.2f;
        return text;
    }
}
