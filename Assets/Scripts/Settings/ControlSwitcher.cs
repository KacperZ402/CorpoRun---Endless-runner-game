using UnityEngine;

// Przełącza sterowanie: swipe'y albo strzałki na ekranie – zależnie od opcji.
// Wrzuć na obiekt, który jest zawsze aktywny (np. Canvas HUD-u), NIE na obiekt ze strzałkami.
public class ControlsSwitcher : MonoBehaviour
{
    [SerializeField] private GameObject arrowsRoot;
    [SerializeField] private SwipeInput swipeInput;

    private void OnEnable()
    {
        GameSettings.OnChanged += Apply;
        Apply();
    }

    private void OnDisable()
    {
        GameSettings.OnChanged -= Apply;
    }

    private void Apply()
    {
        bool arrows = GameSettings.Controls == GameSettings.ControlMode.Buttons;

        if (arrowsRoot != null) arrowsRoot.SetActive(arrows);
        if (swipeInput != null) swipeInput.enabled = !arrows;
    }
}