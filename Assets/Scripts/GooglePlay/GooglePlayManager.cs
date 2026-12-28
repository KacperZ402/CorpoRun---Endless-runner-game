using System;
using UnityEngine;
#if UNITY_ANDROID
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
#endif

// Konto Google Play Games: logowanie gracza i zapis postępu w chmurze Google (Saved Games).
// - Przy starcie gry Google sam loguje gracza. Gdy się nie uda (np. anulował), logowanie z przycisku: SignIn().
// - Po zalogowaniu zapis z chmury scala się z tym z telefonu (SaveData.Merge – postęp nie przepada),
//   a wynik wraca do chmury. Potem każda zmiana zapisu też leci do chmury: najwyżej co syncInterval sekund
//   i od razu, gdy gra schodzi do tła.
// - Działa tylko na telefonie z Androidem. W edytorze gracz po prostu zostaje niezalogowany.
// Siedzi na obiekcie GameSaver, więc żyje przez całą grę, także przez Restart i Menu Główne.
public class GooglePlayManager : MonoBehaviour
{
    public enum CloudState { NotSynced, Syncing, Synced, Failed }

    public static GooglePlayManager Instance { get; private set; }

    // Zmiana logowania albo stanu chmury – UI może się odświeżyć
    public static event Action Changed;

#pragma warning disable 0414 // poza Androidem nazwa pliku nie jest używana
    [Tooltip("Nazwa pliku zapisu w chmurze (litery, cyfry, - . _ ~). Nie zmieniaj po wydaniu gry – gracze straciliby dostęp do starych zapisów.")]
    [SerializeField] private string cloudFileName = "corporun_save";
#pragma warning restore 0414
    [Tooltip("Zmiany zapisu lecą do chmury najwyżej co tyle sekund. Po błędzie – kolejna próba po tym samym czasie.")]
    [SerializeField] private float syncInterval = 10f;

    public bool IsSignedIn { get; private set; }
    public bool IsSigningIn { get; private set; }
    public string PlayerName { get; private set; } = "";
    public CloudState Cloud { get; private set; }

    private bool syncing;
    private float nextSyncTime;
    private int changeCount; // rośnie przy każdej zmianie zapisu
    private int sentCount;   // tyle zmian jest już w chmurze
    private bool subscribed;

    private bool HasUnsentChanges => changeCount != sentCount;

    private void Awake()
    {
        // drugi obiekt (scena wczytana ponownie) – zostaje ten pierwszy, już zalogowany
        if (Instance != null && Instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }
        Instance = this;

        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (GameSaver.Instance == null)
        {
            Debug.LogWarning("[GooglePlay] Brak GameSaver w scenie – zapis w chmurze wyłączony.");
            return;
        }
        GameSaver.Instance.OnDataChanged += OnSaveChanged;
        subscribed = true;

#if UNITY_ANDROID
        if (Application.isEditor) return;

        IsSigningIn = true;
        Changed?.Invoke();
        PlayGamesPlatform.Activate();
        PlayGamesPlatform.Instance.Authenticate(OnSignInFinished); // wynik automatycznego logowania przy starcie
#endif
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;

        if (subscribed && GameSaver.Instance != null)
            GameSaver.Instance.OnDataChanged -= OnSaveChanged;
    }

    private void OnSaveChanged() => changeCount++;

    private void Update()
    {
        // po błędzie ponawiamy też bez własnych zmian, bo w chmurze może czekać postęp z innego telefonu
        bool needsSync = HasUnsentChanges || Cloud == CloudState.Failed;
        if (IsSignedIn && needsSync && Time.unscaledTime >= nextSyncTime)
            Sync();
    }

    // Gra schodzi do tła – niewysłane zmiany lecą od razu
    // (Unity stoi w tle, więc wysyłanie kończy się dopiero po powrocie do gry; zapis na dysku jest i tak bezpieczny)
    private void OnApplicationPause(bool paused)
    {
        if (paused && HasUnsentChanges)
            Sync();
    }

    // Logowanie z przycisku – gdy automatyczne logowanie przy starcie się nie udało
    public void SignIn()
    {
        if (IsSignedIn || IsSigningIn) return;

#if UNITY_ANDROID
        if (Application.isEditor)
        {
            Debug.Log("[GooglePlay] Logowanie działa tylko na telefonie z Androidem.");
            return;
        }

        IsSigningIn = true;
        Changed?.Invoke();
        PlayGamesPlatform.Instance.ManuallyAuthenticate(OnSignInFinished);
#endif
    }

    // Synchronizacja: otwarcie pliku w chmurze → scalenie z zapisem w telefonie → wysłanie wyniku
    public void Sync()
    {
        if (!IsSignedIn || syncing || GameSaver.Instance == null) return;

#if UNITY_ANDROID
        syncing = true;
        Cloud = CloudState.Syncing;
        Changed?.Invoke();

        PlayGamesPlatform.Instance.SavedGame.OpenWithAutomaticConflictResolution(cloudFileName,
            DataSource.ReadCacheOrNetwork, ConflictResolutionStrategy.UseMostRecentlySaved, OnCloudOpened);
#endif
    }

#if UNITY_ANDROID
    private void OnSignInFinished(SignInStatus status)
    {
        IsSigningIn = false;
        IsSignedIn = status == SignInStatus.Success;
        PlayerName = IsSignedIn ? PlayGamesPlatform.Instance.GetUserDisplayName() ?? "" : "";
        Changed?.Invoke();

        if (IsSignedIn)
            Sync(); // od razu ściągamy postęp z chmury (np. gra na nowym telefonie)
        else
            Debug.Log("[GooglePlay] Gracz niezalogowany: " + status);
    }

    private void OnCloudOpened(SavedGameRequestStatus status, ISavedGameMetadata game)
    {
        if (status != SavedGameRequestStatus.Success)
        {
            // gracz wylogował się w aplikacji Gry Play – wraca przycisk logowania
            if (status == SavedGameRequestStatus.AuthenticationError)
                IsSignedIn = false;

            FinishSync(false, "otwarcie pliku: " + status);
            return;
        }

        PlayGamesPlatform.Instance.SavedGame.ReadBinaryData(game,
            (readStatus, bytes) => OnCloudRead(game, readStatus, bytes));
    }

    private void OnCloudRead(ISavedGameMetadata game, SavedGameRequestStatus status, byte[] bytes)
    {
        GameSaver saver = GameSaver.Instance;
        if (status != SavedGameRequestStatus.Success || saver == null)
        {
            FinishSync(false, "odczyt: " + status);
            return;
        }

        // pusty plik = pierwsze połączenie z chmurą – wtedy po prostu wysyłamy zapis z telefonu
        if (saver.TryReadCloudBytes(bytes, out SaveData cloud))
            saver.MergeFromCloud(cloud);

        int sending = changeCount; // razem ze zmianami ze scalenia
        SaveData data = saver.Data;
        SavedGameMetadataUpdate info = new SavedGameMetadataUpdate.Builder()
            .WithUpdatedDescription($"Best: {data.highScore} m, coins: {data.coins}")
            .Build();

        PlayGamesPlatform.Instance.SavedGame.CommitUpdate(game, info, saver.ToCloudBytes(),
            (commitStatus, _) =>
            {
                bool ok = commitStatus == SavedGameRequestStatus.Success;
                if (ok) sentCount = sending;
                FinishSync(ok, "wysyłanie: " + commitStatus);
            });
    }
#endif

    private void FinishSync(bool ok, string step)
    {
        syncing = false;
        Cloud = ok ? CloudState.Synced : CloudState.Failed;
        nextSyncTime = Time.unscaledTime + syncInterval;

        if (!ok)
            Debug.LogWarning("[GooglePlay] Zapis w chmurze nie wyszedł (" + step + ") – kolejna próba za " + syncInterval + " s.");

        Changed?.Invoke();
    }
}
