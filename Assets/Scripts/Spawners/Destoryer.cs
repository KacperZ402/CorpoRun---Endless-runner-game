using System.Collections;
using UnityEngine;

// Trigger za platform¹. Gdy gracz go minie, przeszkody, monety i propy platformy wracaj¹ do poola, a ona sama znika.
public class SegmentReturnTrigger : MonoBehaviour
{
    [Header("Gracz")]
    public string playerTag = "Player";

    [Header("Layery, które maj¹ zostaæ w scenie")]
    public string keepLayerName = "Keep";

    [Tooltip("Ile obiektów wraca do poola na klatkê – mniej = p³ynniej")]
    [SerializeField] private int returnsPerFrame = 10;

    private int keepLayer;
    private bool triggered;

    private void Awake()
    {
        keepLayer = LayerMask.NameToLayer(keepLayerName);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag(playerTag)) return;

        // Segment = rodzic triggera
        if (transform.parent == null) return;

        triggered = true;
        StartCoroutine(ReturnSegment(transform.parent));
    }

    private IEnumerator ReturnSegment(Transform segment)
    {
        // Od koñca listy, bo rodzic jest na niej przed dzieæmi: najpierw wraca monitor z biurka, potem puste biurko
        PoolableObject[] items = segment.GetComponentsInChildren<PoolableObject>(true);
        int returned = 0;

        for (int i = items.Length - 1; i >= 0; i--)
        {
            PoolableObject item = items[i];

            // bez prefaba = sta³a czêœæ wiêkszego propa (np. mysz przy monitorze), wraca razem z nim
            if (item == null || item.prefab == null || item.gameObject.layer == keepLayer) continue;

            // moneta mog³a w miêdzyczasie wróciæ do poola sama i stoi ju¿ na innej platformie
            if (!item.transform.IsChildOf(segment)) continue;

            item.ReturnToPool();

            if (++returned % Mathf.Max(1, returnsPerFrame) == 0)
                yield return null;
        }

        Destroy(segment.gameObject);
    }
}
