using Aquaba.Locomotion;
using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Crossfades ambient habitat audio loops across Healthy, Transition, and Degraded zones,
    /// and modulates subtle underwater swim-flow audio based on current locomotion speed.
    /// </summary>
    public class AquabaAudioController : MonoBehaviour
    {
        [Header("Zone Ambience Loops")]
        [SerializeField] private AudioSource healthyAmbienceSource;
        [SerializeField] private AudioSource transitionAmbienceSource;
        [SerializeField] private AudioSource degradedAmbienceSource;

        [Header("Swim Flow Feedback")]
        [SerializeField] private AudioSource swimFlowSource;
        [SerializeField] private UnderwaterSwimLocomotion swimLocomotion;
        [SerializeField] private float maxSwimVolume = 0.28f;
        [SerializeField] private float maxAmbienceVolume = 0.55f;
        [SerializeField] private float fadeSpeed = 2.0f;

        private float _targetHealthy = 1f;
        private float _targetTransition;
        private float _targetDegraded;

        public void SetZoneMix(float healthyWeight, float transitionWeight, float degradedWeight)
        {
            _targetHealthy = Mathf.Clamp01(healthyWeight);
            _targetTransition = Mathf.Clamp01(transitionWeight);
            _targetDegraded = Mathf.Clamp01(degradedWeight);
        }

        private void Start()
        {
            EnsurePlaying(healthyAmbienceSource);
            EnsurePlaying(transitionAmbienceSource);
            EnsurePlaying(degradedAmbienceSource);
            EnsurePlaying(swimFlowSource);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            LerpVolume(healthyAmbienceSource, _targetHealthy * maxAmbienceVolume, dt);
            LerpVolume(transitionAmbienceSource, _targetTransition * maxAmbienceVolume, dt);
            LerpVolume(degradedAmbienceSource, _targetDegraded * maxAmbienceVolume, dt);

            if (swimFlowSource != null && swimLocomotion != null)
            {
                float speedNorm = swimLocomotion.CurrentSpeedNormalized;
                float targetSwim = speedNorm * maxSwimVolume;
                LerpVolume(swimFlowSource, targetSwim, dt * 2.5f);
                swimFlowSource.pitch = Mathf.Lerp(0.85f, 1.18f, speedNorm);
            }
        }

        private void LerpVolume(AudioSource source, float target, float dt)
        {
            if (source == null) return;
            source.volume = Mathf.MoveTowards(source.volume, target, fadeSpeed * dt);
        }

        private static void EnsurePlaying(AudioSource source)
        {
            if (source != null && source.clip != null && !source.isPlaying)
            {
                source.loop = true;
                source.Play();
            }
        }
    }
}
