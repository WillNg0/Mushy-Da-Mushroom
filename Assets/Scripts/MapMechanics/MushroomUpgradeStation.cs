using UnityEngine;

public class MushroomUpgradeStation : MapInteractable
{
    private SlingshotUpgrades upgrades;
    private float messageEndsAt;

    private void OnEnable()
    {
        upgrades = FindAnyObjectByType<SlingshotUpgrades>();
        if (upgrades != null)
        {
            upgrades.Changed += OnUpgradePurchased;
        }
        RefreshLabel();
    }

    private void OnDisable()
    {
        if (upgrades != null)
        {
            upgrades.Changed -= OnUpgradePurchased;
        }
    }

    private void Update()
    {
        if (messageEndsAt > 0f && Time.time >= messageEndsAt)
        {
            messageEndsAt = 0f;
            RefreshLabel();
        }
    }

    public override void Interact()
    {
        if (upgrades == null || upgrades.FullyUpgraded)
        {
            return;
        }

        if (!upgrades.TryPurchaseUpgrade())
        {
            messageEndsAt = Time.time + 2f;
            SetLabel("SLINGSHOT UPGRADES\nNeed " + upgrades.NextCost + " points");
        }
    }

    private void OnUpgradePurchased()
    {
        messageEndsAt = 0f;
        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (upgrades == null)
        {
            SetLabel("SLINGSHOT UPGRADES\nUnavailable");
        }
        else if (upgrades.FullyUpgraded)
        {
            SetLabel("SLINGSHOT UPGRADES\nFully upgraded");
        }
        else
        {
            SetLabel("SLINGSHOT UPGRADES\n[E] " + upgrades.NextDamage + " damage - " + upgrades.NextCost + " points");
        }
    }
}
