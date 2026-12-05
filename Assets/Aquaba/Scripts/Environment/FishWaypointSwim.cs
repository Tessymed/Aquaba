using System.Collections.Generic;
using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Lightweight waypoint loop swimmer with gentle banking, sinusoidal swim wiggle,
    /// and guardrail corridor clamping so fish stay inside the river rock boundaries (PRD FR-05).
    /// </summary>
    public class FishWaypointSwim : MonoBehaviour
    {
        [SerializeField] private Transform[] waypoints;
        [SerializeField] private float swimSpeed = 1.1f;
        [SerializeField] private float turnSpeed = 2.8f;
        [SerializeField] private float reachThreshold = 0.55f;

        [Header("Procedural Swim Wiggle & Visual")]
        [SerializeField] private Transform bodyVisual;
        [SerializeField] private Vector3 visualRotationOffsetEuler = Vector3.zero;
        [SerializeField] private float wiggleFrequency = 6.0f;
        [SerializeField] private float wiggleAmplitudeDegrees = 4f;
        [SerializeField] private bool swayAllDirectChildrenWhenNoBodyVisual = true;
        [SerializeField] private Animator swimAnimator;
        [SerializeField] private float swimAnimSpeedMultiplier = 1f;

        [Header("Side-Rock Guardrail Bounds")]
        [SerializeField] private bool enforceCorridorBounds = true;
        [SerializeField] private float corridorMinX = -4.2f;
        [SerializeField] private float corridorMaxX = 4.2f;
        [SerializeField] private float corridorMinY = 0.9f;
        [SerializeField] private float corridorMaxY = 3.1f;
        [SerializeField] private float corridorMinZ = 2.0f;
        [SerializeField] private float corridorMaxZ = 66.0f;
        [SerializeField] private LayerMask obstacleMask = ~(1 << 2);
        [SerializeField] private float obstacleLookAhead = 0.85f;

        private int _currentIndex;
        private float _phaseOffset;

        private void Awake()
        {
            _phaseOffset = Random.Range(0f, Mathf.PI * 2f);

            if (bodyVisual == null && transform.childCount == 1)
            {
                bodyVisual = transform.GetChild(0);
            }

            if (swimAnimator == null)
            {
                swimAnimator = GetComponentInChildren<Animator>();
            }

            if (waypoints == null || waypoints.Length == 0)
            {
                AutoDiscoverSiblingWaypoints();
            }
        }

        private void Start()
        {
            if (swimAnimator != null && swimAnimator.runtimeAnimatorController != null)
            {
                swimAnimator.speed = Mathf.Clamp(swimSpeed * swimAnimSpeedMultiplier, 0.7f, 1.8f);
                swimAnimator.Play(0, 0, Random.value);
            }
        }

        public void SetWaypoints(Transform[] newWaypoints)
        {
            waypoints = newWaypoints;
            _currentIndex = 0;
        }

        public void SetCorridorBounds(float minX, float maxX, float minY, float maxY, float minZ, float maxZ)
        {
            enforceCorridorBounds = true;
            corridorMinX = minX;
            corridorMaxX = maxX;
            corridorMinY = minY;
            corridorMaxY = maxY;
            corridorMinZ = minZ;
            corridorMaxZ = maxZ;
        }

        private void AutoDiscoverSiblingWaypoints()
        {
            if (transform.parent == null) return;

            var found = new List<Transform>();
            for (int i = 0; i < transform.parent.childCount; i++)
            {
                Transform sibling = transform.parent.GetChild(i);
                if (sibling == transform) continue;
                if (sibling.name.StartsWith("WP_"))
                {
                    found.Add(sibling);
                }
            }

            if (found.Count > 0)
            {
                waypoints = found.ToArray();
            }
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

            Vector3 targetPos = target.position;
            if (enforceCorridorBounds)
            {
                targetPos.x = Mathf.Clamp(targetPos.x, corridorMinX, corridorMaxX);
                targetPos.y = Mathf.Clamp(targetPos.y, corridorMinY, corridorMaxY);
                targetPos.z = Mathf.Clamp(targetPos.z, corridorMinZ, corridorMaxZ);
            }

            Vector3 toTarget = targetPos - transform.position;
            float dist = toTarget.magnitude;
            if (dist <= reachThreshold)
            {
                _currentIndex = (_currentIndex + 1) % waypoints.Length;
                return;
            }

            Vector3 dir = toTarget / dist;

            // Avoid swimming into side rocks, boat, or seabed.
            if (Physics.SphereCast(transform.position, 0.18f, dir, out RaycastHit hit, obstacleLookAhead, obstacleMask, QueryTriggerInteraction.Ignore))
            {
                Vector3 reflectDir = Vector3.Reflect(dir, hit.normal);
                reflectDir.y = Mathf.Clamp(reflectDir.y, -0.25f, 0.35f);
                if (reflectDir.sqrMagnitude > 0.001f)
                {
                    dir = reflectDir.normalized;
                }
            }

            Quaternion desiredRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, desiredRot, turnSpeed * Time.deltaTime);

            Vector3 nextPos = transform.position + transform.forward * (swimSpeed * Time.deltaTime);
            if (enforceCorridorBounds)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, corridorMinX, corridorMaxX);
                nextPos.y = Mathf.Clamp(nextPos.y, corridorMinY, corridorMaxY);
                nextPos.z = Mathf.Clamp(nextPos.z, corridorMinZ, corridorMaxZ);
            }
            transform.position = nextPos;

            float activeAmp = (swimAnimator != null && swimAnimator.runtimeAnimatorController != null)
                ? Mathf.Min(wiggleAmplitudeDegrees, 2.5f)
                : wiggleAmplitudeDegrees;
            float yawWiggle = Mathf.Sin((Time.time * wiggleFrequency) + _phaseOffset) * activeAmp;
            Quaternion wiggleRot = Quaternion.Euler(0f, yawWiggle, 0f) * Quaternion.Euler(visualRotationOffsetEuler);

            if (bodyVisual != null)
            {
                bodyVisual.localRotation = wiggleRot;
            }
            else if (swayAllDirectChildrenWhenNoBodyVisual && transform.childCount > 0)
            {
                for (int i = 0; i < transform.childCount; i++)
                {
                    transform.GetChild(i).localRotation = wiggleRot;
                }
            }
        }
    }
}
