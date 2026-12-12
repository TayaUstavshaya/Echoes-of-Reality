using System;
using System.Collections.Generic;
using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace EchoesOfReality.Editor
{
    /// <summary>
    /// Consolidated Unity 6 Editor setup for V14-V17 visual, audio, UI tutorial, weapon stat,
    /// recoil/heat-glow, floating combat text, enemy projectile, and spawn rift upgrades.
    /// Safe to re-run from menu; preserves all Unity 6 XR/Input/Session fixes.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupUnity6Polish
    {
        private const string DoneMarkerPath = "Library/EchoesSetupUnity6Polish.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ArsenalStandPrefabPath = "Assets/Prefabs/WeaponArsenalStand.prefab";

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");
        private static readonly int BumpScaleId = Shader.PropertyToID("_BumpScale");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int GlossinessId = Shader.PropertyToID("_Glossiness");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int EmissionMapId = Shader.PropertyToID("_EmissionMap");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");

        static EchoesSetupUnity6Polish()
        {
            if (File.Exists(DoneMarkerPath))
            {
                return;
            }

            EditorApplication.delayCall += TryRunAutoSetup;
        }

        private static void TryRunAutoSetup()
        {
            if (File.Exists(DoneMarkerPath))
            {
                return;
            }

            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                return;
            }

            ApplyAllPolish(forceSaveScene: true);
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredEditMode)
            {
                return;
            }

            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            if (!File.Exists(DoneMarkerPath))
            {
                EditorApplication.delayCall += () => ApplyAllPolish(forceSaveScene: true);
            }
        }

        /// <summary>
        /// Applies all V14-V17 materials, FBX models, card/crystal descriptions, tutorial UI,
        /// and V17 combat pools onto SampleScene and WeaponArsenalStand prefab.
        /// </summary>
        [MenuItem("Echoes of Reality/Apply Unity 6 Polish (V14-V17)")]
        public static void ApplyAllPolishMenu()
        {
            ApplyAllPolish(forceSaveScene: true);
        }

        private static void ApplyAllPolish(bool forceSaveScene)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[EchoesSetupUnity6Polish] Deferred while Play Mode is active.");
                return;
            }

            ConfigureTextures();
            MaterialSet mats = CreateOrUpdateMaterials();
            UpdateAnomalyPrefabs();

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || activeScene.path != ScenePath)
            {
                if (File.Exists(ScenePath))
                {
                    activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                }
            }

            UpgradeWeaponRackItems(mats);
            UpgradeArsenalStandSceneAndPrefab(mats);
            BuildTutorialAndShopUI();
            WireV17Systems(mats);

            AssetDatabase.SaveAssets();
            if (activeScene.IsValid() && forceSaveScene)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
            }

            Directory.CreateDirectory(Path.GetDirectoryName(DoneMarkerPath) ?? "Library");
            File.WriteAllText(DoneMarkerPath, "Applied UTC: " + DateTime.UtcNow.ToString("O"));
            Debug.Log("[EchoesSetupUnity6Polish] V14-V17 Unity 6 polish setup completed successfully.");
        }

        // =====================================================================
        // Phase 1: Texture Importers
        // =====================================================================

        private static void ConfigureTextures()
        {
            bool anyReimported = false;

            anyReimported |= ConfigureUiSprite("Assets/Textures/UI_BarFill.png");

            string[] normalMaps =
            {
                "Assets/Textures/Tex_BrushedMetal_Normal.png",
                "Assets/Textures/Tex_CarbonWeave_Normal.png",
                "Assets/Textures/Tex_Ceramic_Normal.png",
                "Assets/Textures/Tex_GripKnurl_Normal.png",
                "Assets/Textures/Anomaly_Crystal_Normal.png"
            };
            for (int i = 0; i < normalMaps.Length; i++)
            {
                anyReimported |= ConfigureColorOrNormalTexture(normalMaps[i], isNormal: true, wrap: TextureWrapMode.Repeat);
            }

            string[] repeatTextures =
            {
                "Assets/Textures/Tex_BrushedMetal_Albedo.png",
                "Assets/Textures/Tex_CarbonWeave_Albedo.png",
                "Assets/Textures/Tex_GripKnurl_Albedo.png",
                "Assets/Textures/Anomaly_Phantom_Albedo.png",
                "Assets/Textures/Anomaly_Phantom_Emission.png",
                "Assets/Textures/Anomaly_Wraith_Albedo.png",
                "Assets/Textures/Anomaly_Wraith_Emission.png",
                "Assets/Textures/Anomaly_Banshee_Albedo.png",
                "Assets/Textures/Anomaly_Banshee_Emission.png",
                "Assets/Textures/Anomaly_Teleporter_Albedo.png",
                "Assets/Textures/Anomaly_Teleporter_Emission.png",
                "Assets/Textures/Anomaly_Boss_Albedo.png",
                "Assets/Textures/Anomaly_Boss_Emission.png"
            };
            for (int i = 0; i < repeatTextures.Length; i++)
            {
                anyReimported |= ConfigureColorOrNormalTexture(repeatTextures[i], isNormal: false, wrap: TextureWrapMode.Repeat);
            }

            anyReimported |= ConfigureColorOrNormalTexture("Assets/Textures/Tex_ScannerRadar_Albedo.png", isNormal: false, wrap: TextureWrapMode.Clamp);
            anyReimported |= ConfigureColorOrNormalTexture("Assets/Textures/Tex_ScannerRadar_Emission.png", isNormal: false, wrap: TextureWrapMode.Clamp);

            if (anyReimported)
            {
                AssetDatabase.Refresh();
            }
        }

        private static bool ConfigureUiSprite(string assetPath)
        {
            if (!File.Exists(assetPath)) return false;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;

            bool dirty = importer.textureType != TextureImporterType.Sprite
                         || importer.spriteImportMode != SpriteImportMode.Single
                         || !importer.sRGBTexture
                         || !importer.alphaIsTransparency
                         || importer.filterMode != FilterMode.Bilinear
                         || importer.wrapMode != TextureWrapMode.Clamp;

            if (!dirty) return false;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.sRGBTexture = true;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return true;
        }

        private static bool ConfigureColorOrNormalTexture(string assetPath, bool isNormal, TextureWrapMode wrap)
        {
            if (!File.Exists(assetPath)) return false;
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return false;

            TextureImporterType expectedType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool expectedSrgb = !isNormal;
            bool dirty = importer.textureType != expectedType
                         || (!isNormal && importer.sRGBTexture != expectedSrgb)
                         || importer.wrapMode != wrap;

            if (!dirty) return false;

            importer.textureType = expectedType;
            if (!isNormal)
            {
                importer.sRGBTexture = true;
            }
            importer.wrapMode = wrap;
            importer.SaveAndReimport();
            return true;
        }

        // =====================================================================
        // Phase 2: Materials (V15, V17, and Anomaly Revealed Mats)
        // =====================================================================

        private sealed class MaterialSet
        {
            public Material CeramicWhite;
            public Material CarbonBody;
            public Material DarkGunmetal;
            public Material BrushedChrome;
            public Material GripRubber;
            public Material AccentEmerald;
            public Material AccentViolet;
            public Material AccentOrange;
            public Material AccentIceBlue;
            public Material GlowCyan;
            public Material GlowEmerald;
            public Material GlowViolet;
            public Material GlowAmber;
            public Material GlowIceCyan;
            public Material ScannerScreen;
            public Material MedShell;
            public Material MedTrim;
            public Material MedCross;
            public Material MedGlow;
            public Material GrenShell;
            public Material EnemyOrbMat;
            public Material RiftRingMat;
            public Material RiftCoreMat;
        }

        private static void EnsureAssetFolder(string parent, string child)
        {
            string combined = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }

        private static Shader ResolveLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        private static MaterialSet CreateOrUpdateMaterials()
        {
            EnsureAssetFolder("Assets", "Materials");
            EnsureAssetFolder("Assets/Materials", "V15");
            EnsureAssetFolder("Assets/Materials", "V17");

            Texture2D texMetalAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_BrushedMetal_Albedo.png");
            Texture2D texMetalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_BrushedMetal_Normal.png");
            Texture2D texCarbonAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_CarbonWeave_Albedo.png");
            Texture2D texCarbonNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_CarbonWeave_Normal.png");
            Texture2D texCeramicNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_Ceramic_Normal.png");
            Texture2D texGripAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_GripKnurl_Albedo.png");
            Texture2D texGripNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_GripKnurl_Normal.png");
            Texture2D texRadarAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_ScannerRadar_Albedo.png");
            Texture2D texRadarEmission = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Tex_ScannerRadar_Emission.png");
            Texture2D texCrystalNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Anomaly_Crystal_Normal.png");

            var set = new MaterialSet
            {
                CeramicWhite = CreateOrUpdateLitMat("Assets/Materials/V15/V15_CeramicWhite.mat",
                    new Color(0.90f, 0.92f, 0.95f, 1f), 0.08f, 0.58f, null, texCeramicNormal, 0.45f, false, Color.black, null),
                CarbonBody = CreateOrUpdateLitMat("Assets/Materials/V15/V15_CarbonBody.mat",
                    new Color(0.26f, 0.29f, 0.34f, 1f), 0.35f, 0.52f, texCarbonAlbedo, texCarbonNormal, 0.65f, false, Color.black, null),
                DarkGunmetal = CreateOrUpdateLitMat("Assets/Materials/V15/V15_DarkGunmetal.mat",
                    new Color(0.28f, 0.31f, 0.36f, 1f), 0.78f, 0.62f, texMetalAlbedo, texMetalNormal, 0.55f, false, Color.black, null),
                BrushedChrome = CreateOrUpdateLitMat("Assets/Materials/V15/V15_BrushedChrome.mat",
                    new Color(0.76f, 0.80f, 0.85f, 1f), 0.88f, 0.76f, texMetalAlbedo, texMetalNormal, 0.45f, false, Color.black, null),
                GripRubber = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GripRubber.mat",
                    new Color(0.16f, 0.17f, 0.19f, 1f), 0.02f, 0.24f, texGripAlbedo, texGripNormal, 0.75f, false, Color.black, null),

                AccentEmerald = CreateOrUpdateLitMat("Assets/Materials/V15/V15_AccentEmerald.mat",
                    new Color(0.12f, 0.72f, 0.44f, 1f), 0.35f, 0.66f, null, texCeramicNormal, 0.25f, false, Color.black, null),
                AccentViolet = CreateOrUpdateLitMat("Assets/Materials/V15/V15_AccentViolet.mat",
                    new Color(0.54f, 0.28f, 0.90f, 1f), 0.35f, 0.66f, null, texCeramicNormal, 0.25f, false, Color.black, null),
                AccentOrange = CreateOrUpdateLitMat("Assets/Materials/V15/V15_AccentOrange.mat",
                    new Color(0.92f, 0.44f, 0.12f, 1f), 0.35f, 0.66f, null, texCeramicNormal, 0.25f, false, Color.black, null),
                AccentIceBlue = CreateOrUpdateLitMat("Assets/Materials/V15/V15_AccentIceBlue.mat",
                    new Color(0.28f, 0.76f, 0.96f, 1f), 0.35f, 0.68f, null, texCeramicNormal, 0.25f, false, Color.black, null),

                GlowCyan = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GlowCyan.mat",
                    new Color(0.15f, 0.95f, 1.0f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(0.15f, 0.95f, 1.0f, 1f) * 2.4f, null),
                GlowEmerald = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GlowEmerald.mat",
                    new Color(0.20f, 0.96f, 0.48f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(0.20f, 0.96f, 0.48f, 1f) * 2.4f, null),
                GlowViolet = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GlowViolet.mat",
                    new Color(0.72f, 0.34f, 1.0f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(0.72f, 0.34f, 1.0f, 1f) * 2.4f, null),
                GlowAmber = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GlowAmber.mat",
                    new Color(1.0f, 0.56f, 0.14f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(1.0f, 0.56f, 0.14f, 1f) * 2.4f, null),
                GlowIceCyan = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GlowIceCyan.mat",
                    new Color(0.35f, 0.88f, 1.0f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(0.35f, 0.88f, 1.0f, 1f) * 2.4f, null),

                ScannerScreen = CreateOrUpdateLitMat("Assets/Materials/V15/V15_ScannerScreen.mat",
                    Color.white, 0.05f, 0.88f, texRadarAlbedo, null, 0f, true, new Color(0.75f, 0.95f, 1.0f, 1f) * 1.4f, texRadarEmission),

                MedShell = CreateOrUpdateLitMat("Assets/Materials/V15/V15_MedShell.mat",
                    new Color(0.94f, 0.96f, 0.98f, 1f), 0.06f, 0.62f, null, texCeramicNormal, 0.35f, false, Color.black, null),
                MedTrim = CreateOrUpdateLitMat("Assets/Materials/V15/V15_MedTrim.mat",
                    new Color(0.20f, 0.26f, 0.32f, 1f), 0.42f, 0.55f, null, null, 0f, false, Color.black, null),
                // Green cross for Geneva Convention compliance
                MedCross = CreateOrUpdateLitMat("Assets/Materials/V15/V15_MedCross.mat",
                    new Color(0.08f, 0.80f, 0.34f, 1f), 0.05f, 0.60f, null, null, 0f, true, new Color(0.04f, 0.42f, 0.16f, 1f), null),
                MedGlow = CreateOrUpdateLitMat("Assets/Materials/V15/V15_MedGlow.mat",
                    new Color(0.12f, 0.92f, 0.46f, 1f), 0.1f, 0.85f, null, null, 0f, true, new Color(0.12f, 0.92f, 0.46f, 1f) * 2.2f, null),

                GrenShell = CreateOrUpdateLitMat("Assets/Materials/V15/V15_GrenShell.mat",
                    new Color(0.22f, 0.27f, 0.34f, 1f), 0.48f, 0.58f, texCarbonAlbedo, texCarbonNormal, 0.6f, false, Color.black, null),

                EnemyOrbMat = CreateOrUpdateLitMat("Assets/Materials/V17/V17_EnemyOrbMat.mat",
                    new Color(1.0f, 0.18f, 0.42f, 1f), 0.15f, 0.88f, null, null, 0f, true, new Color(1.0f, 0.18f, 0.42f, 1f) * 3.5f, null),
                RiftRingMat = CreateOrUpdateLitMat("Assets/Materials/V17/V17_RiftRingMat.mat",
                    new Color(0.35f, 0.85f, 1.0f, 1f), 0.15f, 0.88f, null, null, 0f, true, new Color(0.35f, 0.85f, 1.0f, 1f) * 3.2f, null),
                RiftCoreMat = CreateOrUpdateTransparentMat("Assets/Materials/V17/V17_RiftCoreMat.mat",
                    new Color(0.06f, 0.02f, 0.14f, 0.88f), new Color(0.22f, 0.08f, 0.45f, 1f))
            };

            UpdateAnomalyRevealedMat("Assets/Materials/RevealedMat.mat",
                "Assets/Textures/Anomaly_Phantom_Albedo.png",
                "Assets/Textures/Anomaly_Phantom_Emission.png",
                texCrystalNormal,
                new Color(0.30f, 0.92f, 1.0f, 1f) * 2.4f);

            UpdateAnomalyRevealedMat("Assets/Materials/WraithRevealedMat.mat",
                "Assets/Textures/Anomaly_Wraith_Albedo.png",
                "Assets/Textures/Anomaly_Wraith_Emission.png",
                texCrystalNormal,
                new Color(0.95f, 0.28f, 0.88f, 1f) * 2.4f);

            UpdateAnomalyRevealedMat("Assets/Materials/BansheeRevealedMat.mat",
                "Assets/Textures/Anomaly_Banshee_Albedo.png",
                "Assets/Textures/Anomaly_Banshee_Emission.png",
                texCrystalNormal,
                new Color(1.0f, 0.22f, 0.25f, 1f) * 2.4f);

            UpdateAnomalyRevealedMat("Assets/Materials/TeleporterRevealedMat.mat",
                "Assets/Textures/Anomaly_Teleporter_Albedo.png",
                "Assets/Textures/Anomaly_Teleporter_Emission.png",
                texCrystalNormal,
                new Color(0.65f, 0.24f, 1.0f, 1f) * 2.5f);

            UpdateAnomalyRevealedMat("Assets/Materials/BossRevealedMat.mat",
                "Assets/Textures/Anomaly_Boss_Albedo.png",
                "Assets/Textures/Anomaly_Boss_Emission.png",
                texCrystalNormal,
                new Color(1.0f, 0.65f, 0.14f, 1f) * 2.6f);

            return set;
        }

        private static Material CreateOrUpdateLitMat(
            string path,
            Color baseColor,
            float metallic,
            float smoothness,
            Texture2D albedoTex,
            Texture2D normalTex,
            float bumpScale,
            bool emissive,
            Color emissionColor,
            Texture2D emissionMap)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader litShader = ResolveLitShader();
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (litShader != null && mat.shader != litShader)
            {
                mat.shader = litShader;
            }

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, baseColor);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, metallic);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, smoothness);
            if (mat.HasProperty(GlossinessId)) mat.SetFloat(GlossinessId, smoothness);

            if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, albedoTex);
            if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, albedoTex);

            if (normalTex != null && mat.HasProperty(BumpMapId))
            {
                mat.SetTexture(BumpMapId, normalTex);
                if (mat.HasProperty(BumpScaleId)) mat.SetFloat(BumpScaleId, bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                if (mat.HasProperty(BumpMapId)) mat.SetTexture(BumpMapId, null);
                mat.DisableKeyword("_NORMALMAP");
            }

            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, emissionColor);
                if (mat.HasProperty(EmissionMapId)) mat.SetTexture(EmissionMapId, emissionMap);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, Color.black);
                if (mat.HasProperty(EmissionMapId)) mat.SetTexture(EmissionMapId, null);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material CreateOrUpdateTransparentMat(string path, Color baseColor, Color emissionColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader litShader = ResolveLitShader();
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, path);
            }

            if (mat.HasProperty(SurfaceId)) mat.SetFloat(SurfaceId, 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, baseColor);
            if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, baseColor);
            if (mat.HasProperty(MetallicId)) mat.SetFloat(MetallicId, 0.05f);
            if (mat.HasProperty(SmoothnessId)) mat.SetFloat(SmoothnessId, 0.85f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, emissionColor);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void UpdateAnomalyRevealedMat(
            string matPath,
            string albedoPath,
            string emissionPath,
            Texture2D normalTex,
            Color emissionColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) return;

            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            Texture2D emission = AssetDatabase.LoadAssetAtPath<Texture2D>(emissionPath);

            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(LegacyColorId)) mat.SetColor(LegacyColorId, Color.white);
            if (albedo != null)
            {
                if (mat.HasProperty(BaseMapId)) mat.SetTexture(BaseMapId, albedo);
                if (mat.HasProperty(MainTexId)) mat.SetTexture(MainTexId, albedo);
            }

            if (normalTex != null && mat.HasProperty(BumpMapId))
            {
                mat.SetTexture(BumpMapId, normalTex);
                if (mat.HasProperty(BumpScaleId)) mat.SetFloat(BumpScaleId, 0.7f);
                mat.EnableKeyword("_NORMALMAP");
            }

            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty(EmissionColorId)) mat.SetColor(EmissionColorId, emissionColor);
            if (emission != null && mat.HasProperty(EmissionMapId))
            {
                mat.SetTexture(EmissionMapId, emission);
            }

            EditorUtility.SetDirty(mat);
        }

        // =====================================================================
        // Phase 3: Anomaly Prefabs (Mesh + RevealedMat + HiddenAmbientLoopClip)
        // =====================================================================

        private static void UpdateAnomalyPrefabs()
        {
            AudioClip humClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/AnomalyHiddenHum.wav");

            UpdateSingleAnomalyPrefab("Assets/Prefabs/PhantomAnomalyPrefab.prefab", "Assets/Models/PhantomAnomaly.fbx", "Assets/Materials/RevealedMat.mat", humClip);
            UpdateSingleAnomalyPrefab("Assets/Prefabs/WraithAnomalyPrefab.prefab", "Assets/Models/WraithGhost.fbx", "Assets/Materials/WraithRevealedMat.mat", humClip);
            UpdateSingleAnomalyPrefab("Assets/Prefabs/BansheeAnomalyPrefab.prefab", "Assets/Models/BansheeGhost.fbx", "Assets/Materials/BansheeRevealedMat.mat", humClip);
            UpdateSingleAnomalyPrefab("Assets/Prefabs/TeleporterAnomalyPrefab.prefab", "Assets/Models/TeleporterGhost.fbx", "Assets/Materials/TeleporterRevealedMat.mat", humClip);
            UpdateSingleAnomalyPrefab("Assets/Prefabs/BossAnomalyPrefab.prefab", "Assets/Models/BossAnomaly.fbx", "Assets/Materials/BossRevealedMat.mat", humClip);
        }

        private static void UpdateSingleAnomalyPrefab(string prefabPath, string fbxPath, string revealedMatPath, AudioClip humClip)
        {
            if (!File.Exists(prefabPath)) return;

            Mesh mesh = LoadFirstMeshFromFbx(fbxPath);
            Material revealedMat = AssetDatabase.LoadAssetAtPath<Material>(revealedMatPath);

            GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
            if (root == null) return;

            try
            {
                Component anomalyComp = root.GetComponent<PhantomAnomaly>();
                if (anomalyComp == null) anomalyComp = root.GetComponent<PhantomTeleporter>();
                if (anomalyComp == null) anomalyComp = root.GetComponent<WaveBoss>();

                if (anomalyComp != null)
                {
                    var so = new SerializedObject(anomalyComp);
                    if (revealedMat != null)
                    {
                        SerializedProperty revProp = so.FindProperty("revealedMaterial");
                        if (revProp != null) revProp.objectReferenceValue = revealedMat;
                    }

                    if (humClip != null)
                    {
                        SerializedProperty humProp = so.FindProperty("hiddenAmbientLoopClip");
                        if (humProp != null) humProp.objectReferenceValue = humClip;
                    }

                    SerializedProperty rendProp = so.FindProperty("targetRenderer");
                    Renderer targetRend = rendProp != null ? rendProp.objectReferenceValue as Renderer : root.GetComponentInChildren<Renderer>(true);
                    if (targetRend != null && mesh != null)
                    {
                        var mf = targetRend.GetComponent<MeshFilter>();
                        if (mf != null)
                        {
                            mf.sharedMesh = mesh;
                        }
                    }

                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Mesh LoadFirstMeshFromFbx(string fbxPath)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Mesh m)
                {
                    return m;
                }
            }
            return null;
        }

        // =====================================================================
        // Phase 4: Weapon Rack Items (5 Blasters, Scanner, Green Medkit, Grenade)
        // =====================================================================

        private static void UpgradeWeaponRackItems(MaterialSet mats)
        {
            UpgradeWeapon("PulsePistolWeapon", "Assets/Models/BlasterModel.fbx",
                new Vector3(0f, -0.052f, -0.010f), new Vector3(0f, 0.032f, 0.185f),
                new Dictionary<string, Material>
                {
                    { "body", mats.CeramicWhite },
                    { "barrel", mats.DarkGunmetal },
                    { "grip", mats.GripRubber },
                    { "glow", mats.GlowCyan }
                });

            UpgradeWeapon("RapidRepeaterWeapon", "Assets/Models/RapidBlaster.fbx",
                new Vector3(0f, -0.052f, -0.010f), new Vector3(0f, 0.026f, 0.245f),
                new Dictionary<string, Material>
                {
                    { "body", mats.CarbonBody },
                    { "barrel", mats.BrushedChrome },
                    { "grip", mats.GripRubber },
                    { "accent", mats.AccentEmerald },
                    { "glow", mats.GlowEmerald }
                });

            UpgradeWeapon("HeavyRailBlasterWeapon", "Assets/Models/RailBlaster.fbx",
                new Vector3(0f, -0.052f, -0.010f), new Vector3(0f, 0.026f, 0.320f),
                new Dictionary<string, Material>
                {
                    { "body", mats.CarbonBody },
                    { "barrel", mats.BrushedChrome },
                    { "grip", mats.GripRubber },
                    { "accent", mats.AccentViolet },
                    { "glow", mats.GlowViolet }
                });

            UpgradeWeapon("PlasmaShotgunBlaster", "Assets/Models/ShotgunBlaster.fbx",
                new Vector3(0f, -0.052f, -0.010f), new Vector3(0f, 0.028f, 0.265f),
                new Dictionary<string, Material>
                {
                    { "body", mats.DarkGunmetal },
                    { "barrel", mats.BrushedChrome },
                    { "grip", mats.GripRubber },
                    { "accent", mats.AccentOrange },
                    { "glow", mats.GlowAmber }
                });

            UpgradeWeapon("StasisBeamBlaster", "Assets/Models/StasisBlaster.fbx",
                new Vector3(0f, -0.052f, -0.010f), new Vector3(0f, 0.026f, 0.265f),
                new Dictionary<string, Material>
                {
                    { "body", mats.CeramicWhite },
                    { "barrel", mats.BrushedChrome },
                    { "grip", mats.GripRubber },
                    { "accent", mats.AccentIceBlue },
                    { "glow", mats.GlowIceCyan }
                });

            UpgradeHandheldScanner(mats);
            UpgradeMedkit(mats);
            UpgradeGrenade(mats);
        }

        private static void UpgradeWeapon(
            string objectName,
            string fbxPath,
            Vector3 gripLocalPos,
            Vector3 muzzleLocalPos,
            Dictionary<string, Material> slotMap)
        {
            GameObject go = FindSceneObject(objectName);
            if (go == null) return;

            ReplaceChildModelWithFbx(go.transform, fbxPath, slotMap, matsFallback: null);

            Transform grip = EnsureChildTransform(go.transform, "GripAttachPoint", gripLocalPos, Quaternion.identity);
            Transform muzzle = EnsureChildTransform(go.transform, "MuzzleOrigin", muzzleLocalPos, Quaternion.identity);

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                grab.attachTransform = grip;
                grab.useDynamicAttach = false;
                EditorUtility.SetDirty(grab);
            }

            var blaster = go.GetComponent<BlasterController>();
            if (blaster != null)
            {
                var so = new SerializedObject(blaster);
                so.FindProperty("muzzleOrigin").objectReferenceValue = muzzle;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(go);
        }

        private static void UpgradeHandheldScanner(MaterialSet mats)
        {
            GameObject go = FindSceneObject("HandheldScanner");
            if (go == null) return;

            ReplaceChildModelWithFbx(go.transform, "Assets/Models/ScannerModel.fbx", new Dictionary<string, Material>
            {
                { "body", mats.CarbonBody },
                { "barrel", mats.BrushedChrome },
                { "grip", mats.GripRubber },
                { "screen", mats.ScannerScreen },
                { "glow", mats.GlowCyan }
            }, matsFallback: mats.CarbonBody);

            Transform grip = EnsureChildTransform(go.transform, "GripAttachPoint", new Vector3(0f, -0.052f, -0.010f), Quaternion.identity);

            var box = go.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = new Vector3(0f, -0.01f, 0.06f);
                box.size = new Vector3(0.095f, 0.185f, 0.24f);
            }

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                grab.attachTransform = grip;
                grab.useDynamicAttach = false;
                EditorUtility.SetDirty(grab);
            }

            EditorUtility.SetDirty(go);
        }

        private static void UpgradeMedkit(MaterialSet mats)
        {
            Transform medSlot = null;
            GameObject rackRoot = GameObject.Find("WeaponRackRoot");
            if (rackRoot != null)
            {
                medSlot = rackRoot.transform.Find("MedkitSlot");
                if (medSlot != null)
                {
                    Vector3 lp = medSlot.localPosition;
                    medSlot.localPosition = new Vector3(lp.x, 0.072f, lp.z);
                }
            }

            GameObject go = FindSceneObject("MedkitItem");
            if (go == null) return;

            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;
            if (medSlot != null)
            {
                go.transform.position = medSlot.position;
            }

            DestroyNamedChildren(go.transform, "TopCrossH", "TopCrossV", "FrontCrossH", "FrontCrossV");
            NormalizeEffectChild(go.transform, "HealParticles");

            Renderer[] spawnedRenderers = ReplaceChildModelWithFbx(go.transform, "Assets/Models/MedkitModel.fbx", new Dictionary<string, Material>
            {
                { "medshell", mats.MedShell },
                { "medtrim", mats.MedTrim },
                { "medcross", mats.MedCross },
                { "medglow", mats.MedGlow }
            }, matsFallback: mats.MedShell);

            Transform grip = EnsureChildTransform(go.transform, "GripAttachPoint", new Vector3(0f, 0.010f, 0f), Quaternion.identity);

            var box = go.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center = new Vector3(0f, 0.01f, 0f);
                box.size = new Vector3(0.155f, 0.125f, 0.095f);
            }

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                grab.attachTransform = grip;
                grab.useDynamicAttach = false;
                EditorUtility.SetDirty(grab);
            }

            var medkit = go.GetComponent<MedkitItem>();
            if (medkit != null)
            {
                var so = new SerializedObject(medkit);
                SerializedProperty rendArray = so.FindProperty("medkitRenderers");
                if (rendArray != null)
                {
                    rendArray.arraySize = spawnedRenderers.Length;
                    for (int i = 0; i < spawnedRenderers.Length; i++)
                    {
                        rendArray.GetArrayElementAtIndex(i).objectReferenceValue = spawnedRenderers[i];
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(go);
        }

        private static void UpgradeGrenade(MaterialSet mats)
        {
            Transform grenSlot = null;
            GameObject rackRoot = GameObject.Find("WeaponRackRoot");
            if (rackRoot != null)
            {
                grenSlot = rackRoot.transform.Find("GrenadeSlot");
                if (grenSlot != null)
                {
                    Vector3 lp = grenSlot.localPosition;
                    grenSlot.localPosition = new Vector3(lp.x, 0.064f, lp.z);
                }
            }

            GameObject go = FindSceneObject("ImpulseGrenade");
            if (go == null) return;

            go.transform.localScale = Vector3.one;
            go.transform.localRotation = Quaternion.identity;
            if (grenSlot != null)
            {
                go.transform.position = grenSlot.position;
            }

            DestroyNamedChildren(go.transform, "CoreRing");
            NormalizeEffectChild(go.transform, "BlastParticles");

            Renderer[] spawnedRenderers = ReplaceChildModelWithFbx(go.transform, "Assets/Models/GrenadeModel.fbx", new Dictionary<string, Material>
            {
                { "grenshell", mats.GrenShell },
                { "barrel", mats.BrushedChrome },
                { "grip", mats.GripRubber },
                { "glow", mats.GlowCyan }
            }, matsFallback: mats.GrenShell);

            Transform grip = EnsureChildTransform(go.transform, "GripAttachPoint", Vector3.zero, Quaternion.identity);

            var sphere = go.GetComponent<SphereCollider>();
            if (sphere != null)
            {
                sphere.radius = 0.052f;
            }

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab != null)
            {
                grab.attachTransform = grip;
                grab.useDynamicAttach = false;
                EditorUtility.SetDirty(grab);
            }

            var grenade = go.GetComponent<ImpulseGrenade>();
            if (grenade != null)
            {
                var so = new SerializedObject(grenade);
                SerializedProperty rendArray = so.FindProperty("grenadeRenderers");
                if (rendArray != null)
                {
                    rendArray.arraySize = spawnedRenderers.Length;
                    for (int i = 0; i < spawnedRenderers.Length; i++)
                    {
                        rendArray.GetArrayElementAtIndex(i).objectReferenceValue = spawnedRenderers[i];
                    }
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(go);
        }

        private static Renderer[] ReplaceChildModelWithFbx(
            Transform root,
            string fbxPath,
            Dictionary<string, Material> slotMap,
            Material matsFallback)
        {
            GameObject fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbxAsset == null)
            {
                return root.GetComponentsInChildren<Renderer>(true);
            }

            Transform existingModel = root.Find("Model");
            if (existingModel != null)
            {
                Object.DestroyImmediate(existingModel.gameObject);
            }
            else
            {
                // Clean up stray root MeshRenderer/MeshFilter if older prototype placed mesh on root.
                var rootMf = root.GetComponent<MeshFilter>();
                var rootMr = root.GetComponent<MeshRenderer>();
                if (rootMr != null) Object.DestroyImmediate(rootMr);
                if (rootMf != null) Object.DestroyImmediate(rootMf);
            }

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, root);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            Collider[] childColliders = instance.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < childColliders.Length; i++)
            {
                Object.DestroyImmediate(childColliders[i]);
            }

            MeshRenderer[] renderers = instance.GetComponentsInChildren<MeshRenderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Material[] shared = renderers[r].sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                var mapped = new Material[shared.Length];
                for (int m = 0; m < shared.Length; m++)
                {
                    string slotName = shared[m] != null ? shared[m].name.ToLowerInvariant() : string.Empty;
                    Material chosen = matsFallback;
                    foreach (KeyValuePair<string, Material> kvp in slotMap)
                    {
                        if (slotName.Contains(kvp.Key))
                        {
                            chosen = kvp.Value;
                            break;
                        }
                    }

                    mapped[m] = chosen != null ? chosen : shared[m];
                }

                renderers[r].sharedMaterials = mapped;
            }

            return renderers;
        }

        // =====================================================================
        // Phase 5: WeaponArsenalStand (Scene + Prefab) Holos, Cards & Crystals
        // =====================================================================

        private static void UpgradeArsenalStandSceneAndPrefab(MaterialSet mats)
        {
            Sprite barFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Textures/UI_BarFill.png");

            GameObject sceneStand = GameObject.Find("WeaponArsenalStand");
            if (sceneStand != null)
            {
                ApplyArsenalStandUpgrade(sceneStand, barFillSprite);
                EditorUtility.SetDirty(sceneStand);
            }

            if (File.Exists(ArsenalStandPrefabPath))
            {
                GameObject prefabRoot = PrefabUtility.LoadPrefabContents(ArsenalStandPrefabPath);
                if (prefabRoot != null)
                {
                    try
                    {
                        ApplyArsenalStandUpgrade(prefabRoot, barFillSprite);
                        PrefabUtility.SaveAsPrefabAsset(prefabRoot, ArsenalStandPrefabPath);
                    }
                    finally
                    {
                        PrefabUtility.UnloadPrefabContents(prefabRoot);
                    }
                }
            }
        }

        private static void ApplyArsenalStandUpgrade(GameObject standRoot, Sprite barFillSprite)
        {
            if (standRoot == null) return;

            SwapHoloWeaponMesh(standRoot.transform, "HoloWeapon_RapidRepeater", "Assets/Models/RapidBlaster.fbx");
            SwapHoloWeaponMesh(standRoot.transform, "HoloWeapon_HeavyRailBlaster", "Assets/Models/RailBlaster.fbx");
            SwapHoloWeaponMesh(standRoot.transform, "HoloWeapon_HeavyRail", "Assets/Models/RailBlaster.fbx");
            SwapHoloWeaponMesh(standRoot.transform, "HoloWeapon_PlasmaShotgun", "Assets/Models/ShotgunBlaster.fbx");
            SwapHoloWeaponMesh(standRoot.transform, "HoloWeapon_StasisBeam", "Assets/Models/StasisBlaster.fbx");

            WeaponStatCardUI[] cards = standRoot.GetComponentsInChildren<WeaponStatCardUI>(true);
            for (int i = 0; i < cards.Length; i++)
            {
                UpgradeWeaponStatCard(cards[i], barFillSprite);
            }

            UpgradeCrystalModule[] crystals = standRoot.GetComponentsInChildren<UpgradeCrystalModule>(true);
            for (int i = 0; i < crystals.Length; i++)
            {
                UpgradeCrystalCard(crystals[i]);
            }
        }

        private static void SwapHoloWeaponMesh(Transform standRoot, string targetName, string fbxPath)
        {
            Transform holoTr = FindChildRecursive(standRoot, targetName);
            if (holoTr == null) return;

            Mesh mesh = LoadFirstMeshFromFbx(fbxPath);
            if (mesh == null) return;

            var mf = holoTr.GetComponentInChildren<MeshFilter>(true);
            if (mf != null)
            {
                mf.sharedMesh = mesh;
                EditorUtility.SetDirty(mf);
            }
        }

        private static void UpgradeWeaponStatCard(WeaponStatCardUI card, Sprite barFillSprite)
        {
            if (card == null) return;

            Transform cardTr = card.transform;
            var cardRt = cardTr.GetComponent<RectTransform>();
            if (cardRt != null)
            {
                cardRt.sizeDelta = new Vector2(410f, 310f);
            }

            RepositionLabel(cardTr.Find("WeaponName"), new Vector2(-62f, 120f), new Vector2(245f, 34f), 22f, TextAlignmentOptions.Left);
            RepositionLabel(cardTr.Find("LevelLabel"), new Vector2(140f, 120f), new Vector2(100f, 30f), 19f, TextAlignmentOptions.Right);

            TMP_Text roleTmp = EnsureLabel(cardTr, "RoleDescription", new Vector2(0f, 88f), new Vector2(372f, 30f), 14.5f,
                TextAlignmentOptions.Center, new Color(0.84f, 0.94f, 1.0f, 1.0f), TextWrappingModes.Normal);

            ConfigureStatRowLayout(cardTr, "Damage", 46f, barFillSprite, out TMP_Text dmgValTmp);
            ConfigureStatRowLayout(cardTr, "Fire Rate", 10f, barFillSprite, out TMP_Text rateValTmp);
            ConfigureStatRowLayout(cardTr, "Cooling", -26f, barFillSprite, out TMP_Text coolValTmp);

            RepositionLabel(cardTr.Find("StatusText"), new Vector2(0f, -66f), new Vector2(372f, 28f), 18f, TextAlignmentOptions.Center);
            Transform actionBtnTr = cardTr.Find("ActionButton");
            if (actionBtnTr != null)
            {
                var btnRt = actionBtnTr.GetComponent<RectTransform>();
                if (btnRt != null)
                {
                    btnRt.anchoredPosition = new Vector2(0f, -112f);
                    btnRt.sizeDelta = new Vector2(260f, 40f);
                }
            }

            var so = new SerializedObject(card);
            if (barFillSprite != null)
            {
                ApplySpriteToBar(so.FindProperty("damageFillBar"), barFillSprite);
                ApplySpriteToBar(so.FindProperty("fireRateFillBar"), barFillSprite);
                ApplySpriteToBar(so.FindProperty("coolingEffectFillBar"), barFillSprite);
            }
            so.FindProperty("roleDescriptionText").objectReferenceValue = roleTmp;
            so.FindProperty("damageValueText").objectReferenceValue = dmgValTmp;
            so.FindProperty("fireRateValueText").objectReferenceValue = rateValTmp;
            so.FindProperty("coolingValueText").objectReferenceValue = coolValTmp;
            so.ApplyModifiedPropertiesWithoutUndo();

            card.RefreshCard();
            EditorUtility.SetDirty(card);
        }

        private static void ConfigureStatRowLayout(
            Transform cardTr,
            string metricPrefix,
            float yPos,
            Sprite barFillSprite,
            out TMP_Text valueTmp)
        {
            RepositionLabel(cardTr.Find(metricPrefix + "_Label"), new Vector2(-134f, yPos), new Vector2(114f, 24f), 15f, TextAlignmentOptions.Left);

            Transform trackTr = cardTr.Find(metricPrefix + "_Track");
            if (trackTr != null)
            {
                var trackRt = trackTr.GetComponent<RectTransform>();
                if (trackRt != null)
                {
                    trackRt.anchoredPosition = new Vector2(12f, yPos);
                    trackRt.sizeDelta = new Vector2(138f, 14f);
                }

                Transform fillTr = trackTr.Find(metricPrefix + "_Fill");
                if (fillTr != null)
                {
                    var fillImg = fillTr.GetComponent<Image>();
                    if (fillImg != null)
                    {
                        if (barFillSprite != null) fillImg.sprite = barFillSprite;
                        fillImg.type = Image.Type.Filled;
                        fillImg.fillMethod = Image.FillMethod.Horizontal;
                        fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
                        EditorUtility.SetDirty(fillImg);
                    }
                }
            }

            string cleanName = metricPrefix.Replace(" ", string.Empty) + "Value";
            valueTmp = EnsureLabel(cardTr, cleanName, new Vector2(142f, yPos), new Vector2(96f, 24f), 14.5f,
                TextAlignmentOptions.Right, Color.white, TextWrappingModes.NoWrap);
        }

        private static void ApplySpriteToBar(SerializedProperty imgProp, Sprite barFillSprite)
        {
            if (imgProp == null) return;
            var img = imgProp.objectReferenceValue as Image;
            if (img == null) return;

            img.sprite = barFillSprite;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            EditorUtility.SetDirty(img);
        }

        private static void UpgradeCrystalCard(UpgradeCrystalModule mod)
        {
            if (mod == null) return;

            Transform cardTr = mod.transform.parent != null && mod.transform.parent.parent != null
                ? mod.transform.parent.parent.Find("UpgradeCardCanvas")
                : null;
            if (cardTr == null)
            {
                var msoCheck = new SerializedObject(mod);
                var billboardProp = msoCheck.FindProperty("labelBillboardRoot");
                if (billboardProp != null && billboardProp.objectReferenceValue is Transform bt)
                {
                    cardTr = bt;
                }
            }
            if (cardTr == null) return;

            var cardRt = cardTr.GetComponent<RectTransform>();
            if (cardRt != null)
            {
                cardRt.sizeDelta = new Vector2(268f, 192f);
            }

            RepositionLabel(cardTr.Find("Title"), new Vector2(0f, 68f), new Vector2(246f, 30f), 21f, TextAlignmentOptions.Center);
            RepositionLabel(cardTr.Find("LevelLabel"), new Vector2(0f, 40f), new Vector2(236f, 24f), 16f, TextAlignmentOptions.Center);

            TMP_Text descTmp = EnsureLabel(cardTr, "DescriptionLabel", new Vector2(0f, 4f), new Vector2(248f, 48f), 14f,
                TextAlignmentOptions.Center, new Color(0.84f, 0.93f, 1.0f, 1.0f), TextWrappingModes.Normal);

            Transform buyTr = cardTr.Find("BuyButton");
            if (buyTr != null)
            {
                var buyRt = buyTr.GetComponent<RectTransform>();
                if (buyRt != null)
                {
                    buyRt.anchoredPosition = new Vector2(0f, -52f);
                    buyRt.sizeDelta = new Vector2(190f, 42f);
                }
            }

            var mso = new SerializedObject(mod);
            mso.FindProperty("descriptionText").objectReferenceValue = descTmp;
            mso.ApplyModifiedPropertiesWithoutUndo();
            mod.RefreshVisuals();
            EditorUtility.SetDirty(mod);
        }

        // =====================================================================
        // Phase 6: Tutorial Panel, How To Play Buttons, Shop Guide & HUD Banner
        // =====================================================================

        private static void BuildTutorialAndShopUI()
        {
            GameObject canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            if (canvasGo == null) return;

            var uiMgr = canvasGo.GetComponent<SpatialUIManager>();
            Transform canvasTr = canvasGo.transform;

            Button howToPlayBtn = null;
            Transform mainMenu = canvasTr.Find("MainMenuPanel");
            if (mainMenu != null)
            {
                howToPlayBtn = SetupMainMenuWithHowToPlay(mainMenu);
            }

            Button hudHelpBtn = null;
            GameObject bannerGo = null;
            TMP_Text bannerTmp = null;
            Transform hudPanel = canvasTr.Find("HUDPanel");
            if (hudPanel != null)
            {
                hudHelpBtn = EnsureHelpButton(hudPanel, "HudHelpButton", new Vector2(330f, 185f));
                EnsureCombatTutorialBanner(hudPanel, out bannerGo, out bannerTmp);
            }

            Button shopHelpBtn = null;
            Transform shopPanel = canvasTr.Find("ShopPanel");
            if (shopPanel != null)
            {
                shopHelpBtn = EnsureHelpButton(shopPanel, "ShopHelpButton", new Vector2(330f, 185f));
                TMP_Text shopHint = EnsureLabel(shopPanel, "ShopGuideHint", new Vector2(0f, -205f), new Vector2(680f, 46f), 16f,
                    TextAlignmentOptions.Center, new Color(0.75f, 0.94f, 1.0f, 1.0f), TextWrappingModes.Normal);
                shopHint.text = "TIP: Grab glowing upgrade crystals on the Arsenal Stand or press BUY. Hover weapon cards to compare stats!";
            }

            BuildTutorialPanel(canvasTr, out GameObject tutorialPanelGo, out Button tutorialBackBtn);

            if (uiMgr != null)
            {
                var uso = new SerializedObject(uiMgr);
                if (tutorialPanelGo != null) uso.FindProperty("tutorialPanel").objectReferenceValue = tutorialPanelGo;
                if (howToPlayBtn != null) uso.FindProperty("howToPlayButton").objectReferenceValue = howToPlayBtn;
                if (hudHelpBtn != null) uso.FindProperty("hudHelpButton").objectReferenceValue = hudHelpBtn;
                if (shopHelpBtn != null) uso.FindProperty("shopHelpButton").objectReferenceValue = shopHelpBtn;
                if (tutorialBackBtn != null) uso.FindProperty("tutorialBackButton").objectReferenceValue = tutorialBackBtn;
                uso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(uiMgr);
            }

            GameObject gameSystems = GameObject.Find("GameSystems");
            if (gameSystems != null)
            {
                var guide = gameSystems.GetComponent<CombatTutorialGuide>();
                if (guide == null) guide = gameSystems.AddComponent<CombatTutorialGuide>();

                var gso = new SerializedObject(guide);
                GameLoopController loop = gameSystems.GetComponent<GameLoopController>();
                EcholocationScanner echoScanner = Object.FindFirstObjectByType<EcholocationScanner>(FindObjectsInactive.Include);
                HandheldScanner handScanner = Object.FindFirstObjectByType<HandheldScanner>(FindObjectsInactive.Include);
                WeaponRackController rack = Object.FindFirstObjectByType<WeaponRackController>(FindObjectsInactive.Include);

                if (loop != null) gso.FindProperty("gameLoopController").objectReferenceValue = loop;
                if (echoScanner != null) gso.FindProperty("echolocationScanner").objectReferenceValue = echoScanner;
                if (handScanner != null) gso.FindProperty("handheldScanner").objectReferenceValue = handScanner;
                if (rack != null) gso.FindProperty("weaponRack").objectReferenceValue = rack;
                if (bannerGo != null) gso.FindProperty("bannerRoot").objectReferenceValue = bannerGo;
                if (bannerTmp != null) gso.FindProperty("bannerText").objectReferenceValue = bannerTmp;
                gso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(guide);
            }
        }

        private static Button SetupMainMenuWithHowToPlay(Transform mainMenu)
        {
            EnsureMenuButtonPos(mainMenu.Find("StartButton"), new Vector2(0f, 100f), new Vector2(360f, 44f));
            EnsureMenuButtonPos(mainMenu.Find("CampaignButton"), new Vector2(0f, 48f), new Vector2(360f, 44f));

            Button howToBtn = EnsureStyledButton(mainMenu, "HowToPlayButton", "HOW TO PLAY & CONTROLS",
                new Vector2(0f, -4f), new Vector2(360f, 44f), new Color(0.12f, 0.56f, 0.72f, 0.96f), 20f);

            EnsureMenuButtonPos(mainMenu.Find("SettingsButton"), new Vector2(0f, -56f), new Vector2(360f, 44f));
            EnsureMenuButtonPos(mainMenu.Find("RecalibrateButton"), new Vector2(0f, -108f), new Vector2(360f, 44f));
            EnsureMenuButtonPos(mainMenu.Find("QuitButton"), new Vector2(0f, -160f), new Vector2(360f, 44f));

            return howToBtn;
        }

        private static void EnsureMenuButtonPos(Transform tr, Vector2 pos, Vector2 size)
        {
            if (tr == null) return;
            var rt = tr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
                EditorUtility.SetDirty(rt);
            }
        }

        private static Button EnsureHelpButton(Transform parent, string name, Vector2 pos)
        {
            return EnsureStyledButton(parent, name, "?", pos, new Vector2(44f, 44f), new Color(0.12f, 0.54f, 0.76f, 0.95f), 24f);
        }

        private static void EnsureCombatTutorialBanner(Transform hudPanel, out GameObject bannerGo, out TMP_Text bannerTmp)
        {
            Transform existing = hudPanel.Find("CombatTutorialBanner");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            bannerGo = new GameObject("CombatTutorialBanner");
            bannerGo.transform.SetParent(hudPanel, false);
            var rt = bannerGo.AddComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(0f, 185f);
            rt.sizeDelta = new Vector2(560f, 54f);
            bannerGo.AddComponent<Image>().color = new Color(0.03f, 0.12f, 0.20f, 0.88f);

            bannerTmp = EnsureLabel(bannerGo.transform, "BannerText", Vector2.zero, new Vector2(536f, 44f), 17f,
                TextAlignmentOptions.Center, new Color(0.75f, 0.98f, 1.0f, 1.0f), TextWrappingModes.Normal);
            bannerTmp.text = "STEP 1: Press LEFT TRIGGER or wave Handheld Scanner to reveal hidden ghosts!";

            bannerGo.SetActive(false);
        }

        private static void BuildTutorialPanel(Transform canvasTr, out GameObject panelGo, out Button backBtn)
        {
            Transform existing = canvasTr.Find("TutorialPanel");
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            panelGo = new GameObject("TutorialPanel");
            panelGo.transform.SetParent(canvasTr, false);
            var panelRt = panelGo.AddComponent<RectTransform>();
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(760f, 484f);
            panelGo.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.14f, 0.94f);

            TMP_Text header = EnsureLabel(panelGo.transform, "TutorialHeader", new Vector2(0f, 208f), new Vector2(680f, 40f), 28f,
                TextAlignmentOptions.Center, new Color(0.25f, 0.95f, 1.0f, 1.0f), TextWrappingModes.NoWrap);
            header.text = "HOW TO PLAY & CONTROLS";

            EnsureTutorialSection(panelGo.transform, "SectionCombat", new Vector2(0f, 130f), 90f, 14f,
                "1. COMBAT LOOP (SCAN BEFORE YOU SHOOT!)",
                "Hidden phantoms are immune and whisper nearby. Pulse SCAN (Left Trigger / Handheld Scanner / Open Palm) to reveal them, then shoot with Right Trigger or Pinch. Dodge or shoot incoming red enemy orbs!");

            EnsureTutorialSection(panelGo.transform, "SectionGestures", new Vector2(0f, 16f), 116f, 13.5f,
                "2. HAND TRACKING GESTURES",
                "Left Open Palm: Echo Scan  |  Left Middle Pinch or Peace (V): Pause\nRight Finger-Gun: Summon/Swap Owned Gun  |  Right Open Palm (0.5s): Dismiss Gun\nRight Index Pinch: Fire (hold = auto)  |  Any Pinch / Fist: UI Click & Grab Items");

            EnsureTutorialSection(panelGo.transform, "SectionArsenal", new Vector2(0f, -104f), 92f, 14f,
                "3. ARSENAL STAND, MEDKIT & GRENADE",
                "Between waves, grab weapons or glowing Upgrade Crystals on the Arsenal Stand to boost Damage, Fire Rate, Health, Scan Radius & Cooling. Hold Green Medkit to chest (+50 HP). Throw Grenade to blast groups.");

            backBtn = EnsureStyledButton(panelGo.transform, "TutorialBackButton", "BACK",
                new Vector2(0f, -196f), new Vector2(240f, 46f), new Color(0.14f, 0.45f, 0.68f, 0.96f), 22f);

            panelGo.SetActive(false);
        }

        private static void EnsureTutorialSection(Transform parent, string name, Vector2 pos, float boxHeight, float bodyFontSize, string title, string body)
        {
            var boxGo = new GameObject(name);
            boxGo.transform.SetParent(parent, false);
            var boxRt = boxGo.AddComponent<RectTransform>();
            boxRt.anchoredPosition = pos;
            boxRt.sizeDelta = new Vector2(700f, boxHeight);
            boxGo.AddComponent<Image>().color = new Color(0.07f, 0.14f, 0.22f, 0.85f);

            float titleY = boxHeight * 0.5f - 21f;
            float bodyH = Mathf.Max(46f, boxHeight - 40f);
            float bodyY = -12f;

            TMP_Text titleTmp = EnsureLabel(boxGo.transform, "Title", new Vector2(0f, titleY), new Vector2(672f, 26f), 17.5f,
                TextAlignmentOptions.Left, new Color(0.32f, 0.94f, 1.0f, 1.0f), TextWrappingModes.NoWrap);
            titleTmp.text = title;

            TMP_Text bodyTmp = EnsureLabel(boxGo.transform, "Body", new Vector2(0f, bodyY), new Vector2(672f, bodyH), bodyFontSize,
                TextAlignmentOptions.Left, new Color(0.92f, 0.96f, 1.0f, 1.0f), TextWrappingModes.Normal);
            bodyTmp.text = body;
        }

        // =====================================================================
        // Phase 7: V17 Combat Feedback & MR Pools on GameSystems
        // =====================================================================

        private static void WireV17Systems(MaterialSet mats)
        {
            GameObject gameSystems = GameObject.Find("GameSystems");
            if (gameSystems == null) return;

            var gameLoop = gameSystems.GetComponent<GameLoopController>();

            var fctPool = gameSystems.GetComponent<FloatingCombatTextPool>();
            if (fctPool == null) fctPool = gameSystems.AddComponent<FloatingCombatTextPool>();
            var fctSo = new SerializedObject(fctPool);
            fctSo.FindProperty("defaultCapacity").intValue = 20;
            fctSo.FindProperty("maxPoolSize").intValue = 40;
            fctSo.ApplyModifiedPropertiesWithoutUndo();

            var projPool = gameSystems.GetComponent<EnemyProjectilePool>();
            if (projPool == null) projPool = gameSystems.AddComponent<EnemyProjectilePool>();
            var projSo = new SerializedObject(projPool);
            if (gameLoop != null) projSo.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            if (mats.EnemyOrbMat != null) projSo.FindProperty("orbMaterial").objectReferenceValue = mats.EnemyOrbMat;
            AudioClip launchClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ProjectileLaunch.wav");
            AudioClip interceptClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ProjectileIntercept.wav");
            if (launchClip != null) projSo.FindProperty("launchClip").objectReferenceValue = launchClip;
            if (interceptClip != null) projSo.FindProperty("interceptClip").objectReferenceValue = interceptClip;
            projSo.ApplyModifiedPropertiesWithoutUndo();

            var riftPool = gameSystems.GetComponent<SpawnRiftPortalPool>();
            if (riftPool == null) riftPool = gameSystems.AddComponent<SpawnRiftPortalPool>();
            var riftSo = new SerializedObject(riftPool);
            if (mats.RiftRingMat != null) riftSo.FindProperty("portalRingMat").objectReferenceValue = mats.RiftRingMat;
            if (mats.RiftCoreMat != null) riftSo.FindProperty("portalCoreMat").objectReferenceValue = mats.RiftCoreMat;
            AudioClip riftClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/RiftPortalOpen.wav");
            if (riftClip != null) riftSo.FindProperty("portalOpenClip").objectReferenceValue = riftClip;
            riftSo.ApplyModifiedPropertiesWithoutUndo();

            var spawner = gameSystems.GetComponent<AnomalyPoolSpawner>();
            if (spawner != null)
            {
                var spSo = new SerializedObject(spawner);
                spSo.FindProperty("projectilePool").objectReferenceValue = projPool;
                spSo.FindProperty("spawnRiftPool").objectReferenceValue = riftPool;
                spSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(spawner);
            }

            DamageIndicatorUI damageInd = Object.FindFirstObjectByType<DamageIndicatorUI>(FindObjectsInactive.Include);
            if (damageInd != null && gameLoop != null)
            {
                var dSo = new SerializedObject(damageInd);
                dSo.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
                dSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(damageInd);
            }

            EditorUtility.SetDirty(gameSystems);
        }

        // =====================================================================
        // Hierarchy & UI Helpers
        // =====================================================================

        private static GameObject FindSceneObject(string objectName)
        {
            GameObject direct = GameObject.Find(objectName);
            if (direct != null) return direct;

            Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t != null && t.gameObject.scene.IsValid() && t.name == objectName)
                {
                    return t.gameObject;
                }
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform parent, string childName)
        {
            if (parent == null) return null;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == childName) return c;
                Transform nested = FindChildRecursive(c, childName);
                if (nested != null) return nested;
            }
            return null;
        }

        private static Transform EnsureChildTransform(Transform parent, string childName, Vector3 localPos, Quaternion localRot)
        {
            Transform child = parent.Find(childName);
            if (child == null)
            {
                var go = new GameObject(childName);
                child = go.transform;
                child.SetParent(parent, false);
            }
            child.localPosition = localPos;
            child.localRotation = localRot;
            child.localScale = Vector3.one;
            return child;
        }

        private static void DestroyNamedChildren(Transform parent, params string[] names)
        {
            if (parent == null || names == null) return;
            for (int i = 0; i < names.Length; i++)
            {
                Transform child = parent.Find(names[i]);
                if (child != null)
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }
        }

        private static void NormalizeEffectChild(Transform parent, string childName)
        {
            if (parent == null) return;
            Transform child = parent.Find(childName);
            if (child != null)
            {
                child.localPosition = Vector3.zero;
                child.localRotation = Quaternion.identity;
                child.localScale = Vector3.one;
            }
        }

        private static TMP_Text EnsureLabel(
            Transform parent,
            string name,
            Vector2 pos,
            Vector2 size,
            float fontSize,
            TextAlignmentOptions align,
            Color color,
            TextWrappingModes wrapMode)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name);
            if (existing == null) go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            if (rt == null) rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (tmp == null) tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.textWrappingMode = wrapMode;
            EditorUtility.SetDirty(tmp);
            return tmp;
        }

        private static void RepositionLabel(Transform tr, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align)
        {
            if (tr == null) return;
            var rt = tr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }

            var tmp = tr.GetComponent<TextMeshProUGUI>();
            if (tmp != null)
            {
                tmp.fontSize = fontSize;
                tmp.alignment = align;
                EditorUtility.SetDirty(tmp);
            }
        }

        private static Button EnsureStyledButton(
            Transform parent,
            string name,
            string text,
            Vector2 pos,
            Vector2 size,
            Color bgColor,
            float fontSize)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                Object.DestroyImmediate(existing.gameObject);
            }

            var btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchoredPosition = pos;
            btnRt.sizeDelta = size;
            btnGo.AddComponent<Image>().color = bgColor;
            var btn = btnGo.AddComponent<Button>();

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(8f, 4f);
            lblRt.offsetMax = new Vector2(-8f, -4f);

            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;

            return btn;
        }
    }
}
