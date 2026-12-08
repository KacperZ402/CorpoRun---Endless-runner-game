using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CorpoRun.UI
{
    [System.Serializable] public class BoolEvent : UnityEvent<bool> { }

    // Przełącznik włącz/wyłącz: tło zmienia kolor, gałka przesuwa się na bok.
    public class SwitchUI : Selectable, IPointerClickHandler, ISubmitHandler
    {
        [SerializeField] private bool isOn;

        [Header("Wygląd")]
        [SerializeField] private Image background;
        [SerializeField] private RectTransform knob;
        [SerializeField] private Color onColor = new Color(0.30f, 0.80f, 0.45f);
        [SerializeField] private Color offColor = new Color(0.45f, 0.45f, 0.45f);
        [Tooltip("O ile pikseli gałka przesuwa się od środka w lewo/prawo")]
        [SerializeField] private float knobOffset = 30f;
        [SerializeField] private float animationSpeed = 8f;

        public BoolEvent onValueChanged = new BoolEvent();
        public bool IsOn => isOn;

        private float t; // 0 = wyłączony, 1 = włączony

        protected override void Awake()
        {
            base.Awake();
            Snap();
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
            AudioManager.Play(SoundType.Click);
            Set(!isOn, true);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (!IsInteractable()) return;
            AudioManager.Play(SoundType.Click);
            Set(!isOn, true);
        }

        // notify = false: ustawienie bez eventu (np. przy wczytaniu opcji) – gałka od razu na miejscu
        public void Set(bool value, bool notify)
        {
            isOn = value;

            if (notify) onValueChanged.Invoke(isOn);
            else Snap();
        }

        private void Update()
        {
            float target = isOn ? 1f : 0f;
            if (Mathf.Approximately(t, target)) return; // nic się nie animuje – zero roboty

            // unscaled, żeby działało też w menu pauzy
            t = Mathf.MoveTowards(t, target, animationSpeed * Time.unscaledDeltaTime);
            ApplyVisuals();
        }

        private void Snap()
        {
            t = isOn ? 1f : 0f;
            ApplyVisuals();
        }

        private void ApplyVisuals()
        {
            if (knob != null)
            {
                Vector2 pos = knob.anchoredPosition;
                pos.x = Mathf.Lerp(10, knobOffset, t);
                knob.anchoredPosition = pos;
            }

            if (background != null)
                background.color = Color.Lerp(offColor, onColor, t);
        }
    }
}