using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;

namespace Aquaba.UI
{
    /// <summary>
    /// Shows XR controller pointer rays ONLY when interacting with UI cards:
    /// - Arrival ("Start Swim") panel open
    /// - Pause menu open
    /// - Evidence UI card visible AND controller aimed toward it (hidden immediately during free swimming or when pointing away)
    /// </summary>
    public class AquabaRayVisibilityController : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private AquabaHUDController hudController;
        [SerializeField] private EvidenceStationController evidenceStation;

        [Header("Controller Ray Targets")]
        [SerializeField] private Transform leftControllerTransform;
        [SerializeField] private Transform rightControllerTransform;

        [Header("Aiming Hysteresis Toward Evidence Card")]
        [SerializeField] private float maxInteractDistance = 11.5f;
        [Range(0f, 1f)]
        [SerializeField] private float pointOnDotThreshold = 0.48f;
        [Range(0f, 1f)]
        [SerializeField] private float pointOffDotThreshold = 0.30f;

        private struct ControllerRayRig
        {
            public Transform controller;
            public XRRayInteractor rayInteractor;
            public XRInteractorLineVisual lineVisual;
            public LineRenderer lineRenderer;
            public bool isCurrentlyShown;
        }

        private ControllerRayRig _leftRig;
        private ControllerRayRig _rightRig;
        private bool _initialized;

        private void Awake()
        {
            AutoResolveReferences();
            ApplyRayState(ref _leftRig, true, force: true);
            ApplyRayState(ref _rightRig, true, force: true);
        }

        private void AutoResolveReferences()
        {
            if (hudController == null) hudController = FindFirstObjectByType<AquabaHUDController>();
            if (evidenceStation == null) evidenceStation = FindFirstObjectByType<EvidenceStationController>();

            if (leftControllerTransform == null)
            {
                GameObject lc = GameObject.Find("Left Controller");
                if (lc != null) leftControllerTransform = lc.transform;
            }
            if (rightControllerTransform == null)
            {
                GameObject rc = GameObject.Find("Right Controller");
                if (rc != null) rightControllerTransform = rc.transform;
            }

            _leftRig = BuildRig(leftControllerTransform);
            _rightRig = BuildRig(rightControllerTransform);
            _initialized = true;
        }

        private static ControllerRayRig BuildRig(Transform controller)
        {
            if (controller == null) return default;
            return new ControllerRayRig
            {
                controller = controller,
                rayInteractor = controller.GetComponent<XRRayInteractor>(),
                lineVisual = controller.GetComponent<XRInteractorLineVisual>(),
                lineRenderer = controller.GetComponent<LineRenderer>(),
                isCurrentlyShown = false
            };
        }

        private void LateUpdate()
        {
            if (!_initialized) AutoResolveReferences();

            bool modalOpen = hudController != null && hudController.IsAnyMenuOpen;
            bool evidenceVisible = evidenceStation != null && evidenceStation.IsCardVisible;
            Vector3 cardCenter = evidenceStation != null ? evidenceStation.CardWorldCenter : Vector3.zero;

            UpdateControllerRay(ref _leftRig, modalOpen, evidenceVisible, cardCenter);
            UpdateControllerRay(ref _rightRig, modalOpen, evidenceVisible, cardCenter);
        }

        private void UpdateControllerRay(ref ControllerRayRig rig, bool modalOpen, bool evidenceVisible, Vector3 cardCenter)
        {
            if (rig.controller == null) return;

            bool shouldShow = false;
            if (modalOpen)
            {
                shouldShow = true;
            }
            else if (evidenceVisible)
            {
                Vector3 toCard = cardCenter - rig.controller.position;
                float dist = toCard.magnitude;
                if (dist <= maxInteractDistance && dist > 0.05f)
                {
                    float dot = Vector3.Dot(rig.controller.forward, toCard / dist);
                    float threshold = rig.isCurrentlyShown ? pointOffDotThreshold : pointOnDotThreshold;
                    if (dot >= threshold || (rig.rayInteractor != null && rig.rayInteractor.IsOverUIGameObject()))
                    {
                        shouldShow = true;
                    }
                }
            }

            ApplyRayState(ref rig, shouldShow, force: false);
        }

        private static void ApplyRayState(ref ControllerRayRig rig, bool show, bool force)
        {
            if (rig.controller == null) return;
            if (!force && rig.isCurrentlyShown == show) return;

            rig.isCurrentlyShown = show;
            if (rig.rayInteractor != null) rig.rayInteractor.enabled = show;
            if (rig.lineVisual != null) rig.lineVisual.enabled = show;
            if (rig.lineRenderer != null) rig.lineRenderer.enabled = show;
        }
    }
}
