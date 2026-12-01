using UnityEngine;

// Ustawienia gracza (dźwięk, sterowanie, grafika). Trzymane w PlayerPrefs, osobno od zapisu gry.
public static class GameSettings
{
    public enum ControlMode { Swipe = 0, Buttons = 1 }

    private const string MusicKey = "settings.musicVolume";
    private const string SfxKey = "settings.sfxVolume";
    private const string MultiSwipeKey = "settings.multiSwipe";
    private const string SensitivityKey = "settings.swipeSensitivity";
    private const string ControlsKey = "settings.controls";
    private const string QualityKey = "settings.quality";

    // Wywoływane po każdej zmianie ustawienia
    public static event System.Action OnChanged;

    public static float MusicVolume
    {
        get => PlayerPrefs.GetFloat(MusicKey, 1f);
        set { PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
    }

    public static float SfxVolume
    {
        get => PlayerPrefs.GetFloat(SfxKey, 1f);
        set { PlayerPrefs.SetFloat(SfxKey, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
    }

    public static bool MultiSwipe
    {
        get => PlayerPrefs.GetInt(MultiSwipeKey, 0) == 1;
        set { PlayerPrefs.SetInt(MultiSwipeKey, value ? 1 : 0); OnChanged?.Invoke(); }
    }

    // 0 = mało czułe (długi swipe), 1 = bardzo czułe (krótki swipe)
    public static float SwipeSensitivity
    {
        get => PlayerPrefs.GetFloat(SensitivityKey, 0.5f);
        set { PlayerPrefs.SetFloat(SensitivityKey, Mathf.Clamp01(value)); OnChanged?.Invoke(); }
    }

    public static ControlMode Controls
    {
        get => (ControlMode)PlayerPrefs.GetInt(ControlsKey, (int)ControlMode.Swipe);
        set { PlayerPrefs.SetInt(ControlsKey, (int)value); OnChanged?.Invoke(); }
    }

    // Indeks poziomu jakości z Project Settings → Quality
    public static int QualityLevel
    {
        get => PlayerPrefs.GetInt(QualityKey, QualitySettings.GetQualityLevel());
        set
        {
            int level = Mathf.Clamp(value, 0, QualitySettings.names.Length - 1);
            PlayerPrefs.SetInt(QualityKey, level);
            QualitySettings.SetQualityLevel(level, true);
            OnChanged?.Invoke();
        }
    }

    // Zapis na dysk – wołany przy zamknięciu panelu opcji
    public static void Save()
    {
        PlayerPrefs.Save();
    }

    // Zapisana jakość grafiki ustawia się sama przy starcie gry, zanim załaduje się pierwsza scena
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ApplyOnStartup()
    {
        if (!PlayerPrefs.HasKey(QualityKey)) return;

        int level = Mathf.Clamp(PlayerPrefs.GetInt(QualityKey), 0, QualitySettings.names.Length - 1);
        QualitySettings.SetQualityLevel(level, true);
    }
}