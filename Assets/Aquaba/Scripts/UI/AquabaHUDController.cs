using Aquaba.Core;
using Aquaba.Locomotion;
using UnityEngine;
using UnityEngine.UI;

namespace Aquaba.UI
{
    /// <summary>
    /// Manages the Arrival orientation prompt, Pause / Comfort HUD (Recenter, Restart, Turn Mode, Aim Mode),
    /// and subtle stage feedback without obstructing the underwater view.
    /// </summary>
    public class AquabaHUDController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private AquabaExperienceManager experienceManager;
        [SerializeField] private UnderwaterSwimLocomotion swimLocomotion;
        [SerializeField] private Transform headTransform;

        [Header("Arrival Panel")]
        [SerializeField] private GameObject arrivalPanel;
        [SerializeField] private Button startButton;

        [Header("Pause & Comfort Menu")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button recenterButton;
        [SerializeField] private Button restartButton;
        [SerializeField] private Button toggleTurnModeButton;
        [SerializeField] private Text turnModeLabel;
        [SerializeField] private Button toggleAimModeButton;
        [SerializeField] private Text aimModeLabel;
        [SerializeField] private Text stageStatusLabel;

        [Header("Screen Fade CanvasGroup")]
        [SerializeField] private CanvasGroup fadeCanvasGroup;
        [SerializeField] private float hudDistance = 2.0f;

        private float _arrivalAlignTimer;

        public bool IsAnyMenuOpen =>
            (arrivalPanel != null && arrivalPanel.activeInHierarchy) ||
            (pausePanel != null && pausePanel.activeInHierarchy);

        private void Awake()
        {
            if (startButton != null)
                startButton.onClick.AddListener(OnStartPressed);
            if (resumeButton != null)
                resumeButton.onClick.AddListener(OnResumePressed);
            if (recenterButton != null)
                recenterButton.onClick.AddListener(OnRecenterPressed);
            if (restartButton != null)
                restartButton.onClick.AddListener(OnRestartPressed);
            if (toggleTurnModeButton != null)
                toggleTurnModeButton.onClick.AddListener(OnToggleTurnMode);
            if (toggleAimModeButton != null)
                toggleAimModeButton.onClick.AddListener(OnToggleAimMode);

            RefreshComfortLabels();
        }

        public void ShowArrival(bool show)
        {
            if (arrivalPanel != null)
            {
                if (show)
                {
                    _arrivalAlignTimer = 0.55f;
                    PositionPanelInFrontOfHead(arrivalPanel.transform);
                }
                arrivalPanel.SetActive(show);
            }
        }

        private void LateUpdate()
        {
            if (_arrivalAlignTimer > 0f && arrivalPanel != null && arrivalPanel.activeSelf)
            {
                _arrivalAlignTimer -= Time.unscaledDeltaTime;
                PositionPanelInFrontOfHead(arrivalPanel.transform);
            }
        }

        public void ShowPauseMenu(bool show)
        {
            if (pausePanel != null)
            {
                if (show)
                {
                    PositionPanelInFrontOfHead(pausePanel.transform);
                    RefreshComfortLabels();
                }
                pausePanel.SetActive(show);
            }
        }

        public void UpdateStageLabel(ExperienceStage stage)
        {
            if (stageStatusLabel != null)
            {
                stageStatusLabel.text = $"Stage: {stage}";
            }
        }

        public void SetFadeAlpha(float alpha)
        {
            if (fadeCanvasGroup != null)
            {
                fadeCanvasGroup.alpha = Mathf.Clamp01(alpha);
            }
        }

        private void PositionPanelInFrontOfHead(Transform panelTransform)
        {
            if (headTransform == null || panelTransform == null) return;

            Vector3 flatForward = headTransform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            panelTransform.position = headTransform.position + flatForward * hudDistance + Vector3.up * -0.05f;
            panelTransform.rotation = Quaternion.LookRotation(flatForward, Vector3.up);
        }

        private void OnStartPressed()
        {
            if (experienceManager != null) experienceManager.BeginExperience();
        }

        private void OnResumePressed()
        {
            if (experienceManager != null) experienceManager.SetPaused(false);
        }

        private void OnRecenterPressed()
        {
            if (experienceManager != null) experienceManager.RecenterParticipant();
        }

        private void OnRestartPressed()
        {
            if (experienceManager != null) experienceManager.RestartExperience();
        }

        private void OnToggleTurnMode()
        {
            if (swimLocomotion == null) return;
            swimLocomotion.TurnMode = swimLocomotion.TurnMode == TurnComfortMode.SnapTurn
                ? TurnComfortMode.SmoothTurn
                : TurnComfortMode.SnapTurn;
            RefreshComfortLabels();
        }

        private void OnToggleAimMode()
        {
            if (swimLocomotion == null) return;
            swimLocomotion.AimMode = swimLocomotion.AimMode == SwimAimMode.LeftController
                ? SwimAimMode.HeadGaze
                : SwimAimMode.LeftController;
            RefreshComfortLabels();
        }

        private void RefreshComfortLabels()
        {
            if (swimLocomotion == null) return;

            if (turnModeLabel != null)
            {
                turnModeLabel.text = swimLocomotion.TurnMode == TurnComfortMode.SnapTurn
                    ? "Turn: Snap (30 deg)"
                    : "Turn: Smooth";
            }
            if (aimModeLabel != null)
            {
                aimModeLabel.text = swimLocomotion.AimMode == SwimAimMode.LeftController
                    ? "Swim Aim: Left Controller"
                    : "Swim Aim: Head Gaze";
            }
        }
    }
}
