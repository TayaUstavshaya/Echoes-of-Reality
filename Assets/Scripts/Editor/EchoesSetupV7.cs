using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// One-time setup wiring PowerUpPoolSpawner, Combo HUD text, DamageIndicatorUI vignette,
    /// and WristWatchHUD directional damage arrow + shield status.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV7
    {
        private const string MarkerPath = "Library/EchoesSetupV7.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string ArrowSpritePath = "Assets/Textures/DamageArrow.png";

        static EchoesSetupV7()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Combo, PowerUps & Damage UI")]
        public static void ApplyFromMenu() => Apply();

        private static void RunOnce()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                return;
            }

            if (File.Exists(MarkerPath))
            {
                return;
            }

            if (Apply())
            {
                File.WriteAllText(MarkerPath, "done");
            }
        }

        private static bool Apply()
        {
            AssetDatabase.Refresh();

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (EditorSceneManager.GetActiveScene().isDirty) return false;
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            var gameSystems = GameObject.Find("GameSystems");
            if (gameSystems == null) return false;

            var gameLoop = gameSystems.GetComponent<GameLoopController>();
            var spawner = gameSystems.GetComponent<AnomalyPoolSpawner>();
            var anchorCtrl = Object.FindObjectOfType<MRSessionAnchorController>();
            Camera mainCam = Camera.main;

            // 1. PowerUpPoolSpawner on GameSystems
            var powerUpSpawner = gameSystems.GetComponent<PowerUpPoolSpawner>();
            if (powerUpSpawner == null)
            {
                powerUpSpawner = gameSystems.AddComponent<PowerUpPoolSpawner>();
            }

            Material orbMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/RevealedMat.mat");
            AudioClip pickupClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/WaveClear.wav");

            var pso = new SerializedObject(powerUpSpawner);
            if (mainCam != null) pso.FindProperty("mainCameraTransform").objectReferenceValue = mainCam.transform;
            if (anchorCtrl != null) pso.FindProperty("anchorController").objectReferenceValue = anchorCtrl;
            if (gameLoop != null) pso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            if (orbMat != null) pso.FindProperty("orbMaterial").objectReferenceValue = orbMat;
            if (pickupClip != null) pso.FindProperty("pickupClip").objectReferenceValue = pickupClip;
            pso.ApplyModifiedPropertiesWithoutUndo();

            if (spawner != null)
            {
                var sso = new SerializedObject(spawner);
                sso.FindProperty("powerUpSpawner").objectReferenceValue = powerUpSpawner;
                sso.ApplyModifiedPropertiesWithoutUndo();
            }

            // 2. ComboText on SpatialCanvas/HUDPanel
            var canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            var uiMgr = canvasGo != null ? canvasGo.GetComponent<SpatialUIManager>() : null;
            if (uiMgr != null)
            {
                Transform hudPanel = canvasGo.transform.Find("HUDPanel");
                if (hudPanel != null)
                {
                    Transform existingCombo = hudPanel.Find("ComboText");
                    if (existingCombo != null) Object.DestroyImmediate(existingCombo.gameObject);

                    var comboGo = new GameObject("ComboText");
                    comboGo.transform.SetParent(hudPanel, false);
                    var rt = comboGo.AddComponent<RectTransform>();
                    rt.anchoredPosition = new Vector2(0f, 110f);
                    rt.sizeDelta = new Vector2(360f, 42f);
                    var tmp = comboGo.AddComponent<TextMeshProUGUI>();
                    tmp.text = "Combo: x1.0 (0)";
                    tmp.fontSize = 26f;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = Color.white;

                    var uso = new SerializedObject(uiMgr);
                    uso.FindProperty("comboText").objectReferenceValue = tmp;
                    uso.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // 3. DamageVignetteCanvas under Main Camera
            if (mainCam != null)
            {
                Transform oldVignette = mainCam.transform.Find("DamageVignetteCanvas");
                if (oldVignette != null) Object.DestroyImmediate(oldVignette.gameObject);

                var vigCanvasGo = new GameObject("DamageVignetteCanvas");
                vigCanvasGo.transform.SetParent(mainCam.transform, false);
                var canvas = vigCanvasGo.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = mainCam;
                canvas.planeDistance = 0.35f;
                canvas.sortingOrder = 100;

                var imgGo = new GameObject("DamageVignetteImage");
                imgGo.transform.SetParent(vigCanvasGo.transform, false);
                var imgRt = imgGo.AddComponent<RectTransform>();
                imgRt.anchorMin = Vector2.zero;
                imgRt.anchorMax = Vector2.one;
                imgRt.offsetMin = Vector2.zero;
                imgRt.offsetMax = Vector2.zero;

                var vigImg = imgGo.AddComponent<Image>();
                vigImg.color = new Color(0.9f, 0.08f, 0.08f, 0f);
                vigImg.raycastTarget = false;

                var dmgUi = vigCanvasGo.AddComponent<DamageIndicatorUI>();
                var dso = new SerializedObject(dmgUi);
                if (gameLoop != null) dso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
                dso.FindProperty("vignetteImage").objectReferenceValue = vigImg;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }

            // 4. Directional Damage Arrow + Shield Status on WristWatchHUD
            Sprite arrowSprite = EnsureArrowSprite();
            var leftCtrl = GameObject.Find("XR Origin (XR Rig)/Camera Offset/Left Controller");
            if (leftCtrl != null)
            {
                var watchHud = leftCtrl.GetComponentInChildren<WristWatchHUD>(true);
                if (watchHud != null)
                {
                    Transform wCanvas = watchHud.transform.Find("WatchCanvas");
                    if (wCanvas != null)
                    {
                        Transform oldWeapon = wCanvas.Find("WeaponLabel");
                        if (oldWeapon != null) Object.DestroyImmediate(oldWeapon.gameObject);

                        Transform oldShield = wCanvas.Find("ShieldStatusLabel");
                        if (oldShield != null) Object.DestroyImmediate(oldShield.gameObject);

                        var shieldGo = new GameObject("ShieldStatusLabel");
                        shieldGo.transform.SetParent(wCanvas, false);
                        var srt = shieldGo.AddComponent<RectTransform>();
                        srt.anchoredPosition = new Vector2(0f, -72f);
                        srt.sizeDelta = new Vector2(200f, 20f);
                        var stmp = shieldGo.AddComponent<TextMeshProUGUI>();
                        stmp.text = "SHIELD: NONE";
                        stmp.fontSize = 13f;
                        stmp.alignment = TextAlignmentOptions.Center;
                        stmp.color = new Color(0.6f, 0.65f, 0.72f);

                        Transform oldArrow = wCanvas.Find("DamageArrow");
                        if (oldArrow != null) Object.DestroyImmediate(oldArrow.gameObject);

                        var arrowGo = new GameObject("DamageArrow");
                        arrowGo.transform.SetParent(wCanvas, false);
                        var art = arrowGo.AddComponent<RectTransform>();
                        art.anchoredPosition = new Vector2(0f, 68f);
                        art.sizeDelta = new Vector2(34f, 34f);
                        var aImg = arrowGo.AddComponent<Image>();
                        aImg.sprite = arrowSprite;
                        aImg.color = new Color(1f, 0.22f, 0.22f, 0.95f);
                        aImg.raycastTarget = false;
                        arrowGo.SetActive(false);

                        var wso = new SerializedObject(watchHud);
                        wso.FindProperty("shieldStatusText").objectReferenceValue = stmp;
                        wso.FindProperty("damageArrowRect").objectReferenceValue = art;
                        wso.FindProperty("damageArrowImage").objectReferenceValue = aImg;
                        wso.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV7] PowerUps, Combo HUD, Damage Vignette & Watch Arrow configured.");
            return true;
        }

        private static Sprite EnsureArrowSprite()
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(ArrowSpritePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (float)y / (size - 1);
                for (int x = 0; x < size; x++)
                {
                    float nx = Mathf.Abs((float)x / (size - 1) - 0.5f) * 2f;
                    // Upward pointing chevron triangle
                    bool inside = ny >= 0.15f && ny <= 0.92f && nx <= (0.92f - ny) * 1.1f;
                    bool cutout = ny >= 0.15f && ny <= 0.52f && nx <= (0.52f - ny) * 0.95f;
                    byte a = (byte)(inside && !cutout ? 255 : 0);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(ArrowSpritePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(ArrowSpritePath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(ArrowSpritePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(ArrowSpritePath);
        }
    }
}
