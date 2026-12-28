using System.Collections;
using UnityEngine;

// Na początku biegu usuwa przeszkody i monety tuż przed graczem, żeby miał chwilę na rozbieg
public class TrackObstacleCleaner : MonoBehaviour
{
    [Header("Punkt odniesienia")]
    [Tooltip("Obiekt gracza, od którego mierzymy czyszczenie w przód")]
    [SerializeField] private Transform originTransform;

    [Header("Parametry strefy czyszczenia")]
    [SerializeField] private LayerMask obstacleLayer;
    [SerializeField] private float defaultClearDistanceZ = 100f;
    [SerializeField] private float clearWidthX = 15f;
    [SerializeField] private float clearHeightY = 6f;

    // Stały bufor w pamięci - zero alokacji dla Garbage Collectora
    private readonly Collider[] hitBuffer = new Collider[64];

    // Ściany przy drzwiach są na warstwie przeszkód i mają zostać. Tylko te bliżej gracza niż tyle jednostek też znikają:
    // gracz rusza w samych drzwiach, więc zmiana toru w pierwszej chwili biegu kończyłaby się na ścianie
    private const float OpenWallsDistance = 20f;

    public void Start()
    {
        RequestClearOnStart();
    }

    // Czyści strefę startową chwilę po wczytaniu sceny
    public void RequestClearOnStart()
    {
        StartCoroutine(ClearAfterFramesRoutine());
    }

    private IEnumerator ClearAfterFramesRoutine()
    {
        // Czekamy chwilę, aż spawner i silnik fizyczny zbudują początkowe obiekty na scenie
        yield return new WaitForFixedUpdate();
        yield return null;
        yield return null;
        yield return null;

        ClearZoneAhead(defaultClearDistanceZ);
    }

    public void ClearZoneAhead(float distanceZ)
    {
        if (originTransform == null) return;

        // Wymuszamy synchronizację fizyki
        Physics.SyncTransforms();

        Vector3 startPos = originTransform.position;

        // Środek pudełka przesunięty o połowę dystansu do przodu
        Vector3 boxCenter = new Vector3(
            startPos.x,
            startPos.y + (clearHeightY * 0.5f),
            startPos.z + (distanceZ * 0.5f)
        );

        // Wymiary od środka do krawędzi (Half Extents)
        Vector3 boxHalfExtents = new Vector3(
            clearWidthX * 0.5f,
            clearHeightY * 0.5f,
            distanceZ * 0.5f
        );

        int hitCount = Physics.OverlapBoxNonAlloc(
            boxCenter,
            boxHalfExtents,
            hitBuffer,
            Quaternion.identity,
            obstacleLayer,
            QueryTriggerInteraction.Collide
        );

        PlayerMovement player = FindAnyObjectByType<PlayerMovement>(FindObjectsInactive.Include);
        float openWallsUntilZ = player != null ? player.transform.position.z + OpenWallsDistance : startPos.z;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hit = hitBuffer[i];

            Component item = hit.GetComponentInParent<BreakableObstacle>();
            if (item == null) item = hit.GetComponentInParent<PickupItem>();

            if (item != null)
                item.gameObject.SetActive(false);
            else if (hit.bounds.min.z < openWallsUntilZ)
                hit.enabled = false;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (originTransform == null) return;

        Gizmos.color = new Color(0f, 1f, 0f, 0.35f);
        Vector3 startPos = originTransform.position;
        Vector3 center = new Vector3(startPos.x, startPos.y + (clearHeightY * 0.5f), startPos.z + (defaultClearDistanceZ * 0.5f));
        Vector3 size = new Vector3(clearWidthX, clearHeightY, defaultClearDistanceZ);

        Gizmos.DrawCube(center, size);
    }
#endif
}