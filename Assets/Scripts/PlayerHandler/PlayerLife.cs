using UnityEngine;

// Śmierć (wykrywanie po spadku prędkości + ragdoll) i wskrzeszanie gracza.
// Komponent gracza, na tym samym obiekcie co PlayerMovement.
[DefaultExecutionOrder(-10)] // wykrywanie śmierci przed ruchem w każdym kroku fizyki
[RequireComponent(typeof(PlayerMovement), typeof(PlayerInvincibility))]
public class PlayerLife : MonoBehaviour
{
    [Header("Detekcja Śmierci przez Uderzenie")]
    [SerializeField] private float minExpectedSpeedRatio = 0.01f; // Poniżej tej części normalnej prędkości gracz ginie (0.01 = 1%)

    [Header("System Śmierci")]
    [SerializeField] private Collider mainCollider;
    [SerializeField] private Rigidbody mainRb;
    [SerializeField] private GameObject ragdollRoot; // Główna kość ragdolla
    [SerializeField] private PauseAndNavigationMenu navigationMenu;

    [Header("Wskrzeszenie (Revive)")]
    [SerializeField] private float reviveHeightOffset = 5f;
    [SerializeField] private float invincibilityDuration = 2f;

    public bool IsDead { get; private set; }
    public event System.Action OnDied;
    public event System.Action OnRevived;

    private PlayerMovement movement;
    private PlayerInvincibility invincibility;
    private Animator animator;
    private Rigidbody[] ragdollBones;
    private float lastZPosition;
    private int obstacleLayer;

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        invincibility = GetComponent<PlayerInvincibility>();
        animator = GetComponentInChildren<Animator>();
        obstacleLayer = LayerMask.NameToLayer("Obstacle");

        if (mainRb == null) mainRb = GetComponent<Rigidbody>();
        if (mainCollider == null) mainCollider = GetComponent<Collider>();
        if (ragdollRoot != null) ragdollBones = ragdollRoot.GetComponentsInChildren<Rigidbody>(true);
    }

    // Czy w ostatnim kroku fizyki coś zatrzymało gracza. Od tego się ginie, chyba że zadziała tarcza (ShieldPowerUp)
    public bool IsStopped
    {
        get
        {
            float actualSpeedZ = (mainRb.position.z - lastZPosition) / Time.fixedDeltaTime;
            //Debug.Log("Speed: " + actualSpeedZ + "Treshold: " + (movement.moveSpeedZ * minExpectedSpeedRatio));
            return actualSpeedZ < movement.moveSpeedZ * minExpectedSpeedRatio && lastZPosition != 0f;
        }
    }

    private void FixedUpdate()
    {
        if (IsDead) return;

        if (!invincibility.IsActive && IsStopped)
        {
            Die();
            return;
        }
        lastZPosition = mainRb.position.z;
    }

    // Dźwięk uderzenia: materiał z BreakableObstacle, reszta warstwy Obstacle (np. OBstacleWall przy drzwiach) to ściana
    private void OnCollisionEnter(Collision collision)
    {
        if (IsDead || collision.collider.gameObject.layer != obstacleLayer) return;

        // wskoczenie na przeszkodę (kontakt od dołu) to nie uderzenie – tu gra dźwięk lądowania
        if (collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.5f) return;

        BreakableObstacle obstacle = collision.collider.GetComponentInParent<BreakableObstacle>();
        AudioManager.Play(obstacle != null ? obstacle.HitSound : SoundType.HitWall);
    }

    public void Die()
    {
        if (IsDead || invincibility.IsActive) return;
        IsDead = true;
        AudioManager.Play(SoundType.GameOver);

        // Wyłączenie skryptu ruchu = koniec inputu i FixedUpdate ruchu
        movement.enabled = false;

        Vector3 ragdollMomentum = new Vector3(0f, mainRb.linearVelocity.y, movement.moveSpeedZ * 0.5f);

        if (animator != null) animator.enabled = false;
        if (mainCollider != null) mainCollider.enabled = false;
        mainRb.isKinematic = true;

        if (ragdollRoot != null)
        {
            ragdollRoot.SetActive(true);
            foreach (Rigidbody bone in ragdollBones)
                bone.linearVelocity = ragdollMomentum;
        }

        if (GameHUD.Instance != null)
            GameHUD.Instance.SaveRun();

        if (navigationMenu != null)
            navigationMenu.TriggerGameOver();

        OnDied?.Invoke();
    }

    public void Revive()
    {
        if (!IsDead) return;

        Vector3 revivePosition = movement.RespawnPoint;
        revivePosition.y += reviveHeightOffset;
        ClearObstacles(revivePosition);

        // Twarda teleportacja fizyki. Bez interpolacji, bo podczas odliczania czas stoi
        // i postać zatrzymałaby się w połowie drogi między miejscem śmierci a punktem odrodzenia
        RigidbodyInterpolation interpolation = mainRb.interpolation;
        mainRb.interpolation = RigidbodyInterpolation.None;
        mainRb.isKinematic = true;
        transform.position = revivePosition;
        mainRb.position = revivePosition;
        mainRb.linearVelocity = Vector3.zero;
        mainRb.interpolation = interpolation;

        // Sprzątanie ragdolla i pobudka fizyki
        if (ragdollRoot != null) ragdollRoot.SetActive(false);
        mainRb.isKinematic = false;
        mainRb.detectCollisions = true;
        if (mainCollider != null) mainCollider.enabled = true;
        if (animator != null) animator.enabled = true;

        IsDead = false;

        // Reset stanu ruchu i powrót sterowania
        movement.ResetForRevive();
        movement.enabled = true;

        // Zabezpieczenie przed natychmiastowym "death-loopem"
        lastZPosition = revivePosition.z;
        invincibility.Activate(invincibilityDuration);

        AudioManager.Play(SoundType.Revive);
        OnRevived?.Invoke();
    }

    // Chowa przeszkody w środkowym torze tam, gdzie staje postać, żeby podczas odliczania nie tkwiła w kartonie.
    // Bieg się od tego nie zmienia: po wskrzeszeniu gracz jest nieśmiertelny i i tak by przez nie przebiegł.
    private void ClearObstacles(Vector3 position)
    {
        Vector3 center = position + new Vector3(0f, 8f, 4f);
        Vector3 halfSize = new Vector3(4f, 14f, 9f); // 5 jednostek za postacią i 13 przed nią
        foreach (Collider col in Physics.OverlapBox(center, halfSize, Quaternion.identity, 1 << obstacleLayer))
        {
            BreakableObstacle obstacle = col.GetComponentInParent<BreakableObstacle>();
            if (obstacle != null) obstacle.Break();
        }
    }
}