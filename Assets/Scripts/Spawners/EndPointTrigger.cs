using UnityEngine;

public class EndPointTrigger : MonoBehaviour
{
    [SerializeField] private bool debugLogs = true;

    private PlatformManager platformManager;

    private bool triggered = false;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered || !other.CompareTag("Player")) return;
        triggered = true; // już teraz, bo zanim kolejka wykona zadanie, mogą tu wpaść kolejne kości ragdolla
        SpawnWorkQueue.Enqueue(this, ExecuteTrigger);
    }
    public void TriggerManually()
    {
        ExecuteTrigger();
    }
    private void ExecuteTrigger()
    {
        triggered = true;
        if (platformManager == null)
            platformManager = FindObjectOfType<PlatformManager>();

        if (debugLogs)
        {
            string managerInfo = platformManager == null
                ? "null"
                : $"{platformManager.name}#{platformManager.GetEntityId()}";
            Debug.Log($"[EndPointTrigger:{name}] Triggered | parent={(transform.parent != null ? transform.parent.name : "null")} | manager={managerInfo}");
        }

        if (platformManager != null)
        {
            platformManager.OnTriggerActivated(transform.parent);
        }
        else if (debugLogs)
        {
            Debug.LogWarning($"[EndPointTrigger:{name}] Nie znaleziono PlatformManager na scenie.");
        }
    }
}