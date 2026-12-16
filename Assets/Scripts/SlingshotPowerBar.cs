using UnityEngine;
using UnityEngine.UI;

public class SlingshotPowerBar : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SlingshotFire slingshotFire;
    [SerializeField] private GameObject powerBar;
    [SerializeField] private Image fillImage;

    [Header("Power Colors")]
    [SerializeField]
    private Color lowPowerColor =
        new Color(0.45f, 0.70f, 0.30f);

    [SerializeField]
    private Color mediumPowerColor =
        new Color(0.90f, 0.80f, 0.30f);

    [SerializeField]
    private Color fullPowerColor =
        new Color(1f, 0.55f, 0.15f);

    private void Start()
    {
        ResetBar();
    }

    private void LateUpdate()
    {
        if (slingshotFire == null ||
            powerBar == null ||
            fillImage == null)
        {
            return;
        }

        bool charging =
            slingshotFire.isActiveAndEnabled &&
            slingshotFire.IsCharging;

        if (!charging)
        {
            ResetBar();
            return;
        }

        if (!powerBar.activeSelf)
        {
            powerBar.SetActive(true);
        }

        float power = slingshotFire.ChargePercent;

        fillImage.fillAmount = power;

        // Green -> Yellow -> Orange
        if (power <= 0.5f)
        {
            fillImage.color = Color.Lerp(
                lowPowerColor,
                mediumPowerColor,
                power * 2f
            );
        }
        else
        {
            fillImage.color = Color.Lerp(
                mediumPowerColor,
                fullPowerColor,
                (power - 0.5f) * 2f
            );
        }
    }

    private void ResetBar()
    {
        if (fillImage != null)
        {
            fillImage.fillAmount = 0f;
            fillImage.color = lowPowerColor;
        }

        if (powerBar != null && powerBar.activeSelf)
        {
            powerBar.SetActive(false);
        }
    }

    private void OnDisable()
    {
        ResetBar();
    }
}