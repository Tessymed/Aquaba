using Aquaba.Core;
using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Spatial trigger volume marking Healthy, Transition, Degraded, or Evidence zones along the route.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ZoneTriggerVolume : MonoBehaviour
    {
        [SerializeField] private ExperienceStage zoneStage = ExperienceStage.Healthy;
        [SerializeField] private AquabaExperienceManager experienceManager;

        private void Reset()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (experienceManager == null)
            {
                return;
            }

            if (other.CompareTag("MainCamera") || other.CompareTag("Player"))
            {
                experienceManager.NotifyZoneEntered(zoneStage);
            }
        }
    }
}
