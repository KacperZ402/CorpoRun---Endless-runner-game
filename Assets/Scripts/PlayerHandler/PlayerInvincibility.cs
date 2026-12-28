using System.Collections;
using UnityEngine;

// Nieśmiertelność: miganie postaci + wyłączona kolizja z przeszkodami.
// Używana po Revive, po zużyciu tarczy oraz w trakcie boosta i tuż po nim.
public class PlayerInvincibility : MonoBehaviour
{
    [SerializeField] private Renderer[] playerRenderers; // Wszystkie meshe postaci
    [SerializeField] private float blinkInterval = 0.15f; // Szybkość migania (w sekundach)
    [SerializeField] private float fastBlinkInterval = 0.1f;
    [SerializeField, Range(0f, 1f)] private float fastBlinkFrom = 0.7f; // od której części czasu szybsze miganie

    public bool IsActive { get; private set; }

    private Coroutine routine;
    private Collider body;
    private int playerLayer;
    private int obstacleLayer;

    private void Awake()
    {
        body = GetComponent<Collider>();
        playerLayer = LayerMask.NameToLayer("Player");
        obstacleLayer = LayerMask.NameToLayer("Obstacle");
    }

    public void Activate(float duration, bool blink = true)
    {
        if (routine != null) StopCoroutine(routine);
        IsActive = true;
        routine = StartCoroutine(InvincibilityRoutine(duration, blink));
    }

    private IEnumerator InvincibilityRoutine(float duration, bool blink)
    {
        SetObstacleCollision(false);
        if (!blink)
        {
            SetVisible(true);
            yield return new WaitForSeconds(duration);
            while (IsInsideObstacle()) yield return null;
            Finish();
            yield break;
        }

        float timer = 0f;
        float nextBlink = 0f;
        bool isVisible = true;
        float fastBlinkThreshold = duration * fastBlinkFrom;

        while (timer < duration || IsInsideObstacle())
        {
            if (timer >= nextBlink)
            {
                isVisible = !isVisible;
                nextBlink += timer >= fastBlinkThreshold ? fastBlinkInterval : blinkInterval;
            }

            // w pauzie i podczas odliczania czas stoi, więc ukryta postać zniknęłaby na długo – wtedy zawsze ją widać
            SetVisible(isVisible || PauseAndNavigationMenu.IsGamePaused);

            yield return null;
            timer += Time.deltaTime;
        }

        Finish();
    }

    // Nieśmiertelność trwa, dopóki gracz nie wyjdzie z przeszkody, przez którą akurat przebiega.
    // Kolizja włączona w jej środku wypchnęłaby go do tyłu, a PlayerLife uznałby to za śmiertelne uderzenie.
    private bool IsInsideObstacle()
    {
        return Physics.CheckBox(body.bounds.center, body.bounds.extents, Quaternion.identity,
            1 << obstacleLayer, QueryTriggerInteraction.Ignore);
    }

    private void Finish()
    {
        SetVisible(true);
        SetObstacleCollision(true);
        IsActive = false;
        routine = null;
    }

    private void OnDisable()
    {
        // Gdyby obiekt zniknął w trakcie (restart, wyjście do menu) – przywracamy kolizję
        if (!IsActive) return;
        if (routine != null) StopCoroutine(routine);
        Finish();
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in playerRenderers)
            if (r != null) r.enabled = visible;
    }

    private void SetObstacleCollision(bool enabled)
    {
        if (playerLayer != -1 && obstacleLayer != -1)
            Physics.IgnoreLayerCollision(playerLayer, obstacleLayer, !enabled);
    }
}