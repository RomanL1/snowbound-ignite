using UnityEngine;

namespace Snowbound
{
    [RequireComponent(typeof(Collider))]
    public class FinishLine : MonoBehaviour
    {
        void Reset() => GetComponent<Collider>().isTrigger = true;

        void OnTriggerEnter(Collider other)
        {
            var rider = other.GetComponentInParent<RivalSystem>();
            if (rider != null && GameModeManager.Instance != null) GameModeManager.Instance.RiderFinished(rider);
        }
    }
}
