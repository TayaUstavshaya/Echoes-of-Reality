using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Hands.OpenXR;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// Enables OpenXR bare-hand tracking features, wires <see cref="XRHandGestureController"/> onto XR Origin,
    /// and adds the <c>Recenter UI</c> button to <c>SettingsPanel</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV12
    {
        private const string MarkerPath = "Library/EchoesSetupV12.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        static EchoesSetupV12()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply XR Hand Tracking & Recenter UI")]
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

            try
            {
                if (Apply())
                {
                    File.WriteAllText(MarkerPath, "done");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[EchoesSetupV12] Failed: {ex}");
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

            EnableHandTrackingForTarget(BuildTargetGroup.Android);
            EnableHandTrackingForTarget(BuildTargetGroup.Standalone);
            ConfigureHandGestureController();
            AddRecenterUiButton();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV12] XR Hand Tracking (OpenXR + Gestures) and Recenter UI configured.");
            return true;
        }

        private static void EnableHandTrackingForTarget(BuildTargetGroup targetGroup)
        {
            OpenXRSettings settings = OpenXRSettings.GetSettingsForBuildTargetGroup(targetGroup);
            if (settings == null)
            {
                return;
            }

            var handTracking = settings.GetFeature<HandTracking>();
            if (handTracking != null)
            {
                handTracking.enabled = true;
            }

            var metaAim = settings.GetFeature<MetaHandTrackingAim>();
            if (metaAim != null)
            {
                metaAim.enabled = true;
            }

            var handInteraction = settings.GetFeature<HandInteractionProfile>();
            if (handInteraction != null)
            {
                handInteraction.enabled = true;
            }

            EditorUtility.SetDirty(settings);
        }

        private static void ConfigureHandGestureController()
        {
            GameObject xrOriginGo = GameObject.Find("XR Origin (XR Rig)");
            if (xrOriginGo == null)
            {
                MRSessionAnchorController anchorCtrl = Object.FindObjectOfType<MRSessionAnchorController>();
                if (anchorCtrl != null)
                {
                    xrOriginGo = anchorCtrl.gameObject;
                }
            }

            if (xrOriginGo == null)
            {
                Debug.LogWarning("[EchoesSetupV12] XR Origin (XR Rig) not found in SampleScene.");
                return;
            }

            var modalityManagers = Object.FindObjectsOfType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true);
            for (int i = 0; i < modalityManagers.Length; i++)
            {
                if (modalityManagers[i] != null && modalityManagers[i].enabled)
                {
                    modalityManagers[i].enabled = false;
                    EditorUtility.SetDirty(modalityManagers[i]);
                }
            }

            XRHandGestureController gestureCtrl = xrOriginGo.GetComponent<XRHandGestureController>();
            if (gestureCtrl == null)
            {
                gestureCtrl = xrOriginGo.AddComponent<XRHandGestureController>();
            }

            GameLoopController gameLoop = Object.FindObjectOfType<GameLoopController>();
            WeaponRackController weaponRack = Object.FindObjectOfType<WeaponRackController>();
            EcholocationScanner scanner = Object.FindObjectOfType<EcholocationScanner>();
            Transform cameraOffset = xrOriginGo.transform.Find("Camera Offset");
            Transform leftCtrlTr = cameraOffset != null ? cameraOffset.Find("Left Controller") : null;
            Transform rightCtrlTr = cameraOffset != null ? cameraOffset.Find("Right Controller") : null;
            if (leftCtrlTr != null && !leftCtrlTr.gameObject.activeSelf)
            {
                leftCtrlTr.gameObject.SetActive(true);
                EditorUtility.SetDirty(leftCtrlTr.gameObject);
            }
            if (rightCtrlTr != null && !rightCtrlTr.gameObject.activeSelf)
            {
                rightCtrlTr.gameObject.SetActive(true);
                EditorUtility.SetDirty(rightCtrlTr.gameObject);
            }
            ActionBasedController leftCtrl = leftCtrlTr != null ? leftCtrlTr.GetComponent<ActionBasedController>() : null;
            ActionBasedController rightCtrl = rightCtrlTr != null ? rightCtrlTr.GetComponent<ActionBasedController>() : null;
            UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor leftRay = leftCtrlTr != null ? leftCtrlTr.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true) : null;
            UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor rightRay = rightCtrlTr != null ? rightCtrlTr.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>(true) : null;
            HandAnimatorController leftAnim = leftCtrlTr != null ? leftCtrlTr.GetComponentInChildren<HandAnimatorController>(true) : null;
            HandAnimatorController rightAnim = rightCtrlTr != null ? rightCtrlTr.GetComponentInChildren<HandAnimatorController>(true) : null;
            AudioClip summonClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/WaveClear.wav");

            var so = new SerializedObject(gestureCtrl);
            if (gameLoop != null) so.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            if (weaponRack != null) so.FindProperty("weaponRack").objectReferenceValue = weaponRack;
            if (scanner != null) so.FindProperty("echolocationScanner").objectReferenceValue = scanner;
            if (cameraOffset != null) so.FindProperty("trackingOriginSpace").objectReferenceValue = cameraOffset;
            if (leftCtrl != null) so.FindProperty("leftController").objectReferenceValue = leftCtrl;
            if (rightCtrl != null) so.FindProperty("rightController").objectReferenceValue = rightCtrl;
            if (leftRay != null) so.FindProperty("leftRayInteractor").objectReferenceValue = leftRay;
            if (rightRay != null) so.FindProperty("rightRayInteractor").objectReferenceValue = rightRay;
            if (leftAnim != null) so.FindProperty("leftHandAnimator").objectReferenceValue = leftAnim;
            if (rightAnim != null) so.FindProperty("rightHandAnimator").objectReferenceValue = rightAnim;
            if (summonClip != null) so.FindProperty("summonWeaponClip").objectReferenceValue = summonClip;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddRecenterUiButton()
        {
            GameObject canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            if (canvasGo == null) return;

            SpatialUIManager uiMgr = canvasGo.GetComponent<SpatialUIManager>();
            Transform settingsPanel = canvasGo.transform.Find("SettingsPanel");
            if (uiMgr == null || settingsPanel == null) return;

            Transform backBtnTr = settingsPanel.Find("SettingsBackButton");
            if (backBtnTr != null)
            {
                var backRt = backBtnTr.GetComponent<RectTransform>();
                if (backRt != null)
                {
                    backRt.anchoredPosition = new Vector2(-135f, -165f);
                    backRt.sizeDelta = new Vector2(220f, 54f);
                }
            }

            Transform oldRecenter = settingsPanel.Find("RecenterUIButton");
            if (oldRecenter != null)
            {
                Object.DestroyImmediate(oldRecenter.gameObject);
            }

            var btnGo = new GameObject("RecenterUIButton");
            btnGo.transform.SetParent(settingsPanel, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchoredPosition = new Vector2(135f, -165f);
            btnRt.sizeDelta = new Vector2(240f, 54f);
            btnGo.AddComponent<Image>().color = new Color(0.10f, 0.56f, 0.42f, 0.95f);
            var recenterBtn = btnGo.AddComponent<Button>();

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchorMin = Vector2.zero;
            lblRt.anchorMax = Vector2.one;
            lblRt.offsetMin = new Vector2(10f, 4f);
            lblRt.offsetMax = new Vector2(-10f, -4f);
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.text = "Recenter UI";
            tmp.fontSize = 22f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            var uso = new SerializedObject(uiMgr);
            uso.FindProperty("recenterUiButton").objectReferenceValue = recenterBtn;
            uso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
