using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;


namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// Configures upright smooth level sliding on <c>WeaponRackRoot</c> and <c>WeaponArsenalStand</c>,
    /// and centered smooth orbital movement around the player on <c>SpatialUIRoot</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV10
    {
        private const string MarkerPath = "Library/EchoesSetupV10.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        static EchoesSetupV10()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Smooth Upright Grab & Orbital Menu")]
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
                Debug.LogError($"[EchoesSetupV10] Failed: {ex}");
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

            MRSessionAnchorController anchorController = Object.FindObjectOfType<MRSessionAnchorController>();

            GameObject weaponRack = GameObject.Find("WeaponRackRoot");
            if (weaponRack != null)
            {
                Vector3 euler = weaponRack.transform.eulerAngles;
                weaponRack.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
                ApplyConstrainedGrab(
                    weaponRack,
                    ConstrainedGrabMode.UprightLevelSlide,
                    anchorController,
                    facePlayer: false,
                    forwardAway: true,
                    vertSens: 0.65f,
                    minH: 0.72f,
                    maxH: 1.48f,
                    minR: 1.0f,
                    maxR: 2.4f);
            }

            GameObject spatialUi = GameObject.Find("SpatialUIRoot");
            if (spatialUi != null)
            {
                Vector3 euler = spatialUi.transform.eulerAngles;
                spatialUi.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
                ApplyConstrainedGrab(
                    spatialUi,
                    ConstrainedGrabMode.OrbitalAroundPlayer,
                    anchorController,
                    facePlayer: true,
                    forwardAway: true,
                    vertSens: 1.0f,
                    minH: 0.7f,
                    maxH: 2.0f,
                    minR: 1.0f,
                    maxR: 2.4f);
            }

            GameObject arsenalStand = GameObject.Find("WeaponArsenalStand");
            if (arsenalStand != null)
            {
                Vector3 euler = arsenalStand.transform.eulerAngles;
                arsenalStand.transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
                ApplyConstrainedGrab(
                    arsenalStand,
                    ConstrainedGrabMode.UprightLevelSlide,
                    anchorController,
                    facePlayer: true,
                    forwardAway: false,
                    vertSens: 0.35f,
                    minH: 0.0f,
                    maxH: 0.35f,
                    minR: 1.0f,
                    maxR: 2.4f);

                if (PrefabUtility.IsPartOfPrefabInstance(arsenalStand))
                {
                    PrefabUtility.ApplyPrefabInstance(arsenalStand, InteractionMode.AutomatedAction);
                }
            }

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV10] Applied smooth upright grab to WeaponRackRoot, WeaponArsenalStand, and orbital movement to SpatialUIRoot.");
            return true;
        }

        private static void ApplyConstrainedGrab(
            GameObject go,
            ConstrainedGrabMode mode,
            MRSessionAnchorController anchor,
            bool facePlayer,
            bool forwardAway,
            float vertSens,
            float minH,
            float maxH,
            float minR,
            float maxR)
        {
            var transformer = go.GetComponent<UprightSmoothGrabTransformer>();
            if (transformer == null)
            {
                transformer = go.AddComponent<UprightSmoothGrabTransformer>();
            }

            var tso = new SerializedObject(transformer);
            tso.FindProperty("movementMode").enumValueIndex = (int)mode;
            if (anchor != null) tso.FindProperty("anchorController").objectReferenceValue = anchor;
            tso.FindProperty("facePlayerHorizontally").boolValue = facePlayer;
            tso.FindProperty("forwardFacesAwayFromPlayer").boolValue = forwardAway;
            tso.FindProperty("verticalSensitivity").floatValue = vertSens;
            tso.FindProperty("minHeightAboveFloor").floatValue = minH;
            tso.FindProperty("maxHeightAboveFloor").floatValue = maxH;
            tso.FindProperty("minOrbitRadius").floatValue = minR;
            tso.FindProperty("maxOrbitRadius").floatValue = maxR;
            tso.ApplyModifiedPropertiesWithoutUndo();

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab == null)
            {
                return;
            }

            var gso = new SerializedObject(grab);
            gso.FindProperty("m_SmoothPosition").boolValue = true;
            gso.FindProperty("m_SmoothPositionAmount").floatValue = 10f;
            gso.FindProperty("m_TightenPosition").floatValue = 0.1f;
            gso.FindProperty("m_SmoothRotation").boolValue = true;
            gso.FindProperty("m_SmoothRotationAmount").floatValue = 10f;
            gso.FindProperty("m_TightenRotation").floatValue = 0.1f;
            gso.FindProperty("m_TrackPosition").boolValue = true;
            gso.FindProperty("m_TrackRotation").boolValue = true;
            gso.FindProperty("m_ThrowOnDetach").boolValue = false;
            gso.FindProperty("m_AddDefaultGrabTransformers").boolValue = false;

            SerializedProperty singleArr = gso.FindProperty("m_StartingSingleGrabTransformers");
            singleArr.arraySize = 1;
            singleArr.GetArrayElementAtIndex(0).objectReferenceValue = transformer;

            SerializedProperty multiArr = gso.FindProperty("m_StartingMultipleGrabTransformers");
            multiArr.arraySize = 1;
            multiArr.GetArrayElementAtIndex(0).objectReferenceValue = transformer;

            gso.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
