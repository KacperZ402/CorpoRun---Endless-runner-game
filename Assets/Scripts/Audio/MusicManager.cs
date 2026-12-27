using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

// Rodzaje muzyki w grze
public enum MusicType
{
    Menu, // menu główne i ekran śmierci
    Run   // w trakcie biegu
}

// Muzyka w tle: w trakcie biegu gra muzyka Run, poza nim (menu główne, ekran śmierci) – muzyka Menu.
// Sama sprawdza stan gry co klatkę, więc inne skrypty nic nie muszą wywoływać.
// Zmiana muzyki = płynne przenikanie (dwa źródła: stare cichnie, nowe wchodzi).
// Gdy gracz wyjdzie z gry, muzyka staje, żeby nie zużywać baterii.
// Wrzuć na obiekt w głównym poziomie hierarchii (np. AudioManager albo GameSaver) – obiekt przetrwa
// przeładowanie sceny przy Restart / Menu Główne, więc muzyka się nie urywa.
public class MusicManager : MonoBehaviour
{
    [System.Serializable]
    public class Music
    {
        [HideInInspector] public string name; // nazwa wpisu na liście w Inspectorze
        public MusicType type;
        [Tooltip("Utwór gra w pętli. Kilka utworów = przy każdym wejściu losowany jest inny niż ostatnio.")]
        public AudioClip[] tracks;
        [Range(0f, 1f)] public float volume = 1f;

        [System.NonSerialized] public AudioClip lastTrack;
    }

    public static MusicManager Instance { get; private set; }

    [Tooltip("Menu = menu główne i ekran śmierci, Run = bieg. Pusty wpis = cisza.")]
    [SerializeField] private List<Music> music = new List<Music>();

    [Header("Odtwarzanie")]
    [Tooltip("Grupa Music z AudioMixera. Puste = głośność brana prosto z ustawień (suwak muzyki).")]
    [SerializeField] private AudioMixerGroup musicGroup;
    [Tooltip("Czas przenikania przy zmianie muzyki (s)")]
    [SerializeField] private float fadeDuration = 1f;

    [Header("Pauza")]
    [Tooltip("Głośność muzyki biegu w pauzie (1 = bez zmian, 0 = cisza)")]
    [SerializeField, Range(0f, 1f)] private float pausedVolume = 0.4f;
    [Tooltip("Zaznacz, żeby w pauzie grała muzyka menu zamiast przyciszonej muzyki biegu")]
    [SerializeField] private bool menuMusicInPause = false;

    [Header("Śmierć")]
    [Tooltip("Po śmierci muzyka biegu cichnie, a muzyka menu wchodzi dopiero po tylu sekundach – żeby było słychać dźwięk GameOver")]
    [SerializeField] private float menuMusicDelayAfterDeath = 2.5f;

    private const float PauseFadeTime = 0.3f; // jak szybko muzyka przycisza się po wciśnięciu pauzy

    private Music[] byType;
    private readonly AudioSource[] sources = new AudioSource[2];
    private readonly Music[] sourceMusic = new Music[2]; // z którego wpisu gra dane źródło
    private readonly float[] fades = new float[2];        // 0–1, przenikanie danego źródła
    private int active = -1;                               // źródło, które ma być słychać (-1 = cisza)
    private MusicType? current;                            // null = cisza
    private float pauseLevel = 1f;
    private bool away;                                     // gracz wyszedł z gry, muzyka stoi
    private float settingsVolume = 1f;

    private PlayerLife player;
    private bool wasDead;
    private float diedAt;

    private void Awake()
    {
        // drugi MusicManager (scena wczytana ponownie) – zostaje ten pierwszy, który już gra
        if (Instance != null && Instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }
        Instance = this;

        // Restart i Menu Główne przeładowują scenę – obiekt zostaje, muzyka gra dalej
        if (transform.parent == null)
            DontDestroyOnLoad(gameObject);

        byType = new Music[System.Enum.GetValues(typeof(MusicType)).Length];
        foreach (Music m in music)
            if (m != null) byType[(int)m.type] = m;

        // dwa źródła na osobnym dziecku: przy zmianie muzyki jedno cichnie, a drugie wchodzi
        Transform holder = new GameObject("Music").transform;
        holder.SetParent(transform, false);

        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = holder.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f; // 2D
            source.priority = 0;      // najwyższy – efekty dźwiękowe nigdy nie wytną muzyki
            source.volume = 0f;
            source.outputAudioMixerGroup = musicGroup;
            sources[i] = source;
        }
    }

    private void OnEnable()
    {
        GameSettings.OnChanged += ReadSettings;
        SceneManager.sceneLoaded += OnSceneLoaded;
        ReadSettings();
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= ReadSettings;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        FindPlayer();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        FindPlayer();
    }

    // Restart przeładowuje scenę – nowy gracz
    private void FindPlayer()
    {
        if (player == null)
            player = FindAnyObjectByType<PlayerLife>(FindObjectsInactive.Include);
    }

    // Z mixerem głośnością rządzi AudioSettingsApplier, bez mixera – mnożymy przez suwak muzyki
    private void ReadSettings()
    {
        settingsVolume = musicGroup != null ? 1f : GameSettings.MusicVolume;
    }

    private void Update()
    {
        // Telefon odbiera grze fokus od razu, gdy gracz z niej wychodzi albo coś ją zasłoni.
        // W edytorze tego nie sprawdzamy, bo tam wystarczy kliknąć poza oknem Game
        SetAway(!Application.isFocused && !Application.isEditor);
        if (away) return;

        bool dead = player != null && player.IsDead;
        if (dead && !wasDead) diedAt = Time.unscaledTime;
        wasDead = dead;

        MusicType? wanted = WantedMusic(dead);
        if (wanted != current)
            SwitchTo(wanted);

        // czas rzeczywisty – w pauzie timeScale = 0; Min, bo pierwsza klatka po wczytaniu sceny bywa długa
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        float fadeStep = fadeDuration > 0f ? dt / fadeDuration : 1f;

        bool ducked = PauseAndNavigationMenu.IsGamePaused && current == MusicType.Run;
        pauseLevel = Mathf.MoveTowards(pauseLevel, ducked ? pausedVolume : 1f, dt / PauseFadeTime);

        for (int i = 0; i < sources.Length; i++)
        {
            fades[i] = Mathf.MoveTowards(fades[i], i == active ? 1f : 0f, fadeStep);

            float trackVolume = sourceMusic[i] != null ? sourceMusic[i].volume : 0f;
            sources[i].volume = fades[i] * trackVolume * settingsVolume * pauseLevel;

            // wyciszone do końca – zatrzymujemy, żeby nie grało na próżno
            if (fades[i] <= 0f && i != active && sources[i].isPlaying)
                sources[i].Stop();
        }
    }

    // Gra znika z ekranu i Unity zaraz zatrzyma skrypty, więc Update może już nie zdążyć
    private void OnApplicationPause(bool paused)
    {
        if (paused) SetAway(true);
    }

    // Po powrocie muzyka rusza od tego samego miejsca
    private void SetAway(bool value)
    {
        if (away == value) return;
        away = value;
        pauseLevel = 0f; // wraca płynnie, od ciszy

        foreach (AudioSource source in sources)
        {
            if (away) source.Pause();
            else source.UnPause();
        }
    }

    // "Gra trwa" = gracz jest na scenie (w menu głównym jest wyłączony) i żyje
    private MusicType? WantedMusic(bool dead)
    {
        if (player == null || !player.gameObject.activeInHierarchy)
            return MusicType.Menu;

        // ekran śmierci: chwila ciszy na dźwięk GameOver, potem muzyka menu
        if (dead)
            return Time.unscaledTime - diedAt >= menuMusicDelayAfterDeath ? MusicType.Menu : (MusicType?)null;

        if (PauseAndNavigationMenu.IsGamePaused && menuMusicInPause)
            return MusicType.Menu;

        return MusicType.Run;
    }

    private void SwitchTo(MusicType? type)
    {
        current = type;
        Music entry = type.HasValue ? byType[(int)type.Value] : null;

        // ta muzyka jeszcze wycisza się na drugim źródle (np. szybki revive) – wraca od tego samego miejsca
        for (int i = 0; i < sources.Length; i++)
        {
            if (i != active && entry != null && sourceMusic[i] == entry && sources[i].isPlaying)
            {
                active = i;
                return;
            }
        }

        AudioClip clip = PickTrack(entry);
        if (clip == null)
        {
            active = -1; // pusty wpis = cisza
            return;
        }

        // nowy utwór na drugim źródle (obecne cichnie), a przy ciszy – na tym cichszym
        int index = active >= 0 ? 1 - active : (fades[0] <= fades[1] ? 0 : 1);
        AudioSource source = sources[index];
        source.clip = clip;
        source.Play();
        fades[index] = 0f;
        sourceMusic[index] = entry;
        active = index;
    }

    // Losowy utwór, w miarę możliwości inny niż ostatnio (puste pola pomija)
    private static AudioClip PickTrack(Music entry)
    {
        if (entry == null || entry.tracks == null || entry.tracks.Length == 0) return null;

        int start = Random.Range(0, entry.tracks.Length);
        AudioClip picked = null;
        for (int i = 0; i < entry.tracks.Length; i++)
        {
            AudioClip clip = entry.tracks[(start + i) % entry.tracks.Length];
            if (clip == null) continue;

            picked = clip;
            if (clip != entry.lastTrack) break;
        }

        entry.lastTrack = picked;
        return picked;
    }

    // Lista zawsze ma wpis na każdy rodzaj muzyki – nowe rodzaje dopisują się same
    private void Reset() => FillMusicList();
    private void OnValidate() => FillMusicList();

    private void FillMusicList()
    {
        foreach (MusicType type in System.Enum.GetValues(typeof(MusicType)))
        {
            if (!music.Exists(m => m != null && m.type == type))
                music.Add(new Music { type = type });
        }

        foreach (Music m in music)
            if (m != null) m.name = m.type.ToString();
    }
}
