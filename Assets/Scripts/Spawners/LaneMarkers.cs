using System.Collections.Generic;
using UnityEngine;

// Widoczne w grze linie torów (paski na podłodze). Wrzuć na segment obok SegmentObstacleSpawner –
// bierze z niego długość segmentu, szerokość torów i startAnchor, więc linie zgadzają się z przeszkodami.
[RequireComponent(typeof(SegmentObstacleSpawner))]
public class LaneMarkers : MonoBehaviour
{
    public enum Mode { Dividers, Centers }

    [SerializeField] private Material material;

    [Tooltip("Dividers = linie między torami, Centers = linia na środku każdego toru")]
    [SerializeField] private Mode mode = Mode.Dividers;
    [Tooltip("Dodatkowo linie na zewnętrznych krawędziach torów")]
    [SerializeField] private bool drawOuterEdges = false;

    [SerializeField] private float lineWidth = 0.15f;
    [Tooltip("Długość kreski")]
    [SerializeField] private float dashLength = 2f;
    [Tooltip("Przerwa między kreskami (0 = linia ciągła)")]
    [SerializeField] private float gapLength = 1.5f;
    [Tooltip("Wysokość nad podłogą – żeby linia nie migała razem z podłogą")]
    [SerializeField] private float heightOffset = 0.02f;

    private Mesh mesh;

    private void Awake()
    {
        SegmentObstacleSpawner spawner = GetComponent<SegmentObstacleSpawner>();
        if (spawner.startAnchor == null || material == null) return;

        mesh = BuildMesh(spawner);

        // obiekt z liniami pod startAnchor – ten sam układ współrzędnych co przeszkody
        GameObject lines = new GameObject("LaneMarkers");
        lines.transform.SetParent(spawner.startAnchor, false);
        lines.AddComponent<MeshFilter>().sharedMesh = mesh;

        MeshRenderer meshRenderer = lines.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh); // mesh stworzony w kodzie trzeba sprzątać ręcznie
    }

    private Mesh BuildMesh(SegmentObstacleSpawner s)
    {
        List<float> xs = GetLineXs(s);
        List<Vector3> vertices = new List<Vector3>();
        List<int> triangles = new List<int>();

        float half = lineWidth * 0.5f;
        bool dashed = gapLength > 0f && dashLength > 0f;
        float dash = dashed ? dashLength : s.segmentLength;
        float step = dashed ? dashLength + gapLength : s.segmentLength;

        foreach (float x in xs)
        {
            for (float z = 0f; z < s.segmentLength; z += step)
            {
                float zEnd = Mathf.Min(z + dash, s.segmentLength);
                int v = vertices.Count;

                vertices.Add(new Vector3(x - half, heightOffset, z));
                vertices.Add(new Vector3(x + half, heightOffset, z));
                vertices.Add(new Vector3(x - half, heightOffset, zEnd));
                vertices.Add(new Vector3(x + half, heightOffset, zEnd));

                // dwa trójkąty widoczne z góry
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 1);
                triangles.Add(v + 1); triangles.Add(v + 2); triangles.Add(v + 3);
            }
        }

        Mesh m = new Mesh { name = "LaneMarkers" };
        m.SetVertices(vertices);
        m.SetTriangles(triangles, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // Pozycje X linii w układzie startAnchor (tory są w -laneWidth, 0, +laneWidth)
    private List<float> GetLineXs(SegmentObstacleSpawner s)
    {
        List<float> xs = new List<float>();
        bool[] enabled = s.LaneEnabled;

        bool LaneOn(int lane) => enabled == null || enabled.Length < 3 || enabled[lane + 1];

        if (mode == Mode.Centers)
        {
            for (int lane = -1; lane <= 1; lane++)
                if (LaneOn(lane)) xs.Add(lane * s.laneWidth);

            return xs;
        }

        // linie między sąsiednimi włączonymi torami
        for (int lane = -1; lane < 1; lane++)
            if (LaneOn(lane) && LaneOn(lane + 1)) xs.Add((lane + 0.5f) * s.laneWidth);

        if (drawOuterEdges)
        {
            for (int lane = -1; lane <= 1; lane++)
            {
                if (!LaneOn(lane)) continue;
                if (lane == -1 || !LaneOn(lane - 1)) xs.Add((lane - 0.5f) * s.laneWidth);
                if (lane == 1 || !LaneOn(lane + 1)) xs.Add((lane + 0.5f) * s.laneWidth);
            }
        }

        return xs;
    }
}