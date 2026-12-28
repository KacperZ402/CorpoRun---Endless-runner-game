using UnityEngine;

// Tarcza: dopóki power-up jest aktywny, pierwsze uderzenie w przeszkodę ją zbija zamiast zabić gracza.
// Komponent gracza (na obiekcie z Rigidbody, bo reaguje na kolizje).
public class ShieldPowerUp : MonoBehaviour
{
    [Tooltip("Krótka nieśmiertelność po zbiciu przeszkody – żeby wyhamowanie nie zostało uznane za śmierć")]
    [SerializeField] private float graceTime = 0.5f;

    private PowerUpManager powerUps;
    private PlayerInvincibility invincibility;
    private PlayerLife life;
    private int obstacleLayer;

    private void Awake()
    {
        powerUps = GetComponent<PowerUpManager>();
        invincibility = GetComponent<PlayerInvincibility>();
        life = GetComponent<PlayerLife>();
        obstacleLayer = LayerMask.NameToLayer("Obstacle");
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!CanBreak(collision)) return;

        // wskoczenie na przeszkodę (kontakt od dołu) nic graczowi nie robi, więc nie zużywa tarczy – chyba że go zatrzymało
        bool landed = collision.contactCount > 0 && collision.GetContact(0).normal.y > 0.5f;
        if (!landed || life.IsStopped)
            Break(collision);
    }

    // Gracz stoi już na przeszkodzie i wpadł na jej wyższą część. To dalej ten sam collider, więc nie ma nowego OnCollisionEnter
    private void OnCollisionStay(Collision collision)
    {
        if (CanBreak(collision) && life.IsStopped)
            Break(collision);
    }

    private bool CanBreak(Collision collision)
    {
        return powerUps != null && powerUps.IsActive(PowerUpType.Shield)
            && collision.collider.gameObject.layer == obstacleLayer;
    }

    private void Break(Collision collision)
    {
        // tarcza działa tylko raz
        powerUps.Deactivate(PowerUpType.Shield);

        BreakableObstacle obstacle = collision.collider.GetComponentInParent<BreakableObstacle>();
        if (obstacle != null)
            obstacle.Break();

        // chwila nieśmiertelności: PlayerLife nie uzna wyhamowania za śmierć,
        // a gracz przejdzie przez przeszkodę, nawet jeśli nie da się jej zbić
        if (invincibility != null)
            invincibility.Activate(graceTime);
    }
}