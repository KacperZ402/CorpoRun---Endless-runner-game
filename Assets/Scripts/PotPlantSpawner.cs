using System.Collections.Generic;
using UnityEngine;

// Stawia w doniczce losowy kwiatek
public class PotPlantSpawner : PropSpawnerBase
{
    [Header("Lista mo¿liwych kwiatków do zrespienia")]
    public List<GameObject> flowerPrefabs;

    protected override void BuildPlan(List<SpawnRequest> plan)
    {
        if (flowerPrefabs == null || flowerPrefabs.Count == 0)
        {
            Debug.LogWarning("Brak prefabów w flowerPrefabs!");
            return;
        }

        GameObject prefab = flowerPrefabs[Random.Range(0, flowerPrefabs.Count)];
        plan.Add(new SpawnRequest(prefab, transform.position, Quaternion.identity));
    }
}