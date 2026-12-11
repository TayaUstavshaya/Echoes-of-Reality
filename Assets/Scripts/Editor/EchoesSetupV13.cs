using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

using UnityEngine.XR.Interaction.Toolkit.Inputs;

namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// Configures the tactile Medkit item on the weapon rack, adds the Buy Medkit button
    /// to <c>ShopPanel</c>, and ensures <see cref="XRInputModalityManager"/> remains disabled.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV13
    {
        private const string MarkerPath = "Library/EchoesSetupV13.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string CaseMatPath = "Assets/Materials/MedkitCaseMat.mat";
        private const string CrossMatPath = "Assets/Materials/MedkitCrossMat.mat";

        static EchoesSetupV13()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Medkit & Gesture Overhaul")]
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
                Debug.LogError($"[EchoesSetupV13] Failed: {ex}");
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

            GameLoopController gameLoop = Object.FindObjectOfType<GameLoopController>();
            BuildMedkitOnWeaponRack(gameLoop);
            UpdateShopPanelWithMedkit();
            VerifyControllersAndModality();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV13] Medkit item, ShopPanel Buy Medkit button, and bare-hand controller guards applied.");
            return true;
        }

        private static void BuildMedkitOnWeaponRack(GameLoopController gameLoop)
        {
            GameObject rackRoot = GameObject.Find("WeaponRackRoot");
            if (rackRoot == null) return;

            Transform shelfBase = rackRoot.transform.Find("ShelfBase");
            if (shelfBase == null) shelfBase = rackRoot.transform.Find("RackTable");
            if (shelfBase != null)
            {
                Vector3 s = shelfBase.localScale;
                shelfBase.localScale = new Vector3(1.38f, s.y, Mathf.Max(s.z, 0.26f));
                EditorUtility.SetDirty(shelfBase);
            }

            Transform oldSlot = rackRoot.transform.Find("MedkitSlot");
            if (oldSlot != null) Object.DestroyImmediate(oldSlot.gameObject);

            GameObject oldMedkit = GameObject.Find("MedkitItem");
            if (oldMedkit != null) Object.DestroyImmediate(oldMedkit);

            var slotGo = new GameObject("MedkitSlot");
            slotGo.transform.SetParent(rackRoot.transform, false);
            slotGo.transform.localPosition = new Vector3(0.62f, 0.11f, 0f);

            Material caseMat = EnsureUrpMaterial(
                CaseMatPath,
                new Color(0.88f, 0.94f, 0.98f, 1f),
                0.35f,
                0.78f,
                true,
                new Color(0.05f, 0.16f, 0.22f));
            Material crossMat = EnsureUrpMaterial(
                CrossMatPath,
                new Color(0.12f, 0.96f, 0.45f, 1f),
                0.15f,
                0.85f,
                true,
                new Color(0.10f, 0.96f, 0.42f) * 1.9f);

            var medkitGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            medkitGo.name = "MedkitItem";
            medkitGo.transform.SetParent(slotGo.transform, false);
            medkitGo.transform.localScale = new Vector3(0.13f, 0.085f, 0.095f);
            medkitGo.GetComponent<Renderer>().sharedMaterial = caseMat;

            CreateCrossBar(medkitGo.transform, "TopCrossH", new Vector3(0f, 0.515f, 0f), new Vector3(0.48f, 0.05f, 0.16f), crossMat);
            CreateCrossBar(medkitGo.transform, "TopCrossV", new Vector3(0f, 0.515f, 0f), new Vector3(0.16f, 0.05f, 0.48f), crossMat);
            CreateCrossBar(medkitGo.transform, "FrontCrossH", new Vector3(0f, 0f, -0.515f), new Vector3(0.44f, 0.18f, 0.05f), crossMat);
            CreateCrossBar(medkitGo.transform, "FrontCrossV", new Vector3(0f, 0f, -0.515f), new Vector3(0.16f, 0.52f, 0.05f), crossMat);

            var col = medkitGo.GetComponent<BoxCollider>();

            var rb = medkitGo.GetComponent<Rigidbody>();
            if (rb == null) rb = medkitGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var gripGo = new GameObject("GripAttachPoint");
            gripGo.transform.SetParent(medkitGo.transform, false);
            gripGo.transform.localPosition = new Vector3(0f, -0.01f, 0f);

            var grab = medkitGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.useDynamicAttach = false;
            grab.attachTransform = gripGo.transform;
            grab.throwOnDetach = false;
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;

            var psGo = new GameObject("HealParticles");
            psGo.transform.SetParent(medkitGo.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.65f;
            main.startSpeed = 1.4f;
            main.startSize = 0.045f;
            main.startColor = new Color(0.15f, 0.98f, 0.48f, 1f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 26) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var audio = medkitGo.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;

            AudioClip healClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/WaveClear.wav");
            AudioClip rejectClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/AnomalyHit.wav");

            var medkit = medkitGo.AddComponent<MedkitItem>();
            var mso = new SerializedObject(medkit);
            if (gameLoop != null) mso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            mso.FindProperty("rackSlotTransform").objectReferenceValue = slotGo.transform;
            mso.FindProperty("medkitCollider").objectReferenceValue = col;
            mso.FindProperty("healParticles").objectReferenceValue = ps;
            mso.FindProperty("spatialAudioSource").objectReferenceValue = audio;
            if (healClip != null) mso.FindProperty("healClip").objectReferenceValue = healClip;
            if (rejectClip != null) mso.FindProperty("rejectClip").objectReferenceValue = rejectClip;
            mso.ApplyModifiedPropertiesWithoutUndo();

            var rackCtrl = rackRoot.GetComponent<WeaponRackController>();
            if (rackCtrl != null)
            {
                var rso = new SerializedObject(rackCtrl);
                rso.FindProperty("medkitItem").objectReferenceValue = medkit;
                rso.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rackCtrl);
            }
        }

        private static void CreateCrossBar(Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = localScale;
            bar.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(bar.GetComponent<Collider>());
        }

        private static void UpdateShopPanelWithMedkit()
        {
            var canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            var uiMgr = canvasGo != null ? canvasGo.GetComponent<SpatialUIManager>() : null;
            if (uiMgr == null) return;

            Transform shopPanel = canvasGo.transform.Find("ShopPanel");
            if (shopPanel == null) return;

            var panelRt = shopPanel.GetComponent<RectTransform>();
            if (panelRt != null)
            {
                panelRt.sizeDelta = new Vector2(540f, 430f);
            }

            RepositionRect(shopPanel.Find("ShopWaveTitle"), new Vector2(0f, 162f));
            RepositionRect(shopPanel.Find("ShopShardsText"), new Vector2(0f, 118f));
            RepositionRect(shopPanel.Find("BuyGrenadeButton"), new Vector2(0f, 56f));
            RepositionRect(shopPanel.Find("NextWaveButton"), new Vector2(0f, -76f));
            RepositionRect(shopPanel.Find("ShopReturnMenuButton"), new Vector2(0f, -142f));

            Transform oldMedkitBtn = shopPanel.Find("BuyMedkitButton");
            if (oldMedkitBtn != null) Object.DestroyImmediate(oldMedkitBtn.gameObject);

            Button buyMedkitBtn = CreateMenuButton(
                shopPanel,
                "BuyMedkitButton",
                "Buy Medkit +50 HP (15 Shards) [1/3]",
                new Vector2(0f, -8f),
                new Vector2(390f, 50f),
                new Color(0.10f, 0.62f, 0.34f, 0.95f));

            var uso = new SerializedObject(uiMgr);
            uso.FindProperty("buyMedkitButton").objectReferenceValue = buyMedkitBtn;
            uso.FindProperty("buyMedkitLabel").objectReferenceValue = buyMedkitBtn.GetComponentInChildren<TMP_Text>();
            uso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(uiMgr);
        }

        private static void VerifyControllersAndModality()
        {
            var modalityManagers = Object.FindObjectsOfType<XRInputModalityManager>(true);
            for (int i = 0; i < modalityManagers.Length; i++)
            {
                if (modalityManagers[i] != null && modalityManagers[i].enabled)
                {
                    modalityManagers[i].enabled = false;
                    EditorUtility.SetDirty(modalityManagers[i]);
                }
            }

            GameObject leftCtrl = GameObject.Find("XR Origin (XR Rig)/Camera Offset/Left Controller");
            if (leftCtrl != null && !leftCtrl.activeSelf)
            {
                leftCtrl.SetActive(true);
                EditorUtility.SetDirty(leftCtrl);
            }

            GameObject rightCtrl = GameObject.Find("XR Origin (XR Rig)/Camera Offset/Right Controller");
            if (rightCtrl != null && !rightCtrl.activeSelf)
            {
                rightCtrl.SetActive(true);
                EditorUtility.SetDirty(rightCtrl);
            }
        }

        private static void RepositionRect(Transform target, Vector2 anchoredPos)
        {
            if (target != null && target.TryGetComponent(out RectTransform rt))
            {
                rt.anchoredPosition = anchoredPos;
            }
        }

        private static Button CreateMenuButton(Transform parent, string name, string labelText, Vector2 pos, Vector2 size, Color color)
        {
            var btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchoredPosition = pos;
            btnRt.sizeDelta = size;
            btnGo.AddComponent<Image>().color = color;
            var btn = btnGo.AddComponent<Button>();

            var lblGo = new GameObject("Label");
            lblGo.transform.SetParent(btnGo.transform, false);
            var lblRt = lblGo.AddComponent<RectTransform>();
            lblRt.anchoredPosition = Vector2.zero;
            lblRt.sizeDelta = size - new Vector2(16f, 8f);
            var tmp = lblGo.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = 21f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.text = labelText;

            return btn;
        }

        private static Material EnsureUrpMaterial(string path, Color baseColor, float metallic, float smoothness, bool emissive, Color emissionColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                AssetDatabase.CreateAsset(mat, path);
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emissive)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
