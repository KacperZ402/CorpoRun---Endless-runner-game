using Unity.VisualScripting;
using UnityEngine;

public class GlassBreaking : MonoBehaviour
{
    [Header("Prefab")]
    public GameObject replacementPrefab;   // Prefab odłamków szkła

    private bool hasBroken = false;

    private void OnTriggerEnter(Collider collision)
    {
        if (hasBroken) return;

        if (collision.CompareTag("Player"))
        {
            hasBroken = true;

            // Dźwięk gra przy graczu (AudioManager), a nie w miejscu szyby
            AudioManager.Play(SoundType.GlassBreak);

            // Podmień szybę na odłamki, przypisując do tego samego rodzica
            if (replacementPrefab != null)
            {
                GameObject shards = Instantiate(
                    replacementPrefab,
                    transform.position,
                    transform.rotation,
                    transform.parent // <- tutaj przypisujemy do rodzica
                );
            }
            GameObject.Destroy(gameObject); // Usuń oryginalną szybę
        }
    }
}
