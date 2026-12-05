using System;
using System.Collections.Generic;
using System.IO;
using Aquaba.Core;
using Aquaba.Environment;
using Aquaba.Locomotion;
using Aquaba.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Aquaba.Editor
{
    /// <summary>
    /// Non-destructive environment polish & asset wiring tools for Aquaba: Below the Surface.
    /// Fixes Eelgrass alpha-clip materials & scattering, snaps floating props to Seabed1,
    /// adds solid colliders to prevent swimming into 3D models, binds animated & aligned guppy
    /// fish loops inside the African Rock guardrails, upgrades WaterSurfaceCeiling & water motes,
    /// adds volumetric god rays & seabed caustics, wires UI ray visibility & Visuals media,
    /// secures start/end corridor visibility and blocks, and tunes proximity Evidence reveal.
    /// </summary>
    [InitializeOnLoad]
    public static class AquabaEnvironmentTools
    {
        private const string ScenePath = "Assets/Aquaba/Scenes/BelowTheSurface.unity";
        private const string EelgrassFolder = "Assets/Aquaba/Prefabs/EelGrass";
        private const string EelgrassTexFolder = "Assets/Aquaba/Materials/Textures/Eel Grass";
        private const string EelgrassMatPath = "Assets/Aquaba/Materials/Materials/Eel Frass.mat";
        private const string SeabedMatPath = "Assets/Aquaba/Materials/Materials/beachfloor.mat";
        private const string GodRayMatPath = "Assets/Aquaba/Materials/Mat_UnderwaterGodRay.mat";
        private const string WaterMatPath = "Assets/Aquaba/Materials/Mat_WaterSurface.mat";
        private const string WaterMotesMatPath = "Assets/Aquaba/Materials/Mat_WaterMotes.mat";
        private const string WaterMoteTexPath = "Assets/Aquaba/Materials/WaterBubbleSprite.png";
        private const string RippleMeshPath = "Assets/Aquaba/Materials/WaterRipplePlaneMesh.asset";
        private const string VisualImage1Path = "Assets/Aquaba/Visuals/pexels-collab-media-173741945-15060365.jpg";
        private const string VisualImage2Path = "Assets/Aquaba/Visuals/Sebnem Coskun.jpg";
        private const string VisualVideoPath = "Assets/Aquaba/Visuals/Video_360p.mp4";
        private const string MenuBgPath = "Assets/Aquaba/UI/menu UI.png";
        private const string StartButtonPath = "Assets/Aquaba/UI/Start Button.png";
        private const string CustomFontPath = "Assets/Aquaba/UI/moonlight-bold.ttf";
        private const string BottleFbxPath = "Assets/Aquaba/Prefabs/Water bottle.fbx";
        private const string CupWhiteFbxPath = "Assets/Aquaba/Prefabs/SM_plastic_cup.fbx";
        private const string CupCrushedFbxPath = "Assets/Aquaba/Prefabs/SM_plastic_cup_crushed.fbx";
        private const string BottleTexFolder = "Assets/Aquaba/Materials/Textures/Water Bottle";
        private const string CupTexFolder = "Assets/Aquaba/Materials/Textures/Plastic Cup";
        private const string GuppyPrefabPath = "Assets/Aquaba/Prefabs/guppy_F.prefab";
        private const string GuppyFbxPath = "Assets/Aquaba/Prefabs/guppy_F.FBX";
        private const string GuppyMatPath = "Assets/Aquaba/Materials/Materials/Guppy.mat";
        private const string GuppySwim1Path = "Assets/Aquaba/Prefabs/Guppy_animations/swim1.FBX";
        private const string GuppySwim2Path = "Assets/Aquaba/Prefabs/Guppy_animations/swim2.FBX";
        private const string GuppyControllerPath = "Assets/Aquaba/Materials/GuppyAnimator.controller";
        private const string PolishMarkerName = "EnvironmentPolished_v7";
        private const string SessionKey = "Aquaba_EnvPolish_v7";

        static AquabaEnvironmentTools()
        {
            if (SessionState.GetBool(SessionKey, false))
            {
                return;
            }

            if (File.Exists(ScenePath) && !File.ReadAllText(ScenePath).Contains(PolishMarkerName))
            {
                SessionState.SetBool(SessionKey, true);
                EditorApplication.delayCall += RunAutoPolishIfNeeded;
            }
        }

        private static void RunAutoPolishIfNeeded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            if (File.Exists(ScenePath) && !File.ReadAllText(ScenePath).Contains(PolishMarkerName))
            {
                ApplyFullEnvironmentPolish();
            }
        }

        [MenuItem("Aquaba/Environment Tools/Apply Full Environment Polish (All 9 Fixes)")]
        public static void ApplyFullEnvironmentPolish()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            if (!activeScene.IsValid())
            {
                Debug.LogError("[Aquaba] Could not open BelowTheSurface.unity.");
                return;
            }

            Material eelMat = FixEelgrassMaterialAndPrefabs(out List<GameObject> eelPrefabs, forceRebuildAlphaTex: true);
            AddMissingCollidersToSolidModels();
            Physics.SyncTransforms();

            MeasureCorridor(out float innerMinX, out float innerMaxX, out float avgSeabedY, out float rockGuardrailTopY);
            float maxSwimCeilingY = Mathf.Clamp(rockGuardrailTopY - 0.28f, avgSeabedY + 1.15f, 2.15f);
            float waterY = Mathf.Max(maxSwimCeilingY + 0.70f, avgSeabedY + 2.05f);

            ConfigureCorridorEndpointsAndWalls(innerMinX, innerMaxX, avgSeabedY, maxSwimCeilingY, out float minCorridorZ, out float maxCorridorZ);
            SnapFloatingPropsToSeabed();
            Physics.SyncTransforms();

            ScatterEelgrassOnFloor(eelPrefabs, innerMinX, innerMaxX, Mathf.Max(6.5f, minCorridorZ + 0.5f));
            FixFishWaypointsAndBounds(innerMinX, innerMaxX, avgSeabedY, maxSwimCeilingY + 0.2f, Mathf.Max(8.5f, minCorridorZ + 1.8f), Mathf.Min(65f, maxCorridorZ - 4.5f));

            UpgradeWaterSurfaceRipples(waterY);
            ConfigureFloatingWaterBubbles(avgSeabedY, waterY, forceRebuildSprite: true);
            UpgradeSeabedCausticsAndGodRays(avgSeabedY, waterY, innerMinX, innerMaxX, out Material seabedMat, out Material godRayMat);
            UpgradeQuestControllerModels();
            ConfigureRayVisibilityController();
            ConfigureArrivalMenuUI();
            ConfigureEvidenceVisualsAndLayout();
            BuildAndScatterFloatingPlasticWaste(innerMinX, innerMaxX, avgSeabedY, waterY, maxCorridorZ);
            TuneFogAndSwimBands(eelMat, seabedMat, godRayMat, innerMinX, innerMaxX, avgSeabedY, maxSwimCeilingY, waterY, minCorridorZ, maxCorridorZ);

            EnsurePolishMarker();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[Aquaba] Full Environment Polish v7 complete! Corridor X=[{innerMinX:F2}, {innerMaxX:F2}], Z=[{minCorridorZ:F2}, {maxCorridorZ:F2}], SeabedY={avgSeabedY:F2}, RockCrestY={rockGuardrailTopY:F2}, MaxSwimY={maxSwimCeilingY:F2}, WaterY={waterY:F2}");
        }

        [MenuItem("Aquaba/Environment Tools/1. Fix Eelgrass Material & Scatter Across Floor")]
        public static void MenuFixAndScatterEelgrass()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            Material eelMat = FixEelgrassMaterialAndPrefabs(out List<GameObject> eelPrefabs, forceRebuildAlphaTex: true);
            AddMissingCollidersToSolidModels();
            Physics.SyncTransforms();
            MeasureCorridor(out float innerMinX, out float innerMaxX, out _, out _);
            ScatterEelgrassOnFloor(eelPrefabs, innerMinX, innerMaxX, 7.0f);
            BindEelgrassDynamicMaterial(eelMat);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        [MenuItem("Aquaba/Environment Tools/2. Fix Fish Waypoints & Side-Rock Bounds")]
        public static void MenuFixFish()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            MeasureCorridor(out float innerMinX, out float innerMaxX, out float avgSeabedY, out float rockAvgTopY);
            FixFishWaypointsAndBounds(innerMinX, innerMaxX, avgSeabedY, rockAvgTopY, 8.5f, 65.0f);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        [MenuItem("Aquaba/Environment Tools/3. Snap Floating Props to Seabed")]
        public static void MenuSnapProps()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            AddMissingCollidersToSolidModels();
            Physics.SyncTransforms();
            SnapFloatingPropsToSeabed();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        [MenuItem("Aquaba/Environment Tools/4. Add Missing Colliders to Solid 3D Models")]
        public static void MenuAddColliders()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            AddMissingCollidersToSolidModels();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        [MenuItem("Aquaba/Environment Tools/5. Upgrade Water Ripples & Fog Sight Distance")]
        public static void MenuUpgradeWaterAndFog()
        {
            Scene activeScene = EnsureBelowTheSurfaceSceneOpen();
            MeasureCorridor(out float innerMinX, out float innerMaxX, out float avgSeabedY, out float rockGuardrailTopY);
            float maxSwimCeilingY = Mathf.Clamp(rockGuardrailTopY - 0.28f, avgSeabedY + 1.15f, 2.15f);
            float waterY = Mathf.Max(maxSwimCeilingY + 0.70f, avgSeabedY + 2.05f);
            UpgradeWaterSurfaceRipples(waterY);
            ConfigureFloatingWaterBubbles(avgSeabedY, waterY, forceRebuildSprite: true);
            UpgradeSeabedCausticsAndGodRays(avgSeabedY, waterY, innerMinX, innerMaxX, out Material seabedMat, out Material godRayMat);
            Material eelMat = AssetDatabase.LoadAssetAtPath<Material>(EelgrassMatPath);
            TuneFogAndSwimBands(eelMat, seabedMat, godRayMat, innerMinX, innerMaxX, avgSeabedY, maxSwimCeilingY, waterY, 6.8f, 69.8f);
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        private static Scene EnsureBelowTheSurfaceSceneOpen()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.IsValid() && active.path == ScenePath)
            {
                return active;
            }
            return File.Exists(ScenePath) ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single) : active;
        }

        private static Material FixEelgrassMaterialAndPrefabs(out List<GameObject> prefabs, bool forceRebuildAlphaTex = false)
        {
            prefabs = new List<GameObject>();

            // 1. Combine BaseColor.jpg + Opacity.jpg into a lifted RGBA PNG so URP Alpha Clipping is vibrant & never black.
            string baseTexPath = $"{EelgrassTexFolder}/Common_Eelgrass_sjglk_Low_1K_BaseColor.jpg";
            string opacityTexPath = $"{EelgrassTexFolder}/Common_Eelgrass_sjglk_Low_1K_Opacity.jpg";
            string normalTexPath = $"{EelgrassTexFolder}/Common_Eelgrass_sjglk_Low_1K_Normal.jpg";
            string combinedPngPath = $"{EelgrassTexFolder}/Common_Eelgrass_BaseColor_Alpha.png";

            Texture2D combinedTex = BuildOrLoadAlphaTexture(baseTexPath, opacityTexPath, combinedPngPath, forceRebuildAlphaTex);
            EnsureNormalMapImport(normalTexPath);

            // 2. Fix Eel Frass.mat using custom double-sided backlit Aquaba/UnderwaterFoliage shader so foliage is vibrant green at any distance.
            Material eelMat = AssetDatabase.LoadAssetAtPath<Material>(EelgrassMatPath);
            Shader foliageShader = Shader.Find("Aquaba/UnderwaterFoliage")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Universal Render Pipeline/Lit");
            if (eelMat == null)
            {
                eelMat = new Material(foliageShader);
                AssetDatabase.CreateAsset(eelMat, EelgrassMatPath);
            }
            else if (foliageShader != null && eelMat.shader != foliageShader)
            {
                eelMat.shader = foliageShader;
            }

            eelMat.shaderKeywords = Array.Empty<string>();
            if (eelMat.HasProperty("_MetallicGlossMap")) eelMat.SetTexture("_MetallicGlossMap", null);
            if (eelMat.HasProperty("_SpecGlossMap")) eelMat.SetTexture("_SpecGlossMap", null);
            if (eelMat.HasProperty("_OcclusionMap")) eelMat.SetTexture("_OcclusionMap", null);
            if (eelMat.HasProperty("_ParallaxMap")) eelMat.SetTexture("_ParallaxMap", null);

            if (combinedTex != null)
            {
                eelMat.SetTexture("_BaseMap", combinedTex);
                eelMat.SetTexture("_MainTex", combinedTex);
            }

            eelMat.SetColor("_BaseColor", new Color(0.88f, 1.0f, 0.80f, 1f));
            eelMat.SetColor("_Color", new Color(0.88f, 1.0f, 0.80f, 1f));
            eelMat.SetFloat("_Cutoff", 0.28f);
            if (eelMat.HasProperty("_Translucency")) eelMat.SetFloat("_Translucency", 0.72f);
            if (eelMat.HasProperty("_AmbientFloor")) eelMat.SetFloat("_AmbientFloor", 0.54f);
            if (eelMat.HasProperty("_SwayAmplitude")) eelMat.SetFloat("_SwayAmplitude", 0.055f);
            if (eelMat.HasProperty("_SwaySpeed")) eelMat.SetFloat("_SwaySpeed", 1.25f);
            if (eelMat.HasProperty("_SwayFrequency")) eelMat.SetFloat("_SwayFrequency", 0.85f);
            eelMat.SetFloat("_Cull", 0f);
            eelMat.SetOverrideTag("RenderType", "TransparentCutout");
            eelMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            eelMat.enableInstancing = true;
            EditorUtility.SetDirty(eelMat);

            // 3. Build clean GPU-instanced Prefabs for VarA..VarH LOD0 (disable shadows so clumps never crush into black)
            if (Directory.Exists(EelgrassFolder))
            {
                string[] fbxs = Directory.GetFiles(EelgrassFolder, "*.fbx", SearchOption.TopDirectoryOnly);
                Array.Sort(fbxs, StringComparer.OrdinalIgnoreCase);

                foreach (string fbxFull in fbxs)
                {
                    string fbxPath = fbxFull.Replace("\\", "/");
                    GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    if (fbxAsset == null) continue;

                    string varName = Path.GetFileNameWithoutExtension(fbxPath)
                        .Replace("Common_Eelgrass_sjglk_Low_sjglk_", "PF_Eelgrass_");
                    string prefabPath = $"{EelgrassFolder}/{varName}.prefab";

                    GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
                    foreach (Renderer r in temp.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = eelMat;
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    foreach (Collider c in temp.GetComponentsInChildren<Collider>(true))
                    {
                        UnityEngine.Object.DestroyImmediate(c);
                    }

                    GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
                    UnityEngine.Object.DestroyImmediate(temp);
                    if (savedPrefab != null)
                    {
                        prefabs.Add(savedPrefab);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[Aquaba] Configured Eelgrass double-sided alpha-clipped material & {prefabs.Count} LOD prefabs.");
            return eelMat;
        }

        private static Texture2D BuildOrLoadAlphaTexture(string basePath, string opacityPath, string outputPngPath, bool forceRebuild = false)
        {
            if (!forceRebuild)
            {
                Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outputPngPath);
                if (existing != null)
                {
                    return existing;
                }
            }

            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            Texture2D opTex = AssetDatabase.LoadAssetAtPath<Texture2D>(opacityPath);
            if (baseTex == null) return null;

            bool prevBaseRead = SetTextureReadable(basePath, true);
            bool prevOpRead = opTex != null && SetTextureReadable(opacityPath, true);
            baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            opTex = AssetDatabase.LoadAssetAtPath<Texture2D>(opacityPath);

            Texture2D result = new Texture2D(baseTex.width, baseTex.height, TextureFormat.RGBA32, true);
            Color32[] basePixels = baseTex.GetPixels32();
            Color32[] opPixels = opTex != null ? opTex.GetPixels32() : null;

            // Megascans Common_Eelgrass BaseColor averages ~(33, 33, 5) sRGB (~1% linear).
            // Lift & gamma-boost the foliage RGB so blades show rich underwater seagrass green.
            for (int i = 0; i < basePixels.Length; i++)
            {
                byte alpha = 255;
                if (opPixels != null && opPixels.Length == basePixels.Length)
                {
                    alpha = opPixels[i].r;
                }

                float r = Mathf.Clamp01(Mathf.Pow(basePixels[i].r / 255f, 0.48f) * 1.25f);
                float g = Mathf.Clamp01(Mathf.Pow(basePixels[i].g / 255f, 0.45f) * 1.56f);
                float b = Mathf.Clamp01(Mathf.Pow(basePixels[i].b / 255f, 0.56f) * 1.15f);

                // Prevent mipmap dark bleeding by filling transparent background texels with bright leaf green
                if (alpha < 25)
                {
                    basePixels[i] = new Color32(95, 152, 48, alpha);
                }
                else
                {
                    basePixels[i] = new Color32(
                        (byte)Mathf.RoundToInt(Mathf.Max(0.18f, r) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Max(0.32f, g) * 255f),
                        (byte)Mathf.RoundToInt(Mathf.Max(0.08f, b) * 255f),
                        alpha);
                }
            }

            result.SetPixels32(basePixels);
            result.Apply();
            File.WriteAllBytes(outputPngPath, result.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(result);

            SetTextureReadable(basePath, prevBaseRead);
            if (opTex != null) SetTextureReadable(opacityPath, prevOpRead);

            AssetDatabase.ImportAsset(outputPngPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(outputPngPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = false;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(outputPngPath);
        }

        private static bool SetTextureReadable(string assetPath, bool readable)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;
            bool wasReadable = importer.isReadable;
            if (wasReadable != readable)
            {
                importer.isReadable = readable;
                importer.SaveAndReimport();
            }
            return wasReadable;
        }

        private static void EnsureNormalMapImport(string normalPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static void AddMissingCollidersToSolidModels()
        {
            int addedCount = 0;
            MeshFilter[] allMeshes = UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None);

            foreach (MeshFilter mf in allMeshes)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                GameObject go = mf.gameObject;
                if (!go.activeInHierarchy) continue;

                string pathName = GetHierarchyPath(go.transform);

                // Exclude UI, water ceiling, controller visuals, plants, fish, particles, and tiny floor clutter
                if (ContainsAny(pathName,
                    "WaterSurfaceCeiling", "ControllerVisual", "Eelgrass", "HealthyPlant",
                    "TransitionPlant", "DamagedPlant", "guppy", "PF_FreshwaterFish",
                    "Canvas", "Evidence", "Particle", "Starfish", "Clams",
                    "Banana", "Apple", "paper plate", "Paper Bag", "Metal Lid"))
                {
                    continue;
                }

                // Solid models that must block the swimmer: Seabed, Side Rocks, Mossy Rocks, Coral, Boat, Root, Large Waste
                bool isSolidTarget = ContainsAny(pathName,
                    "Seabed", "Riverbed", "Grassland_African_Rock", "Grassland African Rock",
                    "Mossy_Rock", "Thai_Beach_Coral", "Thai Rock Coral", "boat_model_scarit",
                    "Landmark_SubmergedRoot", "DomesticWasteContainer", "Urban_Trash_Container",
                    "Industrial_Junkyard", "DiscardedFishingNet", "Rock_");

                if (!isSolidTarget) continue;

                if (go.GetComponent<Collider>() == null)
                {
                    MeshCollider mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    mc.convex = false;
                    addedCount++;
                }
            }

            Debug.Log($"[Aquaba] Added {addedCount} missing MeshColliders to solid 3D models.");
        }

        private static void MeasureCorridor(out float innerMinX, out float innerMaxX, out float avgSeabedY, out float rockGuardrailTopY)
        {
            // 1. Sample Seabed1 surface height along the center corridor
            var seabedHeights = new List<float>();
            for (float z = 4f; z <= 66f; z += 4f)
            {
                if (TryRaycastSeabed(0f, z, out RaycastHit hit))
                {
                    seabedHeights.Add(hit.point.y);
                }
            }
            avgSeabedY = seabedHeights.Count > 0 ? Average(seabedHeights) : 0.5f;

            // 2. Raycast horizontally Left and Right from corridor center to measure the ACTUAL rock wall envelope
            var leftWallHits = new List<float>();
            var rightWallHits = new List<float>();
            var wallRockTops = new List<float>();

            float[] sampleHeights = { avgSeabedY + 0.65f, avgSeabedY + 1.15f };
            for (float z = 8f; z <= 68f; z += 3f)
            {
                foreach (float sy in sampleHeights)
                {
                    if (TryRaycastSideRock(new Vector3(-0.4f, sy, z), Vector3.left, out RaycastHit leftHit) && leftHit.point.x < -0.55f)
                    {
                        leftWallHits.Add(leftHit.point.x);
                        wallRockTops.Add(leftHit.collider.bounds.max.y);
                    }
                    if (TryRaycastSideRock(new Vector3(-0.4f, sy, z), Vector3.right, out RaycastHit rightHit) && rightHit.point.x > 0.25f)
                    {
                        rightWallHits.Add(rightHit.point.x);
                        wallRockTops.Add(rightHit.collider.bounds.max.y);
                    }
                }
            }

            // Fallback/combine with African Rock renderer bounds on channel borders
            if (wallRockTops.Count == 0)
            {
                Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);
                foreach (Renderer r in renderers)
                {
                    if (r == null || !r.gameObject.activeInHierarchy) continue;
                    string path = GetHierarchyPath(r.transform);
                    if (path.Contains("Grassland_African_Rock") || path.Contains("Grassland African Rock"))
                    {
                        Bounds b = r.bounds;
                        if (b.max.y > avgSeabedY + 0.85f)
                        {
                            wallRockTops.Add(b.max.y);
                        }
                    }
                }
            }

            // Use 25th-percentile tight inner bounds so swimmer stays strictly inside rock faces without riding rock slopes
            innerMinX = leftWallHits.Count > 0 ? Mathf.Clamp(Percentile(leftWallHits, 0.72f), -5.5f, -1.2f) : -2.6f;
            innerMaxX = rightWallHits.Count > 0 ? Mathf.Clamp(Percentile(rightWallHits, 0.28f), 1.2f, 5.5f) : 2.2f;
            if (innerMaxX - innerMinX < 2.2f)
            {
                float mid = 0.5f * (innerMinX + innerMaxX);
                innerMinX = mid - 1.1f;
                innerMaxX = mid + 1.1f;
            }

            // Use 20th-percentile guardrail crest so swim ceiling stays BELOW lower sections of the side African rocks
            rockGuardrailTopY = wallRockTops.Count > 0 ? Percentile(wallRockTops, 0.20f) : 2.35f;
        }

        private static bool TryRaycastSideRock(Vector3 origin, Vector3 dir, out RaycastHit rockHit)
        {
            rockHit = default;
            RaycastHit[] hits = Physics.RaycastAll(origin, dir, 14f, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            bool found = false;
            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                string path = GetHierarchyPath(hit.collider.transform);
                if (ContainsAny(path, "Grassland_African_Rock", "Grassland African Rock") && hit.distance < minDist)
                {
                    minDist = hit.distance;
                    rockHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static void ConfigureCorridorEndpointsAndWalls(
            float innerMinX,
            float innerMaxX,
            float avgSeabedY,
            float maxSwimCeilingY,
            out float minCorridorZ,
            out float maxCorridorZ)
        {
            // Keep physical BankWalls snug against the inner rock guardrail faces (box thickness 1.2m -> +/-0.55m center offset)
            GameObject leftWall = GameObject.Find("BankWall_Left");
            if (leftWall != null)
            {
                leftWall.transform.position = new Vector3(innerMinX - 0.55f, 4f, 38f);
                BoxCollider bc = leftWall.GetComponent<BoxCollider>();
                if (bc != null) bc.size = new Vector3(1.2f, 14f, 92f);
            }

            GameObject rightWall = GameObject.Find("BankWall_Right");
            if (rightWall != null)
            {
                rightWall.transform.position = new Vector3(innerMaxX + 0.55f, 4f, 38f);
                BoxCollider bc = rightWall.GetComponent<BoxCollider>();
                if (bc != null) bc.size = new Vector3(1.2f, 14f, 92f);
            }

            // Compute start cutoff of the first Seabed1 tile so we leave a deep-fog buffer behind the user
            float seabedMinZ = -1.3f;
            GameObject firstSeabed = GameObject.Find("Seabed1");
            if (firstSeabed != null)
            {
                seabedMinZ = ComputeCombinedBounds(firstSeabed.transform).min.z;
            }

            float backWallZ = Mathf.Max(6.0f, seabedMinZ + 7.2f);
            float routeStartZ = backWallZ + 1.0f;
            minCorridorZ = backWallZ + 0.6f;

            GameObject backWall = GameObject.Find("BankWall_Back");
            if (backWall != null)
            {
                backWall.transform.position = new Vector3(0f, 4f, backWallZ);
                BoxCollider bc = backWall.GetComponent<BoxCollider>();
                if (bc != null) bc.size = new Vector3(24f, 14f, 1.2f);
            }

            GameObject startPt = GameObject.Find("RouteStartPoint");
            if (startPt != null)
            {
                Vector3 p = startPt.transform.position;
                p.z = routeStartZ;
                p.y = Mathf.Clamp(avgSeabedY + 0.85f, avgSeabedY + 0.78f, maxSwimCeilingY - 0.15f);
                startPt.transform.position = p;
            }

            GameObject arrivalCanvas = GameObject.Find("ArrivalCanvas");
            if (arrivalCanvas != null)
            {
                Vector3 ap = arrivalCanvas.transform.position;
                ap.z = routeStartZ + 2.2f;
                arrivalCanvas.transform.position = ap;
            }

            // Position Evidence card + proximity trigger + end boundary so user sees card right before finishing
            // and cannot pass behind or clip through the card.
            float cardZ = 72.5f;
            GameObject evidenceStation = GameObject.Find("EvidenceEndpointStation");
            if (evidenceStation != null)
            {
                Vector3 ep = evidenceStation.transform.position;
                cardZ = ep.z;
                ep.x = 0f;
                ep.y = Mathf.Clamp(avgSeabedY + 1.05f, avgSeabedY + 0.85f, maxSwimCeilingY - 0.05f);
                evidenceStation.transform.position = ep;

                EvidenceStationController ctrl = evidenceStation.GetComponent<EvidenceStationController>();
                if (ctrl != null)
                {
                    SerializedObject so = new SerializedObject(ctrl);
                    SetPropBool(so, "autoRevealByProximity", true);
                    SetPropFloat(so, "revealDistance", 6.0f);
                    SetPropFloat(so, "hideDistance", 7.4f);
                    SetPropFloat(so, "fadeInDuration", 0.65f);
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(ctrl);
                }
            }

            GameObject evidenceCanvas = GameObject.Find("EvidenceCanvas");
            if (evidenceCanvas != null)
            {
                CanvasGroup cg = evidenceCanvas.GetComponent<CanvasGroup>();
                if (cg == null) cg = evidenceCanvas.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                evidenceCanvas.SetActive(false);
            }

            GameObject trigEvidence = GameObject.Find("Trigger_Evidence");
            if (trigEvidence != null)
            {
                trigEvidence.transform.position = new Vector3(0f, avgSeabedY + 1.8f, cardZ - 4.0f);
                BoxCollider bc = trigEvidence.GetComponent<BoxCollider>();
                if (bc != null)
                {
                    bc.isTrigger = true;
                    bc.center = Vector3.zero;
                    bc.size = new Vector3(20f, 10f, 5.2f);
                }
            }

            maxCorridorZ = cardZ - 2.7f; // Swimmer stops cleanly ~2.7m in front of the card (~69.8m)
            GameObject endWall = GameObject.Find("BankWall_End");
            if (endWall != null)
            {
                // Place physical end wall just behind the card so XRI UI rays are never occluded by the wall collider
                endWall.transform.position = new Vector3(0f, 4f, cardZ + 0.8f);
                BoxCollider bc = endWall.GetComponent<BoxCollider>();
                if (bc != null) bc.size = new Vector3(24f, 14f, 1.5f);
            }
        }

        private static void SnapFloatingPropsToSeabed()
        {
            int snappedCount = 0;
            var processedRoots = new HashSet<Transform>();
            Renderer[] allRenderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);

            foreach (Renderer r in allRenderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;

                // Walk up to the prefab instance root or prop object
                Transform target = PrefabUtility.GetNearestPrefabInstanceRoot(r.gameObject)?.transform ?? r.transform;
                if (!processedRoots.Add(target)) continue;

                string path = GetHierarchyPath(target);
                string name = target.name;

                // Keep boat, already-seated mossy rock (6), water ceiling, cameras, managers, fish, and UI untouched
                if (ContainsAny(path,
                    "boat_model_scarit", "Mossy_Rock_Cluster_rcsdo_Low (6)", "WaterSurfaceCeiling",
                    "XR Origin", "AquabaManagers", "FishLoop", "guppy", "PF_FreshwaterFish",
                    "Canvas", "EvidenceEndpointStation", "Seabed", "Riverbed", "SuspendedWaterParticles",
                    "FloatingPlasticWaste_Scattered"))
                {
                    continue;
                }

                bool isGroundProp = ContainsAny(name,
                    "Starfish", "Clams", "Thai_Beach_Coral", "Thai Rock Coral", "Mossy_Rock",
                    "Grassland_African_Rock", "Urban_Trash", "Industrial_Junkyard",
                    "Paper Bag", "paper plate", "Metal Lid", "PlasticBottle",
                    "PlasticWrapper", "DiscardedFishingNet", "DomesticWasteContainer", "DamagedPlant", "Rock_");

                if (!isGroundProp) continue;

                Bounds bounds = ComputeCombinedBounds(target);
                if (!TryRaycastSeabed(bounds.center.x, bounds.center.z, out RaycastHit hit))
                {
                    continue;
                }

                bool isLargeRock = ContainsAny(name, "Grassland_African_Rock", "Mossy_Rock", "Thai_Beach_Coral", "Rock_");
                float embed = isLargeRock ? 0.05f : 0.008f;
                float currentGap = bounds.min.y - hit.point.y;

                // Snap floating props cleanly onto Seabed1 (skip African rocks intentionally stacked high > 1.2m)
                bool isSideRock = ContainsAny(name, "Grassland_African_Rock");
                bool shouldSnap = isSideRock
                    ? (currentGap > 0.02f && currentGap < 1.2f)
                    : (currentGap > 0.01f || currentGap < -0.30f);

                if (shouldSnap)
                {
                    target.position += Vector3.up * (hit.point.y - bounds.min.y - embed);
                    snappedCount++;
                }
            }

            Debug.Log($"[Aquaba] Seated {snappedCount} floating props/rocks cleanly onto Seabed1.");
        }

        private static void ScatterEelgrassOnFloor(List<GameObject> eelPrefabs, float innerMinX, float innerMaxX, float minStartZ)
        {
            if (eelPrefabs == null || eelPrefabs.Count == 0) return;

            GameObject envRoot = GameObject.Find("Environment_RiverCorridor");
            Transform parent = envRoot != null ? envRoot.transform : null;

            // Remove old greybox capsule plants so real Eelgrass replaces them cleanly
            var toRemove = new List<GameObject>();
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if (t.name.StartsWith("HealthyPlant_") || t.name.StartsWith("TransitionPlant_"))
                {
                    toRemove.Add(t.gameObject);
                }
            }
            foreach (GameObject go in toRemove)
            {
                UnityEngine.Object.DestroyImmediate(go);
            }

            GameObject existingContainer = GameObject.Find("Eelgrass_Scattered");
            if (existingContainer != null)
            {
                UnityEngine.Object.DestroyImmediate(existingContainer);
            }

            GameObject container = new GameObject("Eelgrass_Scattered");
            if (parent != null) container.transform.SetParent(parent, false);

            float minX = innerMinX + 0.75f;
            float maxX = innerMaxX - 0.75f;
            if (minX >= maxX)
            {
                minX = -3.2f;
                maxX = 3.2f;
            }

            var rng = new System.Random(20261204);
            int placedHealthy = ScatterZoneBand(container.transform, eelPrefabs, rng, 96, minX, maxX, Mathf.Max(6.5f, minStartZ), 28.5f, 0.90f, 1.35f);
            int placedTrans = ScatterZoneBand(container.transform, eelPrefabs, rng, 28, minX, maxX, 29.0f, 45.5f, 0.70f, 1.05f);

            Debug.Log($"[Aquaba] Scattered {placedHealthy + placedTrans} Eelgrass clumps across Seabed1 ({placedHealthy} Healthy, {placedTrans} Transition).");
        }

        private static int ScatterZoneBand(
            Transform parent,
            List<GameObject> eelPrefabs,
            System.Random rng,
            int targetCount,
            float minX,
            float maxX,
            float minZ,
            float maxZ,
            float minScale,
            float maxScale)
        {
            int placed = 0;
            int attempts = 0;
            int maxAttempts = targetCount * 6;

            while (placed < targetCount && attempts < maxAttempts)
            {
                attempts++;
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float z = Mathf.Lerp(minZ, maxZ, (float)rng.NextDouble());

                // Raycast downward and only place where the TOPMOST hit is Seabed1/Riverbed (avoids rocks & boat)
                RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 20f, z), Vector3.down, 35f, ~0, QueryTriggerInteraction.Ignore);
                if (hits.Length == 0) continue;

                Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                RaycastHit topHit = hits[0];
                if (topHit.collider == null || !ContainsAny(GetHierarchyPath(topHit.collider.transform), "Seabed", "Riverbed"))
                {
                    continue;
                }

                GameObject prefab = eelPrefabs[rng.Next(eelPrefabs.Count)];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                inst.name = $"Eelgrass_{placed:000}";
                inst.transform.position = topHit.point - Vector3.up * 0.03f;

                Quaternion align = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, topHit.normal, 0.35f));
                float yaw = (float)rng.NextDouble() * 360f;
                inst.transform.rotation = align * Quaternion.Euler(0f, yaw, 0f);

                float scale = Mathf.Lerp(minScale, maxScale, (float)rng.NextDouble());
                inst.transform.localScale = Vector3.one * scale;
                placed++;
            }

            return placed;
        }

        private static void FixFishWaypointsAndBounds(
            float innerMinX,
            float innerMaxX,
            float avgSeabedY,
            float rockAvgTopY,
            float minFishZ = 8.5f,
            float maxFishZ = 65.0f)
        {
            float fishMinX = innerMinX + 0.85f;
            float fishMaxX = innerMaxX - 0.85f;
            if (fishMinX >= fishMaxX)
            {
                fishMinX = -3.0f;
                fishMaxX = 3.0f;
            }

            float fishMinY = avgSeabedY + 0.55f;
            float fishMaxY = Mathf.Clamp(rockAvgTopY - 0.45f, fishMinY + 1.0f, 3.3f);

            // Clamp all FishLoop_* containers and their WP_* waypoints inside the African Rock guardrails
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null || !t.name.StartsWith("FishLoop_")) continue;

                Vector3 lp = t.position;
                lp.x = Mathf.Clamp(lp.x, fishMinX + 0.6f, fishMaxX - 0.6f);
                lp.y = Mathf.Clamp(lp.y, fishMinY + 0.25f, fishMaxY - 0.25f);
                lp.z = Mathf.Clamp(lp.z, minFishZ, maxFishZ);
                t.position = lp;

                for (int i = 0; i < t.childCount; i++)
                {
                    Transform child = t.GetChild(i);
                    if (child.name.StartsWith("WP_"))
                    {
                        Vector3 wp = child.position;
                        wp.x = Mathf.Clamp(wp.x, fishMinX, fishMaxX);
                        wp.y = Mathf.Clamp(wp.y, fishMinY, fishMaxY);
                        wp.z = Mathf.Clamp(wp.z, minFishZ, maxFishZ);
                        child.position = wp;
                    }
                }
            }

            // Build looping AnimatorController from swim1.FBX & swim2.FBX matched to guppy_F.FBX Avatar
            RuntimeAnimatorController guppyController = EnsureGuppyAnimatorController(out Avatar guppyAvatar);
            GameObject guppyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(GuppyPrefabPath) ?? AssetDatabase.LoadAssetAtPath<GameObject>(GuppyFbxPath);
            Material guppyMat = AssetDatabase.LoadAssetAtPath<Material>(GuppyMatPath);

            // Replace any remaining greybox PF_FreshwaterFish instances with guppy_F
            int replacedGreyboxCount = 0;
            var greyboxFish = new List<Transform>();
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t != null && t.gameObject.activeInHierarchy && t.name.StartsWith("PF_FreshwaterFish"))
                {
                    greyboxFish.Add(t);
                }
            }

            if (guppyPrefab != null)
            {
                foreach (Transform oldFish in greyboxFish)
                {
                    if (oldFish == null) continue;
                    Transform parent = oldFish.parent;
                    Vector3 pos = oldFish.position;
                    Quaternion rot = oldFish.rotation;
                    bool isDegraded = parent != null && parent.name.Contains("Degraded");
                    UnityEngine.Object.DestroyImmediate(oldFish.gameObject);

                    GameObject replacement = (GameObject)PrefabUtility.InstantiatePrefab(guppyPrefab, parent);
                    replacement.name = isDegraded ? "guppy_F_Degraded" : "guppy_F_Replaced";
                    replacement.transform.position = pos;
                    replacement.transform.rotation = rot;
                    replacedGreyboxCount++;
                }
            }

            // Collect all guppy_F transforms (including previously wrapped ones) and ensure VisualAlign + Animator + FishWaypointSwim
            int fixedFishCount = 0;
            int autoLoopIdx = 0;
            GameObject envRoot = GameObject.Find("Environment_RiverCorridor");

            var fishCandidates = new List<Transform>();
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (t.name.StartsWith("guppy_F"))
                {
                    fishCandidates.Add(t);
                }
            }

            Vector3? cachedAlignEuler = null;
            for (int fIdx = 0; fIdx < fishCandidates.Count; fIdx++)
            {
                Transform guppyTrans = fishCandidates[fIdx];
                if (guppyTrans == null) continue;

                // Ensure Guppy.mat is applied so the fish never uses default grey material
                if (guppyMat != null)
                {
                    foreach (Renderer r in guppyTrans.GetComponentsInChildren<Renderer>(true))
                    {
                        Material[] mats = new Material[r.sharedMaterials.Length];
                        for (int m = 0; m < mats.Length; m++) mats[m] = guppyMat;
                        r.sharedMaterials = mats;
                    }
                }

                // Determine or create wrapper hierarchy: FishLoop_* -> AquabaGuppy_* (FishWaypointSwim) -> VisualAlign -> guppy_F (Animator)
                Transform swimmerRoot;
                Transform visualAlign;

                if (guppyTrans.parent != null && guppyTrans.parent.name == "VisualAlign" &&
                    guppyTrans.parent.parent != null && guppyTrans.parent.parent.name.StartsWith("AquabaGuppy_"))
                {
                    visualAlign = guppyTrans.parent;
                    swimmerRoot = visualAlign.parent;
                }
                else
                {
                    // Remove any FishWaypointSwim on the FBX node itself so only the outer swimmerRoot steers
                    FishWaypointSwim innerSwim = guppyTrans.GetComponent<FishWaypointSwim>();
                    float savedSpeed = 1.1f;
                    if (innerSwim != null)
                    {
                        SerializedObject oldSo = new SerializedObject(innerSwim);
                        SerializedProperty spProp = oldSo.FindProperty("swimSpeed");
                        if (spProp != null) savedSpeed = spProp.floatValue;
                        UnityEngine.Object.DestroyImmediate(innerSwim);
                    }

                    Transform origParent = guppyTrans.parent;
                    Vector3 worldPos = guppyTrans.position;

                    GameObject rootObj = new GameObject($"AquabaGuppy_{fIdx + 1:00}");
                    if (origParent != null) rootObj.transform.SetParent(origParent, false);
                    rootObj.transform.position = worldPos;
                    rootObj.transform.rotation = Quaternion.identity;

                    GameObject alignObj = new GameObject("VisualAlign");
                    alignObj.transform.SetParent(rootObj.transform, false);

                    guppyTrans.SetParent(alignObj.transform, false);
                    guppyTrans.localPosition = Vector3.zero;
                    guppyTrans.localRotation = Quaternion.identity;
                    if (guppyTrans.localScale.sqrMagnitude < 0.01f)
                    {
                        guppyTrans.localScale = Vector3.one * 10f;
                    }

                    swimmerRoot = rootObj.transform;
                    visualAlign = alignObj.transform;

                    FishWaypointSwim createdSwim = swimmerRoot.gameObject.AddComponent<FishWaypointSwim>();
                    SetSerializedField(createdSwim, "swimSpeed", savedSpeed);
                }

                // Ensure inside a FishLoop_* parent with WP_* waypoints
                if (swimmerRoot.parent == null || !swimmerRoot.parent.name.StartsWith("FishLoop_"))
                {
                    autoLoopIdx++;
                    GameObject loopObj = new GameObject($"FishLoop_Auto_{autoLoopIdx}");
                    if (envRoot != null) loopObj.transform.SetParent(envRoot.transform, false);

                    Vector3 center = swimmerRoot.position;
                    center.x = Mathf.Clamp(center.x, fishMinX + 0.5f, fishMaxX - 0.5f);
                    center.y = Mathf.Clamp(center.y, fishMinY + 0.3f, fishMaxY - 0.3f);
                    center.z = Mathf.Clamp(center.z, minFishZ + 1.5f, maxFishZ - 1.5f);
                    loopObj.transform.position = center;

                    float rX = Mathf.Min(2.0f, (fishMaxX - fishMinX) * 0.35f);
                    Vector3[] offsets =
                    {
                        new Vector3(rX, 0.15f, 0f),
                        new Vector3(0f, -0.15f, 2.5f),
                        new Vector3(-rX, 0.1f, 0f),
                        new Vector3(0f, 0.2f, -2.5f)
                    };
                    for (int i = 0; i < 4; i++)
                    {
                        GameObject wp = new GameObject($"WP_{i}");
                        wp.transform.SetParent(loopObj.transform, false);
                        wp.transform.position = new Vector3(
                            Mathf.Clamp(center.x + offsets[i].x, fishMinX, fishMaxX),
                            Mathf.Clamp(center.y + offsets[i].y, fishMinY, fishMaxY),
                            Mathf.Clamp(center.z + offsets[i].z, minFishZ, maxFishZ));
                    }
                    swimmerRoot.SetParent(loopObj.transform, true);
                    swimmerRoot.position = loopObj.transform.GetChild(0).position;
                }

                // Collect sibling WP_* transforms
                var wps = new List<Transform>();
                for (int i = 0; i < swimmerRoot.parent.childCount; i++)
                {
                    Transform sibling = swimmerRoot.parent.GetChild(i);
                    if (sibling.name.StartsWith("WP_")) wps.Add(sibling);
                }

                // Compute exact bone-driven dorsal(+Y)/ventral(-Y)/nose(+Z) orientation once
                if (!cachedAlignEuler.HasValue)
                {
                    cachedAlignEuler = ComputeGuppyBoneAlignmentEuler(guppyTrans);
                }
                visualAlign.localRotation = Quaternion.Euler(cachedAlignEuler.Value);

                // Attach & configure Animator right on guppy_F FBX root inside VisualAlign
                if (guppyController != null)
                {
                    Animator anim = guppyTrans.GetComponent<Animator>();
                    if (anim == null) anim = guppyTrans.gameObject.AddComponent<Animator>();
                    anim.runtimeAnimatorController = guppyController;
                    if (guppyAvatar != null) anim.avatar = guppyAvatar;
                    anim.applyRootMotion = false;
                    anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                    EditorUtility.SetDirty(anim);
                }

                FishWaypointSwim swim = swimmerRoot.GetComponent<FishWaypointSwim>();
                if (swim == null)
                {
                    swim = swimmerRoot.gameObject.AddComponent<FishWaypointSwim>();
                }

                bool inDegradedLoop = swimmerRoot.parent != null && swimmerRoot.parent.name.Contains("Degraded");
                if (inDegradedLoop)
                {
                    SetSerializedField(swim, "swimSpeed", 0.55f);
                }

                swim.SetWaypoints(wps.ToArray());
                swim.SetCorridorBounds(fishMinX, fishMaxX, fishMinY, fishMaxY, minFishZ, maxFishZ);
                SetSerializedField(swim, "visualRotationOffsetEuler", cachedAlignEuler.Value);
                SetSerializedField(swim, "bodyVisual", visualAlign);
                SetSerializedField(swim, "swimAnimator", guppyTrans.GetComponent<Animator>());
                SetSerializedField(swim, "wiggleAmplitudeDegrees", guppyController != null ? 2.0f : 6.0f);
                EditorUtility.SetDirty(swim);
                fixedFishCount++;
            }

            Debug.Log($"[Aquaba] Configured {fixedFishCount} animated guppy fish (replaced {replacedGreyboxCount} greybox fish), alignEuler={cachedAlignEuler.GetValueOrDefault()}, X=[{fishMinX:F2}, {fishMaxX:F2}], Z=[{minFishZ:F2}, {maxFishZ:F2}].");
        }

        private static RuntimeAnimatorController EnsureGuppyAnimatorController(out Avatar guppyAvatar)
        {
            guppyAvatar = null;

            // Ensure guppy_F.FBX generates a clean Generic Avatar
            ModelImporter guppyImporter = AssetImporter.GetAtPath(GuppyFbxPath) as ModelImporter;
            if (guppyImporter != null)
            {
                bool changed = false;
                if (guppyImporter.animationType != ModelImporterAnimationType.Generic)
                {
                    guppyImporter.animationType = ModelImporterAnimationType.Generic;
                    changed = true;
                }
                if (guppyImporter.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
                {
                    guppyImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    changed = true;
                }
                if (changed)
                {
                    guppyImporter.SaveAndReimport();
                }
            }

            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(GuppyFbxPath))
            {
                if (asset is Avatar av)
                {
                    guppyAvatar = av;
                    break;
                }
            }

            AnimationClip clip1 = LoadOrConfigureLoopingClip(GuppySwim1Path, guppyAvatar);
            AnimationClip clip2 = LoadOrConfigureLoopingClip(GuppySwim2Path, guppyAvatar);
            AnimationClip primaryClip = clip1 != null ? clip1 : clip2;
            if (primaryClip == null)
            {
                Debug.LogWarning("[Aquaba] Could not find AnimationClip in swim1.FBX or swim2.FBX.");
                return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(GuppyControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(GuppyControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState swimState = sm.AddState("SwimLoop");
            swimState.motion = primaryClip;
            sm.defaultState = swimState;

            if (clip2 != null && clip2 != primaryClip)
            {
                AnimatorState swimAltState = sm.AddState("SwimLoop2");
                swimAltState.motion = clip2;

                // Crossfade gently between swim1 and swim2 clips at end of cycle for natural variation
                AnimatorStateTransition toAlt = swimState.AddTransition(swimAltState);
                toAlt.hasExitTime = true;
                toAlt.exitTime = 1.0f;
                toAlt.duration = 0.25f;

                AnimatorStateTransition toMain = swimAltState.AddTransition(swimState);
                toMain.hasExitTime = true;
                toMain.exitTime = 1.0f;
                toMain.duration = 0.25f;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip LoadOrConfigureLoopingClip(string fbxPath, Avatar sourceAvatar)
        {
            if (!File.Exists(fbxPath)) return null;

            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer != null)
            {
                bool needsReimport = false;
                if (importer.animationType != ModelImporterAnimationType.Generic)
                {
                    importer.animationType = ModelImporterAnimationType.Generic;
                    needsReimport = true;
                }
                if (sourceAvatar != null &&
                    (importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || importer.sourceAvatar != sourceAvatar))
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = sourceAvatar;
                    needsReimport = true;
                }

                ModelImporterClipAnimation[] clips = importer.clipAnimations;
                if (clips == null || clips.Length == 0)
                {
                    clips = importer.defaultClipAnimations;
                }

                if (clips != null && clips.Length > 0)
                {
                    for (int i = 0; i < clips.Length; i++)
                    {
                        if (!clips[i].loopTime || !clips[i].loopPose)
                        {
                            clips[i].loopTime = true;
                            clips[i].loopPose = true;
                            needsReimport = true;
                        }
                    }
                    importer.clipAnimations = clips;
                }

                if (needsReimport)
                {
                    importer.SaveAndReimport();
                }
            }

            foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static Vector3 ComputeGuppyBoneAlignmentEuler(Transform guppyInstance)
        {
            // Temporarily evaluate skeleton in clean parent-less identity orientation
            Transform prevParent = guppyInstance.parent;
            int prevSibling = guppyInstance.GetSiblingIndex();
            Vector3 prevPos = guppyInstance.position;
            Quaternion prevRot = guppyInstance.rotation;
            Vector3 prevScale = guppyInstance.localScale;

            guppyInstance.SetParent(null, false);
            guppyInstance.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Vector3 headSum = Vector3.zero; int headCnt = 0;
            Vector3 tailSum = Vector3.zero; int tailCnt = 0;
            Vector3 dorsalSum = Vector3.zero; int dorsalCnt = 0;
            Vector3 ventralSum = Vector3.zero; int ventralCnt = 0;
            Vector3 leftSum = Vector3.zero; int leftCnt = 0;
            Vector3 rightSum = Vector3.zero; int rightCnt = 0;

            foreach (Transform bone in guppyInstance.GetComponentsInChildren<Transform>(true))
            {
                if (bone == guppyInstance) continue;
                string n = bone.name.ToLowerInvariant();
                if (n.Contains("head") || n.Contains("mouth") || n.Contains("eye") || n.Contains("jaw"))
                {
                    headSum += bone.position; headCnt++;
                }
                if (n.Contains("tail"))
                {
                    tailSum += bone.position; tailCnt++;
                }
                if (n.Contains("upfin") || n.Contains("dorsal") || n.Contains("topfin"))
                {
                    dorsalSum += bone.position; dorsalCnt++;
                }
                if (n.Contains("downfin") || n.Contains("ventral"))
                {
                    ventralSum += bone.position; ventralCnt++;
                }
                if (n.Contains("bellyl"))
                {
                    leftSum += bone.position; leftCnt++;
                }
                if (n.Contains("bellyr"))
                {
                    rightSum += bone.position; rightCnt++;
                }
            }

            Vector3 rawForward = Vector3.zero;
            if (headCnt > 0 && tailCnt > 0)
            {
                rawForward = (headSum / headCnt) - (tailSum / tailCnt);
            }

            Vector3 rawRight = Vector3.zero;
            if (leftCnt > 0 && rightCnt > 0)
            {
                rawRight = (rightSum / rightCnt) - (leftSum / leftCnt);
            }

            Vector3 rawUp = Vector3.zero;
            if (dorsalCnt > 0 && ventralCnt > 0)
            {
                rawUp = (dorsalSum / dorsalCnt) - (ventralSum / ventralCnt);
            }
            else if (ventralCnt > 0 && leftCnt > 0 && rightCnt > 0)
            {
                // Mid-belly flanks are dorsal relative to lower anal/downfin
                Vector3 bellyCenter = 0.5f * ((leftSum / leftCnt) + (rightSum / rightCnt));
                rawUp = bellyCenter - (ventralSum / ventralCnt);
            }

            if (rawForward.sqrMagnitude < 0.0001f)
            {
                Renderer rend = guppyInstance.GetComponentInChildren<Renderer>();
                Vector3 sz = rend != null ? rend.bounds.size : Vector3.forward;
                if (sz.x >= sz.y && sz.x >= sz.z) rawForward = Vector3.right;
                else if (sz.y >= sz.x && sz.y >= sz.z) rawForward = Vector3.up;
                else rawForward = Vector3.forward;
            }
            rawForward.Normalize();

            if (rawUp.sqrMagnitude < 0.0001f && rawRight.sqrMagnitude > 0.0001f)
            {
                rawUp = Vector3.Cross(rawForward, rawRight.normalized);
            }
            if (rawUp.sqrMagnitude < 0.0001f)
            {
                rawUp = Mathf.Abs(Vector3.Dot(rawForward, Vector3.up)) > 0.85f ? Vector3.back : Vector3.up;
            }
            rawUp.Normalize();

            // Verify right-handed/Unity left-handed anatomical consistency using bellyL -> bellyR
            if (rawRight.sqrMagnitude > 0.0001f)
            {
                Vector3 derivedRight = Vector3.Cross(rawUp, rawForward);
                if (Vector3.Dot(derivedRight, rawRight) < 0f)
                {
                    rawUp = -rawUp;
                }
            }

            Quaternion modelBasis = Quaternion.LookRotation(rawForward, rawUp);
            Quaternion fixRot = Quaternion.Inverse(modelBasis);
            Vector3 euler = fixRot.eulerAngles;
            euler = new Vector3(SnapNear90(euler.x), SnapNear90(euler.y), SnapNear90(euler.z));

            // Restore transform cleanly
            guppyInstance.SetParent(prevParent, false);
            guppyInstance.SetSiblingIndex(prevSibling);
            guppyInstance.position = prevPos;
            guppyInstance.rotation = prevRot;
            guppyInstance.localScale = prevScale;

            Debug.Log($"[Aquaba] Guppy bone basis: rawForward={rawForward:F2}, rawUp={rawUp:F2}, rawRight={rawRight:F2} => alignEuler={euler}");
            return euler;
        }

        private static float SnapNear90(float angle)
        {
            float wrapped = Mathf.Repeat(angle + 180f, 360f) - 180f;
            float nearest90 = Mathf.Round(wrapped / 90f) * 90f;
            return Mathf.Abs(wrapped - nearest90) <= 12f ? nearest90 : wrapped;
        }

        private static void UpgradeWaterSurfaceRipples(float waterY)
        {
            GameObject waterCeiling = GameObject.Find("WaterSurfaceCeiling");
            if (waterCeiling == null) return;

            Shader rippleShader = Shader.Find("Aquaba/WaterSurfaceRipples");
            if (rippleShader == null)
            {
                Debug.LogWarning("[Aquaba] Aquaba/WaterSurfaceRipples shader not found yet.");
                return;
            }

            Mesh rippleMesh = CreateOrLoadSubdividedPlaneMesh(32, 80);
            MeshFilter mf = waterCeiling.GetComponent<MeshFilter>();
            if (mf != null && rippleMesh != null)
            {
                mf.sharedMesh = rippleMesh;
            }

            Material waterMat = AssetDatabase.LoadAssetAtPath<Material>(WaterMatPath);
            if (waterMat == null)
            {
                waterMat = new Material(rippleShader);
                AssetDatabase.CreateAsset(waterMat, WaterMatPath);
            }
            else
            {
                waterMat.shader = rippleShader;
            }

            waterMat.SetColor("_ShallowColor", new Color(0.14f, 0.48f, 0.56f, 0.55f));
            waterMat.SetColor("_DeepColor", new Color(0.04f, 0.22f, 0.28f, 0.72f));
            waterMat.SetColor("_RippleColor", new Color(0.75f, 0.96f, 1.0f, 0.85f));
            waterMat.SetFloat("_WaveAmplitude", 0.08f);
            waterMat.SetFloat("_WaveFrequency", 0.42f);
            waterMat.SetFloat("_WaveSpeed", 0.85f);
            waterMat.SetFloat("_RippleScale", 0.85f);
            waterMat.SetFloat("_RippleIntensity", 0.75f);
            EditorUtility.SetDirty(waterMat);

            Renderer r = waterCeiling.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = waterMat;

            waterCeiling.transform.position = new Vector3(0f, waterY, 38f);
            waterCeiling.transform.rotation = Quaternion.identity;
            waterCeiling.transform.localScale = new Vector3(28f, 1f, 92f);

            Debug.Log($"[Aquaba] Upgraded WaterSurfaceCeiling at Y={waterY:F2} with subdivided wave mesh & Voronoi Aquaba/WaterSurfaceRipples shader.");
        }

        private static void ConfigureFloatingWaterBubbles(float avgSeabedY, float waterY, bool forceRebuildSprite = false)
        {
            // Generate a crisp hollow spherical air-bubble sprite (bright rim + upper-left highlight + translucent core)
            Texture2D bubbleTex = forceRebuildSprite ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(WaterMoteTexPath);
            if (bubbleTex == null)
            {
                const int size = 128;
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
                var pixels = new Color32[size * size];
                float half = (size - 1) * 0.5f;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float nx = (x - half) / half;
                        float ny = (y - half) / half;
                        float r = Mathf.Sqrt(nx * nx + ny * ny);

                        if (r >= 0.98f)
                        {
                            pixels[y * size + x] = new Color32(255, 255, 255, 0);
                            continue;
                        }

                        // Soft outer fade at circle silhouette
                        float edgeSoft = Mathf.Clamp01(1f - Mathf.SmoothStep(0.84f, 0.98f, r));
                        // +20% brighter Fresnel rim & subtle translucent interior so small bubbles read crisply underwater
                        float rim = Mathf.Pow(Mathf.Clamp01(r / 0.88f), 2.35f) * 0.96f + 0.24f;
                        // Crisp upper-left light glint
                        float hx = nx + 0.34f;
                        float hy = ny - 0.36f;
                        float highlight = Mathf.Exp(-(hx * hx + hy * hy) * 26f);

                        float alpha = Mathf.Clamp01((rim + highlight) * edgeSoft);
                        byte chR = (byte)Mathf.RoundToInt(Mathf.Lerp(215f, 255f, highlight));
                        byte chG = (byte)Mathf.RoundToInt(Mathf.Lerp(248f, 255f, highlight));
                        byte chB = 255;
                        byte chA = (byte)Mathf.RoundToInt(alpha * 255f);
                        pixels[y * size + x] = new Color32(chR, chG, chB, chA);
                    }
                }

                tex.SetPixels32(pixels);
                tex.Apply();
                File.WriteAllBytes(WaterMoteTexPath, tex.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(tex);

                AssetDatabase.ImportAsset(WaterMoteTexPath, ImportAssetOptions.ForceUpdate);
                TextureImporter importer = AssetImporter.GetAtPath(WaterMoteTexPath) as TextureImporter;
                if (importer != null)
                {
                    importer.sRGBTexture = true;
                    importer.alphaSource = TextureImporterAlphaSource.FromInput;
                    importer.alphaIsTransparency = true;
                    importer.wrapMode = TextureWrapMode.Clamp;
                    importer.mipmapEnabled = true;
                    importer.SaveAndReimport();
                }
                bubbleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(WaterMoteTexPath);
            }

            Material motesMat = AssetDatabase.LoadAssetAtPath<Material>(WaterMotesMatPath);
            Shader urpParticlesUnlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (motesMat != null && bubbleTex != null)
            {
                if (urpParticlesUnlit != null) motesMat.shader = urpParticlesUnlit;
                motesMat.SetTexture("_BaseMap", bubbleTex);
                motesMat.SetTexture("_MainTex", bubbleTex);
                motesMat.SetColor("_BaseColor", new Color(0.90f, 0.99f, 1.0f, 0.95f));
                motesMat.SetFloat("_Surface", 1f); // Transparent
                motesMat.SetFloat("_Blend", 0f);   // Alpha
                motesMat.SetFloat("_Cull", 2f);
                motesMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                motesMat.SetOverrideTag("RenderType", "Transparent");
                motesMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(motesMat);
            }

            GameObject particlesObj = GameObject.Find("SuspendedWaterParticles");
            if (particlesObj != null)
            {
                particlesObj.transform.position = new Vector3(-0.35f, avgSeabedY + 0.60f, 38f);

                ParticleSystemRenderer psr = particlesObj.GetComponent<ParticleSystemRenderer>();
                if (psr != null && motesMat != null)
                {
                    psr.sharedMaterial = motesMat;
                }

                ParticleSystem ps = particlesObj.GetComponent<ParticleSystem>();
                if (ps != null)
                {
                    float riseHeight = Mathf.Max(1.6f, waterY - (avgSeabedY + 0.1f));
                    float lifeMin = Mathf.Clamp(riseHeight / 0.13f, 9f, 14f);
                    float lifeMax = Mathf.Clamp(riseHeight / 0.075f, 14f, 20f);

                    var main = ps.main;
                    main.loop = true;
                    main.prewarm = true;
                    main.maxParticles = 1800;
                    main.startSize = new ParticleSystem.MinMaxCurve(0.0135f, 0.029f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.03f);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
                    main.gravityModifier = 0f; // Steady gentle buoyant terminal speed without acceleration
                    main.simulationSpace = ParticleSystemSimulationSpace.World;

                    var shape = ps.shape;
                    shape.enabled = true;
                    shape.shapeType = ParticleSystemShapeType.Box;
                    shape.position = Vector3.zero;
                    shape.scale = new Vector3(4.8f, 1.15f, 68f);

                    var emission = ps.emission;
                    emission.enabled = true;
                    emission.rateOverTime = 175f;

                    var vel = ps.velocityOverLifetime;
                    vel.enabled = true;
                    vel.space = ParticleSystemSimulationSpace.World;
                    vel.x = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);
                    vel.y = new ParticleSystem.MinMaxCurve(0.055f, 0.115f);
                    vel.z = new ParticleSystem.MinMaxCurve(-0.015f, 0.015f);

                    var noise = ps.noise;
                    noise.enabled = true;
                    noise.strength = 0.055f;
                    noise.frequency = 0.42f;
                    noise.scrollSpeed = 0.25f;
                    noise.damping = true;

                    var col = ps.colorOverLifetime;
                    col.enabled = true;
                    Gradient grad = new Gradient();
                    grad.SetKeys(
                        new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        new[] {
                            new GradientAlphaKey(0f, 0f),
                            new GradientAlphaKey(0.98f, 0.10f),
                            new GradientAlphaKey(0.95f, 0.84f),
                            new GradientAlphaKey(0f, 1f)
                        });
                    col.color = grad;

                    EditorUtility.SetDirty(ps);
                }
            }

            Debug.Log("[Aquaba] Configured SuspendedWaterParticles (+20% bubble visibility & 175-205/s emission).");
        }

        private static void UpgradeSeabedCausticsAndGodRays(
            float avgSeabedY,
            float waterY,
            float innerMinX,
            float innerMaxX,
            out Material seabedMat,
            out Material godRayMat)
        {
            // 1. Upgrade seabed floor material with projected Voronoi caustics matching WaterSurfaceCeiling
            seabedMat = AssetDatabase.LoadAssetAtPath<Material>(SeabedMatPath);
            Shader causticShader = Shader.Find("Aquaba/SeabedCaustics");
            if (seabedMat != null && causticShader != null)
            {
                Texture baseTex = seabedMat.HasProperty("_BaseMap") ? seabedMat.GetTexture("_BaseMap") : null;
                Texture bumpTex = seabedMat.HasProperty("_BumpMap") ? seabedMat.GetTexture("_BumpMap") : null;
                Color baseCol = seabedMat.HasProperty("_BaseColor") ? seabedMat.GetColor("_BaseColor") : Color.white;
                float bumpScale = seabedMat.HasProperty("_BumpScale") ? seabedMat.GetFloat("_BumpScale") : 1f;

                seabedMat.shader = causticShader;
                if (baseTex != null) seabedMat.SetTexture("_BaseMap", baseTex);
                if (bumpTex != null) seabedMat.SetTexture("_BumpMap", bumpTex);
                seabedMat.SetColor("_BaseColor", baseCol);
                seabedMat.SetFloat("_BumpScale", bumpScale);
                seabedMat.SetColor("_CausticColor", new Color(0.68f, 0.96f, 1.0f, 1f));
                seabedMat.SetFloat("_CausticScale", 0.85f);
                seabedMat.SetFloat("_CausticSpeed", 0.85f);
                seabedMat.SetFloat("_CausticIntensity", 0.57f);
                EditorUtility.SetDirty(seabedMat);
            }

            // 2. Create volumetric underwater god-ray sunbeams descending from WaterSurfaceCeiling
            godRayMat = AssetDatabase.LoadAssetAtPath<Material>(GodRayMatPath);
            Shader godRayShader = Shader.Find("Aquaba/UnderwaterGodRay");
            if (godRayShader != null)
            {
                if (godRayMat == null)
                {
                    godRayMat = new Material(godRayShader);
                    AssetDatabase.CreateAsset(godRayMat, GodRayMatPath);
                }
                else
                {
                    godRayMat.shader = godRayShader;
                }

                godRayMat.SetColor("_RayColor", new Color(0.46f, 0.90f, 0.98f, 0.24f));
                godRayMat.SetFloat("_Intensity", 0.82f);
                godRayMat.SetFloat("_ShimmerSpeed", 0.70f);
                godRayMat.SetFloat("_StreakScale", 5.5f);
                godRayMat.enableInstancing = true;
                EditorUtility.SetDirty(godRayMat);

                GameObject envRoot = GameObject.Find("Environment_RiverCorridor");
                Transform parent = envRoot != null ? envRoot.transform : null;

                GameObject existingShafts = GameObject.Find("VolumetricSunShafts");
                if (existingShafts != null) UnityEngine.Object.DestroyImmediate(existingShafts);

                GameObject shaftsRoot = new GameObject("VolumetricSunShafts");
                if (parent != null) shaftsRoot.transform.SetParent(parent, false);

                float midX = 0.5f * (innerMinX + innerMaxX);
                float halfSpanX = Mathf.Max(0.8f, (innerMaxX - innerMinX) * 0.35f);
                float beamHeight = Mathf.Max(1.6f, waterY - avgSeabedY + 0.15f);
                var rng = new System.Random(20261205);

                // Spawn 14 soft angled volumetric shafts across Healthy & Transition waters
                for (int i = 0; i < 14; i++)
                {
                    float z = Mathf.Lerp(9.5f, 44.5f, i / 13f) + ((float)rng.NextDouble() - 0.5f) * 1.4f;
                    float x = midX + ((float)rng.NextDouble() * 2f - 1f) * halfSpanX;
                    float width = Mathf.Lerp(1.25f, 2.35f, (float)rng.NextDouble());

                    GameObject beamHolder = new GameObject($"SunShaft_{i:00}");
                    beamHolder.transform.SetParent(shaftsRoot.transform, false);
                    beamHolder.transform.position = new Vector3(x, avgSeabedY + beamHeight * 0.5f - 0.1f, z);
                    beamHolder.transform.rotation = Quaternion.Euler(14f, (float)rng.NextDouble() * 360f, -12f);

                    for (int p = 0; p < 2; p++)
                    {
                        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        quad.name = p == 0 ? "PlaneA" : "PlaneB";
                        UnityEngine.Object.DestroyImmediate(quad.GetComponent<Collider>());
                        quad.transform.SetParent(beamHolder.transform, false);
                        quad.transform.localPosition = Vector3.zero;
                        quad.transform.localRotation = Quaternion.Euler(0f, p * 75f, 0f);
                        quad.transform.localScale = new Vector3(width, beamHeight, 1f);

                        MeshRenderer mr = quad.GetComponent<MeshRenderer>();
                        mr.sharedMaterial = godRayMat;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        mr.receiveShadows = false;
                    }
                }
            }

            Debug.Log("[Aquaba] Configured seabed water caustics (beachfloor.mat) & volumetric underwater light shafts.");
        }

        private static void ConfigureRayVisibilityController()
        {
            GameObject managers = GameObject.Find("AquabaManagers");
            if (managers == null) return;

            AquabaRayVisibilityController rayCtrl = managers.GetComponent<AquabaRayVisibilityController>();
            if (rayCtrl == null)
            {
                rayCtrl = managers.AddComponent<AquabaRayVisibilityController>();
            }

            SerializedObject so = new SerializedObject(rayCtrl);
            SetSerializedObjectRef(so, "hudController", UnityEngine.Object.FindFirstObjectByType<AquabaHUDController>());
            SetSerializedObjectRef(so, "evidenceStation", UnityEngine.Object.FindFirstObjectByType<EvidenceStationController>());
            GameObject lc = GameObject.Find("Left Controller");
            GameObject rc = GameObject.Find("Right Controller");
            if (lc != null) SetSerializedObjectRef(so, "leftControllerTransform", lc.transform);
            if (rc != null) SetSerializedObjectRef(so, "rightControllerTransform", rc.transform);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rayCtrl);

            Debug.Log("[Aquaba] Configured AquabaRayVisibilityController (rays off during swim, auto-on when aiming at UI cards).");
        }

        private static void ConfigureEvidenceVisualsAndLayout()
        {
            // Ensure image textures import cleanly as readable sRGB UI/RawImage sprites/textures
            EnsureVisualTextureImport(VisualImage1Path);
            EnsureVisualTextureImport(VisualImage2Path);

            Texture2D img1 = AssetDatabase.LoadAssetAtPath<Texture2D>(VisualImage1Path);
            Texture2D img2 = AssetDatabase.LoadAssetAtPath<Texture2D>(VisualImage2Path);
            VideoClip vidClip = AssetDatabase.LoadAssetAtPath<VideoClip>(VisualVideoPath);

            // Resize EvidenceCanvas MediaDisplay, Caption, and Attribution boxes cleanly so long notes & URLs fit without clipping
            GameObject evidenceCanvas = GameObject.Find("EvidenceCanvas");
            if (evidenceCanvas != null)
            {
                Transform mediaTf = evidenceCanvas.transform.Find("MediaDisplay");
                if (mediaTf is RectTransform mediaRt)
                {
                    mediaRt.anchoredPosition = new Vector2(0f, 102f);
                    mediaRt.sizeDelta = new Vector2(960f, 400f);
                }

                Transform capTf = evidenceCanvas.transform.Find("Caption");
                if (capTf is RectTransform capRt)
                {
                    capRt.anchoredPosition = new Vector2(0f, -182f);
                    capRt.sizeDelta = new Vector2(1160f, 132f);
                    Text capTxt = capTf.GetComponent<Text>();
                    if (capTxt != null)
                    {
                        capTxt.resizeTextForBestFit = true;
                        capTxt.resizeTextMinSize = 14;
                        capTxt.resizeTextMaxSize = 23;
                        EditorUtility.SetDirty(capTxt);
                    }
                }

                Transform attrTf = evidenceCanvas.transform.Find("Attribution");
                if (attrTf is RectTransform attrRt)
                {
                    attrRt.anchoredPosition = new Vector2(0f, -284f);
                    attrRt.sizeDelta = new Vector2(1160f, 64f);
                    Text attrTxt = attrTf.GetComponent<Text>();
                    if (attrTxt != null)
                    {
                        attrTxt.resizeTextForBestFit = true;
                        attrTxt.resizeTextMinSize = 12;
                        attrTxt.resizeTextMaxSize = 18;
                        EditorUtility.SetDirty(attrTxt);
                    }
                }
            }

            EvidenceStationController ctrl = UnityEngine.Object.FindFirstObjectByType<EvidenceStationController>();
            if (ctrl != null)
            {
                SerializedObject so = new SerializedObject(ctrl);
                SerializedProperty modeProp = so.FindProperty("mediaMode");
                if (modeProp != null) modeProp.enumValueIndex = (int)EvidenceMediaMode.PhotoSlideshow;
                SetSerializedObjectRef(so, "localVideoClip", vidClip);

                SerializedProperty slidesProp = so.FindProperty("photoSlides");
                if (slidesProp != null && slidesProp.isArray)
                {
                    slidesProp.arraySize = 3;

                    // Slide 1: Collab Media Pexels photo
                    SetSlideEntry(slidesProp.GetArrayElementAtIndex(0),
                        img1, null,
                        "An aerial shot of a polluted riverbank covered with plastic waste and debris highlighting environmental issues.",
                        "Photo by Collab Media from Pexels",
                        "Polluted Riverbank",
                        "Jan 8, 2023",
                        "https://www.pexels.com/photo/plastic-waste-on-a-riverbank-15060365/");

                    // Slide 2: Sebnem Coskun Getty photo
                    SetSlideEntry(slidesProp.GetArrayElementAtIndex(1),
                        img2, null,
                        "Turkish world record-holder free-diver and divers of the Underwater Federation Sahika Encumen dives amid plastic waste in Ortakoy coastline to observe the life and pollution of Bosphorus in Istanbul, Turkey on June 27, 2020. Sahika Encumen, announced as \"Life Below Water Advocate\" by United Nations Development Program (UNDP) Turkey, this time dives in to raise awareness on plastic pollution.",
                        "Sebnem Coskun/Anadolu Agency via Getty",
                        "Bosphorus, Istanbul, Turkey",
                        "June 27, 2020",
                        "https://www.gettyimages.com/detail/news-photo/turkish-world-record-holder-free-diver-and-divers-of-the-news-photo/1223473775");

                    // Slide 3: RU_DIVING underwater rescue video
                    SetSlideEntry(slidesProp.GetArrayElementAtIndex(2),
                        null, vidClip,
                        "Scuba Diver saves Marine Life by freeing it from the suffering of plastic pollution underwater.",
                        "RU_DIVING from reddit",
                        "Underwater Marine Rescue",
                        "2021",
                        "https://www.reddit.com/r/scuba/s/8TXXDqdF4T");
                }

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ctrl);
            }

            Debug.Log($"[Aquaba] Wired Visuals into EvidenceEndpointStation (img1={img1 != null}, img2={img2 != null}, video={vidClip != null}).");
        }

        private static void EnsureVisualTextureImport(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            bool changed = false;
            if (importer.textureType != TextureImporterType.Default) { importer.textureType = TextureImporterType.Default; changed = true; }
            if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (changed) importer.SaveAndReimport();
        }

        private static void SetSlideEntry(
            SerializedProperty slideProp,
            Texture2D image,
            VideoClip videoClip,
            string caption,
            string source,
            string location,
            string date,
            string link)
        {
            if (slideProp == null) return;
            slideProp.FindPropertyRelative("image").objectReferenceValue = image;
            SerializedProperty vidProp = slideProp.FindPropertyRelative("videoClip");
            if (vidProp != null) vidProp.objectReferenceValue = videoClip;
            slideProp.FindPropertyRelative("caption").stringValue = caption;
            slideProp.FindPropertyRelative("source").stringValue = source;
            slideProp.FindPropertyRelative("location").stringValue = location;
            slideProp.FindPropertyRelative("date").stringValue = date;
            SerializedProperty linkProp = slideProp.FindPropertyRelative("link");
            if (linkProp != null) linkProp.stringValue = link;
        }

        private static void SetSerializedObjectRef(SerializedObject so, string propName, UnityEngine.Object obj)
        {
            if (obj == null) return;
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = obj;
        }

        private static void ConfigureArrivalMenuUI()
        {
            Sprite menuSprite = LoadAsSprite(MenuBgPath, 2048);
            Sprite btnSprite = LoadAsSprite(StartButtonPath, 1024);
            Font customFont = AssetDatabase.LoadAssetAtPath<Font>(CustomFontPath);

            GameObject arrivalCanvas = GameObject.Find("ArrivalCanvas");
            if (arrivalCanvas == null) return;

            if (arrivalCanvas.transform is RectTransform canvasRt)
            {
                // Match 3584x2240 (1.60 aspect ratio) accurately
                canvasRt.sizeDelta = new Vector2(896f, 560f);
            }

            Transform bgTf = arrivalCanvas.transform.Find("Background");
            if (bgTf != null)
            {
                if (bgTf is RectTransform bgRt)
                {
                    bgRt.anchorMin = Vector2.zero;
                    bgRt.anchorMax = Vector2.one;
                    bgRt.offsetMin = Vector2.zero;
                    bgRt.offsetMax = Vector2.zero;
                }
                Image bgImg = bgTf.GetComponent<Image>();
                if (bgImg != null && menuSprite != null)
                {
                    bgImg.sprite = menuSprite;
                    bgImg.type = Image.Type.Simple;
                    bgImg.preserveAspect = false;
                    bgImg.color = Color.white;
                    EditorUtility.SetDirty(bgImg);
                }
            }

            // Hide legacy greybox Title & Body text since menu UI.png carries the finished title, subtitle & control legend
            Transform titleTf = arrivalCanvas.transform.Find("Title");
            if (titleTf != null)
            {
                Text titleTxt = titleTf.GetComponent<Text>();
                if (titleTxt != null && customFont != null) titleTxt.font = customFont;
                titleTf.gameObject.SetActive(false);
            }
            Transform bodyTf = arrivalCanvas.transform.Find("Body");
            if (bodyTf != null)
            {
                Text bodyTxt = bodyTf.GetComponent<Text>();
                if (bodyTxt != null && customFont != null) bodyTxt.font = customFont;
                bodyTf.gameObject.SetActive(false);
            }

            // Position & style StartButton at exact pixel placement measured from Aq ba Reference.png
            Transform btnTf = arrivalCanvas.transform.Find("StartButton");
            if (btnTf != null)
            {
                if (btnTf is RectTransform btnRt)
                {
                    btnRt.anchorMin = new Vector2(0.5f, 0.5f);
                    btnRt.anchorMax = new Vector2(0.5f, 0.5f);
                    btnRt.anchoredPosition = new Vector2(0f, -151.5f);
                    btnRt.sizeDelta = new Vector2(189f, 72f);
                }

                Image btnImg = btnTf.GetComponent<Image>();
                if (btnImg != null && btnSprite != null)
                {
                    btnImg.sprite = btnSprite;
                    btnImg.type = Image.Type.Simple;
                    btnImg.preserveAspect = true;
                    btnImg.color = Color.white;
                    EditorUtility.SetDirty(btnImg);
                }

                Button btn = btnTf.GetComponent<Button>();
                if (btn != null)
                {
                    ColorBlock colors = btn.colors;
                    colors.normalColor = Color.white;
                    colors.highlightedColor = new Color(0.90f, 1.0f, 0.88f, 1f);
                    colors.pressedColor = new Color(0.72f, 0.90f, 0.70f, 1f);
                    colors.selectedColor = colors.highlightedColor;
                    colors.colorMultiplier = 1f;
                    btn.colors = colors;
                    EditorUtility.SetDirty(btn);
                }

                // Clear overlapping default text since Start Button.png renders "start swim" crisply
                for (int i = 0; i < btnTf.childCount; i++)
                {
                    Text childTxt = btnTf.GetChild(i).GetComponent<Text>();
                    if (childTxt != null)
                    {
                        if (customFont != null) childTxt.font = customFont;
                        childTxt.text = string.Empty;
                        childTxt.gameObject.SetActive(false);
                    }
                }
            }

            Debug.Log($"[Aquaba] Configured ArrivalCanvas with menu UI.png & Start Button.png (font={(customFont != null ? customFont.name : "none")}).");
        }

        private static Sprite LoadAsSprite(string assetPath, int maxSize)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
                if (!importer.sRGBTexture) { importer.sRGBTexture = true; changed = true; }
                if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
                if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
                if (importer.maxTextureSize != maxSize) { importer.maxTextureSize = maxSize; changed = true; }
                if (changed) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static void BuildAndScatterFloatingPlasticWaste(
            float innerMinX,
            float innerMaxX,
            float avgSeabedY,
            float waterY,
            float maxCorridorZ)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpLit == null) return;

            var wastePrefabs = new List<(GameObject prefab, float targetExtentMeters)>();

            // 1. Water Bottle prefab & transparent-label material
            string bottleRgbaPath = $"{BottleTexFolder}/WaterBottle_RGBA.png";
            Texture2D bottleTex = BuildWaterBottleRgbaTexture(
                $"{BottleTexFolder}/final bottle color.002.jpg",
                $"{BottleTexFolder}/final bottle alpha.png",
                bottleRgbaPath);
            string bottleNormPath = $"{BottleTexFolder}/final bottle normal.002.jpg";
            EnsureNormalMapImport(bottleNormPath);

            Material bottleMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_WaterBottle_Imported.mat",
                urpLit,
                bottleTex,
                AssetDatabase.LoadAssetAtPath<Texture2D>(bottleNormPath),
                null,
                transparent: true,
                tint: new Color(0.92f, 0.98f, 1.0f, 0.85f),
                smoothness: 0.80f);

            GameObject bottlePf = BuildAutoScaledDebrisPrefab(BottleFbxPath, "Assets/Aquaba/Prefabs/PF_WaterBottle.prefab", bottleMat, 0.195f);
            if (bottlePf != null) wastePrefabs.Add((bottlePf, 0.195f));

            // 2. Upright White Plastic Cup (30% smaller -> 0.112m)
            string cupWhiteNorm = $"{CupTexFolder}/SM_plastic_cup_T_plastic_cup_white_Normal_1001.png";
            EnsureNormalMapImport(cupWhiteNorm);
            Material cupWhiteMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_PlasticCup_White.mat",
                urpLit,
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_T_plastic_cup_white_BaseColor_1001-Opacity.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(cupWhiteNorm),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_T_plastic_cup_white_Metallic_1001-SM_plastic_.png"),
                transparent: true,
                tint: new Color(0.95f, 0.97f, 0.99f, 0.82f),
                smoothness: 0.55f);

            GameObject cupPf = BuildAutoScaledDebrisPrefab(CupWhiteFbxPath, "Assets/Aquaba/Prefabs/PF_PlasticCup.prefab", cupWhiteMat, 0.112f);
            if (cupPf != null) wastePrefabs.Add((cupPf, 0.112f));

            // 3. Crushed Plastic Cup (White & Clear variants, 30% smaller -> 0.112m)
            string crushedWhiteNorm = $"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_white_Normal_10.png";
            EnsureNormalMapImport(crushedWhiteNorm);
            Material crushedWhiteMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_PlasticCup_Crushed_White.mat",
                urpLit,
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_white_BaseColor.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(crushedWhiteNorm),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_white_Metallic-.png"),
                transparent: false,
                tint: Color.white,
                smoothness: 0.45f);

            GameObject crushedWhitePf = BuildAutoScaledDebrisPrefab(CupCrushedFbxPath, "Assets/Aquaba/Prefabs/PF_PlasticCup_Crushed_White.prefab", crushedWhiteMat, 0.112f);
            if (crushedWhitePf != null) wastePrefabs.Add((crushedWhitePf, 0.112f));

            string crushedClearNorm = $"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_clear_Normal_10.png";
            EnsureNormalMapImport(crushedClearNorm);
            Material crushedClearMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_PlasticCup_Crushed_Clear.mat",
                urpLit,
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_clear_BaseColor.png"),
                AssetDatabase.LoadAssetAtPath<Texture2D>(crushedClearNorm),
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{CupTexFolder}/SM_plastic_cup_crushed_T_plastic_cup_crushed_clear_Metallic-.png"),
                transparent: true,
                tint: new Color(0.92f, 0.97f, 1.0f, 0.78f),
                smoothness: 0.72f);

            GameObject crushedClearPf = BuildAutoScaledDebrisPrefab(CupCrushedFbxPath, "Assets/Aquaba/Prefabs/PF_PlasticCup_Crushed_Clear.prefab", crushedClearMat, 0.112f);
            if (crushedClearPf != null) wastePrefabs.Add((crushedClearPf, 0.112f));

            if (wastePrefabs.Count == 0)
            {
                Debug.LogWarning("[Aquaba] No bottle or cup FBXs found to scatter.");
                return;
            }

            // Scatter randomly floating across Transition (Z~28.5m) through Degraded End (Z~68.5m) with strict non-overlap checks
            GameObject envRoot = GameObject.Find("Environment_RiverCorridor");
            Transform parent = envRoot != null ? envRoot.transform : null;
            GameObject existing = GameObject.Find("FloatingPlasticWaste_Scattered");
            if (existing != null) UnityEngine.Object.DestroyImmediate(existing);
            Physics.SyncTransforms();

            GameObject container = new GameObject("FloatingPlasticWaste_Scattered");
            if (parent != null) container.transform.SetParent(parent, false);

            float minX = innerMinX + 0.50f;
            float maxX = innerMaxX - 0.50f;
            if (minX >= maxX) { minX = -2.2f; maxX = 1.0f; }

            float minY = avgSeabedY + 0.35f;
            float maxY = Mathf.Max(minY + 0.55f, waterY - 0.25f);
            float minZ = 28.5f;
            float endZ = Mathf.Clamp(maxCorridorZ - 1.2f, 48f, 68.5f);

            var rng = new System.Random(20261206);
            int totalToPlace = 48;
            int placed = 0;
            const float minSeparation = 0.62f;
            float minSepSqr = minSeparation * minSeparation;
            var placedAnchors = new List<Vector3>(totalToPlace);
            int attempts = 0;
            int maxAttempts = totalToPlace * 18;

            while (placed < totalToPlace && attempts < maxAttempts)
            {
                attempts++;
                float t = Mathf.Pow((float)rng.NextDouble(), 0.78f);
                float z = Mathf.Lerp(minZ, endZ, t);
                float x = Mathf.Lerp(minX, maxX, (float)rng.NextDouble());
                float y = Mathf.Lerp(minY, maxY, (float)rng.NextDouble());
                Vector3 candidate = new Vector3(x, y, z);

                // Prevent any floating items from overlapping or entering each other (accounting for drift amplitude)
                bool tooClose = false;
                for (int p = 0; p < placedAnchors.Count; p++)
                {
                    if ((placedAnchors[p] - candidate).sqrMagnitude < minSepSqr)
                    {
                        tooClose = true;
                        break;
                    }
                }
                if (tooClose) continue;

                // Prevent entering seabed, side rocks, boat, coral, or existing scene colliders
                if (Physics.CheckSphere(candidate, 0.26f, ~0, QueryTriggerInteraction.Ignore))
                {
                    continue;
                }

                var chosen = wastePrefabs[rng.Next(wastePrefabs.Count)];
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(chosen.prefab, container.transform);
                inst.name = $"{chosen.prefab.name}_{placed:00}";
                inst.transform.position = candidate;
                inst.transform.rotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f);

                float scaleVar = Mathf.Lerp(0.88f, 1.15f, (float)rng.NextDouble());
                inst.transform.localScale *= scaleVar;

                FloatingDebrisDrift drift = inst.GetComponent<FloatingDebrisDrift>() ?? inst.AddComponent<FloatingDebrisDrift>();
                drift.Configure(
                    minY - 0.08f,
                    maxY + 0.05f,
                    Mathf.Lerp(0.03f, 0.06f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.35f, 0.70f, (float)rng.NextDouble()),
                    Mathf.Lerp(0.02f, 0.045f, (float)rng.NextDouble()),
                    new Vector3(
                        Mathf.Lerp(-5f, 5f, (float)rng.NextDouble()),
                        Mathf.Lerp(-8f, 8f, (float)rng.NextDouble()),
                        Mathf.Lerp(-5f, 5f, (float)rng.NextDouble())),
                    (float)rng.NextDouble() * Mathf.PI * 2f);

                placedAnchors.Add(candidate);
                placed++;
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Aquaba] Built {wastePrefabs.Count} solid collidable plastic prefabs (30% smaller) and scattered {placed} non-overlapping bottles & cups across Z=[{minZ:F1}, {endZ:F1}].");
        }

        private static Texture2D BuildWaterBottleRgbaTexture(string colorPath, string alphaPath, string outputPngPath)
        {
            Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(outputPngPath);
            if (existing != null) return existing;

            Texture2D colTex = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
            Texture2D alphaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(alphaPath);
            if (colTex == null) return null;

            bool prevCol = SetTextureReadable(colorPath, true);
            bool prevAlpha = alphaTex != null && SetTextureReadable(alphaPath, true);
            colTex = AssetDatabase.LoadAssetAtPath<Texture2D>(colorPath);
            alphaTex = AssetDatabase.LoadAssetAtPath<Texture2D>(alphaPath);

            Texture2D result = new Texture2D(colTex.width, colTex.height, TextureFormat.RGBA32, true);
            Color32[] cols = colTex.GetPixels32();
            Color32[] alphas = alphaTex != null ? alphaTex.GetPixels32() : null;

            for (int i = 0; i < cols.Length; i++)
            {
                Color32 c = cols[i];
                // final bottle alpha.png stores opacity in its alpha (.a) channel (with RGB=0)
                byte a = 175;
                if (alphas != null && alphas.Length == cols.Length)
                {
                    byte rawA = Math.Max(alphas[i].a, alphas[i].r);
                    a = (byte)Mathf.Clamp(rawA, 110, 255);
                }

                // Clear plastic areas appear black in color.002.jpg; lift dark transparent shell to subtle icy blue-white
                if (c.r < 12 && c.g < 12 && c.b < 12)
                {
                    cols[i] = new Color32(205, 228, 238, a);
                }
                else
                {
                    cols[i] = new Color32(c.r, c.g, c.b, 255);
                }
            }

            result.SetPixels32(cols);
            result.Apply();
            File.WriteAllBytes(outputPngPath, result.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(result);

            SetTextureReadable(colorPath, prevCol);
            if (alphaTex != null) SetTextureReadable(alphaPath, prevAlpha);

            AssetDatabase.ImportAsset(outputPngPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(outputPngPath) as TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(outputPngPath);
        }

        private static Material CreateOrUpdatePlasticMaterial(
            string matPath,
            Shader urpLit,
            Texture2D baseMap,
            Texture2D bumpMap,
            Texture2D metallicMap,
            bool transparent,
            Color tint,
            float smoothness)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = urpLit;
            }

            mat.shaderKeywords = Array.Empty<string>();
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTexture("_MainTex", baseMap);
            }
            if (bumpMap != null)
            {
                mat.SetTexture("_BumpMap", bumpMap);
                mat.SetFloat("_BumpScale", 0.8f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallicMap != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallicMap);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetColor("_Color", tint);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallicMap != null ? 0.15f : 0.05f);
            mat.SetFloat("_Cull", 0f); // Double-sided so thin cup/bottle walls don't vanish from inside angles

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 1f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_ZWrite", 1f);
                mat.SetOverrideTag("RenderType", "Opaque");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            }

            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static GameObject BuildAutoScaledDebrisPrefab(string fbxPath, string prefabPath, Material mat, float targetMaxDimension)
        {
            GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) return null;

            GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            foreach (Renderer r in temp.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            foreach (Collider c in temp.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(c);
            }

            Bounds b = ComputeCombinedBounds(temp.transform);
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxDim > 0.0001f)
            {
                float normScale = targetMaxDimension / maxDim;
                temp.transform.localScale *= normScale;
            }

            // Add solid convex MeshCollider onto each submesh so bottles & cups have real physical collision
            foreach (MeshFilter mf in temp.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                mc.isTrigger = false;
            }

            if (temp.GetComponent<FloatingDebrisDrift>() == null)
            {
                temp.AddComponent<FloatingDebrisDrift>();
            }

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, prefabPath);
            UnityEngine.Object.DestroyImmediate(temp);
            return saved;
        }

        private static void UpgradeQuestControllerModels()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (urpLit == null) return;

            Material shellMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_ControllerShell_White.mat",
                urpLit, null, null, null, false, new Color(0.92f, 0.94f, 0.97f, 1f), 0.55f);
            Material gripMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_ControllerGrip_Dark.mat",
                urpLit, null, null, null, false, new Color(0.11f, 0.12f, 0.14f, 1f), 0.35f);
            Material accentMat = CreateOrUpdatePlasticMaterial(
                "Assets/Aquaba/Materials/Mat_ControllerAccent_Aqua.mat",
                urpLit, null, null, null, false, new Color(0.18f, 0.85f, 0.92f, 1f), 0.78f);
            accentMat.SetColor("_EmissionColor", new Color(0.06f, 0.35f, 0.42f, 1f));
            accentMat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(accentMat);

            GameObject leftPrefab = BuildQuestControllerPrefab("Assets/Aquaba/Prefabs/PF_QuestController_Left.prefab", isLeft: true, shellMat, gripMat, accentMat);
            GameObject rightPrefab = BuildQuestControllerPrefab("Assets/Aquaba/Prefabs/PF_QuestController_Right.prefab", isLeft: false, shellMat, gripMat, accentMat);

            ReplaceControllerVisual("Left Controller", leftPrefab);
            ReplaceControllerVisual("Right Controller", rightPrefab);

            Debug.Log("[Aquaba] Replaced cylinder ControllerVisuals with detailed Quest 3 Touch Plus 3D controller models.");
        }

        private static GameObject BuildQuestControllerPrefab(string prefabPath, bool isLeft, Material shellMat, Material gripMat, Material accentMat)
        {
            float mirror = isLeft ? -1f : 1f;
            GameObject root = new GameObject(isLeft ? "PF_QuestController_Left" : "PF_QuestController_Right");

            // Ergonomic slanted handle barrel (no colliders so controllers never trigger XR swim overlap depenetration)
            AddControllerPart(root.transform, "GripHandle", PrimitiveType.Capsule, gripMat,
                new Vector3(0f, -0.040f, -0.024f), new Vector3(28f, 0f, mirror * 5f), new Vector3(0.036f, 0.056f, 0.042f));

            // Palm bolster / trigger housing
            AddControllerPart(root.transform, "UpperBody", PrimitiveType.Capsule, gripMat,
                new Vector3(0f, 0.002f, 0.005f), new Vector3(72f, 0f, 0f), new Vector3(0.042f, 0.036f, 0.034f));

            // Signature matte-white slanted Touch Plus faceplate
            AddControllerPart(root.transform, "Faceplate", PrimitiveType.Cylinder, shellMat,
                new Vector3(0f, 0.018f, 0.014f), new Vector3(24f, 0f, 0f), new Vector3(0.054f, 0.007f, 0.064f));

            // Accent ring around top rim
            AddControllerPart(root.transform, "TrimRing", PrimitiveType.Cylinder, accentMat,
                new Vector3(0f, 0.0155f, 0.013f), new Vector3(24f, 0f, 0f), new Vector3(0.056f, 0.003f, 0.066f));

            // Thumbstick shaft + concave cap
            AddControllerPart(root.transform, "ThumbstickBase", PrimitiveType.Cylinder, accentMat,
                new Vector3(-mirror * 0.010f, 0.025f, 0.022f), new Vector3(24f, 0f, 0f), new Vector3(0.013f, 0.006f, 0.013f));
            AddControllerPart(root.transform, "ThumbstickCap", PrimitiveType.Cylinder, gripMat,
                new Vector3(-mirror * 0.010f, 0.031f, 0.024f), new Vector3(24f, 0f, 0f), new Vector3(0.017f, 0.0025f, 0.017f));

            // Primary / Secondary face buttons (X/Y on Left, A/B on Right)
            AddControllerPart(root.transform, isLeft ? "Btn_X" : "Btn_A", PrimitiveType.Cylinder, gripMat,
                new Vector3(mirror * 0.009f, 0.023f, 0.006f), new Vector3(24f, 0f, 0f), new Vector3(0.009f, 0.003f, 0.009f));
            AddControllerPart(root.transform, isLeft ? "Btn_Y" : "Btn_B", PrimitiveType.Cylinder, gripMat,
                new Vector3(mirror * 0.014f, 0.027f, 0.020f), new Vector3(24f, 0f, 0f), new Vector3(0.009f, 0.003f, 0.009f));

            // Menu / Oculus button
            AddControllerPart(root.transform, isLeft ? "Btn_Menu" : "Btn_Meta", PrimitiveType.Cylinder, accentMat,
                new Vector3(-mirror * 0.006f, 0.020f, -0.004f), new Vector3(24f, 0f, 0f), new Vector3(0.007f, 0.002f, 0.007f));

            // Index Trigger & Side Grip Trigger
            AddControllerPart(root.transform, "IndexTrigger", PrimitiveType.Cube, shellMat,
                new Vector3(0f, -0.008f, 0.032f), new Vector3(18f, 0f, 0f), new Vector3(0.014f, 0.022f, 0.016f));
            AddControllerPart(root.transform, "GripTrigger", PrimitiveType.Cube, shellMat,
                new Vector3(-mirror * 0.018f, -0.032f, -0.008f), new Vector3(28f, 0f, mirror * 5f), new Vector3(0.008f, 0.028f, 0.018f));

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            UnityEngine.Object.DestroyImmediate(root);
            return saved;
        }

        private static void AddControllerPart(
            Transform parent,
            string name,
            PrimitiveType primitive,
            Material mat,
            Vector3 localPos,
            Vector3 localEuler,
            Vector3 localScale)
        {
            GameObject part = GameObject.CreatePrimitive(primitive);
            part.name = name;
            UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(localEuler);
            part.transform.localScale = localScale;
            MeshRenderer mr = part.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private static void ReplaceControllerVisual(string controllerName, GameObject modelPrefab)
        {
            if (modelPrefab == null) return;
            GameObject controller = GameObject.Find(controllerName);
            if (controller == null) return;

            Transform oldVisual = controller.transform.Find("ControllerVisual");
            if (oldVisual != null)
            {
                UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);
            }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, controller.transform);
            inst.name = "ControllerVisual";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
        }

        private static Mesh CreateOrLoadSubdividedPlaneMesh(int segX, int segZ)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(RippleMeshPath);
            if (existing != null) return existing;

            Mesh mesh = new Mesh { name = "WaterRipplePlaneMesh" };
            int vCountX = segX + 1;
            int vCountZ = segZ + 1;
            var verts = new Vector3[vCountX * vCountZ];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segX * segZ * 6];

            for (int z = 0; z < vCountZ; z++)
            {
                float tz = (float)z / segZ;
                for (int x = 0; x < vCountX; x++)
                {
                    float tx = (float)x / segX;
                    int idx = z * vCountX + x;
                    verts[idx] = new Vector3(tx - 0.5f, 0f, tz - 0.5f);
                    uvs[idx] = new Vector2(tx, tz);
                }
            }

            int ti = 0;
            for (int z = 0; z < segZ; z++)
            {
                for (int x = 0; x < segX; x++)
                {
                    int a = z * vCountX + x;
                    int b = a + 1;
                    int c = a + vCountX;
                    int d = c + 1;
                    tris[ti++] = a;
                    tris[ti++] = c;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = c;
                    tris[ti++] = d;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            AssetDatabase.CreateAsset(mesh, RippleMeshPath);
            return mesh;
        }

        private static void TuneFogAndSwimBands(
            Material eelMat,
            Material seabedMat,
            Material godRayMat,
            float innerMinX,
            float innerMaxX,
            float avgSeabedY,
            float maxSwimCeilingY,
            float waterY,
            float minCorridorZ = 6.8f,
            float maxCorridorZ = 69.8f)
        {
            // 1. Tighten underwater fog for realistic swimmer visibility + heavy fog veil at Seabed1 start
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.095f;

            EnvironmentZoneController envCtrl = UnityEngine.Object.FindFirstObjectByType<EnvironmentZoneController>();
            if (envCtrl != null)
            {
                SerializedObject so = new SerializedObject(envCtrl);
                SetPresetFog(so.FindProperty("healthyPreset"), 0.095f);
                SetPresetFog(so.FindProperty("transitionPreset"), 0.145f);
                SetPresetFog(so.FindProperty("degradedPreset"), 0.19f);
                SetPresetPlantTint(so.FindProperty("healthyPreset"), new Color(0.84f, 1.0f, 0.78f, 1f));
                SetPresetPlantTint(so.FindProperty("transitionPreset"), new Color(0.68f, 0.68f, 0.40f, 1f));
                SetPresetPlantTint(so.FindProperty("degradedPreset"), new Color(0.48f, 0.46f, 0.30f, 1f));
                SetPresetParticles(so.FindProperty("healthyPreset"), 175f, new Color(0.90f, 0.99f, 1.0f, 0.94f));
                SetPresetParticles(so.FindProperty("transitionPreset"), 190f, new Color(0.82f, 0.88f, 0.74f, 0.86f));
                SetPresetParticles(so.FindProperty("degradedPreset"), 205f, new Color(0.70f, 0.66f, 0.56f, 0.82f));
                SetPropFloat(so, "startBoundaryFogDensity", 0.21f);
                SetPropFloat(so, "startBoundaryFogDistance", 9.0f);
                SetSerializedObjectRef(so, "seabedCausticsMaterial", seabedMat);
                SetSerializedObjectRef(so, "godRayMaterial", godRayMat);
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(envCtrl);
                BindEelgrassDynamicMaterial(eelMat);
            }

            // 2. Tune camera far clip for Quest 3 performance + realistic fog cutoff
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                mainCam.farClipPlane = 45f;
                EditorUtility.SetDirty(mainCam);
            }

            // 3. Configure vertical swim band, tight X/Z corridor clamp (never over side rocks), and idle buoyancy
            float safeMinX = innerMinX + 0.38f;
            float safeMaxX = innerMaxX - 0.38f;
            if (safeMaxX - safeMinX < 1.5f)
            {
                float mid = 0.5f * (innerMinX + innerMaxX);
                safeMinX = mid - 0.75f;
                safeMaxX = mid + 0.75f;
            }

            UnderwaterSwimLocomotion swim = UnityEngine.Object.FindFirstObjectByType<UnderwaterSwimLocomotion>();
            if (swim != null)
            {
                SerializedObject so = new SerializedObject(swim);
                SetPropFloat(so, "maxSwimSpeed", 1.65f);
                SetPropFloat(so, "verticalSwimSpeed", 1.05f);
                SetPropFloat(so, "swimmerRadius", 0.42f);
                SetPropFloat(so, "minHeightAboveFloor", 0.72f);
                SetPropFloat(so, "minFloorY", avgSeabedY + 0.70f);
                SetPropFloat(so, "maxCeilingY", maxSwimCeilingY);
                SetPropFloat(so, "waterSurfaceY", waterY);
                SetPropFloat(so, "surfaceClearance", 0.45f);
                SetPropBool(so, "clampCorridorX", true);
                SetPropFloat(so, "minCorridorX", safeMinX);
                SetPropFloat(so, "maxCorridorX", safeMaxX);
                SetPropBool(so, "clampCorridorZ", true);
                SetPropFloat(so, "minCorridorZ", minCorridorZ);
                SetPropFloat(so, "maxCorridorZ", maxCorridorZ);
                SetPropBool(so, "enableBuoyancyBob", true);
                SetPropFloat(so, "idleBobAmplitude", 0.045f);
                SetPropFloat(so, "idleBobFrequency", 0.90f);

                SerializedProperty maskProp = so.FindProperty("collisionMask");
                if (maskProp != null) maskProp.intValue = ~(1 << 2);

                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(swim);
            }
        }

        private static void BindEelgrassDynamicMaterial(Material eelMat)
        {
            if (eelMat == null) return;
            EnvironmentZoneController envCtrl = UnityEngine.Object.FindFirstObjectByType<EnvironmentZoneController>();
            if (envCtrl == null) return;

            SerializedObject so = new SerializedObject(envCtrl);
            SerializedProperty arr = so.FindProperty("dynamicVegetationMaterials");
            if (arr == null || !arr.isArray) return;

            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == eelMat) return;
            }

            int idx = arr.arraySize;
            arr.InsertArrayElementAtIndex(idx);
            arr.GetArrayElementAtIndex(idx).objectReferenceValue = eelMat;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(envCtrl);
        }

        private static void EnsurePolishMarker()
        {
            if (GameObject.Find(PolishMarkerName) != null) return;
            GameObject managers = GameObject.Find("AquabaManagers");
            GameObject marker = new GameObject(PolishMarkerName);
            if (managers != null) marker.transform.SetParent(managers.transform, false);
        }

        private static bool TryRaycastSeabed(float x, float z, out RaycastHit bestHit)
        {
            bestHit = default;
            RaycastHit[] hits = Physics.RaycastAll(new Vector3(x, 25f, z), Vector3.down, 45f, ~0, QueryTriggerInteraction.Ignore);
            float minDist = float.MaxValue;
            bool found = false;

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider == null) continue;
                string path = GetHierarchyPath(hit.collider.transform);
                if (ContainsAny(path, "Seabed", "Riverbed") && hit.distance < minDist)
                {
                    minDist = hit.distance;
                    bestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private static Bounds ComputeCombinedBounds(Transform root)
        {
            Renderer[] rends = root.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(root.position, Vector3.one * 0.2f);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++)
            {
                b.Encapsulate(rends[i].bounds);
            }
            return b;
        }

        private static string GetHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            foreach (string needle in needles)
            {
                if (text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }
            return false;
        }

        private static void SetPresetFog(SerializedProperty presetProp, float fogDensity)
        {
            if (presetProp == null) return;
            SerializedProperty densityProp = presetProp.FindPropertyRelative("fogDensity");
            if (densityProp != null) densityProp.floatValue = fogDensity;
        }

        private static void SetPresetPlantTint(SerializedProperty presetProp, Color tint)
        {
            if (presetProp == null) return;
            SerializedProperty tintProp = presetProp.FindPropertyRelative("healthyPlantTint");
            if (tintProp != null) tintProp.colorValue = tint;
        }

        private static void SetPresetParticles(SerializedProperty presetProp, float emissionRate, Color particleColor)
        {
            if (presetProp == null) return;
            SerializedProperty rateProp = presetProp.FindPropertyRelative("particleEmissionRate");
            if (rateProp != null) rateProp.floatValue = emissionRate;
            SerializedProperty colProp = presetProp.FindPropertyRelative("particleColor");
            if (colProp != null) colProp.colorValue = particleColor;
        }

        private static void SetPropFloat(SerializedObject so, string name, float val)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.floatValue = val;
        }

        private static void SetPropBool(SerializedObject so, string name, bool val)
        {
            SerializedProperty p = so.FindProperty(name);
            if (p != null) p.boolValue = val;
        }

        private static void SetSerializedField(UnityEngine.Object target, string fieldName, object value)
        {
            if (target == null) return;
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(fieldName);
            if (prop == null) return;
            if (value == null && prop.propertyType == SerializedPropertyType.ObjectReference) prop.objectReferenceValue = null;
            else if (value is UnityEngine.Object obj) prop.objectReferenceValue = obj;
            else if (value is Vector3 vec) prop.vector3Value = vec;
            else if (value is float f) prop.floatValue = f;
            else if (value is bool b) prop.boolValue = b;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float Average(List<float> values)
        {
            float sum = 0f;
            foreach (float v in values) sum += v;
            return sum / Mathf.Max(1, values.Count);
        }

        private static float Percentile(List<float> values, float normalizedPercentile)
        {
            if (values == null || values.Count == 0) return 0f;
            values.Sort();
            int idx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Clamp01(normalizedPercentile) * (values.Count - 1)), 0, values.Count - 1);
            return values[idx];
        }

        private static float Median(List<float> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }
    }
}
