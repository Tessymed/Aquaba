using System;
using System.Collections.Generic;
using System.IO;
using Aquaba.Core;
using Aquaba.Environment;
using Aquaba.Locomotion;
using Aquaba.UI;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace Aquaba.Editor
{
    /// <summary>
    /// Automates Day 1-3 setup for Aquaba: Below the Surface:
    /// Quest 3 OpenXR + Android build configuration, procedural greybox audio/materials/prefabs,
    /// and the full 3-zone + Evidence playable scene.
    /// </summary>
    [InitializeOnLoad]
    public static class AquabaProjectSetup
    {
        private const string ScenePath = "Assets/Aquaba/Scenes/BelowTheSurface.unity";
        private const string InputActionsPath = "Assets/Aquaba/Input/AquabaControls.inputactions";
        private const string AudioFolder = "Assets/Aquaba/Audio";
        private const string MaterialsFolder = "Assets/Aquaba/Materials";
        private const string PrefabsFolder = "Assets/Aquaba/Prefabs";
        private const string SessionKey = "Aquaba_AutoSetup_v5";

        static AquabaProjectSetup()
        {
            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            bool needsBuild = !File.Exists(ScenePath) || !File.ReadAllText(ScenePath).Contains("SetupVersion_v5");
            if (needsBuild)
            {
                SessionState.SetBool(SessionKey, true);
                EditorApplication.delayCall += RunFullSetupSafely;
            }
        }

        private static void RunFullSetupSafely()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            bool needsBuild = !File.Exists(ScenePath) || !File.ReadAllText(ScenePath).Contains("SetupVersion_v5");
            if (needsBuild)
            {
                RunFullSetup();
            }
        }

        [MenuItem("Aquaba/Run Full Day 1-3 Setup (Configure + Build Scene)")]
        public static void RunFullSetup()
        {
            ConfigureQuest3XRAndBuildSettings();
            BuildGreyboxScene();
            Debug.Log("[Aquaba] Full Day 1-3 setup completed. Open BelowTheSurface.unity and press Play to test.");
        }

        [MenuItem("Aquaba/Toggle PC Link XR in Editor")]
        public static void ToggleStandaloneXRInEditor()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perBuildTarget) || perBuildTarget == null)
            {
                Debug.LogWarning("[Aquaba] Run '1. Configure Quest 3 OpenXR & Build Settings' first.");
                return;
            }
            XRGeneralSettings standaloneSettings = perBuildTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone);
            if (standaloneSettings == null) return;
            standaloneSettings.InitManagerOnStart = !standaloneSettings.InitManagerOnStart;
            EditorUtility.SetDirty(standaloneSettings);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Aquaba] Editor PC Link XR (Standalone InitManagerOnStart) is now: {standaloneSettings.InitManagerOnStart}");
        }

        [MenuItem("Aquaba/1. Configure Quest 3 OpenXR & Build Settings")]
        public static void ConfigureQuest3XRAndBuildSettings()
        {
            // Player & Android Settings for Meta Quest 3 (PRD Section 6 & 7)
            PlayerSettings.companyName = "AquabaStudio";
            PlayerSettings.productName = "Aquaba: Below the Surface";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.aquaba.belowthesurface");
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.stereoRenderingPath = StereoRenderingPath.Instancing;
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;

            // Optimize Mobile URP asset for Quest 3 (72Hz target, 2x MSAA, renderScale 1.0)
            var mobileRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            if (mobileRp != null)
            {
                mobileRp.msaaSampleCount = 2;
                mobileRp.renderScale = 1.0f;
                mobileRp.shadowDistance = 35f;
                EditorUtility.SetDirty(mobileRp);
            }

            // XR Plug-in Management: assign OpenXRLoader for Android and Standalone
            EnsureDirectory("Assets/XR");
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perBuildTarget) || perBuildTarget == null)
            {
                perBuildTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(perBuildTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perBuildTarget, true);
            }

            ConfigureLoaderForGroup(perBuildTarget, BuildTargetGroup.Android, true);
            // Keep Standalone OpenXR enabled so Quest Link Play Mode works immediately; toggle via Aquaba > Toggle PC Link XR in Editor for desktop-only.
            ConfigureLoaderForGroup(perBuildTarget, BuildTargetGroup.Standalone, true);

            // Enable OpenXR Meta Quest Support & Touch Plus / Oculus Touch interaction profiles
            ConfigureOpenXRFeatures(BuildTargetGroup.Android);
            ConfigureOpenXRFeatures(BuildTargetGroup.Standalone);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Aquaba] Configured Quest 3 OpenXR, Android ARM64/IL2CPP, and Mobile URP settings.");
        }

        private static void ConfigureLoaderForGroup(XRGeneralSettingsPerBuildTarget perBuildTarget, BuildTargetGroup group, bool initOnStart)
        {
            if (!perBuildTarget.HasSettingsForBuildTarget(group))
            {
                perBuildTarget.CreateDefaultSettingsForBuildTarget(group);
            }
            if (!perBuildTarget.HasManagerSettingsForBuildTarget(group))
            {
                perBuildTarget.CreateDefaultManagerSettingsForBuildTarget(group);
            }

            XRGeneralSettings generalSettings = perBuildTarget.SettingsForBuildTarget(group);
            if (generalSettings != null)
            {
                generalSettings.InitManagerOnStart = initOnStart;
                EditorUtility.SetDirty(generalSettings);
            }

            XRManagerSettings managerSettings = perBuildTarget.ManagerSettingsForBuildTarget(group);
            if (managerSettings != null)
            {
                string loaderType = typeof(OpenXRLoader).FullName;
                if (!XRPackageMetadataStore.IsLoaderAssigned(loaderType, group))
                {
                    XRPackageMetadataStore.AssignLoader(managerSettings, loaderType, group);
                }
                EditorUtility.SetDirty(managerSettings);
            }
            EditorUtility.SetDirty(perBuildTarget);
        }

        private static void ConfigureOpenXRFeatures(BuildTargetGroup group)
        {
            FeatureHelpers.RefreshFeatures(group);

            var openXrSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXrSettings != null)
            {
                openXrSettings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
                EditorUtility.SetDirty(openXrSettings);
            }

            EnableFeature(group, MetaQuestTouchPlusControllerProfile.featureId);
            EnableFeature(group, OculusTouchControllerProfile.featureId);

            if (group == BuildTargetGroup.Android)
            {
                EnableFeature(group, MetaQuestFeature.featureId);
            }
        }

        private static void EnableFeature(BuildTargetGroup group, string featureId)
        {
            var feature = FeatureHelpers.GetFeatureWithIdForBuildTarget(group, featureId);
            if (feature != null)
            {
                feature.enabled = true;
                EditorUtility.SetDirty(feature);
            }
        }

        [MenuItem("Aquaba/2. Build Greybox Experience Scene (BelowTheSurface)")]
        public static void BuildGreyboxScene()
        {
            EnsureDirectory("Assets/Aquaba/Scenes");
            EnsureDirectory(AudioFolder);
            EnsureDirectory(MaterialsFolder);
            EnsureDirectory(PrefabsFolder);

            // Generate procedural placeholder audio clips so Day 1 has working ambience
            AudioClip healthyClip = CreateOrLoadProceduralWav("HealthyAmbience.wav", 6.0f, 110f, true);
            AudioClip transitionClip = CreateOrLoadProceduralWav("TransitionAmbience.wav", 6.0f, 82f, false);
            AudioClip degradedClip = CreateOrLoadProceduralWav("DegradedAmbience.wav", 6.0f, 58f, false);
            AudioClip swimFlowClip = CreateOrLoadProceduralWav("SwimFlow.wav", 3.0f, 160f, false);

            // Shared URP materials (PRD Section 6 & 7: reuse materials, GPU instancing)
            Material riverbedHealthyMat = CreateOrLoadMaterial("Mat_Riverbed_Healthy", new Color(0.28f, 0.36f, 0.28f), 0.15f);
            Material riverbedDegradedMat = CreateOrLoadMaterial("Mat_Riverbed_Degraded", new Color(0.22f, 0.19f, 0.16f), 0.1f);
            Material rockMat = CreateOrLoadMaterial("Mat_Rock", new Color(0.32f, 0.34f, 0.33f), 0.2f);
            Material woodMat = CreateOrLoadMaterial("Mat_RootWood", new Color(0.30f, 0.22f, 0.14f), 0.15f);
            Material plantDynamicMat = CreateOrLoadMaterial("Mat_AquaticPlant_Dynamic", new Color(0.22f, 0.68f, 0.34f), 0.25f);
            Material plantDamagedMat = CreateOrLoadMaterial("Mat_AquaticPlant_Damaged", new Color(0.36f, 0.33f, 0.21f), 0.1f);
            Material fishMat = CreateOrLoadMaterial("Mat_Fish_Freshwater", new Color(0.86f, 0.62f, 0.24f), 0.55f);
            Material plasticMat = CreateOrLoadMaterial("Mat_Waste_Plastic", new Color(0.75f, 0.85f, 0.92f), 0.7f);
            Material wasteDarkMat = CreateOrLoadMaterial("Mat_Waste_Debris", new Color(0.35f, 0.26f, 0.22f), 0.25f);
            Material netMat = CreateOrLoadMaterial("Mat_Waste_FishingNet", new Color(0.55f, 0.62f, 0.56f), 0.15f);
            Material waterSurfaceMat = CreateOrLoadTransparentMaterial("Mat_WaterSurface", new Color(0.18f, 0.56f, 0.64f, 0.38f));
            Material handMat = CreateOrLoadMaterial("Mat_ControllerGuide", new Color(0.72f, 0.88f, 0.94f), 0.4f);
            Material rayMat = CreateOrLoadTransparentMaterial("Mat_RayLine", new Color(0.55f, 0.95f, 0.98f, 0.75f));

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(InputActionsPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh();

            // Load InputActionAsset & InputActionReferences from AquabaControls.inputactions
            InputActionAsset inputAsset = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
            Dictionary<string, InputActionReference> actions = LoadInputActionMap();

            // Create fresh scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ZoneAtmospherePreset.DefaultHealthy.fogColor;
            RenderSettings.fogDensity = ZoneAtmospherePreset.DefaultHealthy.fogDensity;

            // 1. Lighting & Atmosphere
            GameObject sunObj = new GameObject("SunDirectionalLight");
            Light sunLight = sunObj.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(0.75f, 0.96f, 1.0f);
            sunLight.intensity = 1.45f;
            sunLight.shadows = LightShadows.Soft;
            sunObj.transform.rotation = Quaternion.Euler(58f, -25f, 0f);

            // Water surface ceiling plane (at Y = 7.5)
            GameObject waterCeiling = GameObject.CreatePrimitive(PrimitiveType.Quad);
            waterCeiling.name = "WaterSurfaceCeiling";
            waterCeiling.transform.position = new Vector3(0f, 7.5f, 38f);
            waterCeiling.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // faces downward so visible from underwater
            waterCeiling.transform.localScale = new Vector3(32f, 95f, 1f);
            waterCeiling.GetComponent<Renderer>().sharedMaterial = waterSurfaceMat;
            UnityEngine.Object.DestroyImmediate(waterCeiling.GetComponent<Collider>());

            // Suspended underwater particulate system (PRD Section 5: 1 conservative particle system)
            GameObject particleObj = new GameObject("SuspendedWaterParticles");
            particleObj.transform.position = new Vector3(0f, 3.5f, 38f);
            ParticleSystem ps = particleObj.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.maxParticles = 160;
            main.startLifetime = 8f;
            main.startSpeed = 0.08f;
            main.startSize = 0.045f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(18f, 6.5f, 82f);
            var psRenderer = particleObj.GetComponent<ParticleSystemRenderer>();
            Material particleMat = CreateOrLoadTransparentMaterial("Mat_WaterMotes", new Color(0.8f, 0.95f, 0.92f, 0.45f));
            psRenderer.sharedMaterial = particleMat;

            // 2. XR Origin + Mission: ISS Underwater Swim Rig
            GameObject xrOriginObj = BuildXROriginRig(inputAsset, actions, handMat, rayMat, out Camera xrCamera, out Transform leftHand, out Transform rightHand);
            UnderwaterSwimLocomotion swimLocomotion = xrOriginObj.GetComponent<UnderwaterSwimLocomotion>();

            // 3. EventSystem with XRUIInputModule
            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<XRUIInputModule>();

            // 4. Route Markers & Experience Managers
            GameObject managersRoot = new GameObject("AquabaManagers");
            GameObject setupMarker = new GameObject("SetupVersion_v5");
            setupMarker.transform.SetParent(managersRoot.transform, false);
            GameObject routeStart = new GameObject("RouteStartPoint");
            routeStart.transform.SetParent(managersRoot.transform);
            routeStart.transform.position = new Vector3(0f, 2.2f, 2f);

            GameObject routeEnd = new GameObject("RouteEndPoint");
            routeEnd.transform.SetParent(managersRoot.transform);
            routeEnd.transform.position = new Vector3(0f, 2.4f, 66f);

            // Audio Controller
            AquabaAudioController audioCtrl = managersRoot.AddComponent<AquabaAudioController>();
            AudioSource healthySrc = CreateLoopingAudioSource(managersRoot, "Audio_HealthyAmbience", healthyClip);
            AudioSource transSrc = CreateLoopingAudioSource(managersRoot, "Audio_TransitionAmbience", transitionClip);
            AudioSource degradedSrc = CreateLoopingAudioSource(managersRoot, "Audio_DegradedAmbience", degradedClip);
            AudioSource swimSrc = CreateLoopingAudioSource(managersRoot, "Audio_SwimFlow", swimFlowClip);

            SetSerializedField(audioCtrl, "healthyAmbienceSource", healthySrc);
            SetSerializedField(audioCtrl, "transitionAmbienceSource", transSrc);
            SetSerializedField(audioCtrl, "degradedAmbienceSource", degradedSrc);
            SetSerializedField(audioCtrl, "swimFlowSource", swimSrc);
            SetSerializedField(audioCtrl, "swimLocomotion", swimLocomotion);

            // Environment Zone Controller
            EnvironmentZoneController envCtrl = managersRoot.AddComponent<EnvironmentZoneController>();
            SetSerializedField(envCtrl, "swimmerTransform", xrCamera.transform);
            SetSerializedField(envCtrl, "routeStartPoint", routeStart.transform);
            SetSerializedField(envCtrl, "routeEndPoint", routeEnd.transform);
            SetSerializedField(envCtrl, "sunDirectionalLight", sunLight);
            SetSerializedField(envCtrl, "suspendedParticles", ps);
            SetSerializedField(envCtrl, "dynamicVegetationMaterials", new[] { plantDynamicMat });
            SetSerializedField(envCtrl, "audioController", audioCtrl);

            // Experience Manager
            AquabaExperienceManager expMgr = managersRoot.AddComponent<AquabaExperienceManager>();
            SetSerializedField(expMgr, "swimLocomotion", swimLocomotion);
            SetSerializedField(expMgr, "environmentController", envCtrl);
            SetSerializedField(expMgr, "startSpawnPoint", routeStart.transform);
            SetSerializedField(expMgr, "inputActionAsset", inputAsset);
            SetSerializedField(expMgr, "pauseMenuAction", GetAction(actions, "PauseMenu"));
            SetSerializedField(expMgr, "recenterAction", GetAction(actions, "Recenter"));

            // 5. Build HUD & Fade Overlay
            AquabaHUDController hudCtrl = BuildHUD(managersRoot.transform, xrCamera.transform, expMgr, swimLocomotion);
            SetSerializedField(expMgr, "hudController", hudCtrl);

            // 6. Build 3 Spatial Habitat Zones + River Corridor + Wildlife + Waste + Evidence Endpoint
            GameObject worldRoot = new GameObject("Environment_RiverCorridor");
            BuildRiverCorridor(worldRoot.transform, riverbedHealthyMat, riverbedDegradedMat, rockMat, woodMat);
            BuildVegetationAndPollution(worldRoot.transform, plantDynamicMat, plantDamagedMat, plasticMat, wasteDarkMat, netMat);
            BuildAmbientFish(worldRoot.transform, fishMat);
            BuildZoneTriggers(worldRoot.transform, expMgr);

            EvidenceStationController evidenceCtrl = BuildEvidenceStation(worldRoot.transform, expMgr, xrCamera);
            SetSerializedField(expMgr, "evidenceStation", evidenceCtrl);

            // Save Scene and add to Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScene(ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Aquaba] Built greybox scene at {ScenePath} and added to EditorBuildSettings.");
        }

        private static GameObject BuildXROriginRig(
            InputActionAsset inputAsset,
            Dictionary<string, InputActionReference> actions,
            Material handMat,
            Material rayMat,
            out Camera xrCamera,
            out Transform leftHandTransform,
            out Transform rightHandTransform)
        {
            GameObject interactionMgrObj = new GameObject("XR Interaction Manager");
            XRInteractionManager interactionMgr = interactionMgrObj.AddComponent<XRInteractionManager>();

            GameObject rigObj = new GameObject("XR Origin (XR Rig)");
            XROrigin xrOrigin = rigObj.AddComponent<XROrigin>();
            xrOrigin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;

            // InputActionManager enables all InputActionReferences (HMD pose, controller poses, triggers, sticks)
            InputActionManager inputActionMgr = rigObj.AddComponent<InputActionManager>();
            if (inputAsset != null)
            {
                inputActionMgr.actionAssets = new List<InputActionAsset> { inputAsset };
            }

            GameObject cameraOffset = new GameObject("Camera Offset");
            cameraOffset.transform.SetParent(rigObj.transform, false);
            xrOrigin.CameraFloorOffsetObject = cameraOffset;

            // Main XR Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            camObj.transform.SetParent(cameraOffset.transform, false);
            xrCamera = camObj.AddComponent<Camera>();
            xrCamera.nearClipPlane = 0.08f;
            xrCamera.farClipPlane = 120f;
            xrCamera.backgroundColor = new Color(0.05f, 0.34f, 0.38f, 1f);
            xrCamera.clearFlags = CameraClearFlags.SolidColor;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();

            // Small trigger collider on Main Camera so ZoneTriggerVolumes detect head entry
            SphereCollider headCol = camObj.AddComponent<SphereCollider>();
            headCol.isTrigger = true;
            headCol.radius = 0.25f;
            Rigidbody headRb = camObj.AddComponent<Rigidbody>();
            headRb.isKinematic = true;
            headRb.useGravity = false;

            var hmdDriver = camObj.AddComponent<TrackedPoseDriver>();
            hmdDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            hmdDriver.ignoreTrackingState = true;
            hmdDriver.positionInput = CreateDirectPoseProperty("HMD Position", "Vector3", "<XRHMD>/centerEyePosition");
            hmdDriver.rotationInput = CreateDirectPoseProperty("HMD Rotation", "Quaternion", "<XRHMD>/centerEyeRotation");
            hmdDriver.trackingStateInput = CreateDirectPoseProperty("HMD Tracking State", "Integer", "<XRHMD>/trackingState");
            xrOrigin.Camera = xrCamera;

            // Left & Right Controllers
            leftHandTransform = CreateControllerNode(
                "Left Controller",
                cameraOffset.transform,
                interactionMgr,
                "LeftHand",
                handMat,
                rayMat,
                new Vector3(-0.22f, -0.15f, 0.35f));

            rightHandTransform = CreateControllerNode(
                "Right Controller",
                cameraOffset.transform,
                interactionMgr,
                "RightHand",
                handMat,
                rayMat,
                new Vector3(0.22f, -0.15f, 0.35f));

            // Mission: ISS-style Free-Flowing Underwater Swim Locomotion
            UnderwaterSwimLocomotion swim = rigObj.AddComponent<UnderwaterSwimLocomotion>();
            SetSerializedField(swim, "xrOrigin", xrOrigin);
            SetSerializedField(swim, "headTransform", camObj.transform);
            SetSerializedField(swim, "leftControllerTransform", leftHandTransform);
            SetSerializedField(swim, "rightControllerTransform", rightHandTransform);
            SetSerializedField(swim, "inputActionAsset", inputAsset);
            SetSerializedField(swim, "swimMoveAction", GetAction(actions, "SwimMove"));
            SetSerializedField(swim, "turnAndVerticalAction", GetAction(actions, "TurnAndVertical"));
            SetSerializedField(swim, "swimAscendAction", GetAction(actions, "SwimAscend"));
            SetSerializedField(swim, "swimDescendAction", GetAction(actions, "SwimDescend"));
            SetSerializedField(swim, "swimBoostAction", GetAction(actions, "SwimBoost"));

            return rigObj;
        }

        private static Transform CreateControllerNode(
            string name,
            Transform parent,
            XRInteractionManager interactionMgr,
            string handTag,
            Material handMat,
            Material rayMat,
            Vector3 defaultLocalPos)
        {
            GameObject ctrlObj = new GameObject(name);
            ctrlObj.transform.SetParent(parent, false);
            ctrlObj.transform.localPosition = defaultLocalPos;

            var driver = ctrlObj.AddComponent<TrackedPoseDriver>();
            driver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            driver.ignoreTrackingState = true;
            driver.positionInput = CreateDirectPoseProperty($"{handTag} Position", "Vector3",
                $"<XRController>{{{handTag}}}/pointerPosition");
            driver.rotationInput = CreateDirectPoseProperty($"{handTag} Rotation", "Quaternion",
                $"<XRController>{{{handTag}}}/pointerRotation");
            driver.trackingStateInput = CreateDirectPoseProperty($"{handTag} Tracking State", "Integer",
                $"<XRController>{{{handTag}}}/trackingState");

            // Subtle greybox controller/glove indicator
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "ControllerVisual";
            visual.transform.SetParent(ctrlObj.transform, false);
            visual.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            visual.transform.localScale = new Vector3(0.045f, 0.065f, 0.045f);
            visual.GetComponent<Renderer>().sharedMaterial = handMat;
            UnityEngine.Object.DestroyImmediate(visual.GetComponent<Collider>());

            // UI Pointer Ray Interactor
            XRRayInteractor ray = ctrlObj.AddComponent<XRRayInteractor>();
            ray.interactionManager = interactionMgr;
            ray.enableUIInteraction = true;
            ray.maxRaycastDistance = 12f;

            ConfigureDirectTriggerReader(ray.selectInput, $"{handTag} Select", handTag);
            ConfigureDirectTriggerReader(ray.uiPressInput, $"{handTag} UI Press", handTag);

            LineRenderer line = ctrlObj.AddComponent<LineRenderer>();
            // XRInteractorLineVisual supplies world-space points, so LineRenderer must use world space.
            line.useWorldSpace = true;
            line.startWidth = 0.005f;
            line.endWidth = 0.002f;
            line.sharedMaterial = rayMat;

            XRInteractorLineVisual lineVisual = ctrlObj.AddComponent<XRInteractorLineVisual>();
            lineVisual.lineWidth = 0.004f;
            lineVisual.lineLength = 8f;
            lineVisual.stopLineAtFirstRaycastHit = true;

            Gradient idleGrad = new Gradient();
            idleGrad.SetKeys(
                new[] { new GradientColorKey(new Color(0.55f, 0.92f, 0.96f), 0f), new GradientColorKey(new Color(0.55f, 0.92f, 0.96f), 1f) },
                new[] { new GradientAlphaKey(0.65f, 0f), new GradientAlphaKey(0f, 1f) });
            lineVisual.invalidColorGradient = idleGrad;

            Gradient hoverGrad = new Gradient();
            hoverGrad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 1f, 0.95f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 1f) });
            lineVisual.validColorGradient = hoverGrad;

            return ctrlObj.transform;
        }

        private static InputActionProperty CreateDirectPoseProperty(string actionName, string controlType, params string[] bindingPaths)
        {
            var action = new InputAction(actionName, InputActionType.Value, expectedControlType: controlType);
            foreach (string path in bindingPaths)
            {
                action.AddBinding(path);
            }
            return new InputActionProperty(action);
        }

        private static void ConfigureDirectTriggerReader(XRInputButtonReader reader, string actionName, string handTag)
        {
            reader.inputSourceMode = XRInputButtonReader.InputSourceMode.InputAction;
            var performed = new InputAction(actionName, InputActionType.Button);
            performed.AddBinding($"<XRController>{{{handTag}}}/{{TriggerButton}}");
            performed.AddBinding($"<XRController>{{{handTag}}}/triggerPressed");
            reader.inputActionPerformed = performed;

            var value = new InputAction($"{actionName} Value", InputActionType.Value, expectedControlType: "Axis");
            value.AddBinding($"<XRController>{{{handTag}}}/trigger");
            reader.inputActionValue = value;
        }

        private static AquabaHUDController BuildHUD(
            Transform parent,
            Transform headTransform,
            AquabaExperienceManager expMgr,
            UnderwaterSwimLocomotion swim)
        {
            GameObject hudObj = new GameObject("AquabaHUD");
            hudObj.transform.SetParent(parent, false);
            AquabaHUDController hudCtrl = hudObj.AddComponent<AquabaHUDController>();

            // 1. Arrival Orientation Panel
            Camera xrCam = headTransform.GetComponent<Camera>();
            GameObject arrivalCanvas = CreateWorldSpaceCanvas("ArrivalCanvas", hudObj.transform, new Vector2(900, 560), 0.0022f, xrCam, true);
            arrivalCanvas.transform.position = new Vector3(0f, 2.15f, 4.2f);
            AddPanelBackground(arrivalCanvas.transform, new Color(0.04f, 0.14f, 0.18f, 0.92f));

            CreateUIText(arrivalCanvas.transform, "Title", "AQUABA: BELOW THE SURFACE", 44, FontStyle.Bold,
                new Vector2(0, 195), new Vector2(820, 70), new Color(0.75f, 0.96f, 0.95f));

            string instructions =
                "Explore a freshwater habitat in free-flowing 3D underwater flight.\n\n" +
                "• Left Stick (or WASD): Swim in 3D along your left controller aim\n" +
                "• Right Stick Left/Right: Snap / Smooth Turn\n" +
                "• B / A (or Right Stick Up/Down, Space / Ctrl): Ascend & Dive\n" +
                "• Left Grip (or Shift): Gentle swim surge   • Menu / P: Pause & Comfort";

            CreateUIText(arrivalCanvas.transform, "Body", instructions, 24, FontStyle.Normal,
                new Vector2(0, 20), new Vector2(800, 240), Color.white);

            Button startBtn = CreateUIButton(arrivalCanvas.transform, "StartButton", "BEGIN SWIM",
                new Vector2(0, -175), new Vector2(320, 78), new Color(0.14f, 0.56f, 0.52f));

            // 2. Pause & Comfort Menu Panel
            GameObject pauseCanvas = CreateWorldSpaceCanvas("PauseMenuCanvas", hudObj.transform, new Vector2(820, 600), 0.0022f, xrCam, true);
            AddPanelBackground(pauseCanvas.transform, new Color(0.05f, 0.12f, 0.16f, 0.94f));

            CreateUIText(pauseCanvas.transform, "PauseTitle", "COMFORT & EXPERIENCE MENU", 36, FontStyle.Bold,
                new Vector2(0, 230), new Vector2(740, 60), new Color(0.75f, 0.96f, 0.95f));
            Text stageLabel = CreateUIText(pauseCanvas.transform, "StageStatus", "Stage: Arrival", 22, FontStyle.Italic,
                new Vector2(0, 175), new Vector2(700, 40), new Color(0.8f, 0.9f, 0.9f));

            Button resumeBtn = CreateUIButton(pauseCanvas.transform, "ResumeButton", "RESUME SWIM",
                new Vector2(0, 100), new Vector2(460, 64), new Color(0.14f, 0.56f, 0.52f));
            Button recenterBtn = CreateUIButton(pauseCanvas.transform, "RecenterButton", "RECENTER VIEW",
                new Vector2(0, 20), new Vector2(460, 60), new Color(0.18f, 0.36f, 0.44f));
            Button turnBtn = CreateUIButton(pauseCanvas.transform, "TurnModeButton", "Turn: Snap (30 deg)",
                new Vector2(0, -60), new Vector2(460, 60), new Color(0.18f, 0.36f, 0.44f));
            Button aimBtn = CreateUIButton(pauseCanvas.transform, "AimModeButton", "Swim Aim: Left Controller",
                new Vector2(0, -140), new Vector2(460, 60), new Color(0.18f, 0.36f, 0.44f));
            Button restartBtn = CreateUIButton(pauseCanvas.transform, "RestartButton", "RESTART EXPERIENCE",
                new Vector2(0, -225), new Vector2(460, 64), new Color(0.55f, 0.24f, 0.22f));

            pauseCanvas.SetActive(false);

            // 3. Head-locked Fade Overlay for clean Arrival & Restart transitions
            GameObject fadeCanvasObj = CreateWorldSpaceCanvas("FadeCanvas", headTransform, new Vector2(100, 100), 0.02f, xrCam, false);
            fadeCanvasObj.GetComponent<Canvas>().sortingOrder = 100;
            fadeCanvasObj.transform.localPosition = new Vector3(0f, 0f, 0.25f);
            fadeCanvasObj.transform.localRotation = Quaternion.identity;
            Image fadeImg = AddPanelBackground(fadeCanvasObj.transform, Color.black);
            fadeImg.raycastTarget = false;
            CanvasGroup fadeGroup = fadeCanvasObj.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;
            fadeGroup.interactable = false;

            SetSerializedField(hudCtrl, "experienceManager", expMgr);
            SetSerializedField(hudCtrl, "swimLocomotion", swim);
            SetSerializedField(hudCtrl, "headTransform", headTransform);
            SetSerializedField(hudCtrl, "arrivalPanel", arrivalCanvas);
            SetSerializedField(hudCtrl, "startButton", startBtn);
            SetSerializedField(hudCtrl, "pausePanel", pauseCanvas);
            SetSerializedField(hudCtrl, "resumeButton", resumeBtn);
            SetSerializedField(hudCtrl, "recenterButton", recenterBtn);
            SetSerializedField(hudCtrl, "restartButton", restartBtn);
            SetSerializedField(hudCtrl, "toggleTurnModeButton", turnBtn);
            SetSerializedField(hudCtrl, "turnModeLabel", turnBtn.GetComponentInChildren<Text>());
            SetSerializedField(hudCtrl, "toggleAimModeButton", aimBtn);
            SetSerializedField(hudCtrl, "aimModeLabel", aimBtn.GetComponentInChildren<Text>());
            SetSerializedField(hudCtrl, "stageStatusLabel", stageLabel);
            SetSerializedField(hudCtrl, "fadeCanvasGroup", fadeGroup);

            return hudCtrl;
        }

        private static void BuildRiverCorridor(
            Transform root,
            Material healthyBedMat,
            Material degradedBedMat,
            Material rockMat,
            Material woodMat)
        {
            // Modular riverbed sections (PRD Section 5: 1 riverbed section repeated, 3-5 rock forms, 1 root/branch landmark)
            GameObject bedPrefab = CreateRiverbedSectionPrefab(healthyBedMat);
            for (int i = 0; i < 4; i++)
            {
                GameObject section = (GameObject)PrefabUtility.InstantiatePrefab(bedPrefab, root);
                section.name = $"Riverbed_Section_{i}";
                section.transform.position = new Vector3(0f, 0f, i * 20f + 10f);
                if (i >= 2)
                {
                    section.GetComponent<Renderer>().sharedMaterial = degradedBedMat;
                }
            }

            // Gentle invisible riverbank walls to keep swimmers in the river corridor
            CreateRiverbankWall(root, "BankWall_Left", new Vector3(-9.5f, 4f, 38f), new Vector3(1f, 9f, 92f));
            CreateRiverbankWall(root, "BankWall_Right", new Vector3(9.5f, 4f, 38f), new Vector3(1f, 9f, 92f));
            CreateRiverbankWall(root, "BankWall_Back", new Vector3(0f, 4f, -3f), new Vector3(20f, 9f, 1f));
            CreateRiverbankWall(root, "BankWall_End", new Vector3(0f, 4f, 78f), new Vector3(20f, 9f, 1f));

            // Rock clusters repeated along both banks (healthy through degraded)
            GameObject rockPrefab = CreateRockPrefab(rockMat);
            Vector3[] rockPositions =
            {
                new Vector3(-5.2f, 0.5f, 7f), new Vector3(5.8f, 0.7f, 10f), new Vector3(-4.5f, 0.4f, 18f),
                new Vector3(4.9f, 0.6f, 24f), new Vector3(-6.0f, 0.8f, 33f), new Vector3(5.4f, 0.5f, 40f),
                new Vector3(-5.0f, 0.6f, 52f), new Vector3(5.7f, 0.7f, 59f), new Vector3(-4.2f, 0.4f, 65f)
            };
            for (int i = 0; i < rockPositions.Length; i++)
            {
                GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(rockPrefab, root);
                rock.name = $"Rock_{i}";
                rock.transform.position = rockPositions[i];
                rock.transform.rotation = Quaternion.Euler(0f, i * 47f, 0f);
                float s = 0.85f + (i % 3) * 0.45f;
                rock.transform.localScale = new Vector3(s * 1.4f, s * 0.85f, s * 1.1f);
            }

            // Signature Root / Submerged Branch Landmark in Healthy Zone (PRD Section 5)
            GameObject rootLandmark = new GameObject("Landmark_SubmergedRoot");
            rootLandmark.transform.SetParent(root, false);
            rootLandmark.transform.position = new Vector3(-2.6f, 2.3f, 15f);
            CreateWoodSegment(rootLandmark.transform, woodMat, Vector3.zero, new Vector3(15f, 25f, 65f), new Vector3(0.42f, 3.8f, 0.42f));
            CreateWoodSegment(rootLandmark.transform, woodMat, new Vector3(1.4f, 0.6f, 0.8f), new Vector3(-25f, 15f, 42f), new Vector3(0.24f, 2.2f, 0.24f));
            CreateWoodSegment(rootLandmark.transform, woodMat, new Vector3(0.8f, -0.9f, -0.6f), new Vector3(30f, -20f, 50f), new Vector3(0.22f, 1.9f, 0.22f));
        }

        private static void BuildVegetationAndPollution(
            Transform root,
            Material plantDynamicMat,
            Material plantDamagedMat,
            Material plasticMat,
            Material wasteDarkMat,
            Material netMat)
        {
            // Healthy Zone Vegetation (Z = 4..28): dense, varied scale
            GameObject plantPrefab = CreatePlantPrefab(plantDynamicMat);
            for (int i = 0; i < 28; i++)
            {
                float z = 4f + i * 0.85f + (i % 3) * 0.2f;
                float x = ((i % 2 == 0) ? -1f : 1f) * (1.8f + (i * 1.37f) % 5.2f);
                GameObject plant = (GameObject)PrefabUtility.InstantiatePrefab(plantPrefab, root);
                plant.name = $"HealthyPlant_{i}";
                plant.transform.position = new Vector3(x, 0.1f, z);
                plant.transform.rotation = Quaternion.Euler(0f, i * 53f, 0f);
                float h = 0.85f + (i % 4) * 0.35f;
                plant.transform.localScale = new Vector3(0.9f, h, 0.9f);
            }

            // Transition Zone Vegetation (Z = 29..46): sparser, mixed
            for (int i = 0; i < 8; i++)
            {
                float z = 30f + i * 2.1f;
                float x = ((i % 2 == 0) ? -1f : 1f) * (2.6f + (i % 3) * 1.4f);
                GameObject plant = (GameObject)PrefabUtility.InstantiatePrefab(plantPrefab, root);
                plant.name = $"TransitionPlant_{i}";
                plant.transform.position = new Vector3(x, 0.1f, z);
                plant.transform.localScale = new Vector3(0.75f, 0.65f, 0.75f);
            }

            // Degraded Zone Sparse Damaged Vegetation (Z = 48..66)
            for (int i = 0; i < 5; i++)
            {
                float z = 49f + i * 3.5f;
                float x = ((i % 2 == 0) ? -3.4f : 3.8f);
                GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stalk.name = $"DamagedPlant_{i}";
                stalk.transform.SetParent(root, false);
                stalk.transform.position = new Vector3(x, 0.45f, z);
                stalk.transform.rotation = Quaternion.Euler(28f, i * 60f, 18f);
                stalk.transform.localScale = new Vector3(0.14f, 0.55f, 0.14f);
                stalk.GetComponent<Renderer>().sharedMaterial = plantDamagedMat;
            }

            // Pollution Focal Clusters (PRD Section 5: bottle, bag/wrapper, fishing net/line, 1-2 domestic waste objects)
            // Transition first warning bottle cluster (Z = 35)
            CreateWasteCluster(root, "WasteCluster_EarlyCue", new Vector3(1.6f, 0.35f, 35f), plasticMat, wasteDarkMat, netMat, false);
            // Degraded primary focal clusters (Z = 50, 56, 62)
            CreateWasteCluster(root, "WasteCluster_Degraded_01", new Vector3(-1.4f, 0.35f, 51f), plasticMat, wasteDarkMat, netMat, true);
            CreateWasteCluster(root, "WasteCluster_Degraded_02", new Vector3(1.8f, 0.35f, 57f), plasticMat, wasteDarkMat, netMat, true);
            CreateWasteCluster(root, "WasteCluster_Degraded_03", new Vector3(-0.4f, 0.35f, 62f), plasticMat, wasteDarkMat, netMat, true);
        }

        private static void BuildAmbientFish(Transform root, Material fishMat)
        {
            GameObject fishPrefab = CreateFishPrefab(fishMat);

            // 3 thriving fish loops in Healthy Zone
            CreateFishLoop(root, fishPrefab, "FishLoop_Healthy_1", new Vector3(0f, 2.3f, 12f), 4.2f, 1.15f);
            CreateFishLoop(root, fishPrefab, "FishLoop_Healthy_2", new Vector3(1.5f, 3.2f, 18f), 3.4f, 0.95f);
            CreateFishLoop(root, fishPrefab, "FishLoop_Healthy_3", new Vector3(-1.8f, 1.8f, 22f), 3.0f, 1.05f);

            // 1 solitary slow fish in Degraded Zone (clear contrast)
            CreateFishLoop(root, fishPrefab, "FishLoop_Degraded_Lone", new Vector3(2.2f, 2.0f, 55f), 2.5f, 0.65f);
        }

        private static void CreateFishLoop(Transform root, GameObject fishPrefab, string name, Vector3 center, float radius, float speed)
        {
            GameObject loopObj = new GameObject(name);
            loopObj.transform.SetParent(root, false);
            loopObj.transform.position = center;

            Transform[] pts = new Transform[4];
            Vector3[] offsets =
            {
                new Vector3(radius, 0.2f, 0f),
                new Vector3(0f, -0.25f, radius),
                new Vector3(-radius, 0.15f, 0f),
                new Vector3(0f, 0.3f, -radius)
            };

            for (int i = 0; i < 4; i++)
            {
                GameObject wp = new GameObject($"WP_{i}");
                wp.transform.SetParent(loopObj.transform, false);
                wp.transform.localPosition = offsets[i];
                pts[i] = wp.transform;
            }

            GameObject fish = (GameObject)PrefabUtility.InstantiatePrefab(fishPrefab, loopObj.transform);
            fish.transform.position = pts[0].position;
            FishWaypointSwim swim = fish.GetComponent<FishWaypointSwim>();
            swim.SetWaypoints(pts);
            SetSerializedField(swim, "swimSpeed", speed);
        }

        private static void BuildZoneTriggers(Transform root, AquabaExperienceManager expMgr)
        {
            CreateZoneTrigger(root, "Trigger_Healthy", ExperienceStage.Healthy, new Vector3(0f, 3.5f, 12f), new Vector3(18f, 8f, 20f), expMgr);
            CreateZoneTrigger(root, "Trigger_Transition", ExperienceStage.Transition, new Vector3(0f, 3.5f, 36f), new Vector3(18f, 8f, 20f), expMgr);
            CreateZoneTrigger(root, "Trigger_Degraded", ExperienceStage.Degraded, new Vector3(0f, 3.5f, 56f), new Vector3(18f, 8f, 16f), expMgr);
            CreateZoneTrigger(root, "Trigger_Evidence", ExperienceStage.Evidence, new Vector3(0f, 3.5f, 69f), new Vector3(18f, 8f, 10f), expMgr);
        }

        private static EvidenceStationController BuildEvidenceStation(Transform root, AquabaExperienceManager expMgr, Camera xrCamera)
        {
            GameObject stationObj = new GameObject("EvidenceEndpointStation");
            stationObj.transform.SetParent(root, false);
            stationObj.transform.position = new Vector3(0f, 2.5f, 72.5f);

            GameObject canvasObj = CreateWorldSpaceCanvas("EvidenceCanvas", stationObj.transform, new Vector2(1280, 820), 0.0026f, xrCamera, true);
            canvasObj.transform.localPosition = Vector3.zero;
            AddPanelBackground(canvasObj.transform, new Color(0.05f, 0.08f, 0.10f, 0.95f));

            Text title = CreateUIText(canvasObj.transform, "Title", "REAL-WORLD EVIDENCE  |  CONNECT TO REALITY", 34, FontStyle.Bold,
                new Vector2(0, 355), new Vector2(1180, 56), new Color(0.75f, 0.96f, 0.95f));

            GameObject mediaObj = new GameObject("MediaDisplay");
            mediaObj.transform.SetParent(canvasObj.transform, false);
            RawImage mediaImg = mediaObj.AddComponent<RawImage>();
            RectTransform mediaRt = mediaImg.rectTransform;
            mediaRt.anchoredPosition = new Vector2(0, 75);
            mediaRt.sizeDelta = new Vector2(960, 440);

            Text counter = CreateUIText(canvasObj.transform, "SlideCounter", "Evidence 1 / 3", 22, FontStyle.Bold,
                new Vector2(0, -170), new Vector2(400, 36), new Color(0.8f, 0.9f, 0.9f));

            Text caption = CreateUIText(canvasObj.transform, "Caption", "Placeholder documentary caption.", 24, FontStyle.Normal,
                new Vector2(0, -225), new Vector2(1140, 70), Color.white);

            Text attribution = CreateUIText(canvasObj.transform, "Attribution", "Source: [Placeholder] | Location: [Placeholder] | Date: [YYYY-MM-DD]", 20, FontStyle.Italic,
                new Vector2(0, -290), new Vector2(1140, 40), new Color(0.76f, 0.85f, 0.85f));

            Button prevBtn = CreateUIButton(canvasObj.transform, "PrevButton", "< PREV",
                new Vector2(-360, -355), new Vector2(200, 56), new Color(0.18f, 0.36f, 0.44f));
            Button nextBtn = CreateUIButton(canvasObj.transform, "NextButton", "NEXT >",
                new Vector2(-120, -355), new Vector2(200, 56), new Color(0.18f, 0.36f, 0.44f));
            Button restartBtn = CreateUIButton(canvasObj.transform, "RestartButton", "RESTART JOURNEY",
                new Vector2(280, -355), new Vector2(340, 56), new Color(0.14f, 0.56f, 0.52f));

            VideoPlayer vp = stationObj.AddComponent<VideoPlayer>();
            vp.playOnAwake = false;

            EvidenceStationController ctrl = stationObj.AddComponent<EvidenceStationController>();
            SetSerializedField(ctrl, "experienceManager", expMgr);
            SetSerializedField(ctrl, "stationRoot", canvasObj);
            SetSerializedField(ctrl, "mediaDisplay", mediaImg);
            SetSerializedField(ctrl, "titleText", title);
            SetSerializedField(ctrl, "captionText", caption);
            SetSerializedField(ctrl, "attributionText", attribution);
            SetSerializedField(ctrl, "slideCounterText", counter);
            SetSerializedField(ctrl, "previousSlideButton", prevBtn);
            SetSerializedField(ctrl, "nextSlideButton", nextBtn);
            SetSerializedField(ctrl, "restartExperienceButton", restartBtn);
            SetSerializedField(ctrl, "videoPlayer", vp);

            return ctrl;
        }

        private static GameObject CreateRiverbedSectionPrefab(Material bedMat)
        {
            string prefabPath = $"{PrefabsFolder}/PF_RiverbedSection.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "PF_RiverbedSection";
            go.transform.localScale = new Vector3(22f, 1f, 20f);
            go.transform.position = new Vector3(0f, -0.5f, 0f);
            go.GetComponent<Renderer>().sharedMaterial = bedMat;
            go.isStatic = true;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreateRockPrefab(Material rockMat)
        {
            string prefabPath = $"{PrefabsFolder}/PF_RockForm.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PF_RockForm";
            go.transform.localScale = new Vector3(1.5f, 0.9f, 1.2f);
            go.GetComponent<Renderer>().sharedMaterial = rockMat;
            go.isStatic = true;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            UnityEngine.Object.DestroyImmediate(go);
            return prefab;
        }

        private static GameObject CreatePlantPrefab(Material plantMat)
        {
            string prefabPath = $"{PrefabsFolder}/PF_AquaticPlant.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject root = new GameObject("PF_AquaticPlant");
            Vector3[] bladeOffsets =
            {
                new Vector3(0f, 0.7f, 0f),
                new Vector3(0.16f, 0.6f, 0.1f),
                new Vector3(-0.14f, 0.55f, -0.08f)
            };
            Vector3[] bladeRotations =
            {
                new Vector3(4f, 0f, 5f),
                new Vector3(-8f, 35f, -12f),
                new Vector3(10f, -40f, 10f)
            };

            for (int i = 0; i < bladeOffsets.Length; i++)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                blade.name = $"Blade_{i}";
                blade.transform.SetParent(root.transform, false);
                blade.transform.localPosition = bladeOffsets[i];
                blade.transform.localRotation = Quaternion.Euler(bladeRotations[i]);
                blade.transform.localScale = new Vector3(0.14f, 0.75f, 0.08f);
                blade.GetComponent<Renderer>().sharedMaterial = plantMat;
                UnityEngine.Object.DestroyImmediate(blade.GetComponent<Collider>());
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateFishPrefab(Material fishMat)
        {
            string prefabPath = $"{PrefabsFolder}/PF_FreshwaterFish.prefab";
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (existing != null) return existing;

            GameObject root = new GameObject("PF_FreshwaterFish");
            GameObject visual = new GameObject("BodyVisual");
            visual.transform.SetParent(root.transform, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(visual.transform, false);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.16f, 0.28f, 0.12f);
            body.GetComponent<Renderer>().sharedMaterial = fishMat;
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());

            GameObject tail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tail.name = "TailFin";
            tail.transform.SetParent(visual.transform, false);
            tail.transform.localPosition = new Vector3(0f, 0f, -0.30f);
            tail.transform.localScale = new Vector3(0.03f, 0.16f, 0.14f);
            tail.GetComponent<Renderer>().sharedMaterial = fishMat;
            UnityEngine.Object.DestroyImmediate(tail.GetComponent<Collider>());

            FishWaypointSwim swim = root.AddComponent<FishWaypointSwim>();
            SetSerializedField(swim, "bodyVisual", visual.transform);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void CreateWasteCluster(
            Transform parent,
            string name,
            Vector3 position,
            Material plasticMat,
            Material wasteDarkMat,
            Material netMat,
            bool includeHeavyDebris)
        {
            GameObject cluster = new GameObject(name);
            cluster.transform.SetParent(parent, false);
            cluster.transform.position = position;

            // Discarded plastic bottle
            GameObject bottle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bottle.name = "PlasticBottle";
            bottle.transform.SetParent(cluster.transform, false);
            bottle.transform.localPosition = new Vector3(-0.3f, 0.05f, 0.2f);
            bottle.transform.localRotation = Quaternion.Euler(78f, 25f, 12f);
            bottle.transform.localScale = new Vector3(0.14f, 0.24f, 0.14f);
            bottle.GetComponent<Renderer>().sharedMaterial = plasticMat;

            // Plastic bag / wrapper sheet
            GameObject bag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bag.name = "PlasticWrapper";
            bag.transform.SetParent(cluster.transform, false);
            bag.transform.localPosition = new Vector3(0.4f, 0.22f, -0.15f);
            bag.transform.localRotation = Quaternion.Euler(14f, 45f, -18f);
            bag.transform.localScale = new Vector3(0.45f, 0.06f, 0.38f);
            bag.GetComponent<Renderer>().sharedMaterial = plasticMat;

            if (!includeHeavyDebris) return;

            // Tangled fishing net / line bundle
            GameObject net = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            net.name = "DiscardedFishingNet";
            net.transform.SetParent(cluster.transform, false);
            net.transform.localPosition = new Vector3(0.1f, 0.30f, 0.7f);
            net.transform.localScale = new Vector3(0.85f, 0.35f, 0.70f);
            net.GetComponent<Renderer>().sharedMaterial = netMat;

            // Domestic waste drum / container
            GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            drum.name = "DomesticWasteContainer";
            drum.transform.SetParent(cluster.transform, false);
            drum.transform.localPosition = new Vector3(-0.9f, 0.35f, -0.5f);
            drum.transform.localRotation = Quaternion.Euler(65f, -35f, 20f);
            drum.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
            drum.GetComponent<Renderer>().sharedMaterial = wasteDarkMat;
        }

        private static void CreateWoodSegment(Transform parent, Material mat, Vector3 localPos, Vector3 localEuler, Vector3 localScale)
        {
            GameObject seg = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            seg.transform.SetParent(parent, false);
            seg.transform.localPosition = localPos;
            seg.transform.localRotation = Quaternion.Euler(localEuler);
            seg.transform.localScale = localScale;
            seg.GetComponent<Renderer>().sharedMaterial = mat;
            seg.isStatic = true;
        }

        private static void CreateRiverbankWall(Transform parent, string name, Vector3 pos, Vector3 scale)
        {
            GameObject wall = new GameObject(name);
            wall.transform.SetParent(parent, false);
            wall.transform.position = pos;
            BoxCollider col = wall.AddComponent<BoxCollider>();
            col.size = scale;
        }

        private static void CreateZoneTrigger(
            Transform parent,
            string name,
            ExperienceStage stage,
            Vector3 center,
            Vector3 size,
            AquabaExperienceManager expMgr)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            BoxCollider col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            ZoneTriggerVolume trigger = go.AddComponent<ZoneTriggerVolume>();
            SetSerializedField(trigger, "zoneStage", stage);
            SetSerializedField(trigger, "experienceManager", expMgr);
        }

        private static GameObject CreateWorldSpaceCanvas(string name, Transform parent, Vector2 size, float scale, Camera eventCamera, bool addRaycaster)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Canvas canvas = obj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = eventCamera;
            CanvasScaler scaler = obj.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;
            if (addRaycaster)
            {
                obj.AddComponent<GraphicRaycaster>();
                obj.AddComponent<TrackedDeviceGraphicRaycaster>();
            }

            RectTransform rt = canvas.GetComponent<RectTransform>();
            rt.sizeDelta = size;
            rt.localScale = Vector3.one * scale;
            return obj;
        }

        private static Image AddPanelBackground(Transform canvasTransform, Color bgColor)
        {
            GameObject bgObj = new GameObject("Background");
            bgObj.transform.SetParent(canvasTransform, false);
            Image img = bgObj.AddComponent<Image>();
            img.color = bgColor;
            RectTransform rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return img;
        }

        private static Text CreateUIText(
            Transform parent,
            string name,
            string content,
            int fontSize,
            FontStyle style,
            Vector2 anchoredPos,
            Vector2 size,
            Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Text txt = obj.AddComponent<Text>();
            txt.text = content;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            RectTransform rt = txt.rectTransform;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            return txt;
        }

        private static Button CreateUIButton(
            Transform parent,
            string name,
            string label,
            Vector2 anchoredPos,
            Vector2 size,
            Color bgColor)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            Image img = obj.AddComponent<Image>();
            img.color = bgColor;
            Button btn = obj.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            btn.colors = colors;

            RectTransform rt = img.rectTransform;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            Text labelTxt = CreateUIText(obj.transform, "Label", label, 24, FontStyle.Bold, Vector2.zero, size, Color.white);
            labelTxt.raycastTarget = false;
            return btn;
        }

        private static AudioSource CreateLoopingAudioSource(GameObject host, string childName, AudioClip clip)
        {
            GameObject obj = new GameObject(childName);
            obj.transform.SetParent(host.transform, false);
            AudioSource src = obj.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0f;
            return src;
        }

        private static Material CreateOrLoadMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrLoadTransparentMaterial(string name, Color color)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            mat.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AudioClip CreateOrLoadProceduralWav(string fileName, float durationSeconds, float baseFreq, bool addBubbleChimes)
        {
            string assetPath = $"{AudioFolder}/{fileName}";
            if (!File.Exists(assetPath))
            {
                const int sampleRate = 22050;
                int sampleCount = Mathf.RoundToInt(sampleRate * durationSeconds);
                float[] samples = new float[sampleCount];

                System.Random rng = new System.Random(fileName.GetHashCode());
                float lowPass = 0f;
                for (int i = 0; i < sampleCount; i++)
                {
                    float t = (float)i / sampleRate;
                    // Seamless looping harmonic drone + filtered underwater murmur
                    float loopPhase = (float)i / sampleCount * Mathf.PI * 2f;
                    float drone = Mathf.Sin(t * baseFreq * Mathf.PI * 2f) * 0.08f
                                + Mathf.Sin(loopPhase * 2f) * 0.03f;
                    float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                    lowPass = Mathf.Lerp(lowPass, white, 0.035f);
                    float bubble = addBubbleChimes
                        ? Mathf.Sin(t * (baseFreq * 3.0f) * Mathf.PI * 2f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(loopPhase * 3f)), 16f) * 0.12f
                        : 0f;

                    samples[i] = Mathf.Clamp(drone + lowPass * 0.22f + bubble, -0.9f, 0.9f);
                }

                WriteMono16BitWav(assetPath, samples, sampleRate);
                AssetDatabase.ImportAsset(assetPath);
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        }

        private static void WriteMono16BitWav(string path, float[] samples, int sampleRate)
        {
            using (var fs = new FileStream(path, FileMode.Create))
            using (var bw = new BinaryWriter(fs))
            {
                int dataSize = samples.Length * 2;
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataSize);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });
                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataSize);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write((short)Mathf.Clamp(samples[i] * 32767f, short.MinValue, short.MaxValue));
                }
            }
        }

        private static Dictionary<string, InputActionReference> LoadInputActionMap()
        {
            var dict = new Dictionary<string, InputActionReference>();
            UnityEngine.Object[] objs = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath);
            foreach (UnityEngine.Object obj in objs)
            {
                if (obj is InputActionReference actionRef)
                {
                    string key = actionRef.action != null ? actionRef.action.name : actionRef.name;
                    if (!string.IsNullOrEmpty(key))
                    {
                        int slash = key.IndexOf('/');
                        if (slash >= 0 && slash < key.Length - 1)
                        {
                            key = key.Substring(slash + 1);
                        }
                        dict[key] = actionRef;
                    }
                }
            }
            Debug.Log($"[Aquaba] Loaded {dict.Count} InputActionReferences from {InputActionsPath}.");
            return dict;
        }

        private static InputActionReference GetAction(Dictionary<string, InputActionReference> map, string name)
        {
            if (map.TryGetValue(name, out InputActionReference actionRef))
            {
                return actionRef;
            }
            Debug.LogWarning($"[Aquaba] InputActionReference '{name}' was not found in {InputActionsPath}.");
            return null;
        }

        private static void SetBuildScene(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(scenePath, true)
            };
            foreach (var existing in EditorBuildSettings.scenes)
            {
                if (existing.path != scenePath)
                {
                    scenes.Add(new EditorBuildSettingsScene(existing.path, false));
                }
            }
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static void SetSerializedField(UnityEngine.Object target, string fieldName, object value)
        {
            if (target == null) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null)
            {
                Debug.LogWarning($"[Aquaba] Property '{fieldName}' not found on {target.GetType().Name}");
                return;
            }

            if (prop.isArray && value is UnityEngine.Object[] arr)
            {
                prop.arraySize = arr.Length;
                for (int i = 0; i < arr.Length; i++)
                {
                    prop.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
                }
            }
            else if (value is UnityEngine.Object objVal)
            {
                prop.objectReferenceValue = objVal;
            }
            else if (value is float fVal)
            {
                prop.floatValue = fVal;
            }
            else if (value is int iVal)
            {
                prop.intValue = iVal;
            }
            else if (value is bool bVal)
            {
                prop.boolValue = bVal;
            }
            else if (value is string sVal)
            {
                prop.stringValue = sVal;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureDirectory(string assetFolderPath)
        {
            if (!Directory.Exists(assetFolderPath))
            {
                Directory.CreateDirectory(assetFolderPath);
            }
        }
    }
}
