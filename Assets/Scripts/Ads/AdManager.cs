using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using GoogleMobileAds.Ump.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

// Reklamy Google AdMob:
// - za nagrodę (pełnoekranowe): tylko po kliknięciu Continue na ekranie śmierci – patrz PauseAndNavigationMenu.
//   Następna ładuje się z wyprzedzeniem, żeby gracz nie czekał.
// - baner: mały, na środku na dole, widoczny tylko poza biegiem (menu, sklep, opcje, ekran śmierci).
// Startują dopiero, gdy pozwoli na to formularz zgody Google – wymaga tego RODO. Google pokazuje go tylko tam,
// gdzie wymaga tego prawo, i sam zapamiętuje odpowiedź gracza. Treść ustawia się w AdMob → Privacy & messaging.
// App ID gry wpisuje się w menu Assets → Google Mobile Ads → Settings.
// Wrzuć na obiekt GameSaver – żyje przez całą grę, także przez Restart i Menu Główne.
public class AdManager : MonoBehaviour
{
    private enum AdState { Empty, Loading, Ready, Showing }

    public static AdManager Instance { get; private set; }

    // Zmienił się stan reklamy za nagrodę (ładuje się / gotowa / leci) – UI może się odświeżyć
    public static event Action Changed;
    // Gracz obejrzał reklamę za nagrodę i wrócił do gry. Jedna reklama = jedno wywołanie.
    public static event Action AdWatched;

    [Header("Jednostki reklamowe z AdMob (Android)")]
    [Tooltip("Ad unit ID z ukośnikiem: ca-app-pub-.../... W edytorze i w Development Build zamiast nich są reklamy testowe.")]
    [SerializeField] private string rewardedAdUnitId = "";
    [SerializeField] private string bannerAdUnitId = "";

    [Header("Baner")]
    [Tooltip("Po śmierci baner pojawia się dopiero po tylu sekundach – żeby gracz nie kliknął go przypadkiem, gdy jeszcze steruje")]
    [SerializeField] private float bannerDelayAfterDeath = 1f;

    // Jednostki testowe Google – te reklamy można klikać. Za klikanie prawdziwych we własnej grze AdMob może zablokować konto.
    private const string TestRewardedId = "ca-app-pub-3940256099942544/5224354917";
    private const string TestBannerId = "ca-app-pub-3940256099942544/6300978111";

    // Po błędzie (np. brak internetu) kolejna próba po 5 s, potem 10 s, 20 s... najwyżej co minutę
    private const float FirstRetryDelay = 5f;
    private const float MaxRetryDelay = 60f;

    // Załadowana reklama za nagrodę jest ważna tylko przez godzinę
    private static readonly TimeSpan RewardedLifetime = TimeSpan.FromMinutes(55);

    public bool IsRewardedReady => rewardedState == AdState.Ready;

    // Gracz musi mieć w Opcjach przycisk do zmiany zgody. Wymaga tego prawo w niektórych krajach, np. w UE.
    // W edytorze przycisk widać zawsze, żeby dało się go ułożyć.
    public bool PrivacyOptionsRequired => Application.isEditor
        || ConsentInformation.PrivacyOptionsRequirementStatus == PrivacyOptionsRequirementStatus.Required;

    // Można ładować reklamy: gracz odpowiedział w formularzu (także odmownie) albo u niego nie jest on potrzebny
    private static bool CanRequestAds => Application.isEditor || ConsentInformation.CanRequestAds();

    private bool consentChecked;     // false = trzeba zapytać Google, czy gracz musi zobaczyć formularz zgody
    private ConsentForm consentForm; // załadowany formularz, czeka na pokazanie
    private bool initStarted;
    private bool initialized;

    private RewardedAd rewardedAd;
    private AdState rewardedState;
    private DateTime rewardedExpiresAt;
    private int unclaimedRewards;

    private BannerView banner;
    private AdState bannerState;
    private bool bannerVisible;

    private float retryDelay = FirstRetryDelay;
    private float nextRetryTime = float.PositiveInfinity; // nieskończoność = nie ma czego ponawiać

    private PlayerLife player;
    private bool wasDead;
    private float diedAt;

    private void Awake()
    {
        // drugi obiekt (scena wczytana ponownie) – zostaje ten pierwszy, z załadowanymi reklamami
        if (Instance != null && Instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }
        Instance = this;

        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        // Google odpowiada w wątku Androida, a plugin przenosi te odpowiedzi do wątku Unity. Jego kolejkę trzeba włączyć samemu:
        // normalnie rusza dopiero razem z reklamami, a one czekają na odpowiedź z formularza zgody.
        MobileAds.RaiseAdEventsOnUnityMainThread = true;
        MobileAdsEventExecutor.Initialize();

        // w edytorze zgody nie sprawdzamy: testowy formularz pluginu chowa się pod UI gry i zatrzymuje czas
        consentChecked = Application.isEditor;
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnDestroy()
    {
        if (Instance != this) return;
        Instance = null;

        rewardedAd?.Destroy();
        banner?.Destroy();
    }

    private void Start()
    {
        FindPlayer();
        LoadMissing();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindPlayer();

        // w edytorze testowy baner to zwykły obiekt w scenie i znika razem z nią – robimy nowy
        if (Application.isEditor && banner != null)
        {
            banner.Destroy();
            banner = null;
            bannerVisible = false;
            bannerState = AdState.Empty;
            LoadMissing();
        }
    }

    // Restart przeładowuje scenę – nowy gracz
    private void FindPlayer()
    {
        if (player == null)
            player = FindAnyObjectByType<PlayerLife>(FindObjectsInactive.Include);
    }

    private void Update()
    {
        if (rewardedState == AdState.Ready && DateTime.UtcNow > rewardedExpiresAt)
        {
            rewardedState = AdState.Empty; // przeterminowana – trzeba wziąć nową
            LoadMissing();
        }

        if (Time.unscaledTime >= nextRetryTime)
            LoadMissing();

        bool outsideRun = IsOutsideRun();
        // formularz zgody nie może wyskoczyć w trakcie biegu – czeka na menu albo ekran śmierci
        if (outsideRun && consentForm != null)
            ShowConsentForm();

        UpdateBanner(outsideRun);
    }

    // Powrót do gry (np. po włączeniu internetu w ustawieniach) – nieudane ładowanie ponawiamy od razu
    private void OnApplicationFocus(bool focused)
    {
        if (focused) RetryNow();
    }

    // ---------- Zgoda i start ----------

    // Pyta Google, czy gracz musi zobaczyć formularz, i w razie potrzeby go ładuje. Google wymaga tego przy każdym uruchomieniu gry.
    private void CheckConsent()
    {
        ConsentInformation.Update(new ConsentRequestParameters(), error =>
        {
            if (error != null || CanRequestAds) // błąd albo formularz niepotrzebny
            {
                OnConsentResult(error);
                return;
            }

            ConsentForm.Load((form, loadError) =>
            {
                if (loadError != null)
                    OnConsentResult(loadError);
                else
                    consentForm = form; // pokaże go Update
            });
        });
    }

    private void ShowConsentForm()
    {
        ConsentForm form = consentForm;
        consentForm = null; // jeden załadowany formularz = jedno pokazanie

        if (CanRequestAds)
            OnConsentResult(null); // gracz zdążył już odpowiedzieć w Opcjach
        else
            form.Show(OnConsentResult);
    }

    // error == null: gracz odpowiedział w formularzu albo formularz nie był potrzebny
    private void OnConsentResult(FormError error)
    {
        if (error != null && !CanRequestAds)
        {
            consentChecked = false;
            RetryLater($"formularz zgody Google nie zadziałał ({error.Message})");
            return;
        }

        // Błąd, ale Google pozwala na reklamy: np. nie ma internetu, a gracz odpowiedział już poprzednim razem
        if (error != null)
            Debug.LogWarning($"[Ads] Formularz zgody Google nie zadziałał ({error.Message}).");

        retryDelay = FirstRetryDelay;
        LoadMissing();
    }

    // Przycisk „Privacy settings” w Opcjach: gracz zmienia zgodę w formularzu Google (działa od następnych reklam)
    public void ShowPrivacyOptions()
    {
        if (Application.isEditor)
        {
            Debug.Log("[Ads] Przycisk działa. Sam formularz Google otwiera się tylko na telefonie.");
            return;
        }

        ConsentForm.ShowPrivacyOptionsForm(error =>
        {
            if (error != null)
                Debug.LogWarning($"[Ads] Formularz prywatności Google się nie otworzył ({error.Message}).");
        });
    }

    private void StartAdMob()
    {
        if (initStarted) return;
        initStarted = true;

        MobileAds.Initialize(_ =>
        {
            initialized = true;
            LoadMissing();
        });
    }

    // ---------- Ładowanie ----------

    // Ładuje wszystko, czego brakuje: na starcie, po obejrzanej reklamie i po błędzie
    private void LoadMissing()
    {
        nextRetryTime = float.PositiveInfinity;

        if (!consentChecked)
        {
            consentChecked = true;
            CheckConsent(); // odpowiedź przychodzi do OnConsentResult
            return;
        }

        if (!CanRequestAds) return; // czekamy, aż gracz odpowie w formularzu

        if (!initialized)
        {
            StartAdMob();
            return;
        }

        if (rewardedState == AdState.Empty) LoadRewarded();
        if (bannerState == AdState.Empty) LoadBanner();
    }

    private void RetryLater(string problem)
    {
        Debug.LogWarning($"[Ads] {problem} – kolejna próba za {retryDelay} s.");
        nextRetryTime = Time.unscaledTime + retryDelay;
        retryDelay = Mathf.Min(retryDelay * 2f, MaxRetryDelay);
    }

    // Jeśli coś się nie załadowało, próbuje od razu, bez czekania na następną próbę
    public void RetryNow()
    {
        if (nextRetryTime < float.PositiveInfinity)
            LoadMissing();
    }

    // ---------- Reklama za nagrodę ----------

    private void LoadRewarded()
    {
        rewardedAd?.Destroy(); // poprzednia: obejrzana albo przeterminowana
        rewardedAd = null;
        SetRewardedState(AdState.Loading);

        RewardedAd.Load(Debug.isDebugBuild ? TestRewardedId : rewardedAdUnitId, new AdRequest(), OnRewardedLoaded);
    }

    private void OnRewardedLoaded(RewardedAd ad, LoadAdError error)
    {
        if (error != null || ad == null)
        {
            RetryLater($"reklama się nie załadowała ({error?.GetMessage()})");
            SetRewardedState(AdState.Empty);
            return;
        }

        ad.OnAdFullScreenContentClosed += FinishRewarded;
        ad.OnAdFullScreenContentFailed += showError =>
        {
            Debug.LogWarning($"[Ads] Reklama się nie wyświetliła ({showError.GetMessage()}).");
            FinishRewarded();
        };

        rewardedAd = ad;
        rewardedExpiresAt = DateTime.UtcNow + RewardedLifetime;
        retryDelay = FirstRetryDelay;
        SetRewardedState(AdState.Ready);
    }

    // Pokazuje załadowaną reklamę. Obejrzana = event AdWatched.
    public void ShowRewarded()
    {
        if (rewardedState != AdState.Ready) return;

        SetRewardedState(AdState.Showing);
        rewardedAd.Show(_ =>
        {
            unclaimedRewards++;
            GiveRewards();
        });
    }

    private void SetRewardedState(AdState state)
    {
        rewardedState = state;
        Changed?.Invoke();
    }

    // Reklama zamknięta albo w ogóle się nie wyświetliła
    private void FinishRewarded()
    {
        rewardedState = AdState.Empty;
        LoadMissing();
        GiveRewards();
    }

    // Nagroda przychodzi zwykle przed zamknięciem reklamy, ale kolejność nie jest gwarantowana.
    // Oddajemy ją, gdy reklama już nie zasłania gry.
    private void GiveRewards()
    {
        while (unclaimedRewards > 0 && rewardedState != AdState.Showing)
        {
            unclaimedRewards--;
            AdWatched?.Invoke();
        }
    }

    // ---------- Baner ----------

    private void LoadBanner()
    {
        bannerState = AdState.Loading;

        if (banner == null)
        {
            banner = new BannerView(Debug.isDebugBuild ? TestBannerId : bannerAdUnitId, AdSize.Banner, AdPosition.Bottom); // 320x50
            banner.OnBannerAdLoaded += OnBannerLoaded;
            banner.OnBannerAdLoadFailed += OnBannerLoadFailed;
            banner.Hide(); // pokazuje i chowa go UpdateBanner
        }

        banner.LoadAd(new AdRequest()); // tylko raz – potem baner odświeża się sam
    }

    private void OnBannerLoaded()
    {
        retryDelay = FirstRetryDelay;
        bannerState = AdState.Ready;
        if (!bannerVisible)
            banner.Hide(); // drugi raz, bo dopiero załadowany baner da się wstrzymać – schowany się nie odświeża
    }

    private void OnBannerLoadFailed(LoadAdError error)
    {
        if (bannerState != AdState.Loading) return; // nie wyszło samo odświeżenie – zostaje poprzedni baner

        bannerState = AdState.Empty;
        RetryLater($"baner się nie załadował ({error.GetMessage()})");
    }

    private void UpdateBanner(bool outsideRun)
    {
        bool show = outsideRun && bannerState == AdState.Ready;
        if (show == bannerVisible) return;
        bannerVisible = show;

        if (show) banner.Show();
        else banner.Hide();
    }

    // Poza biegiem = menu główne (gracz jest tam wyłączony) albo ekran śmierci. Pauza to nadal bieg.
    private bool IsOutsideRun()
    {
        bool dead = player != null && player.IsDead;
        if (dead && !wasDead) diedAt = Time.unscaledTime;
        wasDead = dead;

        if (player == null || !player.gameObject.activeInHierarchy) return true;
        return dead && Time.unscaledTime - diedAt >= bannerDelayAfterDeath;
    }
}
