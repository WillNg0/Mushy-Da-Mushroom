using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    // stores the instructions panel
    public GameObject instructionsPanel;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject instructionsButton;
    [SerializeField] private GameObject backButton;

    private void Awake()
    {
        backButton.GetComponent<Button>().onClick.AddListener(CloseInstructions);
    }

    // opens the game scene
    public void PlayGame()
    {
        DemoModeSettings.SelectMode(false);
        SceneManager.LoadScene("GameScene");
    }

    public void PlayDemo()
    {
        DemoModeSettings.SelectMode(true);
        SceneManager.LoadScene("GameScene");
    }

    // shows the instructions panel
    public void OpenInstructions()
    {
        mainPanel.SetActive(false);
        instructionsPanel.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(backButton);
    }

    // hides the instructions panel
    public void CloseInstructions()
    {
        instructionsPanel.SetActive(false);
        mainPanel.SetActive(true);
        EventSystem.current?.SetSelectedGameObject(instructionsButton);
    }

    // closes the game
    public void QuitGame() => QuitApplication();

    internal static void QuitApplication()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }
}
