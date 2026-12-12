using System;
using System.Collections.Generic;
using System.IO;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoesOfReality.Editor
{
    /// <summary>
    /// Generates a Cyrillic-enabled LiberationSans fallback TMP FontAsset and adds the
    /// Language switcher row ("ENGLISH (EN)" / "РУССКИЙ (RU)") to SettingsPanel.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupLocalization
    {
        private const string DoneMarkerPath = "Library/EchoesSetupLocalization_v2.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string SourceFontPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
        private const string PrimaryTmpFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const string FallbackFontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans_Cyrillic_Fallback.asset";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";

        private const string PreloadCharacters =
            "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯ" +
            "абвгдеёжзийклмнопрстуфхцчшщъыьэюя" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ" +
            "abcdefghijklmnopqrstuvwxyz" +
            "0123456789 .,!?:;-+*/()[]%№—«»|'";

        static EchoesSetupLocalization()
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

            ApplyLocalizationSetup();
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
                EditorApplication.delayCall += ApplyLocalizationSetup;
            }
        }

        /// <summary>
        /// Creates/updates the Cyrillic TMP fallback font and builds SettingsPanel/LanguageRow.
        /// </summary>
        [MenuItem("Echoes of Reality/Apply Russian Localization & Cyrillic Font")]
        public static void ApplyLocalizationSetupMenu()
        {
            ApplyLocalizationSetup();
        }

        private static void ApplyLocalizationSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[EchoesSetupLocalization] Deferred while Play Mode is active.");
                return;
            }

            TMP_FontAsset fallbackFont = EnsureCyrillicFallbackFont();
            if (fallbackFont != null)
            {
                AttachFallbackToPrimaryAndSettings(fallbackFont);
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if ((!activeScene.IsValid() || activeScene.path != ScenePath) && File.Exists(ScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            BuildLanguageSettingUI();
            UpdateTutorialGesturesLayout();

            AssetDatabase.SaveAssets();
            if (activeScene.IsValid())
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
                EditorSceneManager.SaveScene(activeScene);
            }

            Directory.CreateDirectory("Library");
            File.WriteAllText(DoneMarkerPath, "Applied UTC: " + DateTime.UtcNow.ToString("O"));
            Debug.Log("[EchoesSetupLocalization] Cyrillic fallback font and RU/EN language switcher configured successfully.");
        }

        private static TMP_FontAsset EnsureCyrillicFallbackFont()
        {
            Font sourceFont = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (sourceFont == null)
            {
                Debug.LogWarning($"[EchoesSetupLocalization] Source font not found at {SourceFontPath}");
                return null;
            }

            TMP_FontAsset fallback = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FallbackFontPath);
            if (fallback == null)
            {
                fallback = TMP_FontAsset.CreateFontAsset(
                    sourceFont,
                    44,
                    5,
                    GlyphRenderMode.SDFAA,
                    1024,
                    1024,
                    AtlasPopulationMode.Dynamic,
                    true);

                if (fallback == null)
                {
                    Debug.LogError("[EchoesSetupLocalization] Failed to create TMP_FontAsset for Cyrillic fallback.");
                    return null;
                }

                fallback.name = "LiberationSans_Cyrillic_Fallback";
                AssetDatabase.CreateAsset(fallback, FallbackFontPath);

                if (fallback.material != null && !AssetDatabase.Contains(fallback.material))
                {
                    fallback.material.name = "LiberationSans_Cyrillic_Fallback Material";
                    AssetDatabase.AddObjectToAsset(fallback.material, fallback);
                }

                if (fallback.atlasTextures != null)
                {
                    for (int i = 0; i < fallback.atlasTextures.Length; i++)
                    {
                        Texture2D tex = fallback.atlasTextures[i];
                        if (tex != null && !AssetDatabase.Contains(tex))
                        {
                            tex.name = i == 0 ? "LiberationSans_Cyrillic_Fallback Atlas" : $"LiberationSans_Cyrillic_Fallback Atlas {i}";
                            AssetDatabase.AddObjectToAsset(tex, fallback);
                        }
                    }
                }
                else if (fallback.atlasTexture != null && !AssetDatabase.Contains(fallback.atlasTexture))
                {
                    fallback.atlasTexture.name = "LiberationSans_Cyrillic_Fallback Atlas";
                    AssetDatabase.AddObjectToAsset(fallback.atlasTexture, fallback);
                }
            }

            fallback.TryAddCharacters(PreloadCharacters, out _);
            EditorUtility.SetDirty(fallback);
            if (fallback.material != null) EditorUtility.SetDirty(fallback.material);
            return fallback;
        }

        private static void AttachFallbackToPrimaryAndSettings(TMP_FontAsset fallbackFont)
        {
            TMP_FontAsset primaryFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PrimaryTmpFontPath);
            if (primaryFont != null)
            {
                if (primaryFont.fallbackFontAssetTable == null)
                {
                    primaryFont.fallbackFontAssetTable = new List<TMP_FontAsset>();
                }
                if (!primaryFont.fallbackFontAssetTable.Contains(fallbackFont))
                {
                    primaryFont.fallbackFontAssetTable.Add(fallbackFont);
                    EditorUtility.SetDirty(primaryFont);
                }
            }

            TMP_Settings tmpSettings = AssetDatabase.LoadAssetAtPath<TMP_Settings>(TmpSettingsPath);
            if (tmpSettings != null)
            {
                var so = new SerializedObject(tmpSettings);
                SerializedProperty fallbacksProp = so.FindProperty("m_fallbackFontAssets");
                if (fallbacksProp != null && fallbacksProp.isArray)
                {
                    bool found = false;
                    for (int i = 0; i < fallbacksProp.arraySize; i++)
                    {
                        if (fallbacksProp.GetArrayElementAtIndex(i).objectReferenceValue == fallbackFont)
                        {
                            found = true;
                            break;
                        }
                    }

                    if (!found)
                    {
                        int idx = fallbacksProp.arraySize;
                        fallbacksProp.InsertArrayElementAtIndex(idx);
                        fallbacksProp.GetArrayElementAtIndex(idx).objectReferenceValue = fallbackFont;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }

                EditorUtility.SetDirty(tmpSettings);
            }
        }

        private static void BuildLanguageSettingUI()
        {
            GameObject canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            if (canvasGo == null) return;

            var uiMgr = canvasGo.GetComponent<SpatialUIManager>();
            Transform settingsPanel = canvasGo.transform.Find("SettingsPanel");
            if (settingsPanel == null) return;

            SetAnchoredPos(settingsPanel.Find("SettingsHeader"), new Vector2(0f, 178f));
            SetAnchoredPos(settingsPanel.Find("BgmVolumeRow"), new Vector2(0f, 104f));
            SetAnchoredPos(settingsPanel.Find("SfxVolumeRow"), new Vector2(0f, 42f));
            SetAnchoredPos(settingsPanel.Find("LaserIntensityRow"), new Vector2(0f, -20f));
            SetAnchoredPos(settingsPanel.Find("SettingsBackButton"), new Vector2(-135f, -166f));
            SetAnchoredPos(settingsPanel.Find("RecenterUIButton"), new Vector2(135f, -166f));

            Transform existingRow = settingsPanel.Find("LanguageRow");
            if (existingRow != null)
            {
                Object.DestroyImmediate(existingRow.gameObject);
            }

            var rowGo = new GameObject("LanguageRow");
            rowGo.transform.SetParent(settingsPanel, false);
            var rowRt = rowGo.AddComponent<RectTransform>();
            rowRt.anchoredPosition = new Vector2(0f, -88f);
            rowRt.sizeDelta = new Vector2(660f, 50f);

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(rowGo.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchoredPosition = new Vector2(-150f, 0f);
            lblRt.sizeDelta = new Vector2(280f, 42f);
            var lblTmp = lblGo.AddComponent<TextMeshProUGUI>();
            lblTmp.text = "Language";
            lblTmp.fontSize = 24f;
            lblTmp.alignment = TextAlignmentOptions.Left;
            lblTmp.color = Color.white;
            lblTmp.textWrappingMode = TextWrappingModes.NoWrap;

            var btnGo = new GameObject("LanguageButton");
            btnGo.transform.SetParent(rowGo.transform, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchoredPosition = new Vector2(150f, 0f);
            btnRt.sizeDelta = new Vector2(260f, 44f);
            btnGo.AddComponent<Image>().color = new Color(0.12f, 0.54f, 0.78f, 0.96f);
            var langBtn = btnGo.AddComponent<Button>();

            var btnLblGo = new GameObject("Label");
            btnLblGo.transform.SetParent(btnGo.transform, false);
            var btnLblRt = btnLblGo.AddComponent<RectTransform>();
            btnLblRt.anchorMin = Vector2.zero;
            btnLblRt.anchorMax = Vector2.one;
            btnLblRt.offsetMin = new Vector2(8f, 4f);
            btnLblRt.offsetMax = new Vector2(-8f, -4f);
            var btnLblTmp = btnLblGo.AddComponent<TextMeshProUGUI>();
            btnLblTmp.text = "ENGLISH (EN)";
            btnLblTmp.fontSize = 21f;
            btnLblTmp.alignment = TextAlignmentOptions.Center;
            btnLblTmp.color = Color.white;
            btnLblTmp.textWrappingMode = TextWrappingModes.NoWrap;

            if (uiMgr != null)
            {
                var uso = new SerializedObject(uiMgr);
                uso.FindProperty("languageButton").objectReferenceValue = langBtn;
                uso.FindProperty("languageButtonLabel").objectReferenceValue = btnLblTmp;
                uso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(uiMgr);
            }

            EditorUtility.SetDirty(settingsPanel.gameObject);
        }

        private static void UpdateTutorialGesturesLayout()
        {
            GameObject canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            if (canvasGo == null) return;

            Transform tutorialPanel = canvasGo.transform.Find("TutorialPanel");
            if (tutorialPanel == null) return;

            SetRect(tutorialPanel, Vector2.zero, new Vector2(760f, 484f));
            SetRect(tutorialPanel.Find("TutorialHeader"), new Vector2(0f, 208f), new Vector2(680f, 40f));
            UpdateSectionLayout(tutorialPanel.Find("SectionCombat"), new Vector2(0f, 130f), 90f, 14f, null);
            UpdateSectionLayout(tutorialPanel.Find("SectionGestures"), new Vector2(0f, 16f), 116f, 13.5f,
                "Left Open Palm: Echo Scan  |  Left Middle Pinch or Peace (V): Pause\nRight Finger-Gun: Summon/Swap Owned Gun  |  Right Open Palm (0.5s): Dismiss Gun\nRight Index Pinch: Fire (hold = auto)  |  Any Pinch / Fist: UI Click & Grab Items");
            UpdateSectionLayout(tutorialPanel.Find("SectionArsenal"), new Vector2(0f, -104f), 92f, 14f, null);
            SetRect(tutorialPanel.Find("TutorialBackButton"), new Vector2(0f, -196f), new Vector2(240f, 46f));
            EditorUtility.SetDirty(tutorialPanel.gameObject);
        }

        private static void UpdateSectionLayout(Transform section, Vector2 pos, float height, float bodyFontSize, string defaultBodyText)
        {
            if (section == null) return;
            SetRect(section, pos, new Vector2(700f, height));

            float titleY = height * 0.5f - 21f;
            float bodyH = Mathf.Max(46f, height - 40f);
            SetRect(section.Find("Title"), new Vector2(0f, titleY), new Vector2(672f, 26f));

            Transform bodyTr = section.Find("Body");
            if (bodyTr != null)
            {
                SetRect(bodyTr, new Vector2(0f, -12f), new Vector2(672f, bodyH));
                var bodyTmp = bodyTr.GetComponent<TextMeshProUGUI>();
                if (bodyTmp != null)
                {
                    bodyTmp.fontSize = bodyFontSize;
                    if (!string.IsNullOrEmpty(defaultBodyText))
                    {
                        bodyTmp.text = defaultBodyText;
                    }
                    EditorUtility.SetDirty(bodyTmp);
                }
            }
        }

        private static void SetRect(Transform tr, Vector2 pos, Vector2 size)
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

        private static void SetAnchoredPos(Transform tr, Vector2 pos)
        {
            if (tr == null) return;
            var rt = tr.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                EditorUtility.SetDirty(rt);
            }
        }
    }
}
