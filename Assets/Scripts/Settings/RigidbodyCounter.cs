using System.Collections.Generic;
using UnityEngine;

public class RigidbodyCounter : MonoBehaviour
{
    private class Stats { public int total, dynamic, awake; }

    [ContextMenu("Policz Rigidbody")]
    private void CountBodies()
    {
        var bodies = FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
        var perName = new Dictionary<string, Stats>();
        int dynamic = 0, awake = 0;

        foreach (var rb in bodies)
        {
            string key = rb.name.Replace("(Clone)", "").Trim();
            if (!perName.TryGetValue(key, out var s))
                perName[key] = s = new Stats();

            s.total++;
            if (!rb.isKinematic)
            {
                s.dynamic++;
                dynamic++;
                if (!rb.IsSleeping()) { s.awake++; awake++; }
            }
        }

        Debug.Log($"[Rigidbody] razem: {bodies.Length} | ruchome: {dynamic} | obudzone: {awake}");
        foreach (var kv in perName)
            Debug.Log($"[Rigidbody] {kv.Key}: {kv.Value.total} szt. (ruchome: {kv.Value.dynamic}, obudzone: {kv.Value.awake})");
    }
    [ContextMenu("Policz Animatory")]
    private void CountAnimators()
    {
        var animators = FindObjectsByType<Animator>(FindObjectsSortMode.None);
        var perName = new Dictionary<string, int>();

        foreach (var a in animators)
        {
            string key = $"{a.name.Replace("(Clone)", "").Trim()} [{a.cullingMode}]";
            perName.TryGetValue(key, out int n);
            perName[key] = n + 1;
        }

        Debug.Log($"[Animator] razem: {animators.Length}");
        foreach (var kv in perName)
            Debug.Log($"[Animator] {kv.Key}: {kv.Value} szt.");
    }
}