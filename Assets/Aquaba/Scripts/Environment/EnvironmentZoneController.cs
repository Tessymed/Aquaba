using Aquaba.Core;
using UnityEngine;

namespace Aquaba.Environment
{
    /// <summary>
    /// Continuously blends fog, lighting, suspended particles, vegetation tint, and ambient audio
    /// along the river corridor (Healthy -> Transition -> Degraded) without hard scene cuts.
    /// </summary>
    public class EnvironmentZoneController : MonoBehaviour
    {
        [Header("Route References")]
        [SerializeField] private Transform swimmerTransform;
        [SerializeField] private Transform routeStartPoint;
        [SerializeField] private Transform routeEndPoint;

        [Header("Scene Atmosphere Targets")]
        [SerializeField] private Light sunDirectionalLight;
        [SerializeField] private ParticleSystem suspendedParticles;
        [SerializeField] private Material[] dynamicVegetationMaterials;
        [SerializeField] private Material seabedCausticsMaterial;
        [SerializeField] private Material godRayMaterial;
        [SerializeField] private AquabaAudioController audioController;

        [Header("Zone Presets")]
        [SerializeField] private ZoneAtmospherePreset healthyPreset = ZoneAtmospherePreset.DefaultHealthy;
        [SerializeField] private ZoneAtmospherePreset transitionPreset = ZoneAtmospherePreset.DefaultTransition;
        [SerializeField] private ZoneAtmospherePreset degradedPreset = ZoneAtmospherePreset.DefaultDegraded;

        [Header("Blending")]
        [SerializeField] private float blendSmoothSpeed = 2.5f;
        [Range(0f, 1f)]
        [SerializeField] private float transitionStartProgress = 0.32f;
        [Range(0f, 1f)]
        [SerializeField] private float degradedStartProgress = 0.65f;
        [SerializeField] private float startBoundaryFogDensity = 0.21f;
        [SerializeField] private float startBoundaryFogDistance = 9.0f;

        private float _smoothedProgress;
        private float _manualOverrideProgress = -1f;
        private Camera _swimmerCamera;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int CausticIntensityId = Shader.PropertyToID("_CausticIntensity");
        private static readonly int GodRayIntensityId = Shader.PropertyToID("_Intensity");

        public float CurrentProgress => _smoothedProgress;

        private void Start()
        {
            if (swimmerTransform != null)
            {
                _swimmerCamera = swimmerTransform.GetComponent<Camera>();
            }
            if (_swimmerCamera == null)
            {
                _swimmerCamera = Camera.main;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ApplyPreset(WithStartBoundaryFog(healthyPreset));
        }

        private void Update()
        {
            float targetProgress = _manualOverrideProgress >= 0f
                ? _manualOverrideProgress
                : ComputeSpatialProgress();

            _smoothedProgress = Mathf.MoveTowards(_smoothedProgress, targetProgress, blendSmoothSpeed * Time.deltaTime * 0.25f);
            ZoneAtmospherePreset blended = EvaluatePreset(_smoothedProgress);
            ApplyPreset(WithStartBoundaryFog(blended));
        }

        public void ResetToHealthy()
        {
            _manualOverrideProgress = -1f;
            _smoothedProgress = 0f;
            ApplyPreset(WithStartBoundaryFog(healthyPreset));
        }

        private ZoneAtmospherePreset WithStartBoundaryFog(ZoneAtmospherePreset preset)
        {
            if (_manualOverrideProgress >= 0f || swimmerTransform == null || routeStartPoint == null || startBoundaryFogDistance <= 0.1f)
            {
                return preset;
            }

            Vector3 span = routeEndPoint != null
                ? (routeEndPoint.position - routeStartPoint.position).normalized
                : Vector3.forward;
            float distAhead = Vector3.Dot(swimmerTransform.position - routeStartPoint.position, span);
            if (distAhead < startBoundaryFogDistance)
            {
                float edgeFactor = 1f - Mathf.SmoothStep(0f, startBoundaryFogDistance, Mathf.Max(0f, distAhead));
                preset.fogDensity = Mathf.Max(preset.fogDensity, Mathf.Lerp(preset.fogDensity, startBoundaryFogDensity, edgeFactor));
            }
            return preset;
        }

        public void SetManualProgressOverride(float progress01)
        {
            _manualOverrideProgress = Mathf.Clamp01(progress01);
        }

        public void ClearManualOverride()
        {
            _manualOverrideProgress = -1f;
        }

        private float ComputeSpatialProgress()
        {
            if (swimmerTransform == null || routeStartPoint == null || routeEndPoint == null)
            {
                return 0f;
            }

            Vector3 span = routeEndPoint.position - routeStartPoint.position;
            float sqrLen = span.sqrMagnitude;
            if (sqrLen < 0.001f)
            {
                return 0f;
            }

            Vector3 offset = swimmerTransform.position - routeStartPoint.position;
            return Mathf.Clamp01(Vector3.Dot(offset, span) / sqrLen);
        }

        private ZoneAtmospherePreset EvaluatePreset(float progress)
        {
            if (progress <= transitionStartProgress)
            {
                float t = Mathf.InverseLerp(0f, Mathf.Max(0.01f, transitionStartProgress), progress) * 0.25f;
                return ZoneAtmospherePreset.Lerp(healthyPreset, transitionPreset, t);
            }
            if (progress <= degradedStartProgress)
            {
                float t = Mathf.InverseLerp(transitionStartProgress, degradedStartProgress, progress);
                return ZoneAtmospherePreset.Lerp(healthyPreset, transitionPreset, Mathf.Lerp(0.25f, 1f, t));
            }
            else
            {
                float t = Mathf.InverseLerp(degradedStartProgress, 1f, progress);
                return ZoneAtmospherePreset.Lerp(transitionPreset, degradedPreset, t);
            }
        }

        private void ApplyPreset(ZoneAtmospherePreset preset)
        {
            RenderSettings.fogColor = preset.fogColor;
            RenderSettings.fogDensity = preset.fogDensity;
            if (_swimmerCamera != null)
            {
                _swimmerCamera.backgroundColor = preset.fogColor;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = preset.ambientSkyColor;
            RenderSettings.ambientEquatorColor = preset.ambientEquatorColor;
            RenderSettings.ambientGroundColor = preset.ambientGroundColor;

            if (sunDirectionalLight != null)
            {
                sunDirectionalLight.color = preset.sunLightColor;
                sunDirectionalLight.intensity = preset.sunLightIntensity;
            }

            if (suspendedParticles != null)
            {
                var emission = suspendedParticles.emission;
                emission.rateOverTime = preset.particleEmissionRate;

                var main = suspendedParticles.main;
                main.startColor = preset.particleColor;
            }

            if (dynamicVegetationMaterials != null)
            {
                for (int i = 0; i < dynamicVegetationMaterials.Length; i++)
                {
                    Material mat = dynamicVegetationMaterials[i];
                    if (mat == null) continue;
                    if (mat.HasProperty(BaseColorId))
                    {
                        mat.SetColor(BaseColorId, preset.healthyPlantTint);
                    }
                    else if (mat.HasProperty(ColorId))
                    {
                        mat.SetColor(ColorId, preset.healthyPlantTint);
                    }
                }
            }

            if (audioController != null)
            {
                audioController.SetZoneMix(
                    preset.healthyAudioWeight,
                    preset.transitionAudioWeight,
                    preset.degradedAudioWeight);
            }

            float clarity = Mathf.Clamp01(1f - (_smoothedProgress * 0.88f));
            if (seabedCausticsMaterial != null && seabedCausticsMaterial.HasProperty(CausticIntensityId))
            {
                seabedCausticsMaterial.SetFloat(CausticIntensityId, Mathf.Lerp(0.08f, 0.63f, clarity));
            }
            if (godRayMaterial != null && godRayMaterial.HasProperty(GodRayIntensityId))
            {
                godRayMaterial.SetFloat(GodRayIntensityId, Mathf.Lerp(0.06f, 0.85f, clarity));
            }
        }
    }
}
