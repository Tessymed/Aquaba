using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Aquaba.Locomotion
{
    public enum SwimAimMode
    {
        LeftController = 0,
        RightController = 1,
        HeadGaze = 2
    }

    public enum TurnComfortMode
    {
        SnapTurn = 0,
        SmoothTurn = 1
    }

    /// <summary>
    /// Free-flowing 3D underwater swimming locomotion inspired by Mission: ISS.
    /// Left thumbstick propels smoothly in 3D along the chosen controller/gaze direction
    /// with gentle underwater drag and momentum; right stick turns and controls vertical swim;
    /// dedicated ascend/descend buttons and desktop fallback controls are supported.
    /// </summary>
    public class UnderwaterSwimLocomotion : MonoBehaviour
    {
        [Header("Rig References")]
        [SerializeField] private XROrigin xrOrigin;
        [SerializeField] private Transform headTransform;
        [SerializeField] private Transform leftControllerTransform;
        [SerializeField] private Transform rightControllerTransform;

        [Header("Input Actions")]
        [SerializeField] private InputActionAsset inputActionAsset;
        [SerializeField] private InputActionReference swimMoveAction;
        [SerializeField] private InputActionReference turnAndVerticalAction;
        [SerializeField] private InputActionReference swimAscendAction;
        [SerializeField] private InputActionReference swimDescendAction;
        [SerializeField] private InputActionReference swimBoostAction;

        [Header("Swim Feel (Mission: ISS Style)")]
        [SerializeField] private SwimAimMode aimMode = SwimAimMode.LeftController;
        [SerializeField] private float maxSwimSpeed = 1.65f;
        [SerializeField] private float boostMultiplier = 1.40f;
        [SerializeField] private float acceleration = 3.2f;
        [SerializeField] private float waterDrag = 2.6f;
        [SerializeField] private float verticalSwimSpeed = 1.05f;
        [SerializeField] private float stickDeadzone = 0.14f;

        [Header("Natural Buoyancy Bob (Idle Float)")]
        [SerializeField] private bool enableBuoyancyBob = true;
        [SerializeField] private float idleBobAmplitude = 0.045f;
        [SerializeField] private float idleBobFrequency = 0.90f;
        [SerializeField] private float idleBobBlendSpeed = 2.0f;

        [Header("Turning & Comfort")]
        [SerializeField] private TurnComfortMode turnMode = TurnComfortMode.SnapTurn;
        [SerializeField] private float snapTurnAngle = 30f;
        [SerializeField] private float snapTurnCooldown = 0.30f;
        [SerializeField] private float snapTurnThreshold = 0.65f;
        [SerializeField] private float smoothTurnSpeed = 65f;
        [SerializeField] private float rightStickVerticalThreshold = 0.40f;

        [Header("Collision & Habitat Bounds")]
        [SerializeField] private LayerMask collisionMask = ~(1 << 2);
        [SerializeField] private float swimmerRadius = 0.42f;
        [SerializeField] private float minHeightAboveFloor = 0.80f;
        [SerializeField] private float minFloorY = 1.15f;
        [SerializeField] private float maxCeilingY = 3.25f;
        [SerializeField] private float waterSurfaceY = 4.2f;
        [SerializeField] private float surfaceClearance = 0.45f;
        [SerializeField] private bool clampCorridorX = true;
        [SerializeField] private float minCorridorX = -2.2f;
        [SerializeField] private float maxCorridorX = 1.4f;
        [SerializeField] private bool clampCorridorZ = true;
        [SerializeField] private float minCorridorZ = 6.8f;
        [SerializeField] private float maxCorridorZ = 69.8f;

        [Header("Desktop Play Mode Fallback")]
        [SerializeField] private float desktopLookSensitivity = 0.16f;

        private Vector3 _velocity;
        private float _lastSnapTime = -10f;
        private bool _snapReady = true;
        private bool _locomotionEnabled = true;
        private float _desktopYaw;
        private float _desktopPitch;
        private float _bobBlend;
        private float _appliedBobOffset;
        private float _bobPhase;
        private SphereCollider _probeCollider;
        private readonly Collider[] _overlapBuffer = new Collider[16];
        private readonly RaycastHit[] _floorHitBuffer = new RaycastHit[10];
        private bool _holdArrivalSpawnPose;
        private Vector3 _arrivalSpawnCameraPos;

        private InputAction _swimMove;
        private InputAction _turnAndVertical;
        private InputAction _swimAscend;
        private InputAction _swimDescend;
        private InputAction _swimBoost;

        public SwimAimMode AimMode
        {
            get => aimMode;
            set => aimMode = value;
        }

        public TurnComfortMode TurnMode
        {
            get => turnMode;
            set => turnMode = value;
        }

        public bool LocomotionEnabled
        {
            get => _locomotionEnabled;
            set
            {
                _locomotionEnabled = value;
                if (value)
                {
                    _holdArrivalSpawnPose = false;
                }
                else
                {
                    _velocity = Vector3.zero;
                }
            }
        }

        /// <summary>
        /// Normalized current swim speed (0..1+) for audio and comfort feedback.
        /// </summary>
        public float CurrentSpeedNormalized => Mathf.Clamp01(_velocity.magnitude / Mathf.Max(0.1f, maxSwimSpeed));

        public Vector3 CurrentVelocity => _velocity;

        private void Awake()
        {
            if (xrOrigin == null)
            {
                xrOrigin = GetComponent<XROrigin>();
            }
            if (headTransform == null && xrOrigin != null && xrOrigin.Camera != null)
            {
                headTransform = xrOrigin.Camera.transform;
            }
            if (headTransform != null)
            {
                Vector3 euler = headTransform.localEulerAngles;
                _desktopYaw = euler.y;
                _desktopPitch = euler.x > 180f ? euler.x - 360f : euler.x;
            }

            EnsureProbeCollider();
        }

        private void EnsureProbeCollider()
        {
            if (_probeCollider != null) return;
            GameObject probeObj = new GameObject("SwimmerCollisionProbe");
            probeObj.layer = 2; // Ignore Raycast
            probeObj.transform.SetParent(transform, false);
            _probeCollider = probeObj.AddComponent<SphereCollider>();
            _probeCollider.isTrigger = true;
            _probeCollider.radius = swimmerRadius;
        }

        private void OnEnable()
        {
            if (inputActionAsset != null)
            {
                inputActionAsset.Enable();
            }

            _swimMove = ResolveAndEnable(swimMoveAction, "XR/SwimMove", CreateDefaultSwimMoveAction);
            _turnAndVertical = ResolveAndEnable(turnAndVerticalAction, "XR/TurnAndVertical", CreateDefaultTurnAction);
            _swimAscend = ResolveAndEnable(swimAscendAction, "XR/SwimAscend", CreateDefaultAscendAction);
            _swimDescend = ResolveAndEnable(swimDescendAction, "XR/SwimDescend", CreateDefaultDescendAction);
            _swimBoost = ResolveAndEnable(swimBoostAction, "XR/SwimBoost", CreateDefaultBoostAction);
        }

        private void Update()
        {
            if (xrOrigin == null)
            {
                return;
            }

            if (_locomotionEnabled)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.05f);
                if (dt > 0f)
                {
                    HandleDesktopLookFallback();
                    HandleTurning(dt);
                    HandleSwimming(dt);
                    HandleIdleBuoyancy(dt);
                }
            }

            ResolveOverlaps();
            ClampVerticalSwimBand();
            ClampHorizontalCorridorZ();
        }

        private void LateUpdate()
        {
            if (xrOrigin == null) return;

            // Keep initial camera height pinned at the start swim level while waiting on the Arrival UI
            // so Quest Link headset floor-height warm-up never floats the user near the water ceiling.
            if (!_locomotionEnabled && _holdArrivalSpawnPose)
            {
                xrOrigin.MoveCameraToWorldLocation(_arrivalSpawnCameraPos);
            }

            ClampVerticalSwimBand();
            ClampHorizontalCorridorZ();
        }

        /// <summary>
        /// Stops residual velocity and moves the XR camera to a desired world position and forward direction.
        /// </summary>
        public void TeleportAndReset(Vector3 desiredCameraWorldPos, Vector3 desiredForward)
        {
            _velocity = Vector3.zero;
            _appliedBobOffset = 0f;
            _bobBlend = 0f;
            _arrivalSpawnCameraPos = desiredCameraWorldPos;
            _holdArrivalSpawnPose = true;

            if (xrOrigin == null)
            {
                return;
            }

            desiredForward.y = 0f;
            if (desiredForward.sqrMagnitude < 0.001f)
            {
                desiredForward = Vector3.forward;
            }

            xrOrigin.MatchOriginUpCameraForward(Vector3.up, desiredForward.normalized);
            xrOrigin.MoveCameraToWorldLocation(desiredCameraWorldPos);

            if (!XRSettings.isDeviceActive && headTransform != null)
            {
                _desktopYaw = 0f;
                _desktopPitch = 0f;
                headTransform.localRotation = Quaternion.identity;
            }
        }

        /// <summary>
        /// Recenters the participant's view forward along a reference direction for seated/standing comfort.
        /// </summary>
        public void RecenterYaw(Vector3 referenceForward)
        {
            if (xrOrigin == null)
            {
                return;
            }

            referenceForward.y = 0f;
            if (referenceForward.sqrMagnitude < 0.001f)
            {
                referenceForward = Vector3.forward;
            }

            xrOrigin.MatchOriginUpCameraForward(Vector3.up, referenceForward.normalized);
        }

        private void HandleSwimming(float dt)
        {
            Vector2 moveInput = ReadVector2(_swimMove);
            if (moveInput.magnitude < stickDeadzone)
            {
                moveInput = Vector2.zero;
            }

            Vector2 rightStick = ReadVector2(_turnAndVertical);
            float verticalInput = 0f;

            if (IsPressed(_swimAscend))
            {
                verticalInput += 1f;
            }
            if (IsPressed(_swimDescend))
            {
                verticalInput -= 1f;
            }
            if (Mathf.Abs(rightStick.y) > rightStickVerticalThreshold)
            {
                float normalizedStickY = Mathf.Sign(rightStick.y) *
                    Mathf.InverseLerp(rightStickVerticalThreshold, 1f, Mathf.Abs(rightStick.y));
                verticalInput = Mathf.Clamp(verticalInput + normalizedStickY, -1f, 1f);
            }

            Transform aimRef = ResolveAimTransform();
            Vector3 forward3D = aimRef != null ? aimRef.forward : Vector3.forward;
            Vector3 rightFlat = aimRef != null ? aimRef.right : Vector3.right;
            rightFlat.y = 0f;
            if (rightFlat.sqrMagnitude < 0.001f)
            {
                rightFlat = Vector3.right;
            }
            rightFlat.Normalize();

            Vector3 thrustDirection = (forward3D * moveInput.y) + (rightFlat * moveInput.x);
            if (thrustDirection.sqrMagnitude > 1f)
            {
                thrustDirection.Normalize();
            }

            float speedCap = maxSwimSpeed * (IsPressed(_swimBoost) ? boostMultiplier : 1f);
            Vector3 desiredVelocity = (thrustDirection * speedCap) + (Vector3.up * (verticalInput * verticalSwimSpeed));

            bool hasInput = thrustDirection.sqrMagnitude > 0.001f || Mathf.Abs(verticalInput) > 0.01f;
            if (hasInput)
            {
                _velocity = Vector3.MoveTowards(_velocity, desiredVelocity, acceleration * dt);
            }
            else
            {
                // Exponential water drag gives smooth Mission: ISS-style glide deceleration.
                _velocity *= Mathf.Exp(-waterDrag * dt);
                if (_velocity.sqrMagnitude < 0.0001f)
                {
                    _velocity = Vector3.zero;
                }
            }

            if (_velocity.sqrMagnitude > 0.00001f)
            {
                ApplySlideMovement(_velocity * dt);
            }
        }

        private void HandleTurning(float dt)
        {
            Vector2 rightStick = ReadVector2(_turnAndVertical);
            float turnX = rightStick.x;

            if (turnMode == TurnComfortMode.SnapTurn)
            {
                if (Mathf.Abs(turnX) < stickDeadzone)
                {
                    _snapReady = true;
                }
                else if (_snapReady && Mathf.Abs(turnX) >= snapTurnThreshold && Time.unscaledTime - _lastSnapTime >= snapTurnCooldown)
                {
                    float angle = Mathf.Sign(turnX) * snapTurnAngle;
                    xrOrigin.RotateAroundCameraUsingOriginUp(angle);
                    _lastSnapTime = Time.unscaledTime;
                    _snapReady = false;
                }
            }
            else
            {
                if (Mathf.Abs(turnX) >= stickDeadzone)
                {
                    xrOrigin.RotateAroundCameraUsingOriginUp(turnX * smoothTurnSpeed * dt);
                }
            }
        }

        private void HandleDesktopLookFallback()
        {
            if (XRSettings.isDeviceActive || headTransform == null)
            {
                return;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                _desktopYaw += delta.x * desktopLookSensitivity;
                _desktopPitch = Mathf.Clamp(_desktopPitch - delta.y * desktopLookSensitivity, -80f, 80f);
                headTransform.localRotation = Quaternion.Euler(_desktopPitch, _desktopYaw, 0f);
            }
        }

        private void HandleIdleBuoyancy(float dt)
        {
            if (!enableBuoyancyBob || xrOrigin == null)
            {
                return;
            }

            float targetBlend = 1f - Mathf.Clamp01(_velocity.magnitude / 0.45f);
            _bobBlend = Mathf.MoveTowards(_bobBlend, targetBlend, idleBobBlendSpeed * dt);
            _bobPhase += dt * idleBobFrequency;

            float desiredOffset = Mathf.Sin(_bobPhase) * idleBobAmplitude * _bobBlend;
            float deltaY = desiredOffset - _appliedBobOffset;
            _appliedBobOffset = desiredOffset;

            if (Mathf.Abs(deltaY) > 0.00001f)
            {
                ApplySlideMovement(Vector3.up * deltaY);
            }
        }

        private void ApplySlideMovement(Vector3 displacement)
        {
            Vector3 probeCenter = headTransform != null ? headTransform.position : xrOrigin.transform.position;
            Vector3 remaining = displacement;
            const float skinWidth = 0.05f;

            // Multi-pass spherecast slide prevents entering or snagging on riverbed, rocks, boat, and props.
            for (int iteration = 0; iteration < 3; iteration++)
            {
                float dist = remaining.magnitude;
                if (dist < 0.0001f)
                {
                    break;
                }

                Vector3 dir = remaining / dist;
                if (Physics.SphereCast(probeCenter, swimmerRadius, dir, out RaycastHit hit, dist + skinWidth, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    float safeDist = Mathf.Max(0f, hit.distance - skinWidth);
                    Vector3 step = dir * safeDist;
                    xrOrigin.transform.position += step;
                    probeCenter += step;

                    float leftoverDist = Mathf.Max(0f, dist - safeDist);
                    Vector3 slideDir = Vector3.ProjectOnPlane(dir, hit.normal);
                    remaining = slideDir * leftoverDist;
                    _velocity = Vector3.ProjectOnPlane(_velocity, hit.normal);
                }
                else
                {
                    xrOrigin.transform.position += remaining;
                    probeCenter += remaining;
                    break;
                }
            }
        }

        private void ResolveOverlaps()
        {
            if (xrOrigin == null) return;
            EnsureProbeCollider();
            _probeCollider.radius = swimmerRadius;

            Vector3 probeCenter = headTransform != null ? headTransform.position : xrOrigin.transform.position;
            _probeCollider.transform.position = probeCenter;

            int count = Physics.OverlapSphereNonAlloc(probeCenter, swimmerRadius, _overlapBuffer, collisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = _overlapBuffer[i];
                if (other == null || other == _probeCollider || other.isTrigger)
                {
                    continue;
                }

                bool isSeabed = IsSeabedCollider(other);

                if (Physics.ComputePenetration(
                    _probeCollider, probeCenter, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation,
                    out Vector3 pushDir, out float pushDist))
                {
                    if (!isSeabed && pushDir.y > 0.1f)
                    {
                        // Side rocks and walls must deflect inward horizontally rather than lifting the swimmer over the top.
                        pushDir.y = 0f;
                        if (pushDir.sqrMagnitude > 0.0001f) pushDir.Normalize();
                    }

                    Vector3 correction = pushDir * (pushDist + 0.01f);
                    xrOrigin.transform.position += correction;
                    probeCenter += correction;
                    _probeCollider.transform.position = probeCenter;
                    if (Vector3.Dot(_velocity, pushDir) < 0f)
                    {
                        _velocity = Vector3.ProjectOnPlane(_velocity, pushDir);
                    }
                }
                else
                {
                    // Non-convex MeshCollider fallback: only use seabed for upward lift; keep side rocks horizontal.
                    if (isSeabed && TryGetSeabedHeightAt(probeCenter, out float seabedY))
                    {
                        float targetY = seabedY + minHeightAboveFloor;
                        if (probeCenter.y < targetY)
                        {
                            float lift = targetY - probeCenter.y;
                            xrOrigin.transform.position += Vector3.up * lift;
                            probeCenter += Vector3.up * lift;
                            _probeCollider.transform.position = probeCenter;
                            if (_velocity.y < 0f) _velocity.y = 0f;
                            continue;
                        }
                    }

                    Vector3 closest = other.ClosestPointOnBounds(probeCenter);
                    Vector3 away = probeCenter - closest;
                    if (!isSeabed) away.y = 0f;

                    if (away.sqrMagnitude < 0.0001f)
                    {
                        if (!isSeabed)
                        {
                            // Push toward corridor center X
                            float midX = 0.5f * (minCorridorX + maxCorridorX);
                            away = probeCenter.x <= midX ? Vector3.right : Vector3.left;
                        }
                        else
                        {
                            away = Vector3.up;
                        }
                    }
                    else
                    {
                        away.Normalize();
                    }

                    Vector3 nudge = away * 0.04f;
                    xrOrigin.transform.position += nudge;
                    probeCenter += nudge;
                    _probeCollider.transform.position = probeCenter;
                }
            }
        }

        private void ClampVerticalSwimBand()
        {
            if (xrOrigin == null) return;

            float currentCamY = headTransform != null ? headTransform.position.y : xrOrigin.transform.position.y;
            float maxCamY = Mathf.Min(maxCeilingY, waterSurfaceY - surfaceClearance);
            float effectiveMinY = minFloorY;

            Vector3 probeCenter = headTransform != null ? headTransform.position : xrOrigin.transform.position;
            if (TryGetSeabedHeightAt(probeCenter, out float seabedY))
            {
                effectiveMinY = Mathf.Max(minFloorY, seabedY + minHeightAboveFloor);
            }

            if (effectiveMinY > maxCamY)
            {
                effectiveMinY = maxCamY;
            }

            if (currentCamY > maxCamY)
            {
                xrOrigin.transform.position += Vector3.up * (maxCamY - currentCamY);
                if (_velocity.y > 0f) _velocity.y = 0f;
            }
            else if (currentCamY < effectiveMinY)
            {
                xrOrigin.transform.position += Vector3.up * (effectiveMinY - currentCamY);
                if (_velocity.y < 0f) _velocity.y = 0f;
            }
        }

        private void ClampHorizontalCorridorZ()
        {
            if (xrOrigin == null)
            {
                return;
            }

            if (clampCorridorX && minCorridorX < maxCorridorX)
            {
                float currentCamX = headTransform != null ? headTransform.position.x : xrOrigin.transform.position.x;
                if (currentCamX < minCorridorX)
                {
                    xrOrigin.transform.position += Vector3.right * (minCorridorX - currentCamX);
                    if (_velocity.x < 0f) _velocity.x = 0f;
                }
                else if (currentCamX > maxCorridorX)
                {
                    xrOrigin.transform.position += Vector3.right * (maxCorridorX - currentCamX);
                    if (_velocity.x > 0f) _velocity.x = 0f;
                }
            }

            if (clampCorridorZ && minCorridorZ < maxCorridorZ)
            {
                float currentCamZ = headTransform != null ? headTransform.position.z : xrOrigin.transform.position.z;
                if (currentCamZ < minCorridorZ)
                {
                    xrOrigin.transform.position += Vector3.forward * (minCorridorZ - currentCamZ);
                    if (_velocity.z < 0f) _velocity.z = 0f;
                }
                else if (currentCamZ > maxCorridorZ)
                {
                    xrOrigin.transform.position += Vector3.forward * (maxCorridorZ - currentCamZ);
                    if (_velocity.z > 0f) _velocity.z = 0f;
                }
            }
        }

        private bool TryGetSeabedHeightAt(Vector3 probeCenter, out float seabedY)
        {
            seabedY = minFloorY;
            int count = Physics.RaycastNonAlloc(
                new Vector3(probeCenter.x, Mathf.Max(probeCenter.y + 1.5f, 4f), probeCenter.z),
                Vector3.down,
                _floorHitBuffer,
                16f,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            float closestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _floorHitBuffer[i];
                if (hit.collider == null || !IsSeabedCollider(hit.collider)) continue;
                if (hit.distance < closestDist)
                {
                    closestDist = hit.distance;
                    seabedY = hit.point.y;
                    found = true;
                }
            }
            return found;
        }

        private static bool IsSeabedCollider(Collider col)
        {
            if (col == null) return false;
            string n = col.name;
            if (n.IndexOf("Seabed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Riverbed", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
            Transform root = col.transform.root;
            if (root != null)
            {
                string rn = root.name;
                return rn.IndexOf("Seabed", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                       rn.IndexOf("Riverbed", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
            return false;
        }

        private Transform ResolveAimTransform()
        {
            switch (aimMode)
            {
                case SwimAimMode.LeftController:
                    if (leftControllerTransform != null && XRSettings.isDeviceActive)
                        return leftControllerTransform;
                    return headTransform;
                case SwimAimMode.RightController:
                    if (rightControllerTransform != null && XRSettings.isDeviceActive)
                        return rightControllerTransform;
                    return headTransform;
                default:
                    return headTransform;
            }
        }

        private InputAction ResolveAndEnable(InputActionReference actionRef, string fallbackPath, System.Func<InputAction> createDirectFallback)
        {
            InputAction action = (actionRef != null && actionRef.action != null)
                ? actionRef.action
                : (inputActionAsset != null ? inputActionAsset.FindAction(fallbackPath) : null);

            if (action == null && createDirectFallback != null)
            {
                action = createDirectFallback();
            }

            if (action != null && !action.enabled)
            {
                action.Enable();
            }
            return action;
        }

        private static InputAction CreateDefaultSwimMoveAction()
        {
            var action = new InputAction("SwimMove", InputActionType.Value, expectedControlType: "Vector2");
            action.AddBinding("<XRController>{LeftHand}/{Primary2DAxis}");
            action.AddBinding("<XRController>{LeftHand}/thumbstick");
            action.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            return action;
        }

        private static InputAction CreateDefaultTurnAction()
        {
            var action = new InputAction("TurnAndVertical", InputActionType.Value, expectedControlType: "Vector2");
            action.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            action.AddBinding("<XRController>{RightHand}/thumbstick");
            return action;
        }

        private static InputAction CreateDefaultAscendAction()
        {
            var action = new InputAction("SwimAscend", InputActionType.Button);
            action.AddBinding("<XRController>{RightHand}/{SecondaryButton}");
            action.AddBinding("<XRController>{LeftHand}/{SecondaryButton}");
            action.AddBinding("<Keyboard>/space");
            action.AddBinding("<Keyboard>/e");
            return action;
        }

        private static InputAction CreateDefaultDescendAction()
        {
            var action = new InputAction("SwimDescend", InputActionType.Button);
            action.AddBinding("<XRController>{RightHand}/{PrimaryButton}");
            action.AddBinding("<XRController>{LeftHand}/{PrimaryButton}");
            action.AddBinding("<Keyboard>/leftCtrl");
            action.AddBinding("<Keyboard>/q");
            return action;
        }

        private static InputAction CreateDefaultBoostAction()
        {
            var action = new InputAction("SwimBoost", InputActionType.Button);
            action.AddBinding("<XRController>{LeftHand}/{GripButton}");
            action.AddBinding("<XRController>{RightHand}/{GripButton}");
            action.AddBinding("<Keyboard>/leftShift");
            return action;
        }

        private static Vector2 ReadVector2(InputAction action)
        {
            return action != null ? action.ReadValue<Vector2>() : Vector2.zero;
        }

        private static bool IsPressed(InputAction action)
        {
            return action != null && action.IsPressed();
        }
    }
}
