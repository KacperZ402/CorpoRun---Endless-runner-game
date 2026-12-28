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

    [Header("Odliczanie przed biegiem (po Resume i po Continue)")]
    [Tooltip("Ile sekund gra jeszcze stoi, zanim bieg ruszy. 0 = rusza od razu.")]
    [SerializeField] private int countdownSeconds = 3;
    [Tooltip("Cyfra odliczania. Puste = skrypt sam zrobi ją na środku ekranu, czcionką wyniku z HUD.")]
    [SerializeField] private TMP_Text countdownText;

    [Header("Co ma się stać po obejrzeniu reklamy (Revive)")]
    [Tooltip("Podepnij tu np. metodę RevivePlayer() ze skryptu gracza oraz ClearZoneAhead z TrackObstacleCleaner")]
    public UnityEvent onPlayerRevived;

    // Panel widoczny w biegu i podczas odliczania, a schowany w menu, w pauzie i po śmierci
    public Transform Hud => gameplayHudPanel != null ? gameplayHudPanel.transform : null;

    private GameObject currentActiveSubPanel;

    // Nowy bieg = scena wczytana od nowa, więc te liczniki same wracają do początku
    private int continuesUsed;   // ile razy gracz użył już Continue
    private int adsRequired = 1; // ile reklam kosztuje najbliższe Continue
    private int adsWatched;      // ile z nich gracz już obejrzał
    private Button continueButton;

    private float countdownLeft; // ile sekund zostało do biegu; 0 = odliczanie nie trwa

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

        if (countdownText != null)
            countdownText.gameObject.SetActive(false);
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
        // Min, bo pierwsza klatka po reklamie potrafi trwać wiele sekund
        if (countdownLeft > 0f)
            UpdateCountdown(Mathf.Min(Time.unscaledDeltaTime, 0.1f));

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (currentActiveSubPanel != null)
            {
                ShowMainButtonsPanel();
                return;
            }

            // HUD widać w biegu i podczas odliczania – wtedy przycisk wstecz otwiera menu pauzy
            bool isRunning = gameplayHudPanel != null && gameplayHudPanel.activeSelf;

            if (isRunning)
            {
                PauseGame();
            }
            else if (IsGamePaused)
            {
                ResumeGame();
            }
        }
    }

    // Gracz wychodzi z aplikacji: po powrocie czeka na niego menu pauzy.
    // Telefon zgłasza wyjście na dwa sposoby:

    // 1. Coś zasłoniło grę, ale ona jeszcze działa: pasek powiadomień, lista aplikacji, pierwsza chwila po naciśnięciu Home.
    // W edytorze to pomijamy, bo tam wystarczy kliknąć poza oknem Game, np. w Inspectorze
    private void OnApplicationFocus(bool focused)
    {
        if (!focused && !Application.isEditor) PauseRun();
    }

    // 2. Gra zniknęła z ekranu: inna aplikacja, rozmowa, zgaszony ekran
    private void OnApplicationPause(bool paused)
    {
        if (paused) PauseRun();
    }

    // W menu i na ekranie śmierci (także pod reklamą) nie ma czego zatrzymywać
    private bool RunInProgress => playerLife != null && playerLife.isActiveAndEnabled && !playerLife.IsDead;

    private void PauseRun()
    {
        if (!RunInProgress) return;

        PauseGame();
        SaveRun(); // telefon może zamknąć grę w tle bez ostrzeżenia
    }

    // Monety i rekord z biegu, który gracz przerywa. Po śmierci wynik jest już zapisany (PlayerLife)
    private void SaveRun()
    {
        if (RunInProgress && GameHUD.Instance != null)
            GameHUD.Instance.SaveRun();
    }

    // Wołane przez PlayerLife przy śmierci: chowa HUD i pokazuje ekran śmierci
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

    // Przycisk Continue. Jedno kliknięcie = jedna reklama, więc gracz może przerwać w każdej chwili (Restart / Main Menu)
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

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        // Najpierw odliczanie, bo zatrzymuje grę – wskrzeszony gracz czeka na miejscu i rusza razem z biegiem
        StartCountdown();

        if (playerLife != null)
            playerLife.Revive();
    }

    // Odliczanie 3, 2, 1. Do jego końca gra stoi tak jak w pauzie, ale widać już HUD i tor
    private void StartCountdown()
    {
        if (gameplayHudPanel != null)
            gameplayHudPanel.SetActive(true);

        if (pauseRootContainer != null)
            pauseRootContainer.SetActive(true);

        if (countdownText == null && gameplayHudPanel != null)
            countdownText = CreateCountdownText();

        countdownLeft = countdownSeconds;
        UpdateCountdown(0f);
    }

    private void UpdateCountdown(float elapsed)
    {
        countdownLeft -= elapsed;
        bool finished = countdownLeft <= 0f;

        // co klatkę, bo testowa reklama w edytorze przy zamykaniu sama włącza czas
        IsGamePaused = !finished;
        Time.timeScale = finished ? 1f : 0f;

        if (countdownText == null) return;

        countdownText.gameObject.SetActive(!finished);
        if (finished) return;

        int number = Mathf.CeilToInt(countdownLeft);
        countdownText.SetText("{0}", number);

        // nowa cyfra wskakuje duża i w 0,2 s maleje do zwykłego rozmiaru
        float shownFor = number - countdownLeft;
        countdownText.transform.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, shownFor / 0.2f);
    }

    private TMP_Text CreateCountdownText()
    {
        TMP_Text scoreText = gameplayHudPanel.GetComponentInChildren<TMP_Text>(true); // pierwszy napis w HUD to wynik

        var text = new GameObject("Countdown").AddComponent<TextMeshProUGUI>();
        text.gameObject.layer = gameplayHudPanel.layer;
        text.transform.SetParent(gameplayHudPanel.transform, false);
        text.rectTransform.sizeDelta = new Vector2(400f, 300f);

        if (scoreText != null)
            text.font = scoreText.font;
        text.fontSize = 200f;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false; // nie blokuje przycisków pod spodem
        return text;
    }

    public void PauseGame()
    {
        if (IsGamePaused && countdownLeft <= 0f) return; // menu pauzy już otwarte
        IsGamePaused = true;

        // pauza w trakcie odliczania przerywa je, a po Resume liczymy od nowa
        countdownLeft = 0f;
        if (countdownText != null)
            countdownText.gameObject.SetActive(false);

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
        if (!IsGamePaused || countdownLeft > 0f) return;

        if (currentActiveSubPanel != null)
        {
            currentActiveSubPanel.SetActive(false);
            currentActiveSubPanel = null;
        }

        if (mainButtonsPanel != null)
            mainButtonsPanel.SetActive(false);

        StartCountdown();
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

    // Przycisk Restart (w pauzie i na ekranie śmierci): nowy bieg od razu, z pominięciem menu
    public void RestartGame()
    {
        SaveRun();
        Time.timeScale = 1f;
        IsGamePaused = false;
        MenuCameraTransition.IsRestarting = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Przycisk Main Menu (w pauzie i na ekranie śmierci)
    public void LoadMainMenu()
    {
        SaveRun();
        Time.timeScale = 1f;
        IsGamePaused = false;
        MenuCameraTransition.IsRestarting = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}