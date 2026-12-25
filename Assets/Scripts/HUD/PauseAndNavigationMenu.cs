using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Events;
using UnityEngine.UI;

public class PauseAndNavigationMenu : MonoBehaviour
{
    public static bool IsGamePaused { get; private set; } = false;

    [Header("Główne kontenery UI")]
    [SerializeField] private GameObject mainMenuPanel;
    [SerializeField] private GameObject gameplayHudPanel;
    [SerializeField] private GameObject pauseRootContainer;
    [SerializeField] private GameObject mainButtonsPanel;

    [SerializeField] private PlayerLife playerLife;

    [Header("Ekran Śmierci (Death Screen)")]
    [SerializeField] private GameObject gameOverPanel;
    [Tooltip("Przycisk Continue – wskrzeszenie za obejrzenie reklam")]
    [SerializeField] private GameObject watchAdButton;

    [Header("Continue za reklamy")]
    [Tooltip("Mały napis na przycisku Continue. Puste = dziecko przycisku o nazwie Hint.")]
    [SerializeField] private TMP_Text watchAdHint;
    [Tooltip("Ile razy w jednym biegu można użyć Continue. Potem przycisk znika z ekranu śmierci.")]
    [SerializeField] private int maxContinues = 2;
    [Tooltip("Pierwsze Continue w biegu kosztuje 1 reklamę, a każde następne tyle razy więcej niż poprzednie (3 = najpierw 1, potem 3)")]
    [SerializeField] private int adsMultiplier = 3;
    [SerializeField] private string oneAdText = "watch a short ad";
    [Tooltip("{0} = która to reklama, {1} = ile trzeba obejrzeć")]
    [SerializeField] private string manyAdsText = "watch ad {0}/{1}";
    [SerializeField] private string loadingAdText = "loading ad...";
    [SerializeField] private string noInternetText = "no internet connection";

    [Header("Co ma się stać po obejrzeniu reklamy (Revive)")]
    [Tooltip("Podepnij tu np. metodę RevivePlayer() ze skryptu gracza oraz ClearZoneAhead z TrackObstacleCleaner")]
    public UnityEvent onPlayerRevived;

    private GameObject currentActiveSubPanel;

    // Nowy bieg = scena wczytana od nowa, więc te liczniki same wracają do początku
    private int continuesUsed;   // ile razy gracz użył już Continue
    private int adsRequired = 1; // ile reklam kosztuje najbliższe Continue
    private int adsWatched;      // ile z nich gracz już obejrzał
    private Button continueButton;

    private void Awake()
    {
        IsGamePaused = false;
        Time.timeScale = 1f;

        if (watchAdButton != null)
        {
            continueButton = watchAdButton.GetComponent<Button>();

            Transform hint = watchAdButton.transform.Find("Hint");
            if (watchAdHint == null && hint != null)
                watchAdHint = hint.GetComponent<TMP_Text>();
        }

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(true);

        if (mainButtonsPanel != null)
            mainButtonsPanel.SetActive(false);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
    }

    private void OnEnable()
    {
        AdManager.Changed += RefreshContinue;
        AdManager.AdWatched += OnAdWatched;
    }

    private void OnDisable()
    {
        AdManager.Changed -= RefreshContinue;
        AdManager.AdWatched -= OnAdWatched;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (currentActiveSubPanel != null)
            {
                ShowMainButtonsPanel();
                return;
            }

            bool isRunning = gameplayHudPanel != null && gameplayHudPanel.activeSelf;

            if (!IsGamePaused && isRunning)
            {
                PauseGame();
            }
            else if (IsGamePaused)
            {
                ResumeGame();
            }
        }
    }

    // ---> WYWOŁYWANE PRZY ŚMIERCI GRACZA <---
    public void TriggerGameOver()
    {
        IsGamePaused = false;

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(false);

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(false);

        if (mainButtonsPanel != null)
            mainButtonsPanel.SetActive(false);

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        if (watchAdButton != null)
            watchAdButton.SetActive(continuesUsed < maxContinues);

        // jeśli reklama się wcześniej nie załadowała, próbujemy od razu – gracz właśnie jej potrzebuje
        if (AdManager.Instance != null)
            AdManager.Instance.RetryNow();

        RefreshContinue();
    }

    // Przycisk Continue: klikalny, gdy reklama jest gotowa, a napis mówi, która to reklama z ilu
    private void RefreshContinue()
    {
        bool ready = AdManager.Instance == null || AdManager.Instance.IsRewardedReady;

        if (continueButton != null)
            continueButton.interactable = ready;

        if (watchAdHint == null) return;

        if (ready)
            watchAdHint.text = adsRequired == 1 ? oneAdText : string.Format(manyAdsText, adsWatched + 1, adsRequired);
        else if (Application.internetReachability == NetworkReachability.NotReachable)
            watchAdHint.text = noInternetText;
        else
            watchAdHint.text = loadingAdText;
    }

    // ---> PODPINASZ POD PRZYCISK "CONTINUE" <---
    // Jedno kliknięcie = jedna reklama, więc gracz może przerwać w każdej chwili (Restart / Main Menu)
    public void OnWatchAdForReviveClicked()
    {
        if (AdManager.Instance != null)
        {
            AdManager.Instance.ShowRewarded();
            return;
        }

        Debug.LogWarning("[Ads] Brak AdManager w scenie – Continue bez reklamy.");
        CompleteReviveAfterAd();
    }

    // Reklama obejrzana do końca. Po ostatniej wymaganej gracz od razu wraca do biegu.
    private void OnAdWatched()
    {
        if (gameOverPanel == null || !gameOverPanel.activeSelf) return; // ekran śmierci już zamknięty

        adsWatched++;
        if (adsWatched >= adsRequired)
            CompleteReviveAfterAd();
        else
            RefreshContinue();
    }

    private void CompleteReviveAfterAd()
    {
        // następne Continue w tym biegu będzie droższe
        continuesUsed++;
        adsRequired *= adsMultiplier;
        adsWatched = 0;

        // Chowamy Death Screen i przywracamy HUD oraz przycisk pauzy
        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(true);

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(true);

        if (playerLife != null)
            playerLife.Revive();
    }

    public void PauseGame()
    {
        if (IsGamePaused) return;
        IsGamePaused = true;

        Time.timeScale = 0f;

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(false);

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(false);

        if (mainButtonsPanel != null)
            mainButtonsPanel.SetActive(true);
    }

    public void ResumeGame()
    {
        if (!IsGamePaused) return;
        IsGamePaused = false;

        if (currentActiveSubPanel != null)
        {
            currentActiveSubPanel.SetActive(false);
            currentActiveSubPanel = null;
        }

        if (mainButtonsPanel != null)
            mainButtonsPanel.SetActive(false);

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(true);

        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(true);

        Time.timeScale = 1f;
    }

    public void OpenSubPanel(GameObject targetPanel)
    {
        if (targetPanel == null) return;

        if (IsGamePaused)
        {
            if (mainButtonsPanel != null)
                mainButtonsPanel.SetActive(false);
        }
        else
        {
            if (mainMenuPanel != null)
                mainMenuPanel.SetActive(false);
        }

        if (currentActiveSubPanel != null)
            currentActiveSubPanel.SetActive(false);

        targetPanel.SetActive(true);
        currentActiveSubPanel = targetPanel;
    }

    public void ShowMainButtonsPanel()
    {
        if (currentActiveSubPanel != null)
        {
            currentActiveSubPanel.SetActive(false);
            currentActiveSubPanel = null;
        }

        if (IsGamePaused)
        {
            if (mainButtonsPanel != null)
                mainButtonsPanel.SetActive(true);
        }
        else
        {
            if (mainMenuPanel != null)
                mainMenuPanel.SetActive(true);
        }
    }

    // ---> PODPINASZ POD PRZYCISK "RESTART" (W Pauzie i w Death Screenie) <---
    public void RestartGame()
    {
        Time.timeScale = 1f;
        IsGamePaused = false;
        MenuCameraTransition.IsRestarting = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // ---> PODPINASZ POD PRZYCISK "MAIN MENU" (W Pauzie i w Death Screenie) <---
    public void LoadMainMenu()
    {
        Time.timeScale = 1f;
        IsGamePaused = false;
        MenuCameraTransition.IsRestarting = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}