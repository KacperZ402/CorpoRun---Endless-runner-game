using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Podpina jeden kafelek sklepu pod ulepszenie power-upa.
// Gdy gracza nie stać: wszystkie warstwy przycisku blakną i napis zmienia się na "Not Enough".
public class PowerUpUpgradeItemUI : MonoBehaviour
{
    [SerializeField] private PowerUpUpgrades upgrades;
    [SerializeField] private PowerUpType type;

    [Header("UI (puste pola są pomijane)")]
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text durationText;
    [SerializeField] private TMP_Text priceText;
    [SerializeField] private Button buyButton;
    [SerializeField] private TMP_Text buttonLabel;

    [Header("Formaty tekstów")]
    [SerializeField] private string levelFormat = "Poziom {0}";
    [SerializeField] private string durationFormat = "{0:0.#} s → {1:0.#} s";
    [SerializeField] private string priceFormat = "{0}";

    [Header("Napis na przycisku")]
    [SerializeField] private string affordableLabel = "Upgrade";
    [SerializeField] private string notAffordableLabel = "Not Enough";

    [Header("Przezroczystość (0–255)")]
    [Tooltip("Dodatkowe elementy, które mają blednąć. Przycisk zakupu blednie zawsze (oprócz swojego napisu).")]
    [SerializeField] private Graphic[] extraFadeGraphics;
    [SerializeField, Range(0, 255)] private int affordableAlpha = 255;
    [SerializeField, Range(0, 255)] private int notAffordableAlpha = 20;

    // Wszystkie aktywne kafelki – zakup odświeża cały sklep, a nie tylko kliknięty kafelek
    private static readonly List<PowerUpUpgradeItemUI> activeItems = new List<PowerUpUpgradeItemUI>();

    private readonly List<Graphic> fadeGraphics = new List<Graphic>();
    private readonly List<float> baseAlphas = new List<float>(); // alfa każdej warstwy z projektu

    public static void RefreshAll()
    {
        for (int i = 0; i < activeItems.Count; i++)
            activeItems[i].Refresh();
    }

    private void Awake()
    {
        if (buyButton != null)
        {
            buyButton.onClick.AddListener(Buy);

            // zakup ma własny dźwięk (Buy) zamiast zwykłego kliknięcia
            if (!buyButton.TryGetComponent(out NoClickSound _))
                buyButton.gameObject.AddComponent<NoClickSound>();

            // wszystkie warstwy przycisku (tło, ramki, poświata) – oprócz napisu
            foreach (Graphic g in buyButton.GetComponentsInChildren<Graphic>(true))
            {
                if (buttonLabel != null && g.transform.IsChildOf(buttonLabel.transform)) continue;
                AddFadeGraphic(g);
            }
        }

        if (extraFadeGraphics != null)
        {
            foreach (Graphic g in extraFadeGraphics)
                AddFadeGraphic(g);
        }
    }

    private void AddFadeGraphic(Graphic g)
    {
        if (g == null || fadeGraphics.Contains(g)) return;

        fadeGraphics.Add(g);
        baseAlphas.Add(g.color.a);
    }

    private void OnEnable()
    {
        activeItems.Add(this);

        if (GameSaver.Instance != null)
            GameSaver.Instance.OnDataChanged += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        activeItems.Remove(this);

        if (GameSaver.Instance != null)
            GameSaver.Instance.OnDataChanged -= Refresh;
    }

    public void Refresh()
    {
        if (upgrades == null) return;

        int level = upgrades.GetLevel(type);
        bool canAfford = upgrades.CanAfford(type);

        if (levelText != null)
            levelText.text = string.Format(levelFormat, level);

        if (durationText != null)
            durationText.text = string.Format(durationFormat,
                upgrades.GetDuration(type, level),
                upgrades.GetDuration(type, level + 1));

        if (priceText != null)
            priceText.text = string.Format(priceFormat, upgrades.GetNextPrice(type));

        if (buttonLabel != null)
            buttonLabel.text = canAfford ? affordableLabel : notAffordableLabel;

        if (buyButton != null)
            buyButton.interactable = canAfford;

        SetAlpha(canAfford ? affordableAlpha : notAffordableAlpha);
    }

    private void Buy()
    {
        if (upgrades != null && upgrades.TryBuy(type))
        {
            AudioManager.Play(SoundType.Buy);
            RefreshAll(); // cały panel: ceny, napisy, alfa i przyciski na nowo
        }
    }

    private void SetAlpha(int alpha255)
    {
        float k = alpha255 / 255f;

        for (int i = 0; i < fadeGraphics.Count; i++)
        {
            Graphic g = fadeGraphics[i];
            if (g == null) continue;

            Color c = g.color; // kolor z projektu zostaje, zmienia się tylko alfa
            c.a = baseAlphas[i] * k;
            g.color = c;
        }
    }
}