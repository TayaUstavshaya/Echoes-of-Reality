using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;

namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// One-time scene setup: hold-to-grab, wrist watch on the hand, handheld scanner, music and easier difficulty.
    /// Runs automatically once after compile and is available via menu "Echoes of Reality/Apply Setup V3".
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV3
    {
        private const string MarkerPath = "Library/EchoesSetupV4.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        static EchoesSetupV3()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Setup V3")]
        public static void ApplyFromMenu()
        {
            Apply();
        }

        /// <summary>Entry point for batch mode.</summary>
        public static void ApplyBatch()
        {
            Apply();
        }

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

        private static GameObject Find(string path) => GameObject.Find(path);

        private static bool Apply()
        {
            AssetDatabase.Refresh();

            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (EditorSceneManager.GetActiveScene().isDirty)
                {
                    return false;
                }
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject leftCtrl = Find("XR Origin (XR Rig)/Camera Offset/Left Controller");
            GameObject rightCtrl = Find("XR Origin (XR Rig)/Camera Offset/Right Controller");
            GameObject gs = Find("GameSystems");
            GameObject rackRoot = Find("WeaponRackRoot");
            if (leftCtrl == null || rightCtrl == null || gs == null || rackRoot == null)
            {
                Debug.LogWarning("[EchoesSetupV3] Scene objects not found, skipping.");
                return false;
            }

            ConfigureInteractors(leftCtrl);
            ConfigureInteractors(rightCtrl);
            ConfigureWeaponGrabs();
            HandheldScanner scanner = BuildHandheldScanner(rackRoot);
            BuildWatch(leftCtrl, gs, scanner);
            ConfigureAudio(leftCtrl, gs, scanner);
            ConfigureDifficulty(leftCtrl, gs);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[EchoesSetupV3] Applied: hold-to-grab, no force pull for UI, watch, handheld scanner, music, easier waves.");
            return true;
        }

        private static void ConfigureInteractors(GameObject ctrl)
        {
            Transform attach = ctrl.transform.Find("HandAttachPoint");
            var ray = ctrl.transform.Find("Ray Interactor")?.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor>();
            var direct = ctrl.transform.Find("Direct Interactor")?.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactors.XRDirectInteractor>();

            int hold = (int)UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor.InputTriggerType.StateChange;

            if (ray != null)
            {
                var so = new SerializedObject(ray);
                so.FindProperty("m_UseForceGrab").boolValue = false;
                so.FindProperty("m_SelectActionTrigger").enumValueIndex = hold;
                so.FindProperty("m_AttachTransform").objectReferenceValue = null;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (direct != null)
            {
                var so = new SerializedObject(direct);
                so.FindProperty("m_SelectActionTrigger").enumValueIndex = hold;
                so.FindProperty("m_AttachTransform").objectReferenceValue = attach;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureWeaponGrabs()
        {
            foreach (BlasterController bc in Resources.FindObjectsOfTypeAll<BlasterController>())
            {
                if (!bc.gameObject.scene.IsValid()) continue;
                var grab = bc.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
                if (grab == null) continue;
                var so = new SerializedObject(grab);
                SerializedProperty ease = so.FindProperty("m_AttachEaseInTime");
                if (ease != null) ease.floatValue = 0.15f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static HandheldScanner BuildHandheldScanner(GameObject rackRoot)
        {
            Transform rack = rackRoot.transform;
            SetSlot(rack, "PistolSlot", -0.255f);
            SetSlot(rack, "RepeaterSlot", -0.085f);
            SetSlot(rack, "RailSlot", 0.085f);
            Transform scannerSlot = SetSlot(rack, "ScannerSlot", 0.255f);

            Transform old = rack.root.Find("HandheldScanner");
            if (old == null)
            {
                GameObject found = GameObject.Find("HandheldScanner");
                if (found != null) old = found.transform;
            }
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var scannerFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/ScannerModel.fbx");
            var blasterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BlasterMat.mat");
            var waveMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PulseWaveMat.mat");

            var root = new GameObject("HandheldScanner");
            root.transform.SetPositionAndRotation(scannerSlot.position, scannerSlot.rotation);

            if (scannerFbx != null)
            {
                var mdl = (GameObject)PrefabUtility.InstantiatePrefab(scannerFbx, root.transform);
                mdl.name = "Model";
                mdl.transform.localPosition = Vector3.zero;
                mdl.transform.localRotation = Quaternion.identity;
                if (blasterMat != null)
                {
                    foreach (Renderer r in mdl.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = blasterMat;
                    }
                }
            }

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.01f, 0.06f);
            box.size = new Vector3(0.10f, 0.16f, 0.24f);

            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var grip = new GameObject("GripAttachPoint");
            grip.transform.SetParent(root.transform, false);
            grip.transform.localPosition = new Vector3(0f, -0.048f, -0.015f);

            var grab = root.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.useDynamicAttach = false;
            grab.attachTransform = grip.transform;
            grab.throwOnDetach = false;
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;
            var grabSo = new SerializedObject(grab);
            SerializedProperty ease = grabSo.FindProperty("m_AttachEaseInTime");
            if (ease != null) ease.floatValue = 0.15f;
            grabSo.ApplyModifiedPropertiesWithoutUndo();

            var wave = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            wave.name = "PulseWave";
            wave.transform.SetParent(root.transform, false);
            wave.transform.localPosition = Vector3.zero;
            wave.GetComponent<Renderer>().sharedMaterial = waveMat;
            Object.DestroyImmediate(wave.GetComponent<Collider>());
            wave.SetActive(false);

            var audio = root.AddComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.playOnAwake = false;

            var hs = root.AddComponent<HandheldScanner>();
            var hsSo = new SerializedObject(hs);
            hsSo.FindProperty("rackSlotTransform").objectReferenceValue = scannerSlot;
            hsSo.FindProperty("pulseWaveVisual").objectReferenceValue = wave.transform;
            hsSo.FindProperty("audioSource").objectReferenceValue = audio;
            hsSo.FindProperty("anomalyLayerMask").intValue = 1 << LayerMask.NameToLayer("Anomaly");
            hsSo.ApplyModifiedPropertiesWithoutUndo();

            var rackCtrl = rackRoot.GetComponent<WeaponRackController>();
            if (rackCtrl != null)
            {
                var rackSo = new SerializedObject(rackCtrl);
                rackSo.FindProperty("scannerSlot").objectReferenceValue = scannerSlot;
                rackSo.FindProperty("handheldScanner").objectReferenceValue = hs;
                rackSo.ApplyModifiedPropertiesWithoutUndo();
            }

            return hs;
        }

        private static Transform SetSlot(Transform rack, string slotName, float x)
        {
            Transform slot = rack.Find(slotName);
            if (slot == null)
            {
                slot = new GameObject(slotName).transform;
                slot.SetParent(rack, false);
            }
            slot.localPosition = new Vector3(x, 0.11f, 0f);
            slot.localRotation = Quaternion.identity;

            // Move already-built weapons with their slot.
            foreach (BlasterController bc in Resources.FindObjectsOfTypeAll<BlasterController>())
            {
                if (!bc.gameObject.scene.IsValid()) continue;
                var so = new SerializedObject(bc);
                if (so.FindProperty("rackSlotTransform").objectReferenceValue == slot)
                {
                    bc.transform.SetPositionAndRotation(slot.position, slot.rotation);
                }
            }
            return slot;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        private static void BuildWatch(GameObject leftCtrl, GameObject gs, HandheldScanner scanner)
        {
            // Remove previous watches.
            Transform oldRoot = leftCtrl.transform.Find("WristWatchRoot");
            if (oldRoot != null) Object.DestroyImmediate(oldRoot.gameObject);
            foreach (Transform t in leftCtrl.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t.name == "WristWatch")
                {
                    Object.DestroyImmediate(t.gameObject);
                    break;
                }
            }

            Transform hand = leftCtrl.transform.Find("Left Hand Model");
            if (hand == null) return;

            Transform wrist = FindDeep(hand, "hands:b_l_hand");
            Transform index1 = FindDeep(hand, "hands:b_l_index1");
            Transform pinky1 = FindDeep(hand, "hands:b_l_pinky1");
            Transform middle1 = FindDeep(hand, "hands:b_l_middle1");
            Transform gripBone = FindDeep(hand, "hands:b_l_grip");
            if (wrist == null || index1 == null || pinky1 == null || middle1 == null) return;

            Vector3 fingerDir = (middle1.position - wrist.position).normalized;
            Vector3 across = (index1.position - pinky1.position).normalized;
            Vector3 dorsal = Vector3.Cross(fingerDir, across).normalized;

            if (gripBone != null)
            {
                Vector3 g = gripBone.position - wrist.position;
                Vector3 palmHint = g - fingerDir * Vector3.Dot(g, fingerDir);
                if (palmHint.magnitude > 0.001f && Vector3.Dot(dorsal, palmHint) > 0f)
                {
                    dorsal = -dorsal;
                }
            }

            var watch = new GameObject("WristWatch");
            watch.transform.position = wrist.position + dorsal * 0.045f + fingerDir * 0.03f;
            watch.transform.rotation = Quaternion.LookRotation(-dorsal, fingerDir);
            watch.transform.SetParent(wrist, true);

            var caseMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/WatchMat.mat");
            GameObject watchCase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            watchCase.name = "Case";
            watchCase.transform.SetParent(watch.transform, false);
            watchCase.transform.localPosition = new Vector3(0f, 0f, 0.006f);
            watchCase.transform.localScale = new Vector3(0.11f, 0.085f, 0.008f);
            watchCase.GetComponent<Renderer>().sharedMaterial = caseMat;
            Object.DestroyImmediate(watchCase.GetComponent<Collider>());

            var canvasGo = new GameObject("WatchCanvas");
            canvasGo.transform.SetParent(watch.transform, false);
            canvasGo.transform.localPosition = new Vector3(0f, 0f, 0.0005f);
            canvasGo.transform.localRotation = Quaternion.identity;
            canvasGo.transform.localScale = new Vector3(0.0005f, 0.0005f, 0.0005f);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(210f, 160f);

            Sprite sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Image bg = NewImage(canvasGo.transform, "Bg", new Color(0.03f, 0.07f, 0.11f, 0.95f), Vector2.zero, new Vector2(210f, 160f), null);

            TextMeshProUGUI waveTxt = NewText(canvasGo.transform, "WaveTimer", "WAVE 1   03:00", new Vector2(0f, 62f), new Vector2(200f, 26f), 19f, Color.white);
            Image hpBg = NewImage(canvasGo.transform, "HpBarBg", new Color(0.14f, 0.17f, 0.21f, 1f), new Vector2(0f, 32f), new Vector2(184f, 20f), null);
            Image hpFill = NewImage(hpBg.transform, "HpFill", new Color(0.15f, 0.95f, 0.45f, 1f), Vector2.zero, new Vector2(180f, 16f), sprite);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = 1f;
            TextMeshProUGUI hpTxt = NewText(canvasGo.transform, "HpText", "HP 150/150", new Vector2(0f, 8f), new Vector2(200f, 24f), 18f, Color.white);
            TextMeshProUGUI shardsTxt = NewText(canvasGo.transform, "Shards", "SHARDS 0", new Vector2(-50f, -20f), new Vector2(100f, 22f), 15f, new Color(0.6f, 0.9f, 1f));
            TextMeshProUGUI scoreTxt = NewText(canvasGo.transform, "Score", "SCORE 0", new Vector2(52f, -20f), new Vector2(104f, 22f), 15f, new Color(1f, 0.9f, 0.5f));
            TextMeshProUGUI scanTxt = NewText(canvasGo.transform, "ScanStatus", "SCAN READY", new Vector2(0f, -52f), new Vector2(200f, 24f), 17f, new Color(0.2f, 0.95f, 1f));

            var hud = watch.AddComponent<WristWatchHUD>();
            var so = new SerializedObject(hud);
            so.FindProperty("gameLoopController").objectReferenceValue = gs.GetComponent<GameLoopController>();
            so.FindProperty("scanner").objectReferenceValue = leftCtrl.GetComponent<EcholocationScanner>();
            so.FindProperty("handheldScanner").objectReferenceValue = scanner;
            so.FindProperty("hpFillImage").objectReferenceValue = hpFill;
            so.FindProperty("hpText").objectReferenceValue = hpTxt;
            so.FindProperty("scanStatusText").objectReferenceValue = scanTxt;
            so.FindProperty("waveTimerText").objectReferenceValue = waveTxt;
            so.FindProperty("shardsText").objectReferenceValue = shardsTxt;
            so.FindProperty("scoreText").objectReferenceValue = scoreTxt;
            so.ApplyModifiedPropertiesWithoutUndo();

            Debug.Log($"[EchoesSetupV3] Watch placed on back of left wrist. dorsal={dorsal} fingers={fingerDir}");
        }

        private static Image NewImage(Transform parent, string name, Color color, Vector2 pos, Vector2 size, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = color;
            if (sprite != null) img.sprite = sprite;
            return img;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            return tmp;
        }

        private static AudioClip Clip(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".wav");

        private static void ConfigureAudio(GameObject leftCtrl, GameObject gs, HandheldScanner scanner)
        {
            AudioClip scan = Clip("ScanPulse");

            foreach (BlasterController bc in Resources.FindObjectsOfTypeAll<BlasterController>())
            {
                if (!bc.gameObject.scene.IsValid()) continue;
                AudioClip shot = Clip("LaserPistol");
                if (bc.WeaponType == WeaponType.RapidRepeater) shot = Clip("RapidShot");
                else if (bc.WeaponType == WeaponType.HeavyRailBlaster) shot = Clip("RailBlast");

                var so = new SerializedObject(bc);
                so.FindProperty("fireClip").objectReferenceValue = shot;
                so.FindProperty("ricochetClip").objectReferenceValue = Clip("Ricochet");
                so.FindProperty("overheatClip").objectReferenceValue = Clip("Overheat");
                so.FindProperty("grabClip").objectReferenceValue = Clip("WeaponGrab");
                so.FindProperty("dropClip").objectReferenceValue = Clip("WeaponDrop");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            if (scanner != null)
            {
                var so = new SerializedObject(scanner);
                so.FindProperty("scanClip").objectReferenceValue = scan;
                so.FindProperty("grabClip").objectReferenceValue = Clip("WeaponGrab");
                so.FindProperty("dropClip").objectReferenceValue = Clip("WeaponDrop");
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var echo = leftCtrl.GetComponent<EcholocationScanner>();
            if (echo != null)
            {
                var so = new SerializedObject(echo);
                so.FindProperty("pulseCastClip").objectReferenceValue = scan;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var gl = gs.GetComponent<GameLoopController>();
            var glSo = new SerializedObject(gl);
            var bgm = glSo.FindProperty("bgmSource").objectReferenceValue as AudioSource;
            if (bgm != null)
            {
                bgm.clip = Clip("AmbientBGM");
                bgm.loop = true;
                bgm.playOnAwake = true;
                bgm.spatialBlend = 0f;
                bgm.mute = false;
                bgm.volume = 0.7f;
                bgm.enabled = true;
                EditorUtility.SetDirty(bgm);
            }
            glSo.FindProperty("clickSfx").objectReferenceValue = Clip("UIClick");
            glSo.FindProperty("waveClearSfx").objectReferenceValue = Clip("WaveClear");
            glSo.FindProperty("playerHitSfx").objectReferenceValue = Clip("PlayerHit");
            glSo.FindProperty("roundEndSfx").objectReferenceValue = Clip("RoundEnd");
            glSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureDifficulty(GameObject leftCtrl, GameObject gs)
        {
            var gl = gs.GetComponent<GameLoopController>();
            var so = new SerializedObject(gl);
            SetInt(so, "progression.baseEnemiesPerWave", 3);
            SetInt(so, "progression.enemiesIncrementPerWave", 1);
            SetInt(so, "progression.maxEnemiesPerWave", 10);
            SetFloat(so, "progression.baseAnomalyHP", 40f);
            SetFloat(so, "progression.hpIncrementPerWave", 10f);
            so.ApplyModifiedPropertiesWithoutUndo();

            var echo = leftCtrl.GetComponent<EcholocationScanner>();
            if (echo != null)
            {
                var eso = new SerializedObject(echo);
                SetFloat(eso, "revealDuration", 25f);
                SetFloat(eso, "cooldownSeconds", 3f);
                eso.ApplyModifiedPropertiesWithoutUndo();
            }

            string[] paths =
            {
                "Assets/Prefabs/PhantomAnomalyPrefab.prefab",
                "Assets/Prefabs/WraithAnomalyPrefab.prefab",
                "Assets/Prefabs/BansheeAnomalyPrefab.prefab"
            };
            float[] damage = { 4f, 3f, 6f };

            for (int i = 0; i < paths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) continue;
                var pa = prefab.GetComponent<PhantomAnomaly>();
                if (pa == null) continue;

                var pso = new SerializedObject(pa);
                SetFloat(pso, "attackIntervalSeconds", 10f);
                SetFloat(pso, "firstAttackDelaySeconds", 10f);
                SetFloat(pso, "attackDamage", damage[i]);
                pso.FindProperty("revealPingClip").objectReferenceValue = Clip("AnomalyPing");
                pso.FindProperty("hitClip").objectReferenceValue = Clip("AnomalyHit");
                pso.FindProperty("destroyClip").objectReferenceValue = Clip("AnomalyDestroy");
                pso.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SavePrefabAsset(prefab);
            }
        }

        private static void SetInt(SerializedObject so, string path, int value)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null) p.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string path, float value)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null) p.floatValue = value;
        }
    }
}
