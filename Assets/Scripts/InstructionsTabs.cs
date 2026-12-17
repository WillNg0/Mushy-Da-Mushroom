using UnityEngine;
using UnityEngine.UI;

public sealed class InstructionsTabs : MonoBehaviour
{
    private static readonly Color32 ActiveFace = new Color32(79, 116, 70, 255);
    private static readonly Color32 InactiveFace = new Color32(49, 73, 58, 255);
    private static readonly Color32 ActiveBorder = new Color32(239, 196, 128, 255);
    private static readonly Color32 InactiveBorder = new Color32(172, 125, 74, 255);

    [SerializeField] private Button[] tabs;
    [SerializeField] private Image[] borders;
    [SerializeField] private GameObject[] pages;
    [SerializeField] private Button backButton;

    private void Awake()
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            int index = i;
            tabs[i].onClick.AddListener(() => ShowTab(index));
        }
    }

    private void OnEnable() => ShowTab(0);

    private void ShowTab(int index)
    {
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == index;
            pages[i].SetActive(active);
            tabs[i].image.color = active ? ActiveFace : InactiveFace;
            borders[i].color = active ? ActiveBorder : InactiveBorder;
        }

        var backNavigation = backButton.navigation;
        backNavigation.mode = Navigation.Mode.Explicit;
        backNavigation.selectOnUp = tabs[index];
        backButton.navigation = backNavigation;
    }
}
