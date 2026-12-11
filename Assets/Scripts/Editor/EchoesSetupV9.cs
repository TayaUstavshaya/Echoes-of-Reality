using System.IO;
using EchoesOfReality.Core;
using EchoesOfReality.Gameplay;
using EchoesOfReality.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

using UnityEngine.XR.Interaction.Toolkit.UI;

namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// Cleans up ShopPanel to compact session controls (Next Wave + Main Menu) and assembles the
    /// upright 2-pedestal WeaponArsenalStand (Plasma Shotgun + Stasis Beam + Upgrade Reactor) shown in ShopPhase.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV9
    {
        private const string MarkerPath = "Library/EchoesSetupV9.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PrefabPath = "Assets/Prefabs/WeaponArsenalStand.prefab";

        static EchoesSetupV9()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply Intermission UI & Upright Arsenal Stand")]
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
                Debug.LogError($"[EchoesSetupV9] Failed: {ex}");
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
            CleanShopPanel(gameLoop);
            CleanWatchWeaponLabel();

            if (!RebuildArsenalStand(gameLoop))
            {
                return false;
            }

            BoostEnemyDifficulty();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV9] Symmetrical mirrored 4-weapon + 5-upgrade pedestal showroom applied.");
            return true;
        }

        private static void CleanShopPanel(GameLoopController gameLoop)
        {
            var canvasGo = GameObject.Find("SpatialUIRoot/SpatialCanvas");
            var uiMgr = canvasGo != null ? canvasGo.GetComponent<SpatialUIManager>() : null;
            if (uiMgr == null) return;

            Transform shopPanel = canvasGo.transform.Find("ShopPanel");
            if (shopPanel == null) return;

            // Remove all children except Backdrop/Background so we build a clean compact session panel
            for (int i = shopPanel.childCount - 1; i >= 0; i--)
            {
                Transform child = shopPanel.GetChild(i);
                if (!child.name.Contains("Backdrop") && !child.name.Contains("Background"))
                {
                    Object.DestroyImmediate(child.gameObject);
                }
            }

            var panelRt = shopPanel.GetComponent<RectTransform>();
            if (panelRt != null)
            {
                panelRt.sizeDelta = new Vector2(540f, 360f);
            }

            TMP_Text waveTitle = CreateLabel(shopPanel, "ShopWaveTitle", new Vector2(0f, 128f), new Vector2(460f, 44f), 28f, TextAlignmentOptions.Center, new Color(0.2f, 0.95f, 1f));
            waveTitle.text = "WAVE 1 COMPLETE";

            TMP_Text shardsLbl = CreateLabel(shopPanel, "ShopShardsText", new Vector2(0f, 80f), new Vector2(400f, 36f), 24f, TextAlignmentOptions.Center, Color.white);
            shardsLbl.text = "Shards: 0";

            Button buyGrenadeBtn = CreateMenuButton(shopPanel, "BuyGrenadeButton", "Buy Grenade (10 Shards) [1/5]", new Vector2(0f, 18f), new Vector2(390f, 50f), new Color(0.10f, 0.56f, 0.42f, 0.95f));
            Button nextBtn = CreateMenuButton(shopPanel, "NextWaveButton", "Next Wave / Resume", new Vector2(0f, -48f), new Vector2(390f, 52f), new Color(0.08f, 0.55f, 0.85f, 0.95f));
            Button menuBtn = CreateMenuButton(shopPanel, "ShopReturnMenuButton", "Main Menu", new Vector2(0f, -112f), new Vector2(390f, 44f), new Color(0.22f, 0.28f, 0.36f, 0.95f));

            var uso = new SerializedObject(uiMgr);
            uso.FindProperty("shopWaveTitleText").objectReferenceValue = waveTitle;
            uso.FindProperty("shopShardsText").objectReferenceValue = shardsLbl;
            uso.FindProperty("buyGrenadeButton").objectReferenceValue = buyGrenadeBtn;
            uso.FindProperty("buyGrenadeLabel").objectReferenceValue = buyGrenadeBtn.GetComponentInChildren<TMP_Text>();
            uso.FindProperty("nextWaveButton").objectReferenceValue = nextBtn;
            uso.FindProperty("shopReturnMenuButton").objectReferenceValue = menuBtn;
            uso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CleanWatchWeaponLabel()
        {
            var leftCtrl = GameObject.Find("XR Origin (XR Rig)/Camera Offset/Left Controller");
            if (leftCtrl == null) return;

            var watchHud = leftCtrl.GetComponentInChildren<WristWatchHUD>(true);
            if (watchHud == null) return;

            Transform wCanvas = watchHud.transform.Find("WatchCanvas");
            if (wCanvas == null) return;

            Transform oldWeapon = wCanvas.Find("WeaponLabel");
            if (oldWeapon != null)
            {
                Object.DestroyImmediate(oldWeapon.gameObject);
            }

            Transform shieldLbl = wCanvas.Find("ShieldStatusLabel");
            if (shieldLbl != null)
            {
                var srt = shieldLbl.GetComponent<RectTransform>();
                if (srt != null) srt.anchoredPosition = new Vector2(0f, -72f);
            }
        }

        private static bool RebuildArsenalStand(GameLoopController gameLoop)
        {
            GameObject pedestalModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/WeaponPedestal.fbx");
            if (pedestalModel == null)
            {
                Debug.LogWarning("[EchoesSetupV9] Assets/Models/WeaponPedestal.fbx not found.");
                return false;
            }

            Material metalMat = EnsureUrpMaterial(
                "Assets/Materials/PedestalMetalMat.mat",
                new Color(0.06f, 0.08f, 0.12f, 1f),
                0.85f,
                0.68f,
                false,
                Color.black);

            Material neonMat = EnsureUrpMaterial(
                "Assets/Materials/PedestalNeonMat.mat",
                new Color(0f, 0.85f, 1f, 1f),
                0.2f,
                0.85f,
                true,
                new Color(0f, 0.9f, 1f) * 2.4f);

            Material beamMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BeamMat.mat");
            Material lockedHoloMat = EnsureTransparentHoloMaterial("Assets/Materials/LockedHoloMat.mat", new Color(0.1f, 0.65f, 1f, 0.35f));
            Sprite ringSprite = EnsureRingSprite("Assets/Textures/PedestalProgressRing.png");
            AudioClip chargeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/ScanPulse.wav");
            AudioClip completeClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/WaveClear.wav");

            ARAnchorManager arAnchorMgr = Object.FindObjectOfType<ARAnchorManager>();
            MRSessionAnchorController sessionAnchor = Object.FindObjectOfType<MRSessionAnchorController>();

            GameObject existingStand = GameObject.Find("WeaponArsenalStand");
            if (existingStand != null)
            {
                Object.DestroyImmediate(existingStand);
            }

            var standRoot = new GameObject("WeaponArsenalStand");
            // Centered in front of player (0,0,0) with +Z facing the player:
            // local -X = player's RIGHT (weapons), local +X = player's LEFT (upgrades), center = SpatialUIRoot
            standRoot.transform.position = new Vector3(0f, 0f, 1.70f);
            standRoot.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var standRb = standRoot.AddComponent<Rigidbody>();
            standRb.isKinematic = true;
            standRb.useGravity = false;

            var standCol = standRoot.AddComponent<BoxCollider>();
            standCol.center = new Vector3(0f, 0.05f, 0f);
            standCol.size = new Vector3(1.15f, 0.10f, 0.45f);

            var standGrab = standRoot.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            standGrab.throwOnDetach = false;

            var standTransformer = standRoot.AddComponent<UprightSmoothGrabTransformer>();
            var tso = new SerializedObject(standTransformer);
            tso.FindProperty("movementMode").enumValueIndex = (int)ConstrainedGrabMode.UprightLevelSlide;
            if (sessionAnchor != null) tso.FindProperty("anchorController").objectReferenceValue = sessionAnchor;
            tso.FindProperty("facePlayerHorizontally").boolValue = true;
            tso.FindProperty("forwardFacesAwayFromPlayer").boolValue = false;
            tso.FindProperty("verticalSensitivity").floatValue = 0.35f;
            tso.FindProperty("minHeightAboveFloor").floatValue = 0f;
            tso.FindProperty("maxHeightAboveFloor").floatValue = 0.35f;
            tso.ApplyModifiedPropertiesWithoutUndo();

            var gso = new SerializedObject(standGrab);
            gso.FindProperty("m_SmoothPosition").boolValue = true;
            gso.FindProperty("m_SmoothPositionAmount").floatValue = 10f;
            gso.FindProperty("m_TightenPosition").floatValue = 0.1f;
            gso.FindProperty("m_SmoothRotation").boolValue = true;
            gso.FindProperty("m_SmoothRotationAmount").floatValue = 10f;
            gso.FindProperty("m_TightenRotation").floatValue = 0.1f;
            gso.FindProperty("m_AddDefaultGrabTransformers").boolValue = false;
            var singleArr = gso.FindProperty("m_StartingSingleGrabTransformers");
            singleArr.arraySize = 1;
            singleArr.GetArrayElementAtIndex(0).objectReferenceValue = standTransformer;
            var multiArr = gso.FindProperty("m_StartingMultipleGrabTransformers");
            multiArr.arraySize = 1;
            multiArr.GetArrayElementAtIndex(0).objectReferenceValue = standTransformer;
            gso.ApplyModifiedPropertiesWithoutUndo();

            var standContent = new GameObject("StandContent");
            standContent.transform.SetParent(standRoot.transform, false);

            var anchorComp = standRoot.AddComponent<WeaponArsenalAnchor>();
            var aso = new SerializedObject(anchorComp);
            if (arAnchorMgr != null) aso.FindProperty("arAnchorManager").objectReferenceValue = arAnchorMgr;
            if (sessionAnchor != null) aso.FindProperty("sessionAnchorController").objectReferenceValue = sessionAnchor;
            if (gameLoop != null) aso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            if (Camera.main != null) aso.FindProperty("mainCameraTransform").objectReferenceValue = Camera.main.transform;
            aso.FindProperty("defaultDistanceMeters").floatValue = 1.70f;
            aso.FindProperty("defaultAngleOffsetDeg").floatValue = 0f;
            aso.FindProperty("standGrabHandle").objectReferenceValue = standGrab;
            aso.FindProperty("standContentRoot").objectReferenceValue = standContent;
            aso.ApplyModifiedPropertiesWithoutUndo();

            // Right Wing (-X = player's RIGHT): 4 Weapon Pedestals along forward-facing 26-68 deg arc
            BuildPedestalSlot(
                standContent.transform,
                "Pedestal_RapidRepeater",
                new Vector3(-0.811f, 0f, 0.037f),
                Quaternion.Euler(0f, -26f, 0f),
                WeaponType.RapidRepeater,
                "Assets/Models/RapidBlaster.fbx",
                pedestalModel,
                metalMat,
                neonMat,
                beamMat,
                lockedHoloMat,
                ringSprite,
                chargeClip,
                completeClip,
                gameLoop);

            BuildPedestalSlot(
                standContent.transform,
                "Pedestal_HeavyRailBlaster",
                new Vector3(-1.189f, 0f, 0.283f),
                Quaternion.Euler(0f, -40f, 0f),
                WeaponType.HeavyRailBlaster,
                "Assets/Models/RailBlaster.fbx",
                pedestalModel,
                metalMat,
                neonMat,
                beamMat,
                lockedHoloMat,
                ringSprite,
                chargeClip,
                completeClip,
                gameLoop);

            BuildPedestalSlot(
                standContent.transform,
                "Pedestal_PlasmaShotgun",
                new Vector3(-1.497f, 0f, 0.613f),
                Quaternion.Euler(0f, -54f, 0f),
                WeaponType.PlasmaShotgun,
                "Assets/Models/RapidBlaster.fbx",
                pedestalModel,
                metalMat,
                neonMat,
                beamMat,
                lockedHoloMat,
                ringSprite,
                chargeClip,
                completeClip,
                gameLoop);

            BuildPedestalSlot(
                standContent.transform,
                "Pedestal_StasisBeam",
                new Vector3(-1.715f, 0f, 1.007f),
                Quaternion.Euler(0f, -68f, 0f),
                WeaponType.StasisBeam,
                "Assets/Models/RailBlaster.fbx",
                pedestalModel,
                metalMat,
                neonMat,
                beamMat,
                lockedHoloMat,
                ringSprite,
                chargeClip,
                completeClip,
                gameLoop);

            BuildUpgradeSynthesisTerminal(standContent.transform, pedestalModel, metalMat, neonMat, completeClip, gameLoop);

            // Hidden by default until GameState.ShopPhase
            standContent.SetActive(false);

            string prefabDir = Path.GetDirectoryName(PrefabPath);
            if (!string.IsNullOrEmpty(prefabDir) && !Directory.Exists(prefabDir))
            {
                Directory.CreateDirectory(prefabDir);
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(standRoot, PrefabPath, InteractionMode.AutomatedAction);
            return true;
        }

        private static void BuildPedestalSlot(
            Transform parent,
            string slotName,
            Vector3 localPos,
            Quaternion localRot,
            WeaponType weaponType,
            string weaponModelPath,
            GameObject pedestalPrefab,
            Material metalMat,
            Material neonMat,
            Material weaponHoloMat,
            Material lockedHoloMat,
            Sprite ringSprite,
            AudioClip chargeClip,
            AudioClip completeClip,
            GameLoopController gameLoop)
        {
            var slotRoot = new GameObject(slotName);
            slotRoot.transform.SetParent(parent, false);
            slotRoot.transform.localPosition = localPos;
            slotRoot.transform.localRotation = localRot;

            // Upright pedestal mesh (base at Y=0, original full height top ring at Y=0.90m)
            GameObject pedMesh = (GameObject)PrefabUtility.InstantiatePrefab(pedestalPrefab, slotRoot.transform);
            pedMesh.name = "PedestalMesh";
            pedMesh.transform.localPosition = Vector3.zero;
            pedMesh.transform.localRotation = Quaternion.identity;
            pedMesh.transform.localScale = Vector3.one;
            foreach (Renderer r in pedMesh.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = new[] { metalMat, neonMat };
            }

            WeaponStatCardUI statCard = BuildStatCard(slotRoot.transform, weaponType, gameLoop);

            // Levitating weapon oriented cleanly along showcase X axis (+90 deg Y) at Y = 1.22m
            GameObject weaponAsset = AssetDatabase.LoadAssetAtPath<GameObject>(weaponModelPath);
            GameObject weaponGo = weaponAsset != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(weaponAsset, slotRoot.transform)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            weaponGo.name = $"HoloWeapon_{weaponType}";
            weaponGo.transform.localPosition = new Vector3(0f, 1.22f, 0f);
            weaponGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            weaponGo.transform.localScale = Vector3.one * 0.85f;

            if (weaponHoloMat != null)
            {
                WeaponDefinition def = WeaponCatalog.Get(weaponType);
                var holoMatInstance = new Material(weaponHoloMat);
                holoMatInstance.color = Color.Lerp(Color.white, def.BeamColor, 0.55f);
                foreach (Renderer r in weaponGo.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = holoMatInstance;
                }
            }

            if (weaponGo.GetComponent<Collider>() == null)
            {
                var box = weaponGo.AddComponent<BoxCollider>();
                box.size = new Vector3(0.16f, 0.18f, 0.30f);
            }

            var rb = weaponGo.GetComponent<Rigidbody>();
            if (rb == null) rb = weaponGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var grab = weaponGo.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab == null) grab = weaponGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.throwOnDetach = false;

            // Circular progress ring at pedestal top
            var ringCanvasGo = new GameObject("ProgressRingCanvas");
            ringCanvasGo.transform.SetParent(slotRoot.transform, false);
            ringCanvasGo.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            ringCanvasGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ringCanvasGo.transform.localScale = Vector3.one * 0.001f;
            var ringCanvas = ringCanvasGo.AddComponent<Canvas>();
            ringCanvas.renderMode = RenderMode.WorldSpace;
            ringCanvasGo.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 360f);

            var ringImgGo = new GameObject("ProgressRing");
            ringImgGo.transform.SetParent(ringCanvasGo.transform, false);
            var ringRt = ringImgGo.AddComponent<RectTransform>();
            ringRt.anchorMin = Vector2.zero;
            ringRt.anchorMax = Vector2.one;
            ringRt.offsetMin = Vector2.zero;
            ringRt.offsetMax = Vector2.zero;
            var ringImg = ringImgGo.AddComponent<Image>();
            ringImg.sprite = ringSprite;
            ringImg.color = new Color(0.1f, 0.95f, 1f, 0.95f);
            ringImg.type = Image.Type.Filled;
            ringImg.fillMethod = Image.FillMethod.Radial360;
            ringImg.fillAmount = 0f;

            var beamLine = weaponGo.AddComponent<LineRenderer>();
            beamLine.positionCount = 2;
            beamLine.startWidth = 0.014f;
            beamLine.endWidth = 0.008f;
            beamLine.useWorldSpace = true;
            beamLine.enabled = false;
            if (weaponHoloMat != null) beamLine.sharedMaterial = weaponHoloMat;

            var psGo = new GameObject("MaterializeParticles");
            psGo.transform.SetParent(weaponGo.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = 0.45f;
            main.startSpeed = 1.4f;
            main.startSize = 0.03f;
            main.startColor = new Color(0.15f, 0.95f, 1f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 24) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var audio = weaponGo.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;

            var pedSlot = weaponGo.AddComponent<WeaponPedestalSlot>();
            pedSlot.Initialize(weaponType, gameLoop, statCard);
            var pso = new SerializedObject(pedSlot);
            pso.FindProperty("weaponType").enumValueIndex = (int)weaponType;
            if (gameLoop != null) pso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            pso.FindProperty("statCardUI").objectReferenceValue = statCard;
            if (lockedHoloMat != null) pso.FindProperty("lockedHoloMaterial").objectReferenceValue = lockedHoloMat;
            pso.FindProperty("progressRingImage").objectReferenceValue = ringImg;
            pso.FindProperty("energyBeamLine").objectReferenceValue = beamLine;
            pso.FindProperty("materializeParticles").objectReferenceValue = ps;
            pso.FindProperty("pedestalAudioSource").objectReferenceValue = audio;
            if (chargeClip != null) pso.FindProperty("chargeTickClip").objectReferenceValue = chargeClip;
            if (completeClip != null) pso.FindProperty("materializeCompleteClip").objectReferenceValue = completeClip;
            pso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildUpgradeSynthesisTerminal(
            Transform standRoot,
            GameObject pedestalPrefab,
            Material metalMat,
            Material neonMat,
            AudioClip synthClip,
            GameLoopController gameLoop)
        {
            // Left Wing (+X = player's LEFT): 5 matching Upgrade Pedestals mirrored symmetrically + Reactor Stand
            var termGo = new GameObject("UpgradeSynthesisTerminal");
            termGo.transform.SetParent(standRoot, false);
            termGo.transform.localPosition = Vector3.zero;
            termGo.transform.localRotation = Quaternion.identity;

            // Compact Reactor Stand nestled cleanly inside the left upgrade arc
            var reactorStand = new GameObject("UpgradeReactorStand");
            reactorStand.transform.SetParent(termGo.transform, false);
            reactorStand.transform.localPosition = new Vector3(0.935f, 0f, 0.797f);
            reactorStand.transform.localRotation = Quaternion.Euler(0f, 46f, 0f);

            var pillarGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillarGo.name = "TerminalPillar";
            pillarGo.transform.SetParent(reactorStand.transform, false);
            pillarGo.transform.localPosition = new Vector3(0f, 0.43f, 0f);
            pillarGo.transform.localScale = new Vector3(0.12f, 0.43f, 0.12f);
            pillarGo.GetComponent<Renderer>().sharedMaterial = metalMat;

            var bowlGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bowlGo.name = "UpgradeReactorBowl";
            bowlGo.transform.SetParent(reactorStand.transform, false);
            bowlGo.transform.localPosition = new Vector3(0f, 0.88f, 0f);
            bowlGo.transform.localScale = new Vector3(0.24f, 0.04f, 0.24f);
            bowlGo.GetComponent<Renderer>().sharedMaterial = metalMat;

            var rimGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rimGo.name = "ReactorCoreGlow";
            rimGo.transform.SetParent(bowlGo.transform, false);
            rimGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            rimGo.transform.localScale = new Vector3(0.75f, 0.25f, 0.75f);
            rimGo.GetComponent<Renderer>().sharedMaterial = neonMat;
            Object.DestroyImmediate(rimGo.GetComponent<Collider>());

            var trigCol = bowlGo.AddComponent<SphereCollider>();
            trigCol.isTrigger = true;
            trigCol.radius = 0.95f;

            var ps = bowlGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.4f;
            main.startLifetime = 0.45f;
            main.startSpeed = 1.2f;
            main.startSize = 0.03f;
            main.startColor = new Color(0.2f, 1f, 0.85f, 1f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var audio = bowlGo.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;

            var reactor = bowlGo.AddComponent<UpgradeReactorBowl>();
            var rso = new SerializedObject(reactor);
            rso.FindProperty("synthesisParticles").objectReferenceValue = ps;
            rso.FindProperty("reactorAudioSource").objectReferenceValue = audio;
            if (synthClip != null) rso.FindProperty("synthesisSuccessClip").objectReferenceValue = synthClip;
            rso.ApplyModifiedPropertiesWithoutUndo();

            var bowlLblGo = new GameObject("ReactorLabelCanvas");
            bowlLblGo.transform.SetParent(reactorStand.transform, false);
            bowlLblGo.transform.localPosition = new Vector3(0f, 1.02f, 0f);
            bowlLblGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            bowlLblGo.transform.localScale = Vector3.one * 0.0009f;
            var bc = bowlLblGo.AddComponent<Canvas>();
            bc.renderMode = RenderMode.WorldSpace;
            bowlLblGo.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 40f);
            TMP_Text bowlTxt = CreateLabel(bowlLblGo.transform, "DropPrompt", Vector2.zero, new Vector2(220f, 40f), 20f, TextAlignmentOptions.Center, new Color(0.3f, 0.95f, 1f));
            bowlTxt.text = "DROP CRYSTAL";

            // 5 Matching Upgrade Pedestals arranged symmetrically along the Left Wing
            GameObject crystalMeshAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/UpgradeCrystal.fbx");
            Color cDamage = new Color(1f, 0.22f, 0.22f, 1f);
            Color cCooldown = new Color(1f, 0.78f, 0.15f, 1f);
            Color cScan = new Color(0.15f, 0.88f, 1f, 1f);
            Color cHealth = new Color(0.25f, 1f, 0.45f, 1f);
            Color cHeat = new Color(0.35f, 0.65f, 1f, 1f);

            Material matDamage = EnsureUrpMaterial("Assets/Materials/CrystalMat_Damage.mat", cDamage, 0.15f, 0.85f, true, cDamage * 2.0f);
            Material matCooldown = EnsureUrpMaterial("Assets/Materials/CrystalMat_Cooldown.mat", cCooldown, 0.15f, 0.85f, true, cCooldown * 2.0f);
            Material matScan = EnsureUrpMaterial("Assets/Materials/CrystalMat_ScanRadius.mat", cScan, 0.15f, 0.85f, true, cScan * 2.0f);
            Material matHealth = EnsureUrpMaterial("Assets/Materials/CrystalMat_MaxHealth.mat", cHealth, 0.15f, 0.85f, true, cHealth * 2.0f);
            Material matHeat = EnsureUrpMaterial("Assets/Materials/CrystalMat_HeatCapacity.mat", cHeat, 0.15f, 0.85f, true, cHeat * 2.0f);

            BuildUpgradePedestal(termGo.transform, "Pedestal_Upgrade_Damage", new Vector3(0.752f, 0f, 0.010f), Quaternion.Euler(0f, 24f, 0f), UpgradeType.Damage, cDamage, pedestalPrefab, metalMat, crystalMeshAsset, matDamage, bowlGo.transform, reactor, gameLoop);
            BuildUpgradePedestal(termGo.transform, "Pedestal_Upgrade_Cooldown", new Vector3(1.061f, 0f, 0.185f), Quaternion.Euler(0f, 35f, 0f), UpgradeType.Cooldown, cCooldown, pedestalPrefab, metalMat, crystalMeshAsset, matCooldown, bowlGo.transform, reactor, gameLoop);
            BuildUpgradePedestal(termGo.transform, "Pedestal_Upgrade_ScanRadius", new Vector3(1.331f, 0f, 0.415f), Quaternion.Euler(0f, 46f, 0f), UpgradeType.ScanRadius, cScan, pedestalPrefab, metalMat, crystalMeshAsset, matScan, bowlGo.transform, reactor, gameLoop);
            BuildUpgradePedestal(termGo.transform, "Pedestal_Upgrade_MaxHealth", new Vector3(1.552f, 0f, 0.692f), Quaternion.Euler(0f, 57f, 0f), UpgradeType.MaxHealth, cHealth, pedestalPrefab, metalMat, crystalMeshAsset, matHealth, bowlGo.transform, reactor, gameLoop);
            BuildUpgradePedestal(termGo.transform, "Pedestal_Upgrade_HeatCapacity", new Vector3(1.715f, 0f, 1.007f), Quaternion.Euler(0f, 68f, 0f), UpgradeType.HeatCapacity, cHeat, pedestalPrefab, metalMat, crystalMeshAsset, matHeat, bowlGo.transform, reactor, gameLoop);
        }

        private static void BuildUpgradePedestal(
            Transform parent,
            string slotName,
            Vector3 localPos,
            Quaternion localRot,
            UpgradeType type,
            Color activeColor,
            GameObject pedestalPrefab,
            Material metalMat,
            GameObject crystalPrefab,
            Material crystalMat,
            Transform reactorTransform,
            UpgradeReactorBowl reactorBowl,
            GameLoopController gameLoop)
        {
            var slotRoot = new GameObject(slotName);
            slotRoot.transform.SetParent(parent, false);
            slotRoot.transform.localPosition = localPos;
            slotRoot.transform.localRotation = localRot;

            // Matching full-height pedestal mesh (top ring at Y=0.90m) with color-matched neon ring
            GameObject pedMesh = (GameObject)PrefabUtility.InstantiatePrefab(pedestalPrefab, slotRoot.transform);
            pedMesh.name = "PedestalMesh";
            pedMesh.transform.localPosition = Vector3.zero;
            pedMesh.transform.localRotation = Quaternion.identity;
            pedMesh.transform.localScale = Vector3.one;
            foreach (Renderer r in pedMesh.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = new[] { metalMat, crystalMat };
            }

            // Levitating grabbable crystal at Y=1.22m (matching weapon height)
            var crystalAnchor = new GameObject("CrystalAnchor");
            crystalAnchor.transform.SetParent(slotRoot.transform, false);
            crystalAnchor.transform.localPosition = new Vector3(0f, 1.22f, 0f);

            GameObject go = crystalPrefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(crystalPrefab, crystalAnchor.transform)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = $"Crystal_{type}";
            go.transform.localPosition = Vector3.zero;
            go.transform.localScale = crystalPrefab != null ? Vector3.one * 0.85f : Vector3.one * 0.08f;

            Renderer rend = go.GetComponentInChildren<Renderer>();
            if (rend != null && crystalMat != null)
            {
                rend.sharedMaterial = crystalMat;
            }

            Collider col = go.GetComponent<Collider>();
            if (col == null)
            {
                var sc = go.AddComponent<SphereCollider>();
                sc.radius = 0.14f;
                col = sc;
            }

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;

            var grab = go.GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            if (grab == null) grab = go.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.throwOnDetach = false;

            // Holographic Upgrade Card with clickable BUY button at Y=1.56m (mirroring weapon StatCardCanvas)
            var cardGo = new GameObject("UpgradeCardCanvas");
            cardGo.transform.SetParent(slotRoot.transform, false);
            cardGo.transform.localPosition = new Vector3(0f, 1.56f, 0f);
            cardGo.transform.localScale = Vector3.one * 0.001f;
            var c = cardGo.AddComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            cardGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            cardGo.GetComponent<RectTransform>().sizeDelta = new Vector2(240f, 150f);

            var bgGo = new GameObject("Backdrop");
            bgGo.transform.SetParent(cardGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            bgGo.AddComponent<Image>().color = new Color(0.03f, 0.08f, 0.14f, 0.82f);

            TMP_Text lbl = CreateLabel(cardGo.transform, "Title", new Vector2(0f, 44f), new Vector2(220f, 34f), 22f, TextAlignmentOptions.Center, Color.white);
            TMP_Text lvlTmp = CreateLabel(cardGo.transform, "LevelLabel", new Vector2(0f, 14f), new Vector2(200f, 26f), 17f, TextAlignmentOptions.Center, new Color(0.75f, 0.9f, 1f));
            Button buyBtn = CreateMenuButton(cardGo.transform, "BuyButton", "BUY", new Vector2(0f, -34f), new Vector2(180f, 44f), new Color(0.08f, 0.55f, 0.85f, 0.95f));

            var mod = go.AddComponent<UpgradeCrystalModule>();
            var mso = new SerializedObject(mod);
            mso.FindProperty("upgradeType").enumValueIndex = (int)type;
            if (gameLoop != null) mso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            if (rend != null) mso.FindProperty("crystalRenderer").objectReferenceValue = rend;
            mso.FindProperty("crystalCollider").objectReferenceValue = col;
            mso.FindProperty("labelText").objectReferenceValue = lbl;
            mso.FindProperty("levelText").objectReferenceValue = lvlTmp;
            mso.FindProperty("buyButton").objectReferenceValue = buyBtn;
            mso.FindProperty("buyButtonLabel").objectReferenceValue = buyBtn.GetComponentInChildren<TMP_Text>();
            mso.FindProperty("labelBillboardRoot").objectReferenceValue = cardGo.transform;
            mso.FindProperty("reactorTarget").objectReferenceValue = reactorTransform;
            mso.FindProperty("reactorBowl").objectReferenceValue = reactorBowl;
            mso.FindProperty("activeColor").colorValue = activeColor;
            mso.ApplyModifiedPropertiesWithoutUndo();
            mod.RefreshVisuals();
        }

        private static WeaponStatCardUI BuildStatCard(Transform parent, WeaponType weaponType, GameLoopController gameLoop)
        {
            var cardGo = new GameObject("StatCardCanvas");
            cardGo.transform.SetParent(parent, false);
            cardGo.transform.localPosition = new Vector3(0f, 1.56f, 0f);
            cardGo.transform.localScale = Vector3.one * 0.001f;

            var canvas = cardGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            cardGo.AddComponent<TrackedDeviceGraphicRaycaster>();
            cardGo.GetComponent<RectTransform>().sizeDelta = new Vector2(380f, 265f);

            var cg = cardGo.AddComponent<CanvasGroup>();
            cg.alpha = 0.78f;

            var bgGo = new GameObject("Backdrop");
            bgGo.transform.SetParent(cardGo.transform, false);
            var bgRt = bgGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.AddComponent<Image>();
            bgImg.color = new Color(0.03f, 0.08f, 0.14f, 0.82f);

            TMP_Text nameTmp = CreateLabel(cardGo.transform, "WeaponName", new Vector2(-60f, 96f), new Vector2(230f, 34f), 24f, TextAlignmentOptions.Left, Color.cyan);
            TMP_Text lvlTmp = CreateLabel(cardGo.transform, "LevelLabel", new Vector2(125f, 96f), new Vector2(90f, 30f), 20f, TextAlignmentOptions.Right, Color.white);

            Image dmgFill = CreateStatBar(cardGo.transform, "Damage", new Vector2(0f, 52f), new Color(1f, 0.38f, 0.25f), out _);
            Image rateFill = CreateStatBar(cardGo.transform, "Fire Rate", new Vector2(0f, 16f), new Color(0.25f, 0.92f, 1f), out _);
            Image coolFill = CreateStatBar(cardGo.transform, "Cooling", new Vector2(0f, -20f), new Color(0.35f, 1f, 0.6f), out TMP_Text coolLbl);

            TMP_Text statusTmp = CreateLabel(cardGo.transform, "StatusText", new Vector2(0f, -58f), new Vector2(340f, 28f), 19f, TextAlignmentOptions.Center, Color.green);
            Button actionBtn = CreateMenuButton(cardGo.transform, "ActionButton", "BUY", new Vector2(0f, -102f), new Vector2(260f, 40f), new Color(0.08f, 0.55f, 0.85f, 0.95f));

            var cardUi = cardGo.AddComponent<WeaponStatCardUI>();
            var cso = new SerializedObject(cardUi);
            cso.FindProperty("weaponType").enumValueIndex = (int)weaponType;
            if (gameLoop != null) cso.FindProperty("gameLoopController").objectReferenceValue = gameLoop;
            cso.FindProperty("canvasGroup").objectReferenceValue = cg;
            cso.FindProperty("backgroundImage").objectReferenceValue = bgImg;
            cso.FindProperty("weaponNameText").objectReferenceValue = nameTmp;
            cso.FindProperty("levelText").objectReferenceValue = lvlTmp;
            cso.FindProperty("statusText").objectReferenceValue = statusTmp;
            cso.FindProperty("damageFillBar").objectReferenceValue = dmgFill;
            cso.FindProperty("fireRateFillBar").objectReferenceValue = rateFill;
            cso.FindProperty("coolingEffectFillBar").objectReferenceValue = coolFill;
            cso.FindProperty("coolingEffectLabel").objectReferenceValue = coolLbl;
            cso.FindProperty("actionButton").objectReferenceValue = actionBtn;
            cso.FindProperty("actionButtonLabel").objectReferenceValue = actionBtn.GetComponentInChildren<TMP_Text>();
            cso.FindProperty("idleAlpha").floatValue = 0.78f;
            cso.ApplyModifiedPropertiesWithoutUndo();

            cardUi.RefreshCard();
            return cardUi;
        }

        private static void BoostEnemyDifficulty()
        {
            string[] paths =
            {
                "Assets/Prefabs/PhantomAnomalyPrefab.prefab",
                "Assets/Prefabs/WraithAnomalyPrefab.prefab",
                "Assets/Prefabs/BansheeAnomalyPrefab.prefab"
            };
            float[] damages = { 18f, 15f, 25f };
            float[] intervals = { 4.5f, 4.0f, 5.0f };
            float[] firstDelays = { 4.0f, 3.5f, 4.5f };

            for (int i = 0; i < paths.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (prefab == null) continue;
                var pa = prefab.GetComponent<PhantomAnomaly>();
                if (pa == null) continue;

                var pso = new SerializedObject(pa);
                SerializedProperty dmgProp = pso.FindProperty("attackDamage");
                if (dmgProp != null) dmgProp.floatValue = damages[i];
                SerializedProperty intProp = pso.FindProperty("attackIntervalSeconds");
                if (intProp != null) intProp.floatValue = intervals[i];
                SerializedProperty delayProp = pso.FindProperty("firstAttackDelaySeconds");
                if (delayProp != null) delayProp.floatValue = firstDelays[i];
                pso.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SavePrefabAsset(prefab);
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
            TMP_Text lbl = CreateLabel(btnGo.transform, "Label", Vector2.zero, size - new Vector2(16f, 8f), 22f, TextAlignmentOptions.Center, Color.white);
            lbl.text = labelText;
            return btn;
        }

        private static TMP_Text CreateLabel(Transform parent, string name, Vector2 pos, Vector2 size, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            return tmp;
        }

        private static Image CreateStatBar(Transform parent, string labelText, Vector2 pos, Color fillColor, out TMP_Text label)
        {
            label = CreateLabel(parent, $"{labelText}_Label", new Vector2(-105f, pos.y), new Vector2(140f, 24f), 15f, TextAlignmentOptions.Left, new Color(0.82f, 0.9f, 0.98f));
            label.text = labelText;

            var trackGo = new GameObject($"{labelText}_Track");
            trackGo.transform.SetParent(parent, false);
            var trackRt = trackGo.AddComponent<RectTransform>();
            trackRt.anchoredPosition = new Vector2(68f, pos.y);
            trackRt.sizeDelta = new Vector2(190f, 14f);
            trackGo.AddComponent<Image>().color = new Color(0.12f, 0.16f, 0.22f, 0.9f);

            var fillGo = new GameObject($"{labelText}_Fill");
            fillGo.transform.SetParent(trackGo.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.6f;

            return fillImg;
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

        private static Material EnsureTransparentHoloMaterial(string path, Color baseColor)
        {
            Material mat = EnsureUrpMaterial(path, baseColor, 0.1f, 0.9f, true, new Color(0.1f, 0.75f, 1f) * 1.4f);
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Sprite EnsureRingSprite(string path)
        {
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                float ny = (y - half) / half;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - half) / half;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    bool inRing = r >= 0.72f && r <= 0.95f;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(inRing ? 255 : 0));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
    }
}
