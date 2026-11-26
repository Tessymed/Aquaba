using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Lightweight waypoint loop swimmer with gentle banking and sinusoidal tail wiggle (PRD FR-05).
    /// </summary>
    public class FishWaypointSwim : MonoBehaviour
    {
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float swimSpeed = 1.1f;
        [SerializeField] private float turnSpeed = 2.5f;
        [SerializeField] private float reachThreshold = 0.45f;

        [Header("Procedural Swim Wiggle")]
        [SerializeField] private Transform bodyVisual;
        [SerializeField] private float wiggleFrequency = 5.5f;
        [SerializeField] private float wiggleAmplitudeDegrees = 7f;

        private int _currentIndex;
        private float _phaseOffset;

        private void Awake()
        {
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);
            if (bodyVisual == null && transform.childCount > 0)
            {
                bodyVisual = transform.GetChild(0);
            }
        }

        public void SetWaypoints(Transform[] newWaypoints)
        {
            waypoints = newWaypoints;
            _currentIndex = 0;
        }

        private void Update()
        {
            if (waypoints == null || waypoints.Length == 0)
            {
                return;
            }

            Transform target = waypoints[_currentIndex];
            if (target == null)
            {
                _currentIndex = (_currentIndex + 1) % waypoints.Length;
                return;
            }

            Vector3 toTarget = target.position - transform.position;
            float dist = toTarget.magnitude;
            if (dist <= reachThreshold)
            {
                _currentIndex = (_currentIndex + 1) % waypoints.Length;
                return;
            }

            Vector3 dir = toTarget / dist;
            Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, turnSpeed * Time.deltaTime);
            transform.position += transform.forward * (swimSpeed * Time.deltaTime);

            if (bodyVisual != null)
            {
                float yawWiggle = Mathf.Sin((Time.time * wiggleFrequency) + _phaseOffset) * wiggleAmplitudeDegrees;
                bodyVisual.localRotation = Quaternion.Euler(0f, yawWiggle, 0f);
            }
        }
    }
}
