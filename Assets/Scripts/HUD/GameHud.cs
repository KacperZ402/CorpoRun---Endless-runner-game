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
    private int coinsAlreadySaved = 0; // chroni przed podwójnym dodaniem monet po Revive()
    private bool runCounted = false;   // żeby Revive nie liczył biegu dwa razy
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

    // Wywołaj tę metodę w TriggerDeath() w PlayerMovement
    // Zapisuje rekord + monety z biegu. Bezpieczne przy wielokrotnym wywołaniu (Revive).
    // Zwraca true, jeśli padł nowy rekord (np. do napisu "NEW BEST!" na Game Over).
    public bool SaveRunOnDeath()
    {
        if (GameSaver.Instance == null) return false;

        if (GameHUD.Instance == null) return false;

        int coinsToAdd = sessionCoins - coinsAlreadySaved;
        coinsAlreadySaved = sessionCoins;

        bool firstDeath = !runCounted;
        runCounted = true;

        if (GetCurrentDistance() > GameSaver.Instance.Data.highScore)
        {
            newBest.enabled = true;
        }
        else
        {
            newBest.enabled = false;
        }

        return GameSaver.Instance.SubmitRun(currentDistanceMeters, coinsToAdd, firstDeath);
    }

    // Opcjonalne gettery, jeśli będziesz potrzebować tych danych na ekranie Game Over
    public int GetSessionCoins() => sessionCoins;
    public int GetCurrentDistance() => currentDistanceMeters;
    public int GetTotalCoins() => GameSaver.Instance != null ? GameSaver.Instance.Data.coins : 0;
}