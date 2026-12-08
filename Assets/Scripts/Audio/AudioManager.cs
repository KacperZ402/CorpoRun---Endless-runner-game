using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Wszystkie efekty dźwiękowe w grze
public enum SoundType
{
    // Ruch gracza
    Slide, Jump, Land,
    // Przeszkody
    GlassBreak, DoorBust, HitMetal, HitWood, HitCardboard, HitWall,
    // UI i znajdźki
    Click, Buy, Coin, PowerUp, GameOver, Revive
}

// Odtwarza wszystkie efekty dźwiękowe z pozycji gracza – źródła dźwięku co klatkę idą za graczem.
// Wrzuć na zawsze aktywny obiekt, np. ten z GameSaver (żyje przez restarty, więc dźwięk kliknięcia
// "Restart" nie urwie się w pół). NIE na gracza – gracz jest wyłączony w menu, a wtedy nic by nie grało.
// Wywołanie z dowolnego skryptu: AudioManager.Play(SoundType.Jump);
public class AudioManager : MonoBehaviour
{
    [System.Serializable]
    public class Sound
    {
        [HideInInspector] public string name; // nazwa wpisu na liście w Inspectorze
        public SoundType type;
        [Tooltip("Kilka klipów = przy każdym odtworzeniu losowany jest jeden")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Losowa zmiana wysokości (±), żeby powtórki nie brzmiały identycznie")]
        [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
        [Tooltip("Najkrótszy odstęp między odtworzeniami (s) – np. kilka monet albo kilka colliderów w jednej klatce")]
        public float minInterval = 0.05f;

        [System.NonSerialized] public float lastPlayTime = float.NegativeInfinity;
    }

    public static AudioManager Instance { get; private set; }

    [Tooltip("Każdy typ dźwięku ma tu swój wpis – wystarczy przeciągnąć klipy. Pusty wpis = cisza.")]
    [SerializeField] private List<Sound> sounds = new List<Sound>();

    [Header("Odtwarzanie")]
    [Tooltip("Puste = sam znajdzie obiekt z PlayerMovement (też po restarcie sceny)")]
    [SerializeField] private Transform player;
    [Tooltip("Ile dźwięków może grać naraz")]
    [SerializeField] private int voices = 10;
    [Tooltip("Grupa SFX z AudioMixera. Puste = głośność brana prosto z ustawień (suwak SFX).")]
    [SerializeField] private AudioMixerGroup sfxGroup;

    [Header("UI")]
    [Tooltip("Każdy Button w scenie gra Click. Wyjątek: dodaj NoClickSound na przycisk.")]
    [SerializeField] private bool clickSoundOnAllButtons = true;

    private Sound[] byType;
    private Transform sourceHolder;
    private AudioSource[] sources;
    private int nextSource;
    private float settingsVolume = 1f;
    private readonly HashSet<Button> buttonsWithClick = new HashSet<Button>();

    public static void Play(SoundType type)
    {
        if (Instance != null)
            Instance.PlaySound(type);
    }

    private void Awake()
    {
        // drugi AudioManager (np. scena wczytana ponownie) – zostaje ten pierwszy
        if (Instance != null && Instance != this)
        {
            enabled = false;
            Destroy(this);
            return;
        }
        Instance = this;

        byType = new Sound[System.Enum.GetValues(typeof(SoundType)).Length];
        foreach (Sound s in sounds)
            if (s != null) byType[(int)s.type] = s;

        // źródła na osobnym dziecku – za graczem przesuwa się tylko ono, a nie obiekt z AudioManagerem
        sourceHolder = new GameObject("SFX (at player)").transform;
        sourceHolder.SetParent(transform, false);

        sources = new AudioSource[Mathf.Max(1, voices)];
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sourceHolder.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f; // 2D – ta sama głośność bez względu na to, gdzie jest kamera
            source.outputAudioMixerGroup = sfxGroup;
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
        SetUpScene();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetUpScene();
    }

    private void LateUpdate()
    {
        if (player != null)
            sourceHolder.position = player.position;
    }

    // Restart przeładowuje scenę: nowy gracz i nowe przyciski
    private void SetUpScene()
    {
        if (player == null)
        {
            PlayerMovement movement = FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
            if (movement != null) player = movement.transform;
        }

        if (clickSoundOnAllButtons)
            AddClickSoundToButtons();
    }

    // Z mixerem głośnością rządzi AudioSettingsApplier, bez mixera – mnożymy przez suwak SFX
    private void ReadSettings()
    {
        settingsVolume = sfxGroup != null ? 1f : GameSettings.SfxVolume;
    }

    private void PlaySound(SoundType type)
    {
        Sound s = byType[(int)type];
        if (s == null || s.clips == null || s.clips.Length == 0) return;

        // unscaledTime – w pauzie (timeScale = 0) też liczy się poprawnie
        float now = Time.unscaledTime;
        if (now - s.lastPlayTime < s.minInterval) return;

        AudioClip clip = s.clips[Random.Range(0, s.clips.Length)];
        if (clip == null) return;

        s.lastPlayTime = now;

        AudioSource source = NextSource();
        source.clip = clip;
        source.volume = s.volume * settingsVolume;
        source.pitch = 1f + Random.Range(-s.pitchVariation, s.pitchVariation);
        source.Play();
    }

    // Wolne źródło, a gdy grają wszystkie – kolejne po kolei (najdawniej uruchomione)
    private AudioSource NextSource()
    {
        for (int i = 0; i < sources.Length; i++)
        {
            int index = (nextSource + i) % sources.Length;
            if (!sources[index].isPlaying)
            {
                nextSource = (index + 1) % sources.Length;
                return sources[index];
            }
        }

        AudioSource oldest = sources[nextSource];
        nextSource = (nextSource + 1) % sources.Length;
        return oldest;
    }

    private void AddClickSoundToButtons()
    {
        buttonsWithClick.RemoveWhere(b => b == null); // przyciski z poprzedniej sceny

        foreach (Button button in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!buttonsWithClick.Add(button)) continue; // już ma dźwięk

            Button b = button;
            // NoClickSound sprawdzany przy kliknięciu – sklep dodaje go dopiero przy pierwszym otwarciu panelu
            b.onClick.AddListener(() =>
            {
                if (!b.TryGetComponent(out NoClickSound _))
                    Play(SoundType.Click);
            });
        }
    }

    // Lista zawsze ma wpis na każdy typ dźwięku – nowe typy dopisują się same
    private void Reset() => FillSoundList();
    private void OnValidate() => FillSoundList();

    private void FillSoundList()
    {
        foreach (SoundType type in System.Enum.GetValues(typeof(SoundType)))
        {
            if (!sounds.Exists(s => s != null && s.type == type))
                sounds.Add(new Sound { type = type });
        }

        foreach (Sound s in sounds)
            if (s != null) s.name = s.type.ToString();
    }
}
