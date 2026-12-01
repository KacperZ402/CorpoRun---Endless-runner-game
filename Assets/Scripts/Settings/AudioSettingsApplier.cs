using UnityEngine;
using UnityEngine.Audio;

// Ustawia głośność muzyki i efektów w AudioMixerze.
// Wrzuć na obiekt, który żyje przez całą grę (np. obiekt z GameSaver).
public class AudioSettingsApplier : MonoBehaviour
{
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string musicParam = "MusicVolume";
    [SerializeField] private string sfxParam = "SfxVolume";

    private void OnEnable()
    {
        GameSettings.OnChanged += Apply;
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= Apply;
    }

    // SetFloat na mixerze nie działa w Awake – pierwsze ustawienie dopiero w Start
    private void Start()
    {
        Apply();
    }

    private void Apply()
    {
        if (mixer == null) return;

        mixer.SetFloat(musicParam, ToDecibels(GameSettings.MusicVolume));
        mixer.SetFloat(sfxParam, ToDecibels(GameSettings.SfxVolume));
    }

    // suwak 0–1 → decybele (0 = cisza, 1 = pełna głośność)
    private static float ToDecibels(float volume)
    {
        return Mathf.Log10(Mathf.Clamp(volume, 0.0001f, 1f)) * 20f;
    }
}