using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GameOverScreen : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private GameObject overlay;
    [SerializeField] private EventSystem menuEvents;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button mainMenuButton;

    private float previousTimeScale;
    private bool paused;
    private bool leaving;

    private void Awake()
    {
        overlay.SetActive(false);
        retryButton.onClick.AddListener(Retry);
        mainMenuButton.onClick.AddListener(ReturnToMainMenu);
    }

    private void OnEnable()
    {
        if (playerHealth != null)
            playerHealth.Died += Show;
    }

    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.Died -= Show;
        RestoreTime();
    }

    private void Show(Health player)
    {
        if (paused || leaving)
            return;

        // Release any manual pause before taking ownership of the game clock.
        FindAnyObjectByType<PauseMenu>()?.ReleaseForGameOver();
        previousTimeScale = Time.timeScale;
        paused = true;
        Time.timeScale = 0f;

        if (player.TryGetComponent<InputManager>(out var gameplayInput))
            gameplayInput.enabled = false;

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        overlay.SetActive(true);
        menuEvents.SetSelectedGameObject(retryButton.gameObject);
    }

    private void Retry() => LoadScene(SceneManager.GetActiveScene().name);

    private void ReturnToMainMenu() => LoadScene("MainMenu");

    private void LoadScene(string sceneName)
    {
        if (!paused || leaving)
            return;

        leaving = true;
        RestoreTime();
        SceneManager.LoadScene(sceneName);
    }

    private void RestoreTime()
    {
        if (!paused)
            return;

        Time.timeScale = previousTimeScale;
        paused = false;
    }
}
