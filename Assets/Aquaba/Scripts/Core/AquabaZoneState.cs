using System;
using UnityEngine;

namespace Aquaba.Core
{
    /// <summary>
    /// Linear narrative progression stages defined in the Aquaba: Below the Surface PRD.
    /// </summary>
    public enum ExperienceStage
    {
        Arrival = 0,
        Healthy = 1,
        Transition = 2,
        Degraded = 3,
        Evidence = 4
    }

    /// <summary>
    /// Preset visual, particulate, and audio parameters for a single habitat state.
    /// Smoothly interpolated across zones to avoid hard scene cuts.
    /// </summary>
    [Serializable]
    public struct ZoneAtmospherePreset
    {
        [Header("Water & Fog")]
        public Color fogColor;
        [Range(0.005f, 0.25f)]
        public float fogDensity;

        [Header("Lighting")]
        public Color sunLightColor;
        [Range(0f, 3f)]
        public float sunLightIntensity;
        public Color ambientSkyColor;
        public Color ambientEquatorColor;
        public Color ambientGroundColor;

        [Header("Suspended Particles")]
        [Range(0f, 150f)]
        public float particleEmissionRate;
        public Color particleColor;

        [Header("Vegetation Vitality")]
        public Color healthyPlantTint;

        [Header("Audio Mix Weights (0-1)")]
        [Range(0f, 1f)]
        public float healthyAudioWeight;
        [Range(0f, 1f)]
        public float transitionAudioWeight;
        [Range(0f, 1f)]
        public float degradedAudioWeight;

        public static ZoneAtmospherePreset DefaultHealthy => new ZoneAtmospherePreset
        {
            fogColor = new Color(0.05f, 0.34f, 0.38f, 1f),
            fogDensity = 0.085f,
            sunLightColor = new Color(0.75f, 0.96f, 1.0f, 1f),
            sunLightIntensity = 1.45f,
            ambientSkyColor = new Color(0.24f, 0.56f, 0.62f, 1f),
            ambientEquatorColor = new Color(0.12f, 0.35f, 0.40f, 1f),
            ambientGroundColor = new Color(0.06f, 0.16f, 0.15f, 1f),
            particleEmissionRate = 175f,
            particleColor = new Color(0.90f, 0.99f, 1.0f, 0.94f),
            healthyPlantTint = new Color(0.76f, 0.98f, 0.72f, 1f),
            healthyAudioWeight = 1f,
            transitionAudioWeight = 0f,
            degradedAudioWeight = 0f
        };

        public static ZoneAtmospherePreset DefaultTransition => new ZoneAtmospherePreset
        {
            fogColor = new Color(0.13f, 0.28f, 0.25f, 1f),
            fogDensity = 0.135f,
            sunLightColor = new Color(0.72f, 0.80f, 0.70f, 1f),
            sunLightIntensity = 0.90f,
            ambientSkyColor = new Color(0.20f, 0.34f, 0.32f, 1f),
            ambientEquatorColor = new Color(0.14f, 0.22f, 0.19f, 1f),
            ambientGroundColor = new Color(0.08f, 0.11f, 0.09f, 1f),
            particleEmissionRate = 190f,
            particleColor = new Color(0.82f, 0.88f, 0.74f, 0.86f),
            healthyPlantTint = new Color(0.62f, 0.62f, 0.36f, 1f),
            healthyAudioWeight = 0.25f,
            transitionAudioWeight = 0.85f,
            degradedAudioWeight = 0.20f
        };

        public static ZoneAtmospherePreset DefaultDegraded => new ZoneAtmospherePreset
        {
            fogColor = new Color(0.16f, 0.18f, 0.15f, 1f),
            fogDensity = 0.185f,
            sunLightColor = new Color(0.55f, 0.56f, 0.50f, 1f),
            sunLightIntensity = 0.45f,
            ambientSkyColor = new Color(0.16f, 0.18f, 0.16f, 1f),
            ambientEquatorColor = new Color(0.12f, 0.13f, 0.11f, 1f),
            ambientGroundColor = new Color(0.07f, 0.07f, 0.06f, 1f),
            particleEmissionRate = 205f,
            particleColor = new Color(0.70f, 0.66f, 0.56f, 0.82f),
            healthyPlantTint = new Color(0.45f, 0.42f, 0.28f, 1f),
            healthyAudioWeight = 0f,
            transitionAudioWeight = 0.15f,
            degradedAudioWeight = 1f
        };

        public static ZoneAtmospherePreset Lerp(ZoneAtmospherePreset a, ZoneAtmospherePreset b, float t)
        {
            t = Mathf.Clamp01(t);
            return new ZoneAtmospherePreset
            {
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                sunLightColor = Color.Lerp(a.sunLightColor, b.sunLightColor, t),
                sunLightIntensity = Mathf.Lerp(a.sunLightIntensity, b.sunLightIntensity, t),
                ambientSkyColor = Color.Lerp(a.ambientSkyColor, b.ambientSkyColor, t),
                ambientEquatorColor = Color.Lerp(a.ambientEquatorColor, b.ambientEquatorColor, t),
                ambientGroundColor = Color.Lerp(a.ambientGroundColor, b.ambientGroundColor, t),
                particleEmissionRate = Mathf.Lerp(a.particleEmissionRate, b.particleEmissionRate, t),
                particleColor = Color.Lerp(a.particleColor, b.particleColor, t),
                healthyPlantTint = Color.Lerp(a.healthyPlantTint, b.healthyPlantTint, t),
                healthyAudioWeight = Mathf.Lerp(a.healthyAudioWeight, b.healthyAudioWeight, t),
                transitionAudioWeight = Mathf.Lerp(a.transitionAudioWeight, b.transitionAudioWeight, t),
                degradedAudioWeight = Mathf.Lerp(a.degradedAudioWeight, b.degradedAudioWeight, t)
            };
        }
    }
}
