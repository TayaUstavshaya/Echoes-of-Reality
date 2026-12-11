using System.IO;
using EchoesOfReality.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;


namespace EchoesOfReality.EditorTools
{
    /// <summary>
    /// Configures real-world MR surface physics (<c>ARRoomPlanePrefab</c> on <see cref="ARPlaneManager"/>)
    /// and adds the throwable <see cref="ImpulseGrenade"/> to <c>WeaponRackRoot</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class EchoesSetupV11
    {
        private const string MarkerPath = "Library/EchoesSetupV11.done";
        private const string ScenePath = "Assets/Scenes/SampleScene.unity";
        private const string PlanePrefabPath = "Assets/Prefabs/ARRoomPlanePrefab.prefab";
        private const string GridMatPath = "Assets/Materials/RoomSurfaceGridMat.mat";
        private const string PhysicMatPath = "Assets/Materials/RoomSurfaceBouncy.physicMaterial";

        static EchoesSetupV11()
        {
            EditorApplication.delayCall += RunOnce;
        }

        [MenuItem("Echoes of Reality/Apply MR Room Surfaces & Impulse Grenade")]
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
                Debug.LogError($"[EchoesSetupV11] Failed: {ex}");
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

            ConfigureARRoomPlanes();
            BuildImpulseGrenadeOnRack();
            BuildExtraWeaponRackSlots();

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[EchoesSetupV11] MR Room Surfaces (Floor/Table/Wall colliders + pulse) and ImpulseGrenade configured.");
            return true;
        }

        private static void ConfigureARRoomPlanes()
        {
            Material gridMat = EnsureTransparentGridMaterial();
            PhysicsMaterial bouncyMat = EnsureBouncyPhysicMaterial();

            string prefabDir = Path.GetDirectoryName(PlanePrefabPath);
            if (!string.IsNullOrEmpty(prefabDir) && !Directory.Exists(prefabDir))
            {
                Directory.CreateDirectory(prefabDir);
            }

            var tempPlane = new GameObject("ARRoomPlanePrefab");
            int roomLayer = LayerMask.NameToLayer("RoomSurface");
            if (roomLayer >= 0) tempPlane.layer = roomLayer;

            tempPlane.AddComponent<ARPlane>();
            tempPlane.AddComponent<ARPlaneMeshVisualizer>();
            tempPlane.AddComponent<MeshFilter>();
            var mr = tempPlane.AddComponent<MeshRenderer>();
            mr.sharedMaterial = gridMat;
            mr.enabled = false;

            var mc = tempPlane.AddComponent<MeshCollider>();
            mc.sharedMaterial = bouncyMat;

            tempPlane.AddComponent<RoomSurfacePulseEffect>();

            GameObject planePrefab = PrefabUtility.SaveAsPrefabAsset(tempPlane, PlanePrefabPath);
            Object.DestroyImmediate(tempPlane);

            ARPlaneManager planeManager = Object.FindObjectOfType<ARPlaneManager>();
            if (planeManager != null)
            {
                var pso = new SerializedObject(planeManager);
                pso.FindProperty("m_PlanePrefab").objectReferenceValue = planePrefab;
                SerializedProperty modeProp = pso.FindProperty("m_DetectionMode");
                if (modeProp != null)
                {
                    modeProp.intValue = (int)(PlaneDetectionMode.Horizontal | PlaneDetectionMode.Vertical);
                }
                pso.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildImpulseGrenadeOnRack()
        {
            GameObject rackRoot = GameObject.Find("WeaponRackRoot");
            if (rackRoot == null) return;

            Transform oldSlot = rackRoot.transform.Find("GrenadeSlot");
            if (oldSlot != null) Object.DestroyImmediate(oldSlot.gameObject);

            GameObject oldGrenade = GameObject.Find("ImpulseGrenade");
            if (oldGrenade != null) Object.DestroyImmediate(oldGrenade);

            var slotGo = new GameObject("GrenadeSlot");
            slotGo.transform.SetParent(rackRoot.transform, false);
            slotGo.transform.localPosition = new Vector3(0.48f, 0.11f, 0f);

            var grenadeGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            grenadeGo.name = "ImpulseGrenade";
            grenadeGo.transform.SetParent(slotGo.transform, false);
            grenadeGo.transform.localScale = Vector3.one * 0.085f;

            Material blasterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BlasterMat.mat");
            Material neonMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/PedestalNeonMat.mat");
            if (blasterMat != null)
            {
                grenadeGo.GetComponent<Renderer>().sharedMaterial = blasterMat;
            }

            var coreRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coreRing.name = "CoreRing";
            coreRing.transform.SetParent(grenadeGo.transform, false);
            coreRing.transform.localScale = new Vector3(1.12f, 0.16f, 1.12f);
            if (neonMat != null) coreRing.GetComponent<Renderer>().sharedMaterial = neonMat;
            Object.DestroyImmediate(coreRing.GetComponent<Collider>());

            var col = grenadeGo.GetComponent<SphereCollider>();
            col.material = EnsureBouncyPhysicMaterial();

            var rb = grenadeGo.GetComponent<Rigidbody>();
            if (rb == null) rb = grenadeGo.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var gripGo = new GameObject("GripAttachPoint");
            gripGo.transform.SetParent(grenadeGo.transform, false);
            gripGo.transform.localPosition = new Vector3(0f, -0.015f, 0f);

            var grab = grenadeGo.AddComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
            grab.useDynamicAttach = false;
            grab.attachTransform = gripGo.transform;
            grab.throwOnDetach = false;
            grab.movementType = UnityEngine.XR.Interaction.Toolkit.Interactables.XRBaseInteractable.MovementType.Instantaneous;

            var psGo = new GameObject("BlastParticles");
            psGo.transform.SetParent(grenadeGo.transform, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.55f;
            main.startSpeed = 2.6f;
            main.startSize = 0.08f;
            main.startColor = new Color(0.15f, 0.95f, 1f, 1f);
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 36) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.12f;

            var audio = grenadeGo.AddComponent<AudioSource>();
            audio.spatialBlend = 1.0f;
            audio.playOnAwake = false;

            AudioClip bounceClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/AnomalyHit.wav");
            AudioClip explosionClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/WaveClear.wav");

            var grenade = grenadeGo.AddComponent<ImpulseGrenade>();
            var gso = new SerializedObject(grenade);
            var gameLoopCtrl = Object.FindObjectOfType<EchoesOfReality.Core.GameLoopController>();
            if (gameLoopCtrl != null) gso.FindProperty("gameLoopController").objectReferenceValue = gameLoopCtrl;
            var anchorCtrl = Object.FindObjectOfType<EchoesOfReality.Core.MRSessionAnchorController>();
            if (anchorCtrl != null) gso.FindProperty("anchorController").objectReferenceValue = anchorCtrl;
            gso.FindProperty("blastRadius").floatValue = 1.8f;
            gso.FindProperty("playerSelfDamage").floatValue = 25f;
            gso.FindProperty("respawnSeconds").floatValue = 1.5f;
            gso.FindProperty("rackSlotTransform").objectReferenceValue = slotGo.transform;
            gso.FindProperty("grenadeCollider").objectReferenceValue = col;
            gso.FindProperty("blastParticles").objectReferenceValue = ps;
            gso.FindProperty("spatialAudioSource").objectReferenceValue = audio;
            if (bounceClip != null) gso.FindProperty("bounceClip").objectReferenceValue = bounceClip;
            if (explosionClip != null) gso.FindProperty("explosionClip").objectReferenceValue = explosionClip;
            gso.FindProperty("anomalyLayerMask").intValue = 1 << LayerMask.NameToLayer("Anomaly");
            gso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildExtraWeaponRackSlots()
        {
            GameObject rackRoot = GameObject.Find("WeaponRackRoot");
            if (rackRoot == null) return;

            var rackCtrl = rackRoot.GetComponent<WeaponRackController>();
            if (rackCtrl == null) return;

            // Widen ShelfBase so all 5 weapons + scanner + grenade fit cleanly side by side
            Transform shelfBase = rackRoot.transform.Find("ShelfBase");
            if (shelfBase == null)
            {
                shelfBase = rackRoot.transform.Find("RackTable");
            }
            if (shelfBase != null)
            {
                Vector3 s = shelfBase.localScale;
                shelfBase.localScale = new Vector3(1.18f, s.y, 0.26f);
            }

            Transform moveHandle = rackRoot.transform.Find("RackMoveHandle");
            if (moveHandle != null)
            {
                Vector3 hs = moveHandle.localScale;
                moveHandle.localScale = new Vector3(0.76f, hs.y, hs.z);
            }

            RepositionRackChild(rackRoot.transform, "PistolSlot", -0.46f);
            RepositionRackChild(rackRoot.transform, "RepeaterSlot", -0.30f);
            RepositionRackChild(rackRoot.transform, "RailSlot", -0.14f);
            RepositionRackChild(rackRoot.transform, "ScannerSlot", 0.34f);

            var rso = new SerializedObject(rackCtrl);
            var template = rso.FindProperty("rapidRepeater").objectReferenceValue as BlasterController
                           ?? rso.FindProperty("pulsePistol").objectReferenceValue as BlasterController;
            if (template == null) return;

            BlasterController shotgunBc = EnsureRackWeapon(
                rackRoot.transform,
                "ShotgunSlot",
                "PlasmaShotgunBlaster",
                0.02f,
                EchoesOfReality.Core.WeaponType.PlasmaShotgun,
                "Assets/Models/RapidBlaster.fbx",
                template);

            BlasterController stasisBc = EnsureRackWeapon(
                rackRoot.transform,
                "StasisSlot",
                "StasisBeamBlaster",
                0.18f,
                EchoesOfReality.Core.WeaponType.StasisBeam,
                "Assets/Models/RailBlaster.fbx",
                template);

            rso.FindProperty("shotgunSlot").objectReferenceValue = rackRoot.transform.Find("ShotgunSlot");
            rso.FindProperty("plasmaShotgun").objectReferenceValue = shotgunBc;
            rso.FindProperty("stasisSlot").objectReferenceValue = rackRoot.transform.Find("StasisSlot");
            rso.FindProperty("stasisBeam").objectReferenceValue = stasisBc;
            rso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void RepositionRackChild(Transform rack, string childName, float x)
        {
            Transform child = rack.Find(childName);
            if (child != null)
            {
                child.localPosition = new Vector3(x, 0.11f, 0f);
            }
        }

        private static BlasterController EnsureRackWeapon(
            Transform rack,
            string slotName,
            string weaponName,
            float xPos,
            EchoesOfReality.Core.WeaponType type,
            string modelPath,
            BlasterController template)
        {
            Transform oldSlot = rack.Find(slotName);
            if (oldSlot != null) Object.DestroyImmediate(oldSlot.gameObject);

            GameObject oldWpn = GameObject.Find(weaponName);
            if (oldWpn != null) Object.DestroyImmediate(oldWpn);

            var slotGo = new GameObject(slotName);
            slotGo.transform.SetParent(rack, false);
            slotGo.transform.localPosition = new Vector3(xPos, 0.11f, 0f);

            GameObject clone = Object.Instantiate(template.gameObject, slotGo.transform);
            clone.name = weaponName;
            clone.transform.localPosition = Vector3.zero;
            clone.transform.localRotation = Quaternion.identity;

            // Replace visual mesh if target model exists
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset != null)
            {
                Transform oldModel = clone.transform.Find("Model");
                if (oldModel != null) Object.DestroyImmediate(oldModel.gameObject);
                GameObject newModel = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, clone.transform);
                newModel.name = "Model";
                newModel.transform.localPosition = Vector3.zero;
                newModel.transform.localRotation = Quaternion.identity;
                Material blasterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/BlasterMat.mat");
                if (blasterMat != null)
                {
                    foreach (Renderer r in newModel.GetComponentsInChildren<Renderer>(true))
                    {
                        r.sharedMaterial = blasterMat;
                    }
                }
            }

            var bc = clone.GetComponent<BlasterController>();
            var bso = new SerializedObject(bc);
            bso.FindProperty("weaponType").enumValueIndex = (int)type;
            bso.FindProperty("rackSlotTransform").objectReferenceValue = slotGo.transform;
            bso.ApplyModifiedPropertiesWithoutUndo();

            clone.SetActive(false);
            return bc;
        }

        private static Material EnsureTransparentGridMaterial()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(GridMatPath);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                mat = new Material(shader);
                string dir = Path.GetDirectoryName(GridMatPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                AssetDatabase.CreateAsset(mat, GridMatPath);
            }

            mat.SetColor("_BaseColor", new Color(0.1f, 0.9f, 1f, 0.4f));
            mat.SetFloat("_Surface", 1f);
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.1f, 0.9f, 1f) * 1.6f);
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static PhysicsMaterial EnsureBouncyPhysicMaterial()
        {
            PhysicsMaterial pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(PhysicMatPath);
            if (pm == null)
            {
                pm = new PhysicsMaterial("RoomSurfaceBouncy");
                string dir = Path.GetDirectoryName(PhysicMatPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                AssetDatabase.CreateAsset(pm, PhysicMatPath);
            }

            pm.bounciness = 0.58f;
            pm.dynamicFriction = 0.35f;
            pm.staticFriction = 0.35f;
            pm.bounceCombine = PhysicsMaterialCombine.Maximum;
            EditorUtility.SetDirty(pm);
            return pm;
        }
    }
}
