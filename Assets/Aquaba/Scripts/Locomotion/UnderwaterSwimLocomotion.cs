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
        [SerializeField] private float maxSwimSpeed = 2.4f;
        [SerializeField] private float boostMultiplier = 1.45f;
        [SerializeField] private float acceleration = 3.8f;
        [SerializeField] private float waterDrag = 2.6f;
        [SerializeField] private float verticalSwimSpeed = 1.6f;
        [SerializeField] private float stickDeadzone = 0.14f;

        [Header("Turning & Comfort")]
        [SerializeField] private TurnComfortMode turnMode = TurnComfortMode.SnapTurn;
        [SerializeField] private float snapTurnAngle = 30f;
        [SerializeField] private float snapTurnCooldown = 0.30f;
        [SerializeField] private float snapTurnThreshold = 0.65f;
        [SerializeField] private float smoothTurnSpeed = 65f;
        [SerializeField] private float rightStickVerticalThreshold = 0.40f;

        [Header("Collision & Habitat Bounds")]
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField] private float swimmerRadius = 0.35f;
        [SerializeField] private float minFloorY = 0.45f;
        [SerializeField] private float waterSurfaceY = 7.5f;
        [SerializeField] private float surfaceClearance = 0.45f;

        [Header("Desktop Play Mode Fallback")]
        [SerializeField] private float desktopLookSensitivity = 0.16f;

        private Vector3 _velocity;
        private float _lastSnapTime = -10f;
        private bool _snapReady = true;
        private bool _locomotionEnabled = true;
        private float _desktopYaw;
        private float _desktopPitch;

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
                if (!value)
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
            if (!_locomotionEnabled || xrOrigin == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f)
            {
                return;
            }

            HandleDesktopLookFallback();
            HandleTurning(dt);
            HandleSwimming(dt);
        }

        /// <summary>
        /// Stops residual velocity and moves the XR camera to a desired world position and forward direction.
        /// </summary>
        public void TeleportAndReset(Vector3 desiredCameraWorldPos, Vector3 desiredForward)
        {
            _velocity = Vector3.zero;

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

        private void ApplySlideMovement(Vector3 displacement)
        {
            Vector3 probeCenter = headTransform != null ? headTransform.position : xrOrigin.transform.position;
            Vector3 remaining = displacement;

            // Two-pass spherecast slide prevents snagging on riverbed and rock colliders.
            for (int iteration = 0; iteration < 2; iteration++)
            {
                float dist = remaining.magnitude;
                if (dist < 0.0001f)
                {
                    break;
                }

                Vector3 dir = remaining / dist;
                if (Physics.SphereCast(probeCenter, swimmerRadius, dir, out RaycastHit hit, dist + 0.02f, collisionMask, QueryTriggerInteraction.Ignore))
                {
                    float safeDist = Mathf.Max(0f, hit.distance - 0.02f);
                    Vector3 step = dir * safeDist;
                    xrOrigin.transform.position += step;
                    probeCenter += step;

                    float leftoverDist = dist - safeDist;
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

            // Clamp vertical bounds between riverbed floor and water surface ceiling.
            float currentCamY = headTransform != null ? headTransform.position.y : xrOrigin.transform.position.y;
            float maxCamY = waterSurfaceY - surfaceClearance;
            if (currentCamY > maxCamY)
            {
                xrOrigin.transform.position += Vector3.up * (maxCamY - currentCamY);
                if (_velocity.y > 0f) _velocity.y = 0f;
            }
            else if (currentCamY < minFloorY)
            {
                xrOrigin.transform.position += Vector3.up * (minFloorY - currentCamY);
                if (_velocity.y < 0f) _velocity.y = 0f;
            }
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
