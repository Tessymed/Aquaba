using System.Collections;
using Aquaba.Environment;
using Aquaba.Locomotion;
using Aquaba.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aquaba.Core
{
    /// <summary>
    /// Coordinates the linear Aquaba: Below the Surface experience lifecycle:
    /// Arrival -> Healthy -> Transition -> Degraded -> Evidence, plus Start/Pause/Recenter/Restart (FR-01, FR-07).
    /// </summary>
    public class AquabaExperienceManager : MonoBehaviour
    {
        [Header("Subsystems")]
        [SerializeField] private UnderwaterSwimLocomotion swimLocomotion;
        [SerializeField] private EnvironmentZoneController environmentController;
        [SerializeField] private AquabaHUDController hudController;
        [SerializeField] private EvidenceStationController evidenceStation;

        [Header("Spawn & Waypoints")]
        [SerializeField] private Transform startSpawnPoint;

        [Header("Input Actions")]
        [SerializeField] private InputActionAsset inputActionAsset;
        [SerializeField] private InputActionReference pauseMenuAction;
        [SerializeField] private InputActionReference recenterAction;

        [Header("Transitions")]
        [SerializeField] private float fadeDuration = 0.75f;

        private ExperienceStage _currentStage = ExperienceStage.Arrival;
        private bool _isPaused;
        private bool _isTransitioning;
        private InputAction _resolvedPauseAction;
        private InputAction _resolvedRecenterAction;

        public ExperienceStage CurrentStage => _currentStage;
        public bool IsPaused => _isPaused;

        private void OnEnable()
        {
            if (inputActionAsset != null)
            {
                inputActionAsset.Enable();
            }

            _resolvedPauseAction = ResolveAction(pauseMenuAction, "XR/PauseMenu");
            _resolvedRecenterAction = ResolveAction(recenterAction, "XR/Recenter");

            if (_resolvedPauseAction != null)
            {
                _resolvedPauseAction.Enable();
                _resolvedPauseAction.performed += OnPausePerformed;
            }
            if (_resolvedRecenterAction != null)
            {
                _resolvedRecenterAction.Enable();
                _resolvedRecenterAction.performed += OnRecenterPerformed;
            }
        }

        private void OnDisable()
        {
            if (_resolvedPauseAction != null)
            {
                _resolvedPauseAction.performed -= OnPausePerformed;
            }
            if (_resolvedRecenterAction != null)
            {
                _resolvedRecenterAction.performed -= OnRecenterPerformed;
            }
        }

        private InputAction ResolveAction(InputActionReference actionRef, string fallbackPath)
        {
            if (actionRef != null && actionRef.action != null)
            {
                return actionRef.action;
            }
            if (inputActionAsset != null)
            {
                InputAction found = inputActionAsset.FindAction(fallbackPath);
                if (found != null) return found;
            }

            if (fallbackPath.EndsWith("PauseMenu"))
            {
                var pause = new InputAction("PauseMenu", InputActionType.Button);
                pause.AddBinding("<XRController>{LeftHand}/{MenuButton}");
                pause.AddBinding("<Keyboard>/escape");
                pause.AddBinding("<Keyboard>/p");
                return pause;
            }

            var recenter = new InputAction("Recenter", InputActionType.Button);
            recenter.AddBinding("<Keyboard>/r");
            return recenter;
        }

        private void Start()
        {
            Application.targetFrameRate = 72;
            EnterArrivalState();
        }

        private void Update()
        {
            if (_currentStage == ExperienceStage.Arrival && Keyboard.current != null)
            {
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    BeginExperience();
                }
            }
        }

        public void BeginExperience()
        {
            if (_currentStage != ExperienceStage.Arrival) return;
            _currentStage = ExperienceStage.Healthy;
            _isPaused = false;

            if (hudController != null)
            {
                hudController.ShowArrival(false);
                hudController.ShowPauseMenu(false);
                hudController.UpdateStageLabel(_currentStage);
            }
            if (swimLocomotion != null)
            {
                swimLocomotion.LocomotionEnabled = true;
            }
        }

        public void SetPaused(bool paused)
        {
            if (_currentStage == ExperienceStage.Arrival || _isTransitioning) return;

            _isPaused = paused;
            if (swimLocomotion != null)
            {
                swimLocomotion.LocomotionEnabled = !paused;
            }
            if (hudController != null)
            {
                hudController.ShowPauseMenu(paused);
            }
        }

        public void TogglePause()
        {
            SetPaused(!_isPaused);
        }

        public void RecenterParticipant()
        {
            if (swimLocomotion == null) return;
            Vector3 refForward = startSpawnPoint != null ? startSpawnPoint.forward : Vector3.forward;
            swimLocomotion.RecenterYaw(refForward);
        }

        public void RestartExperience()
        {
            if (_isTransitioning) return;
            StartCoroutine(RestartSequence());
        }

        public void NotifyZoneEntered(ExperienceStage stage)
        {
            if (_currentStage == ExperienceStage.Arrival) return;
            if ((int)stage <= (int)_currentStage && stage != ExperienceStage.Evidence) return;

            _currentStage = stage;
            if (hudController != null)
            {
                hudController.UpdateStageLabel(stage);
            }

            if (stage == ExperienceStage.Evidence && evidenceStation != null)
            {
                evidenceStation.ActivateEvidence();
            }
        }

        private void EnterArrivalState()
        {
            _currentStage = ExperienceStage.Arrival;
            _isPaused = false;

            if (startSpawnPoint != null && swimLocomotion != null)
            {
                swimLocomotion.TeleportAndReset(startSpawnPoint.position, startSpawnPoint.forward);
                swimLocomotion.LocomotionEnabled = false;
            }
            if (environmentController != null)
            {
                environmentController.ResetToHealthy();
            }
            if (evidenceStation != null)
            {
                evidenceStation.ResetEvidence();
            }
            if (hudController != null)
            {
                hudController.ShowPauseMenu(false);
                hudController.ShowArrival(true);
                hudController.UpdateStageLabel(_currentStage);
            }

            StartCoroutine(FadeFromBlack());
        }

        private IEnumerator FadeFromBlack()
        {
            _isTransitioning = true;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (hudController != null)
                {
                    hudController.SetFadeAlpha(1f - Mathf.Clamp01(elapsed / fadeDuration));
                }
                yield return null;
            }
            if (hudController != null) hudController.SetFadeAlpha(0f);
            _isTransitioning = false;
        }

        private IEnumerator RestartSequence()
        {
            _isTransitioning = true;
            if (swimLocomotion != null) swimLocomotion.LocomotionEnabled = false;

            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                if (hudController != null)
                {
                    hudController.SetFadeAlpha(Mathf.Clamp01(elapsed / fadeDuration));
                }
                yield return null;
            }

            if (hudController != null) hudController.SetFadeAlpha(1f);
            _isTransitioning = false;
            EnterArrivalState();
        }

        private void OnPausePerformed(InputAction.CallbackContext ctx)
        {
            if (_currentStage == ExperienceStage.Arrival)
            {
                BeginExperience();
            }
            else
            {
                TogglePause();
            }
        }

        private void OnRecenterPerformed(InputAction.CallbackContext ctx)
        {
            RecenterParticipant();
        }
    }
}
