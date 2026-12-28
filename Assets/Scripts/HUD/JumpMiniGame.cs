using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Minigra przed skokiem na następny budynek: wskaźnik jeździ po pasku, a gracz ma nacisnąć, gdy jest na zielonym polu.
// Trafienie daje pewny skok (PlayerMovement.StartSureJump), a po pudle gracz musi skoczyć sam. W tym czasie gra zwalnia.
// Po każdym skoku zielone pole jest mniejsze, a w nowym biegu wraca do początkowej wielkości.
// Komponent prefabu JumpMiniGame. PlayerMovement wstawia go do HUD, więc w pauzie i po śmierci pasek znika razem z HUD.
public class JumpMiniGame : MonoBehaviour
{
    private enum State { Aiming, Hit, Missed }

    [Header("Trudność")]
    [Tooltip("Ile sekund gracz ma na naciśnięcie. Potem liczy się to jak pudło.")]
    [SerializeField] private float aimSeconds = 2f;
    [Tooltip("W ile sekund wskaźnik przejeżdża z jednego końca paska na drugi. Mniej = trudniej.")]
    [SerializeField] private float passSeconds = 0.8f;
    [Tooltip("Jaką część paska zajmuje zielone pole przy pierwszym skoku w biegu. Mniej = trudniej.")]
    [SerializeField, Range(0.05f, 0.6f)] private float greenSize = 0.25f;
    [Tooltip("O ile zielone pole zmniejsza się po każdym skoku. 0.1 = o 10%, 0 = zawsze takie samo.")]
    [SerializeField, Range(0f, 0.5f)] private float greenShrink = 0.1f;
    [Tooltip("Najmniejsze zielone pole w długim biegu, żeby zawsze dało się w nie trafić")]
    [SerializeField, Range(0.02f, 0.6f)] private float minGreenSize = 0.08f;
    [Tooltip("Ile sekund po pudle zostaje do krawędzi, żeby skoczyć samemu")]
    [SerializeField] private float ownJumpSeconds = 1f;

    [Header("Napisy")]
    [SerializeField] private string aimText = "TAP ON GREEN!";
    [SerializeField] private string hitText = "PERFECT!";
    [SerializeField] private string missText = "JUMP!";
    [SerializeField] private Color hitColor = new Color(0.30f, 0.80f, 0.45f);
    [SerializeField] private Color missColor = new Color(1f, 0.42f, 0.37f);

    [Header("Elementy paska")]
    [SerializeField] private TMP_Text label;
    [SerializeField] private Graphic greenZone;
    [SerializeField] private Graphic indicator;
    [SerializeField] private CanvasGroup group;

    private const float OwnJumpDistance = 15f; // tyle jednostek przed krawędzią kończy się celowanie, reszta jest na własny skok
    private const float IgnorePressFor = 0.2f; // tuż po pokazaniu paska gracz mógł jeszcze robić swipe'a
    private const float HitShownFor = 0.6f;
    private const float FadeSeconds = 0.15f;

    private PlayerMovement player;
    private float edgeZ;
    private float currentGreenSize; // zielone pole w tym biegu, po każdym skoku mniejsze
    private State state;
    private float time;     // ile sekund trwa obecny stan
    private float position; // gdzie jest wskaźnik: 0 = lewy koniec paska, 1 = prawy
    private int pressFrame = -1;

    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();

    // Czy dotknięcia należą teraz do minigry, a nie do sterowania. Także w klatce naciśnięcia,
    // bo to samo dotknięcie mogą w niej jeszcze odczytać SwipeInput i strzałki
    public bool TakesInput => isActiveAndEnabled && (state == State.Aiming || pressFrame == Time.frameCount);

    public void Begin(PlayerMovement runner, float endOfFloorZ)
    {
        // Dalsza krawędź oznacza, że poprzedni skok się udał. Po Continue gracz wraca do tej samej krawędzi,
        // więc zielone pole zostaje takie, jakie było
        if (player == null)
            currentGreenSize = greenSize;
        else if (endOfFloorZ > edgeZ)
            currentGreenSize = Mathf.Max(currentGreenSize * (1f - greenShrink), Mathf.Min(minGreenSize, greenSize));

        player = runner;
        edgeZ = endOfFloorZ;

        // zielone pole jest za każdym razem gdzie indziej, ale nie na samym początku, bo gracz nie zdążyłby zareagować
        float greenStart = Random.Range(Mathf.Min(0.3f, 1f - currentGreenSize), 1f - currentGreenSize);
        greenZone.rectTransform.anchorMin = new Vector2(greenStart, 0f);
        greenZone.rectTransform.anchorMax = new Vector2(greenStart + currentGreenSize, 1f);

        group.alpha = 1f;
        SetState(State.Aiming, aimText, Color.white);
        indicator.color = Color.white;
        MoveIndicator(0f);
        gameObject.SetActive(true);
    }

    // Np. po wskrzeszeniu: gracz podbiegnie do krawędzi jeszcze raz i dostanie nową minigrę
    public void Cancel()
    {
        gameObject.SetActive(false);
    }

    // Pasek znika na dobre albo razem z HUD, a gra wraca do normalnego tempa. W pauzie czas zostaje zatrzymany
    private void OnDisable()
    {
        if (!PauseAndNavigationMenu.IsGamePaused)
            Time.timeScale = 1f;
    }

    private void Update()
    {
        if (PauseAndNavigationMenu.IsGamePaused) return; // odliczanie po pauzie: pasek już widać, ale stoi razem z grą

        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f); // prawdziwe sekundy, bo gra jest zwolniona
        time += delta;

        if (state == State.Aiming)
            UpdateAiming();

        // nowy napis wskakuje duży i zaraz maleje
        label.transform.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, time / 0.15f);

        Time.timeScale = Mathf.MoveTowards(Time.timeScale, WantedTimeScale(), 6f * delta);

        bool finished = state == State.Hit ? time > HitShownFor : state == State.Missed && !CanStillJump;
        if (!finished) return;

        group.alpha -= delta / FadeSeconds;
        if (group.alpha <= 0f)
            gameObject.SetActive(false);
    }

    private void UpdateAiming()
    {
        MoveIndicator(Mathf.PingPong(time / passSeconds, 1f));

        if (time > IgnorePressFor && PressedNow())
        {
            pressFrame = Time.frameCount;

            if (IsOnGreen())
            {
                SetState(State.Hit, hitText, hitColor);
                player.StartSureJump();
                return;
            }

            Miss();
        }
        else if (time >= aimSeconds)
        {
            Miss();
        }
    }

    private void Miss()
    {
        SetState(State.Missed, missText, missColor);
        indicator.color = missColor;
    }

    private void SetState(State newState, string text, Color color)
    {
        state = newState;
        time = 0f;
        label.text = text;
        label.color = color;
    }

    private void MoveIndicator(float newPosition)
    {
        position = newPosition;
        RectTransform rect = indicator.rectTransform;
        rect.anchorMin = new Vector2(position, rect.anchorMin.y);
        rect.anchorMax = new Vector2(position, rect.anchorMax.y);
    }

    // Wystarczy, że wskaźnik dotyka zielonego brzegiem – gracz ocenia to na oko
    private bool IsOnGreen()
    {
        float halfWidth = indicator.rectTransform.rect.width * 0.5f / ((RectTransform)indicator.transform.parent).rect.width;
        return position >= greenZone.rectTransform.anchorMin.x - halfWidth
            && position <= greenZone.rectTransform.anchorMax.x + halfWidth;
    }

    private bool CanStillJump => player.jumpAvailable && player.transform.position.z < edgeZ;

    // Gra zwalnia tyle, ile trzeba, żeby gracz przy każdej prędkości miał tyle samo sekund na celowanie i na własny skok
    private float WantedTimeScale()
    {
        if (state == State.Aiming) return ScaleToReach(edgeZ - OwnJumpDistance, aimSeconds - time);
        if (state == State.Missed && CanStillJump) return ScaleToReach(edgeZ, ownJumpSeconds - time);
        return 1f;
    }

    private float ScaleToReach(float z, float seconds)
    {
        float distance = z - player.transform.position.z;
        return Mathf.Clamp(distance / (player.moveSpeedZ * Mathf.Max(seconds, 0.05f)), 0.05f, 1f);
    }

    // Dotknięcie w dowolnym miejscu, także na strzałce sterowania. Przyciski (pauza) się nie liczą
    private bool PressedNow()
    {
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.phase == TouchPhase.Began && !IsOverButton(touch.position)) return true;
        }
        if (Input.touchCount > 0) return false;

        // w edytorze i na PC: mysz albo klawisz skoku
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return true;
        return Input.GetMouseButtonDown(0) && !IsOverButton(Input.mousePosition);
    }

    private bool IsOverButton(Vector2 screenPosition)
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;

        uiHits.Clear();
        events.RaycastAll(new PointerEventData(events) { position = screenPosition }, uiHits);
        return uiHits.Count > 0 && uiHits[0].gameObject.GetComponentInParent<Button>() != null;
    }
}
