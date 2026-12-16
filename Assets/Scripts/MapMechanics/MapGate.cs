using UnityEngine;

public class MapGate : MapInteractable
{
    private const float MessageDuration = 2f;

    // Gates with the same group open together, such as the three Rise entrances.
    public string unlockGroup;
    public string areaName;
    public GameObject barrier;
    [Min(0)] public int cost;

    public bool IsUnlocked { get; private set; }

    private PointsBank pointsBank;
    private float messageEndsAt;

    private void OnEnable()
    {
        IsUnlocked = false;
        messageEndsAt = 0f;
        pointsBank = FindAnyObjectByType<PointsBank>();

        if (barrier != null)
        {
            barrier.SetActive(true);
        }

        RefreshLabel();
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
        if (IsUnlocked)
        {
            return;
        }

        if (cost > 0 && (pointsBank == null || !pointsBank.TrySpend(cost)))
        {
            messageEndsAt = Time.time + MessageDuration;
            SetLabel(areaName + "\nNeed " + cost + " points");
            return;
        }

        Unlock();
    }

    public void Unlock()
    {
        foreach (MapGate gate in FindObjectsByType<MapGate>())
        {
            if (gate.gameObject.scene == gameObject.scene && gate.unlockGroup == unlockGroup)
            {
                gate.OpenGate();
            }
        }
    }

    private void OpenGate()
    {
        IsUnlocked = true;
        messageEndsAt = 0f;

        if (barrier != null)
        {
            barrier.SetActive(false);
        }

        RefreshLabel();
    }

    private void RefreshLabel()
    {
        if (IsUnlocked)
        {
            SetLabel(areaName + "\nOPEN");
        }
        else
        {
            string price = cost > 0 ? cost.ToString() : "FREE";
            SetLabel(areaName + "\n[E] UNLOCK - " + price);
        }
    }
}
