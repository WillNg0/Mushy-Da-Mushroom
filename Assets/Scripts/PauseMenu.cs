using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-20)]
public sealed class PauseMenu : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private GameObject overlay;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject instructionsPanel;
    [SerializeField] private EventSystem menuEvents;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button instructionsButton;
    [SerializeField] private Button backButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Button quitButton;

    private InputManager gameplayInput;
    private MapInteraction mapInput;
    private bool restoreGameplayInput;
    private bool restoreMapInput;
    private bool paused;
    private float previousTimeScale;

    private void Awake()
    {
        if (playerHealth != null)
        {
            gameplayInput = playerHealth.GetComponent<InputManager>();
            mapInput = playerHealth.GetComponent<MapInteraction>();
        }

        overlay.SetActive(false);
        resumeButton.onClick.AddListener(Resume);
        instructionsButton.onClick.AddListener(ShowInstructions);
        backButton.onClick.AddListener(ReturnToPausePanel);
        mainMenuButton.onClick.AddListener(ReturnToMainMenu);
        quitButton.onClick.AddListener(Quit);
    }

    private void Update()
    {
        if (playerHealth == null || playerHealth.IsDead || Keyboard.current?.escapeKey.wasPressedThisFrame != true)
            return;

        if (paused)
            Resume();
        else
            Pause();
    }

    private void Pause()
    {
        previousTimeScale = Time.timeScale;
        restoreGameplayInput = gameplayInput != null && gameplayInput.enabled;
        restoreMapInput = mapInput != null && mapInput.enabled;
        paused = true;
        Time.timeScale = 0f;

        if (restoreGameplayInput)
            gameplayInput.enabled = false;
        if (restoreMapInput)
            mapInput.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        instructionsPanel.SetActive(false);
        pausePanel.SetActive(true);
        overlay.SetActive(true);
        menuEvents.SetSelectedGameObject(resumeButton.gameObject);
    }

    private void Resume()
    {
        if (!paused)
            return;

        Close();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (restoreGameplayInput && gameplayInput != null)
            gameplayInput.enabled = true;
        if (restoreMapInput && mapInput != null)
            mapInput.enabled = true;
    }

    private void ShowInstructions()
    {
        pausePanel.SetActive(false);
        instructionsPanel.SetActive(true);
        menuEvents.SetSelectedGameObject(backButton.gameObject);
    }

    private void ReturnToPausePanel()
    {
        instructionsPanel.SetActive(false);
        pausePanel.SetActive(true);
        menuEvents.SetSelectedGameObject(instructionsButton.gameObject);
    }

    private void ReturnToMainMenu()
    {
        Close();
        SceneManager.LoadScene("MainMenu");
    }

    private void Quit()
    {
        Close();
        MainMenuController.QuitApplication();
    }

    internal void ReleaseForGameOver() => Close();

    private void OnDisable() => Close();

    private void Close()
    {
        if (!paused)
            return;

        paused = false;
        Time.timeScale = previousTimeScale;
        overlay.SetActive(false);
    }
}
