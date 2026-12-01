using System.IO;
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
    /// One-time setup for Campaign Level Select UI, TeleporterAnomalyPrefab, and BossAnomalyPrefab.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV5
    {
        private const string MarkerPath = "Library/EchoesSetupV5.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";

        static EchoesSetupV5()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Campaign, Teleporter & Boss Setup")]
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

            var gs = GameObject.Find("GameSystems");
            var spawner = gs != null ? gs.GetComponent<AnomalyPoolSpawner>() : null;
            var canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            var uiMgr = canvasGo != null ? canvasGo.GetComponent<SpatialUIManager>() : null;
            if (spawner == null || uiMgr == null) return false;

            Material teleMat = CreateOrUpdateLitMat("Assets/Materials/TeleporterRevealedMat.mat", new Color(0.1f, 0.85f, 1.0f), new Color(0.15f, 0.9f, 1.0f) * 2.5f);
            Material bossMat = CreateOrUpdateLitMat("Assets/Materials/BossRevealedMat.mat", new Color(1.0f, 0.55f, 0.1f), new Color(1.0f, 0.6f, 0.15f) * 2.6f);
            Material coreMat = CreateOrUpdateLitMat("Assets/Materials/BossCoreMat.mat", new Color(1.0f, 0.15f, 0.6f), new Color(1.0f, 0.2f, 0.7f) * 3.0f);
            Material shieldMat = CreateOrUpdateTransparentMat("Assets/Materials/BossShieldMat.mat", new Color(0.15f, 0.75f, 1.0f, 0.25f));

            PhantomTeleporter telePrefab = BuildTeleporterPrefab(teleMat);
            WaveBoss bossPrefab = BuildBossPrefab(bossMat, coreMat, shieldMat);

            var spSo = new SerializedObject(spawner);
            spSo.FindProperty("teleporterPrefab").objectReferenceValue = telePrefab;
            spSo.FindProperty("bossPrefab").objectReferenceValue = bossPrefab;
            spSo.ApplyModifiedPropertiesWithoutUndo();

            BuildLevelSelectUI(canvasGo, uiMgr);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[EchoesSetupV5] Created Teleporter & Boss prefabs and wired Campaign Level Select UI.");
            return true;
        }

        private static PhantomTeleporter BuildTeleporterPrefab(Material revealedMat)
        {
            int anomalyLayer = LayerMask.NameToLayer("Anomaly");
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/TeleporterGhost.fbx");
            var hiddenMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HiddenMat.mat");
            var beamMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeamMat.mat");

            GameObject root = fbx != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(fbx)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            root.name = "TeleporterAnomalyPrefab";
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = anomalyLayer;

            var mr = root.GetComponentInChildren<Renderer>();
            if (mr != null) mr.sharedMaterial = hiddenMat;

            var col = root.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            var sphere = root.AddComponent<SphereCollider>();
            sphere.radius = 0.25f;
            sphere.isTrigger = true;

            var audio = root.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;
            audio.minDistance = 0.5f;
            audio.maxDistance = 14f;
            audio.rolloffMode = AudioRolloffMode.Linear;

            ParticleSystem tpVfx = CreateBurstParticles(root.transform, "TeleportParticles", new Color(0.2f, 0.95f, 1f), 16, beamMat, anomalyLayer);
            ParticleSystem destVfx = CreateBurstParticles(root.transform, "DestroyParticles", new Color(0.2f, 0.95f, 1f), 22, beamMat, anomalyLayer);
            CreateHealthBar(root.transform, 0.28f, new Vector2(140f, 18f), out Canvas hbCanvas, out Image hbFill);

            var tp = root.AddComponent<PhantomTeleporter>();
            var so = new SerializedObject(tp);
            so.FindProperty("targetRenderer").objectReferenceValue = mr;
            so.FindProperty("hiddenMaterial").objectReferenceValue = hiddenMat;
            so.FindProperty("revealedMaterial").objectReferenceValue = revealedMat;
            so.FindProperty("healthBarCanvas").objectReferenceValue = hbCanvas;
            so.FindProperty("healthFillImage").objectReferenceValue = hbFill;
            so.FindProperty("teleportParticles").objectReferenceValue = tpVfx;
            so.FindProperty("destroyParticles").objectReferenceValue = destVfx;
            so.FindProperty("spatialAudioSource").objectReferenceValue = audio;
            so.FindProperty("revealPingClip").objectReferenceValue = Clip("AnomalyPing");
            so.FindProperty("teleportPulseClip").objectReferenceValue = Clip("ScanPulse");
            so.FindProperty("destroyClip").objectReferenceValue = Clip("AnomalyDestroy");
            so.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/TeleporterAnomalyPrefab.prefab");
            Object.DestroyImmediate(root);
            return saved.GetComponent<PhantomTeleporter>();
        }

        private static WaveBoss BuildBossPrefab(Material revealedMat, Material coreMat, Material shieldMat)
        {
            int anomalyLayer = LayerMask.NameToLayer("Anomaly");
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/BossAnomaly.fbx");
            var hiddenMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/HiddenMat.mat");
            var beamMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeamMat.mat");

            GameObject root = fbx != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(fbx)
                : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            root.name = "BossAnomalyPrefab";
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = anomalyLayer;

            var mr = root.GetComponentInChildren<Renderer>();
            if (mr != null) mr.sharedMaterial = hiddenMat;

            var oldCol = root.GetComponent<Collider>();
            if (oldCol != null) Object.DestroyImmediate(oldCol);
            var bossCol = root.AddComponent<SphereCollider>();
            bossCol.radius = 0.36f;
            bossCol.isTrigger = true;

            var audio = root.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;
            audio.minDistance = 0.5f;
            audio.maxDistance = 18f;
            audio.rolloffMode = AudioRolloffMode.Linear;

            // Energy Shield visual sphere (collider removed so raycasts pass to boss/cores cleanly)
            var shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shield.name = "ShieldVisual";
            shield.transform.SetParent(root.transform, false);
            shield.transform.localScale = new Vector3(0.95f, 0.95f, 0.95f);
            shield.layer = anomalyLayer;
            Object.DestroyImmediate(shield.GetComponent<Collider>());
            shield.GetComponent<Renderer>().sharedMaterial = shieldMat;

            CreateHealthBar(root.transform, 0.54f, new Vector2(220f, 24f), out Canvas bossHbCanvas, out Image bossHbFill);
            ParticleSystem bossDestVfx = CreateBurstParticles(root.transform, "DestroyParticles", new Color(1f, 0.6f, 0.1f), 32, beamMat, anomalyLayer);

            // 3 Orbital Generator Cores
            var cores = new BossOrbitalCore[3];
            for (int i = 0; i < 3; i++)
            {
                var cGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cGo.name = "OrbitalCore_" + (i + 1);
                cGo.transform.SetParent(root.transform, false);
                cGo.transform.localScale = new Vector3(0.18f, 0.18f, 0.18f);
                cGo.layer = anomalyLayer;
                var cCol = cGo.GetComponent<SphereCollider>();
                cCol.radius = 0.75f;
                cCol.isTrigger = true;

                var cRend = cGo.GetComponent<Renderer>();
                cRend.sharedMaterial = hiddenMat;

                CreateHealthBar(cGo.transform, 1.1f, new Vector2(100f, 14f), out Canvas cHbCanvas, out Image cHbFill);
                ParticleSystem cDestVfx = CreateBurstParticles(cGo.transform, "CoreDestroyParticles", new Color(1f, 0.25f, 0.7f), 16, beamMat, anomalyLayer);

                var core = cGo.AddComponent<BossOrbitalCore>();
                var cSo = new SerializedObject(core);
                cSo.FindProperty("coreRenderer").objectReferenceValue = cRend;
                cSo.FindProperty("hiddenMaterial").objectReferenceValue = hiddenMat;
                cSo.FindProperty("revealedMaterial").objectReferenceValue = coreMat;
                cSo.FindProperty("healthBarCanvas").objectReferenceValue = cHbCanvas;
                cSo.FindProperty("healthFillImage").objectReferenceValue = cHbFill;
                cSo.FindProperty("destroyParticles").objectReferenceValue = cDestVfx;
                cSo.FindProperty("hitClip").objectReferenceValue = Clip("AnomalyHit");
                cSo.FindProperty("destroyClip").objectReferenceValue = Clip("AnomalyDestroy");
                cSo.ApplyModifiedPropertiesWithoutUndo();
                cores[i] = core;
            }

            var boss = root.AddComponent<WaveBoss>();
            var so = new SerializedObject(boss);
            so.FindProperty("shieldVisual").objectReferenceValue = shield;
            SerializedProperty coresProp = so.FindProperty("orbitalCores");
            coresProp.arraySize = 3;
            for (int i = 0; i < 3; i++) coresProp.GetArrayElementAtIndex(i).objectReferenceValue = cores[i];
            so.FindProperty("shieldRicochetClip").objectReferenceValue = Clip("Ricochet");
            so.FindProperty("shieldDownClip").objectReferenceValue = Clip("WaveClear");
            so.FindProperty("targetRenderer").objectReferenceValue = mr;
            so.FindProperty("hiddenMaterial").objectReferenceValue = hiddenMat;
            so.FindProperty("revealedMaterial").objectReferenceValue = revealedMat;
            so.FindProperty("healthBarCanvas").objectReferenceValue = bossHbCanvas;
            so.FindProperty("healthFillImage").objectReferenceValue = bossHbFill;
            so.FindProperty("destroyParticles").objectReferenceValue = bossDestVfx;
            so.FindProperty("spatialAudioSource").objectReferenceValue = audio;
            so.FindProperty("revealPingClip").objectReferenceValue = Clip("AnomalyPing");
            so.FindProperty("hitClip").objectReferenceValue = Clip("AnomalyHit");
            so.FindProperty("destroyClip").objectReferenceValue = Clip("AnomalyDestroy");
            so.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, "Assets/Prefabs/BossAnomalyPrefab.prefab");
            Object.DestroyImmediate(root);
            return saved.GetComponent<WaveBoss>();
        }

        private static void BuildLevelSelectUI(GameObject canvasGo, SpatialUIManager uiMgr)
        {
            Transform mainMenu = canvasGo.transform.Find("MainMenuPanel");
            if (mainMenu != null)
            {
                RepositionMainMenuButton(mainMenu, "StartButton", "ENDLESS MODE", new Vector2(0f, 76f));
                Button campBtn = EnsureButton(mainMenu, "CampaignButton", "CAMPAIGN (5 LEVELS)", new Vector2(0f, 16f), new Vector2(360f, 50f));
                RepositionMainMenuButton(mainMenu, "SettingsButton", "SETTINGS", new Vector2(0f, -44f));
                RepositionMainMenuButton(mainMenu, "RecalibrateButton", "RECALIBRATE ROOM", new Vector2(0f, -104f));
                RepositionMainMenuButton(mainMenu, "QuitButton", "QUIT", new Vector2(0f, -164f));

                var uiSo = new SerializedObject(uiMgr);
                uiSo.FindProperty("campaignButton").objectReferenceValue = campBtn;
                uiSo.ApplyModifiedPropertiesWithoutUndo();
            }

            Transform oldLvl = canvasGo.transform.Find("LevelSelectPanel");
            if (oldLvl != null) Object.DestroyImmediate(oldLvl.gameObject);

            var lvlPanel = new GameObject("LevelSelectPanel");
            lvlPanel.transform.SetParent(canvasGo.transform, false);
            var rt = lvlPanel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(30f, 24f); rt.offsetMax = new Vector2(-30f, -34f);

            NewText(lvlPanel.transform, "Header", "CAMPAIGN LEVELS (SPEEDRUN)", new Vector2(0f, 185f), new Vector2(700f, 44f), 32f);

            var buttons = new Button[5];
            var labels = new TMP_Text[5];
            for (int i = 0; i < 5; i++)
            {
                float y = 115f - i * 56f;
                Button b = EnsureButton(lvlPanel.transform, $"Level{i + 1}Button", $"Level {i + 1}", new Vector2(0f, y), new Vector2(640f, 46f));
                buttons[i] = b;
                labels[i] = b.GetComponentInChildren<TMP_Text>();
            }

            Button backBtn = EnsureButton(lvlPanel.transform, "LevelSelectBackButton", "BACK", new Vector2(0f, -175f), new Vector2(260f, 50f));
            lvlPanel.SetActive(false);

            var mgrSo = new SerializedObject(uiMgr);
            mgrSo.FindProperty("levelSelectPanel").objectReferenceValue = lvlPanel;
            mgrSo.FindProperty("levelSelectBackButton").objectReferenceValue = backBtn;
            SerializedProperty bProp = mgrSo.FindProperty("levelButtons");
            bProp.arraySize = 5;
            SerializedProperty lProp = mgrSo.FindProperty("levelButtonLabels");
            lProp.arraySize = 5;
            for (int i = 0; i < 5; i++)
            {
                bProp.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i];
                lProp.GetArrayElementAtIndex(i).objectReferenceValue = labels[i];
            }
            mgrSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RepositionMainMenuButton(Transform parent, string name, string label, Vector2 pos)
        {
            Transform t = parent.Find(name);
            if (t == null) return;
            var rt = t.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(360f, 50f);
            var tmp = t.GetComponentInChildren<TMP_Text>();
            if (tmp != null) tmp.text = label;
        }

        private static Button EnsureButton(Transform parent, string name, string label, Vector2 pos, Vector2 size)
        {
            Transform existing = parent.Find(name);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.08f, 0.45f, 0.62f, 0.95f);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            var lbl = NewText(go.transform, "Label", label, Vector2.zero, size, 21f);
            var lrt = lbl.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            return btn;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string text, Vector2 pos, Vector2 size, float fontSize)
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
            tmp.color = Color.white;
            return tmp;
        }

        private static void CreateHealthBar(Transform parent, float yOffset, Vector2 size, out Canvas canvas, out Image fill)
        {
            var hbGo = new GameObject("HealthBarCanvas");
            hbGo.transform.SetParent(parent, false);
            hbGo.transform.localPosition = new Vector3(0f, yOffset, 0f);
            hbGo.transform.localScale = new Vector3(0.002f, 0.002f, 0.002f);
            canvas = hbGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            hbGo.GetComponent<RectTransform>().sizeDelta = size;

            var bgGo = new GameObject("Background");
            bgGo.transform.SetParent(hbGo.transform, false);
            bgGo.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.08f, 0.85f);
            var bgRt = bgGo.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;

            var fillGo = new GameObject("HealthFill");
            fillGo.transform.SetParent(hbGo.transform, false);
            fill = fillGo.AddComponent<Image>();
            fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;
            fill.color = new Color(0.15f, 0.95f, 0.55f, 1f);
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f); fillRt.offsetMax = new Vector2(-2f, -2f);
            hbGo.SetActive(false);
        }

        private static ParticleSystem CreateBurstParticles(Transform parent, string name, Color color, short count, Material mat, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.layer = layer;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false; main.loop = false;
            main.duration = 0.45f; main.startLifetime = 0.35f;
            main.startSpeed = 1.8f; main.startSize = 0.035f;
            main.startColor = color;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, count) });
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return ps;
        }

        private static Material CreateOrUpdateLitMat(string path, Color baseColor, Color emission)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Metallic", 0.25f);
            mat.SetFloat("_Smoothness", 0.85f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            return SaveMat(path, mat);
        }

        private static Material CreateOrUpdateTransparentMat(string path, Color baseColor)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            mat.SetColor("_BaseColor", baseColor);
            return SaveMat(path, mat);
        }

        private static Material SaveMat(string path, Material mat)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mat, existing);
                Object.DestroyImmediate(mat);
                return existing;
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static AudioClip Clip(string name) =>
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + name + ".wav");
    }
}
