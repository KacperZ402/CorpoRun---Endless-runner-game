using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CorpoRun.UI
{
    [System.Serializable] public class IntEvent : UnityEvent<int> { }

    // Przełącznik z kilkoma segmentami (np. Niska / Średnia / Wysoka). Zaznaczony jest zawsze jeden.
    public class SegmentedUI : MonoBehaviour
    {
        [Tooltip("Przyciski segmentów w kolejności. Puste = wszystkie przyciski w dzieciach (w kolejności z Hierarchy).")]
        [SerializeField] private Button[] segments;
        [SerializeField] private int selectedIndex;

        [Header("Wygląd")]
        [SerializeField] private Color selectedColor = new Color(0.30f, 0.80f, 0.45f);
        [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.15f);
        [SerializeField] private Color selectedTextColor = Color.white;
        [SerializeField] private Color normalTextColor = new Color(1f, 1f, 1f, 0.7f);

        public IntEvent onValueChanged = new IntEvent();
        public int SelectedIndex => selectedIndex;
        public int Count => segments != null ? segments.Length : 0;

        private TMP_Text[] labels;
        private bool initialized;

        private void Awake()
        {
            Init();
        }

        // OptionsUI może zawołać Select, zanim ten obiekt dostanie Awake – stąd leniwa inicjalizacja
        private void Init()
        {
            if (initialized) return;
            initialized = true;

            if (segments == null || segments.Length == 0)
                segments = GetComponentsInChildren<Button>(true);

            labels = new TMP_Text[segments.Length];

            for (int i = 0; i < segments.Length; i++)
            {
                int index = i; // kopia dla lambdy
                segments[i].onClick.AddListener(() => Select(index, true));
                labels[i] = segments[i].GetComponentInChildren<TMP_Text>(true);
            }

            UpdateVisuals();
        }

        // notify = false: ustawienie bez eventu (np. przy wczytaniu opcji)
        public void Select(int index, bool notify)
        {
            Init();
            if (segments.Length == 0) return;

            index = Mathf.Clamp(index, 0, segments.Length - 1);
            bool changed = index != selectedIndex;

            selectedIndex = index;
            UpdateVisuals();

            if (notify && changed)
                onValueChanged.Invoke(selectedIndex);
        }

        private void UpdateVisuals()
        {
            for (int i = 0; i < segments.Length; i++)
            {
                bool selected = i == selectedIndex;

                if (segments[i].targetGraphic != null)
                    segments[i].targetGraphic.color = selected ? selectedColor : normalColor;

                if (labels[i] != null)
                    labels[i].color = selected ? selectedTextColor : normalTextColor;
            }
        }
    }
}