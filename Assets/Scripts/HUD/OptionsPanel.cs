using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Settings = global::GameSettings; // ustawienia w PlayerPrefs

namespace CorpoRun.UI
{
    // Panel opcji: głośność, sterowanie, multi swipe, czułość swipe, grafika, prywatność reklam.
    // Niezależny od sklepu – wszystko zapisuje przez GameSettings.
    public class OptionsUI : MonoBehaviour
    {
        public Button backButton;

        [Header("Dźwięk")]
        public Slider musicSlider;
        public TMP_Text musicValue;
        public Slider sfxSlider;
        public TMP_Text sfxValue;

        [Header("Sterowanie")]
        [Tooltip("Segmenty: 0 = Swipe, 1 = Strzałki")]
        public SwitchUI controls;
        public SwitchUI multiSwipe;
        public SegmentedUI swipeSensitivity;
        [Tooltip("Czułość dla kolejnych segmentów (0 = mało czułe, 1 = bardzo czułe)")]
        public float[] swipeSensitivityLevels = { 0f, 0.5f, 1f };
        [Tooltip("Opcjonalnie: CanvasGroup na wierszach z ustawieniami swipe'ów – blednie przy strzałkach")]
        public CanvasGroup swipeOptionsGroup;

        [Header("Grafika")]
        public SegmentedUI graphics;
        [Tooltip("Który poziom z Project Settings → Quality odpowiada kolejnym segmentom")]
        public int[] graphicsQualityLevels = { 0, 1, 2 };

        [Header("Prywatność reklam")]
        [Tooltip("Przycisk, który otwiera formularz zgody Google. Na telefonie widać go tylko tam, gdzie jest wymagany, np. w UE")]
        [SerializeField] private GameObject privacyButton;

        public UnityEvent onClosed = new UnityEvent();

        void Awake()
        {
            if (backButton != null)
                backButton.onClick.AddListener(Close);

            if (musicSlider != null)
                musicSlider.onValueChanged.AddListener(value =>
                {
                    Settings.MusicVolume = ToVolume(musicSlider, value);
                    ShowPercent(musicValue, musicSlider, value);
                });

            if (sfxSlider != null)
                sfxSlider.onValueChanged.AddListener(value =>
                {
                    Settings.SfxVolume = ToVolume(sfxSlider, value);
                    ShowPercent(sfxValue, sfxSlider, value);
                });

            if (controls != null)
                controls.onValueChanged.AddListener(on =>
                {
                    Settings.Controls = on ? Settings.ControlMode.Buttons : Settings.ControlMode.Swipe;
                    UpdateSwipeOptions();
                });

            if (multiSwipe != null)
                multiSwipe.onValueChanged.AddListener(on => Settings.MultiSwipe = on);

            if (swipeSensitivity != null)
                swipeSensitivity.onValueChanged.AddListener(index =>
                    Settings.SwipeSensitivity = swipeSensitivityLevels[ClampIndex(index, swipeSensitivityLevels.Length)]);

            if (graphics != null)
                graphics.onValueChanged.AddListener(index =>
                    Settings.QualityLevel = graphicsQualityLevels[ClampIndex(index, graphicsQualityLevels.Length)]);
        }

        void OnEnable()
        {
            Load();
            RefreshPrivacyButton();
        }

        // zapis na dysk przy zamknięciu panelu
        void OnDisable() => Settings.Save();

        public void Open() => gameObject.SetActive(true);

        public void Close()
        {
            gameObject.SetActive(false);
            onClosed.Invoke();
        }

        // Przy otwarciu panel pokazuje aktualne ustawienia (false = bez ponownego zapisu)
        void Load()
        {
            LoadSlider(musicSlider, musicValue, Settings.MusicVolume);
            LoadSlider(sfxSlider, sfxValue, Settings.SfxVolume);

            if (controls != null)
                controls.Set(Settings.Controls == Settings.ControlMode.Buttons, false);

            if (multiSwipe != null)
                multiSwipe.Set(Settings.MultiSwipe, false);

            if (swipeSensitivity != null)
                swipeSensitivity.Select(NearestIndex(swipeSensitivityLevels, Settings.SwipeSensitivity), false);

            if (graphics != null)
                graphics.Select(NearestIndex(graphicsQualityLevels, Settings.QualityLevel), false);

            UpdateSwipeOptions();
        }

        // Przy strzałkach ustawienia swipe'ów nie mają znaczenia
        void UpdateSwipeOptions()
        {
            if (swipeOptionsGroup == null) return;

            bool swipe = Settings.Controls == Settings.ControlMode.Swipe;
            swipeOptionsGroup.interactable = swipe;
            swipeOptionsGroup.alpha = swipe ? 1f : 0.4f;
        }

        static void LoadSlider(Slider slider, TMP_Text valueText, float volume)
        {
            if (slider == null) return;

            slider.SetValueWithoutNotify(Mathf.Lerp(slider.minValue, slider.maxValue, volume));
            ShowPercent(valueText, slider, slider.value);
        }

        // suwak może mieć zakres 0–1 albo 0–100 – zamieniamy na głośność 0–1
        static float ToVolume(Slider slider, float value)
        {
            float range = slider.maxValue - slider.minValue;
            return range > 0f ? (value - slider.minValue) / range : 0f;
        }

        static void ShowPercent(TMP_Text text, Slider slider, float value)
        {
            if (text != null)
                text.text = Mathf.RoundToInt(ToVolume(slider, value) * 100f).ToString();
        }

        static int ClampIndex(int index, int length)
        {
            return Mathf.Clamp(index, 0, Mathf.Max(0, length - 1));
        }

        // zapisana wartość → najbliższy segment
        static int NearestIndex(float[] values, float target)
        {
            int best = 0;
            float bestDiff = float.MaxValue;

            for (int i = 0; i < values.Length; i++)
            {
                float diff = Mathf.Abs(values[i] - target);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }
            return best;
        }

        static int NearestIndex(int[] values, int target)
        {
            int best = 0;
            int bestDiff = int.MaxValue;

            for (int i = 0; i < values.Length; i++)
            {
                int diff = Mathf.Abs(values[i] - target);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = i;
                }
            }
            return best;
        }

        private void RefreshPrivacyButton()
        {
            if (privacyButton != null)
                privacyButton.SetActive(AdManager.Instance != null && AdManager.Instance.PrivacyOptionsRequired);
        }

        // Przycisk „Privacy settings”: otwiera formularz zgody Google
        public void OnPrivacyClicked()
        {
            if (AdManager.Instance != null)
                AdManager.Instance.ShowPrivacyOptions();
        }

        public void OpenPrivacyPolicy() => Application.OpenURL("https://docs.google.com/document/d/e/2PACX-1vR7eDW93S6KJGviU_ZAJ69xL9XIMPZBseGEM7Q_yiEe0KKHDGyjFzAT6dGHMLGgKg/pub");
    }
}