using UnityEngine;

[RequireComponent(typeof(Camera))]
public class LayerCullDistances : MonoBehaviour
{
    [System.Serializable]
    private struct LayerDistance
    {
        public string layerName;
        public float distance;
    }

    [SerializeField]
    private LayerDistance[] layers =
    {
        new LayerDistance { layerName = "SmallProps", distance = 40f }
    };

    private void Start() => Apply();

    // Pozwala stroić odległość w Inspectorze w trakcie Play Mode
    private void OnValidate()
    {
        if (Application.isPlaying) Apply();
    }

    private void Apply()
    {
        var distances = new float[32]; // 0 = bez zmian (rysuje do far clip plane kamery)

        foreach (var entry in layers)
        {
            int layer = LayerMask.NameToLayer(entry.layerName);
            if (layer < 0)
            {
                Debug.LogWarning($"[LayerCullDistances] Nie ma warstwy \"{entry.layerName}\"", this);
                continue;
            }
            distances[layer] = entry.distance;
        }

        GetComponent<Camera>().layerCullDistances = distances;
    }
}