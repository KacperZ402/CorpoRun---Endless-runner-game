using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Header("Referencje")]
    [SerializeField] private Transform playerTransform;
    [SerializeField] private PowerUpManager powerUps;

    [Header("Elementy UI (TextMeshPro)")]
    [SerializeField] private TMP_Text coinsText;
    [SerializeField] private TMP_Text distanceText;
    [SerializeField] private TMP_Text highScoreText;
    [SerializeField] private float distanceDivider = 5f;

    [SerializeField] private Image newBest;

    private int sessionCoins = 0;
    private int coinsAlreadySaved = 0; // chroni przed podwójnym dodaniem monet, gdy bieg zapisuje się kilka razy
    private bool runCounted = false;   // żeby kolejny zapis nie liczył biegu drugi raz
    private bool recordBroken = false; // ten bieg pobił rekord – pamiętane, bo kolejny zapis porównuje już z nowym rekordem
    private int currentDistanceMeters = 0;
    private int highScoreMeters = 0;

    private float startZ;
    private float maxReachedZ;

    private void Awake()
    {
        // Konfiguracja Singletona
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        if (playerTransform != null)
        {
            startZ = playerTransform.position.z;
            maxReachedZ = startZ;
        }
        else
        {
            Debug.LogError("Brak przypisanego PlayerTransform w GameHUD!");
        }

        // Wczytanie rekordu z GameSaver
        if (GameSaver.Instance != null)
        {
            highScoreMeters = GameSaver.Instance.Data.highScore;
            GameSaver.Instance.OnDataChanged += OnSaveChanged;
        }
        else
            Debug.LogError("Brak GameSaver w scenie! Dodaj go do pierwszej sceny.");

        // Inicjalizacja UI na starcie (SetText nie generuje śmieci dla Garbage Collectora)
        UpdateCoinsUI();
        if (distanceText != null) distanceText.SetText("{0}", 0);
        if (highScoreText != null) highScoreText.SetText("BEST: {0}", highScoreMeters);
    }

    private void OnDestroy()
    {
        if (GameSaver.Instance != null)
            GameSaver.Instance.OnDataChanged -= OnSaveChanged;
    }

    // Rekord mógł urosnąć po pobraniu zapisu z chmury Google (np. gra na nowym telefonie)
    private void OnSaveChanged()
    {
        int saved = GameSaver.Instance.Data.highScore;
        if (saved <= highScoreMeters) return;

        highScoreMeters = saved;
        if (highScoreText != null)
            highScoreText.SetText("BEST: {0}", highScoreMeters);
    }

    private void Update()
    {
        if (playerTransform == null) return;

        // Sprawdzamy, czy gracz pobił swój najdalszy punkt w tej sesji
        // Dzięki temu po Revive() i cofnięciu na wcześniejszą platformę wynik nie spadnie
        if (playerTransform.position.z > maxReachedZ)
        {
            maxReachedZ = playerTransform.position.z;
            int newMeters = Mathf.FloorToInt((maxReachedZ - startZ) / distanceDivider);

            // Odświeżamy Canvas TYLKO wtedy, gdy zmieniła się pełna liczba metrów
            if (newMeters > currentDistanceMeters)
            {
                currentDistanceMeters = newMeters;

                if (distanceText != null)
                    distanceText.SetText("{0}", currentDistanceMeters);

                // Aktualizacja rekordu na żywo podczas biegu
                if (currentDistanceMeters > highScoreMeters)
                {
                    highScoreMeters = currentDistanceMeters;
                    if (highScoreText != null)
                        highScoreText.SetText("BEST: {0}", highScoreMeters);
                }
            }
        }
    }

    public void AddCoin(int amount = 1)
    {
        if (powerUps != null)
            amount *= powerUps.CoinMultiplier;

        sessionCoins += amount;
        UpdateCoinsUI();
    }

    private void UpdateCoinsUI()
    {
        if (coinsText != null)
            coinsText.SetText("{0}", sessionCoins);
    }

    // Zapisuje rekord + monety z biegu: przy śmierci (PlayerLife), a także przy Restart, Main Menu
    // i wyjściu z aplikacji (PauseAndNavigationMenu). W jednym biegu można to wołać wiele razy.
    public void SaveRun()
    {
        if (GameSaver.Instance == null) return;

        int coinsToAdd = sessionCoins - coinsAlreadySaved;
        coinsAlreadySaved = sessionCoins;

        bool countRun = !runCounted;
        runCounted = true;

        if (GameSaver.Instance.SubmitRun(currentDistanceMeters, coinsToAdd, countRun))
            recordBroken = true;

        // "NEW BEST" na ekranie śmierci. Drugi warunek: w trakcie biegu z chmury mógł przyjść jeszcze lepszy wynik
        newBest.enabled = recordBroken && currentDistanceMeters >= GameSaver.Instance.Data.highScore;
    }

    // Dane biegu i portfela dla innych elementów UI
    public int GetSessionCoins() => sessionCoins;
    public int GetCurrentDistance() => currentDistanceMeters;
    public int GetTotalCoins() => GameSaver.Instance != null ? GameSaver.Instance.Data.coins : 0;
}