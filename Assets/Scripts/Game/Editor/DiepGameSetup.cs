using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using Photon.Pun;
using TMPro;
using System.IO;
using System.Collections.Generic;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DiepMultiplayer.Editor
{
    public class DiepGameSetup : EditorWindow
    {
        [MenuItem("Tron Game/1. Setup Tron Game Scene & Prefabs", false, 1)]
        [MenuItem("Diep.io Game/1. Setup Game Scene & Prefabs", false, 1)]
        public static void SetupAllMenu()
        {
            SetupAll(true);
        }

        public static void SetupAll(bool showDialog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            string previousScenePath = SceneManager.GetActiveScene().path;

            EnsureDirectories();
            Material groundMat = CreateOrGetMaterial("Assets/Materials/ArenaGround.mat", new Color(0.03f, 0.04f, 0.08f));
            Material wallMat = CreateOrGetMaterial("Assets/Materials/ArenaWall.mat", new Color(0.05f, 0.45f, 0.75f), true);
            Material playerMat = CreateOrGetMaterial("Assets/Materials/TankPlayer.mat", new Color(0.0f, 0.95f, 1.0f), true);
            Material botMat = CreateOrGetMaterial("Assets/Materials/TankBot.mat", new Color(1.0f, 0.32f, 0.0f), true);
            Material chassisMat = CreateOrGetMaterial("Assets/Materials/TronCycleChassis.mat", new Color(0.07f, 0.08f, 0.12f));
            Material shieldMat = CreateOrGetMaterial("Assets/Materials/TankShield.mat", new Color(1.0f, 0.9f, 0.1f, 0.35f), true);
            Material bulletMat = CreateOrGetMaterial("Assets/Materials/BulletMat.mat", new Color(0.0f, 0.95f, 1.0f), true);

            GameObject bulletPrefab = CreateBulletPrefab(bulletMat);
            GameObject ammoOrbPrefab = CreateAmmoOrbPrefab();
            GameObject powerUpPrefab = CreatePowerUpPrefab();
            GameObject playerTankPrefab = CreatePlayerCyclePrefab(playerMat, chassisMat, shieldMat, bulletPrefab);
            GameObject botTankPrefab = CreateBotCyclePrefab(botMat, chassisMat, shieldMat, bulletPrefab);
            CreateOptionsOverlayPrefab();
            CreatePauseOverlayPrefab();

            CreateGameScene(groundMat, wallMat, ammoOrbPrefab, powerUpPrefab);
            AddSceneToBuildSettings("Assets/Scenes/GameScene.unity");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(previousScenePath) && previousScenePath != "Assets/Scenes/GameScene.unity" && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath);
            }

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Sukses!", "Scene 'GameScene' dan semua Prefab Tron Car (Car Blue & Car Red) berhasil diperbarui dan siap dimainkan!", "OK");
            }
        }

        public static void SetupCarPrefabsOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            EnsureDirectories();
            Material playerMat = CreateOrGetMaterial("Assets/Materials/TankPlayer.mat", new Color(0.0f, 0.95f, 1.0f), true);
            Material botMat = CreateOrGetMaterial("Assets/Materials/TankBot.mat", new Color(1.0f, 0.32f, 0.0f), true);
            Material chassisMat = CreateOrGetMaterial("Assets/Materials/TronCycleChassis.mat", new Color(0.07f, 0.08f, 0.12f));
            Material shieldMat = CreateOrGetMaterial("Assets/Materials/TankShield.mat", new Color(1.0f, 0.9f, 0.1f, 0.35f), true);
            Material bulletMat = CreateOrGetMaterial("Assets/Materials/BulletMat.mat", new Color(0.0f, 0.95f, 1.0f), true);

            GameObject bulletPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BulletPrefab.prefab");
            if (bulletPrefab == null) bulletPrefab = CreateBulletPrefab(bulletMat);

            CreatePlayerCyclePrefab(playerMat, chassisMat, shieldMat, bulletPrefab);
            CreateBotCyclePrefab(botMat, chassisMat, shieldMat, bulletPrefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void EnsureDirectories()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder("Assets/Scenes"))
                AssetDatabase.CreateFolder("Assets", "Scenes");
        }

        private static Material CreateOrGetMaterial(string path, Color color, bool emissive = false)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                mat.color = color;
                if (emissive && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 1.5f);
                }
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.color = color;
                if (emissive && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", color * 1.5f);
                }
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        private static GameObject CreateBulletPrefab(Material mat)
        {
            string path = "Assets/Resources/BulletPrefab.prefab";
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "BulletPrefab";
            obj.transform.localScale = Vector3.one * 0.45f;
            obj.GetComponent<MeshRenderer>().sharedMaterial = mat;

            SphereCollider col = obj.GetComponent<SphereCollider>();
            col.isTrigger = true;

            Bullet bullet = obj.AddComponent<Bullet>();
            bullet.speed = 28f;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, path);
            DestroyImmediate(obj);
            return prefab;
        }

        private static GameObject CreateAmmoOrbPrefab()
        {
            string path = "Assets/Resources/AmmoOrbPrefab.prefab";
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            obj.name = "AmmoOrbPrefab";
            obj.transform.localScale = Vector3.one * 0.7f;

            SphereCollider col = obj.GetComponent<SphereCollider>();
            col.isTrigger = true;

            AmmoOrb orb = obj.AddComponent<AmmoOrb>();
            orb.meshRenderer = obj.GetComponent<MeshRenderer>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, path);
            DestroyImmediate(obj);
            return prefab;
        }

        private static GameObject CreatePowerUpPrefab()
        {
            string path = "Assets/Resources/PowerUpPrefab.prefab";
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = "PowerUpPrefab";
            obj.transform.localScale = Vector3.one;

            BoxCollider col = obj.GetComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(1.65f, 1.65f, 1.65f);

            MeshRenderer rootMr = obj.GetComponent<MeshRenderer>();
            if (rootMr != null) rootMr.enabled = false;

            PowerUpItem pItem = obj.AddComponent<PowerUpItem>();
            pItem.meshRenderer = rootMr;
            pItem.hologramBaseMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D/TronHologramItem.mat");

            pItem.speedUpVisual = CreatePowerUpModelChild(obj.transform, "Visual_SpeedBoost", "Assets/3D/SpeedUp.fbx", 1.75f);
            pItem.shieldVisual = CreatePowerUpModelChild(obj.transform, "Visual_Shield", "Assets/3D/Shield (1).fbx", 1.75f, "Assets/3D/Shield.fbx");
            pItem.lengthUpVisual = CreatePowerUpModelChild(obj.transform, "Visual_TrailBoost", "Assets/3D/LenghtUp.fbx", 1.75f);
            pItem.bombVisual = CreatePowerUpModelChild(obj.transform, "Visual_EMP", "Assets/3D/Bomb.fbx", 1.75f);

            // Floating text label
            GameObject textObj = new GameObject("LabelText");
            textObj.transform.SetParent(obj.transform, false);
            textObj.transform.localPosition = new Vector3(0, 1.65f, 0);
            TextMeshPro tm = textObj.AddComponent<TextMeshPro>();
            tm.fontSize = 4.5f;
            tm.alignment = TextAlignmentOptions.Center;
            pItem.labelText = tm;

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obj, path);
            DestroyImmediate(obj);
            return prefab;
        }

        private static GameObject CreatePowerUpModelChild(Transform parent, string childName, string assetPath, float targetMaxDim, string fallbackAssetPath = null)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (modelAsset == null && !string.IsNullOrEmpty(fallbackAssetPath))
            {
                modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fallbackAssetPath);
            }

            if (modelAsset == null)
            {
                Debug.LogWarning($"[Tron Game] Asset 3D PowerUp tidak ditemukan di '{assetPath}'.");
                return null;
            }

            GameObject container = new GameObject(childName);
            container.transform.SetParent(parent, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;

            GameObject modelInst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            if (modelInst == null) modelInst = Object.Instantiate(modelAsset);
            modelInst.name = "Mesh";
            modelInst.transform.SetParent(container.transform, false);
            modelInst.transform.localPosition = Vector3.zero;
            modelInst.transform.localRotation = Quaternion.identity;
            modelInst.transform.localScale = Vector3.one;

            foreach (var c in modelInst.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(c);
            foreach (var anim in modelInst.GetComponentsInChildren<Animator>(true))
            {
                if (anim.runtimeAnimatorController == null) DestroyImmediate(anim);
            }

            if (TryCalculateCarMeshBounds(modelInst, out Bounds b))
            {
                float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                float scaleFactor = targetMaxDim / maxDim;
                modelInst.transform.localScale *= scaleFactor;

                if (TryCalculateCarMeshBounds(modelInst, out Bounds scaledBounds))
                {
                    modelInst.transform.position += -scaledBounds.center;
                }
            }

            container.SetActive(false);
            return container;
        }

        private static void BuildTronCarOrFallbackVisual(GameObject root, string carAssetPath, Material fallbackNeonMat, Material fallbackChassisMat)
        {
            GameObject carAsset = AssetDatabase.LoadAssetAtPath<GameObject>(carAssetPath);
            if (carAsset == null)
            {
                Debug.LogWarning($"[Tron Game] Asset 3D tidak ditemukan di '{carAssetPath}', menggunakan visual fallback.");
                BuildTronCycleVisualHierarchy(root, fallbackNeonMat, fallbackChassisMat);
                return;
            }

            GameObject visualRoot = new GameObject("TronCycleVisual");
            visualRoot.transform.SetParent(root.transform, false);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;
            visualRoot.transform.localScale = Vector3.one;

            GameObject carObj = (GameObject)PrefabUtility.InstantiatePrefab(carAsset);
            if (carObj == null)
            {
                carObj = Object.Instantiate(carAsset);
            }
            carObj.name = "CarModel";
            carObj.transform.SetParent(visualRoot.transform, false);
            carObj.transform.localPosition = Vector3.zero;
            carObj.transform.localRotation = Quaternion.identity;
            carObj.transform.localScale = Vector3.one;

            foreach (var col in carObj.GetComponentsInChildren<Collider>(true))
            {
                DestroyImmediate(col);
            }
            foreach (var anim in carObj.GetComponentsInChildren<Animator>(true))
            {
                if (anim.runtimeAnimatorController == null)
                {
                    DestroyImmediate(anim);
                }
            }

            AlignAndNormalizeCarModel(carObj, 2.8f);
        }

        private static void AlignAndNormalizeCarModel(GameObject carObj, float targetLength)
        {
            // 1. Align forward direction (+Z) using "Ban Depan" and "Ban Belakang" meshes if present
            MeshFilter[] meshFilters = carObj.GetComponentsInChildren<MeshFilter>(true);
            Vector3 frontSum = Vector3.zero;
            int frontCount = 0;
            Vector3 rearSum = Vector3.zero;
            int rearCount = 0;

            foreach (var mf in meshFilters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                string lowerName = mf.gameObject.name.ToLowerInvariant();
                Vector3 worldCenter = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);

                if (lowerName.Contains("depan"))
                {
                    frontSum += worldCenter;
                    frontCount++;
                }
                else if (lowerName.Contains("belakang"))
                {
                    rearSum += worldCenter;
                    rearCount++;
                }
            }

            if (frontCount > 0 && rearCount > 0)
            {
                Vector3 frontCenter = frontSum / frontCount;
                Vector3 rearCenter = rearSum / rearCount;
                Vector3 forwardVec = frontCenter - rearCenter;

                // Ensure the forward axis lies in the XZ plane first if model came in vertically
                if (Mathf.Abs(forwardVec.y) > Mathf.Max(Mathf.Abs(forwardVec.x), Mathf.Abs(forwardVec.z)))
                {
                    Quaternion uprightRot = Quaternion.FromToRotation(forwardVec.normalized, Vector3.forward);
                    carObj.transform.rotation = uprightRot * carObj.transform.rotation;

                    // Re-evaluate wheel positions after upright rotation
                    frontSum = Vector3.zero;
                    rearSum = Vector3.zero;
                    foreach (var mf in meshFilters)
                    {
                        if (mf == null || mf.sharedMesh == null) continue;
                        string lowerName = mf.gameObject.name.ToLowerInvariant();
                        Vector3 worldCenter = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);
                        if (lowerName.Contains("depan")) frontSum += worldCenter;
                        else if (lowerName.Contains("belakang")) rearSum += worldCenter;
                    }
                    forwardVec = (frontSum / frontCount) - (rearSum / rearCount);
                }

                forwardVec.y = 0f;
                if (forwardVec.sqrMagnitude > 0.0001f)
                {
                    Quaternion yawRot = Quaternion.FromToRotation(forwardVec.normalized, Vector3.forward);
                    carObj.transform.rotation = yawRot * carObj.transform.rotation;
                }
            }

            // 2. Ensure wheels sit below the body (upright +Y)
            if (TryCalculateCarMeshBounds(carObj, out Bounds preScaleBounds))
            {
                float wheelYSum = 0f;
                int wheelCount = 0;
                foreach (var mf in meshFilters)
                {
                    if (mf == null || mf.sharedMesh == null) continue;
                    if (mf.gameObject.name.ToLowerInvariant().Contains("ban"))
                    {
                        wheelYSum += mf.transform.TransformPoint(mf.sharedMesh.bounds.center).y;
                        wheelCount++;
                    }
                }
                if (wheelCount > 0 && (wheelYSum / wheelCount) > preScaleBounds.center.y)
                {
                    carObj.transform.rotation = Quaternion.Euler(0f, 0f, 180f) * carObj.transform.rotation;
                    TryCalculateCarMeshBounds(carObj, out preScaleBounds);
                }

                // 3. Uniformly scale so car length along +Z matches targetLength
                float currentLength = preScaleBounds.size.z;
                if (currentLength < 0.01f) currentLength = Mathf.Max(preScaleBounds.size.x, preScaleBounds.size.y, 0.01f);
                float uniformScale = targetLength / currentLength;
                carObj.transform.localScale *= uniformScale;

                // 4. Center horizontally and rest bottom of tires on ground (root spawns at y = 0.5)
                if (TryCalculateCarMeshBounds(carObj, out Bounds finalBounds))
                {
                    Vector3 offset = new Vector3(
                        -finalBounds.center.x,
                        -0.48f - finalBounds.min.y,
                        -finalBounds.center.z
                    );
                    carObj.transform.position += offset;
                }
            }
        }

        private static bool TryCalculateCarMeshBounds(GameObject rootObj, out Bounds combinedBounds)
        {
            combinedBounds = new Bounds();
            bool hasBounds = false;

            MeshFilter[] filters = rootObj.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds localB = mf.sharedMesh.bounds;
                Vector3 c = localB.center;
                Vector3 e = localB.extents;
                Matrix4x4 m = mf.transform.localToWorldMatrix;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 worldCorner = m.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            if (!hasBounds)
                            {
                                combinedBounds = new Bounds(worldCorner, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                combinedBounds.Encapsulate(worldCorner);
                            }
                        }
                    }
                }
            }

            return hasBounds;
        }

        private static void BuildTronCycleVisualHierarchy(GameObject root, Material neonMat, Material chassisMat)
        {
            GameObject visualRoot = new GameObject("TronCycleVisual");
            visualRoot.transform.SetParent(root.transform);
            visualRoot.transform.localPosition = Vector3.zero;
            visualRoot.transform.localRotation = Quaternion.identity;

            // 1. Dark Cyber Chassis Core
            GameObject chassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chassis.name = "ChassisCore";
            chassis.transform.SetParent(visualRoot.transform);
            chassis.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            chassis.transform.localScale = new Vector3(0.72f, 0.48f, 2.0f);
            chassis.GetComponent<MeshRenderer>().sharedMaterial = chassisMat;
            DestroyImmediate(chassis.GetComponent<Collider>());

            // 2. Glowing Neon Canopy Spine
            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.name = "NeonCanopy";
            canopy.transform.SetParent(visualRoot.transform);
            canopy.transform.localPosition = new Vector3(0f, 0.52f, -0.05f);
            canopy.transform.localScale = new Vector3(0.46f, 0.28f, 1.45f);
            canopy.GetComponent<MeshRenderer>().sharedMaterial = neonMat;
            DestroyImmediate(canopy.GetComponent<Collider>());

            // 3. Glowing Side Neon Rails
            GameObject sideRails = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sideRails.name = "NeonRails";
            sideRails.transform.SetParent(visualRoot.transform);
            sideRails.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            sideRails.transform.localScale = new Vector3(0.86f, 0.14f, 1.75f);
            sideRails.GetComponent<MeshRenderer>().sharedMaterial = neonMat;
            DestroyImmediate(sideRails.GetComponent<Collider>());

            // 4. Front Light Wheel
            GameObject frontWheel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            frontWheel.name = "FrontWheelNeon";
            frontWheel.transform.SetParent(visualRoot.transform);
            frontWheel.transform.localPosition = new Vector3(0f, 0.24f, 0.92f);
            frontWheel.transform.localScale = new Vector3(0.45f, 0.72f, 0.78f);
            frontWheel.GetComponent<MeshRenderer>().sharedMaterial = neonMat;
            DestroyImmediate(frontWheel.GetComponent<Collider>());

            // 5. Rear Light Wheel
            GameObject rearWheel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rearWheel.name = "RearWheelNeon";
            rearWheel.transform.SetParent(visualRoot.transform);
            rearWheel.transform.localPosition = new Vector3(0f, 0.24f, -0.92f);
            rearWheel.transform.localScale = new Vector3(0.48f, 0.72f, 0.78f);
            rearWheel.GetComponent<MeshRenderer>().sharedMaterial = neonMat;
            DestroyImmediate(rearWheel.GetComponent<Collider>());
        }

        private const string TronTrailVfxPath = "Assets/Prefabs/VFX/TronTrailVFX.prefab";
        private const string TronShieldVfxPath = "Assets/Prefabs/VFX/TronShieldVFX.prefab";
        private const string TronEmpBombVfxPath = "Assets/Prefabs/VFX/TronEMPBombVFX.prefab";

        /// <summary>
        /// Assigns TronTrailVFX, TronShieldVFX, and TronEMPBombVFX prefabs onto a vehicle
        /// and builds ShieldBubble directly from TronShieldVFX.prefab when available.
        /// </summary>
        private static void AttachVehicleVfxAndShield(GameObject root, TankBase ctrl, Material fallbackShieldMat)
        {
            GameObject trailPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronTrailVfxPath);
            GameObject shieldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronShieldVfxPath);
            GameObject empBombPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronEmpBombVfxPath);

            ctrl.trailSegmentPrefab = trailPrefab;
            ctrl.shieldVfxPrefab = shieldPrefab;
            ctrl.empBombVfxPrefab = empBombPrefab;

            GameObject shield;
            if (shieldPrefab != null)
            {
                shield = (GameObject)PrefabUtility.InstantiatePrefab(shieldPrefab);
                if (shield == null) shield = Object.Instantiate(shieldPrefab);
                shield.name = "ShieldBubble";
                shield.transform.SetParent(root.transform, false);
                shield.transform.localPosition = Vector3.zero;
                shield.transform.localRotation = Quaternion.identity;
                shield.transform.localScale = Vector3.one;
            }
            else
            {
                shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                shield.name = "ShieldBubble";
                shield.transform.SetParent(root.transform, false);
                shield.transform.localPosition = new Vector3(0f, -0.1f, 0f);
                shield.transform.localScale = new Vector3(2.2f, 1.8f, 3.4f);
                shield.GetComponent<MeshRenderer>().sharedMaterial = fallbackShieldMat;
                DestroyImmediate(shield.GetComponent<Collider>());
            }

            ctrl.shieldBubble = shield;
            shield.SetActive(false);
        }

        public static void EnsureGameSceneVfxReferences()
        {
            string scenePath = "Assets/Scenes/GameScene.unity";
            if (!File.Exists(scenePath) || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            string previousScenePath = SceneManager.GetActiveScene().path;
            bool openedTemporarily = (previousScenePath != scenePath);
            Scene gameScene = openedTemporarily
                ? EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single)
                : SceneManager.GetActiveScene();

            GameManager gm = Object.FindFirstObjectByType<GameManager>();
            if (gm != null)
            {
                gm.trailSegmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronTrailVfxPath);
                gm.shieldVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronShieldVfxPath);
                gm.empBombVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronEmpBombVfxPath);
                EditorUtility.SetDirty(gm);
                EnsurePauseMenuOnScene(gameScene);
                EditorSceneManager.MarkSceneDirty(gameScene);
                EditorSceneManager.SaveScene(gameScene);
            }
            else if (EnsurePauseMenuOnScene(gameScene))
            {
                EditorSceneManager.MarkSceneDirty(gameScene);
                EditorSceneManager.SaveScene(gameScene);
            }

            if (openedTemporarily && !string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }
        }

        private static bool EnsurePauseMenuOnScene(Scene gameScene)
        {
            Canvas hudCanvas = Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
            foreach (GameObject root in gameScene.GetRootGameObjects())
            {
                if (root.name == "HUDCanvas")
                {
                    Canvas c = root.GetComponent<Canvas>();
                    if (c != null) hudCanvas = c;
                    break;
                }
            }
            if (hudCanvas == null) return false;

            if (hudCanvas.transform.Find("PauseMenuBackdrop/PauseMenuModal/PauseCloseButton") != null &&
                hudCanvas.transform.Find("PauseButton") != null &&
                hudCanvas.GetComponent<GamePauseUI>() != null)
            {
                return false;
            }

            SetupPauseMenuUI(hudCanvas.gameObject);
            Transform gameOverTf = hudCanvas.transform.Find("GameOverModal");
            Transform pauseBdTf = hudCanvas.transform.Find("PauseMenuBackdrop");
            if (gameOverTf != null && pauseBdTf != null)
            {
                pauseBdTf.SetSiblingIndex(gameOverTf.GetSiblingIndex());
            }
            return true;
        }

        private static GameObject CreatePlayerCyclePrefab(Material neonMat, Material chassisMat, Material shieldMat, GameObject bulletPrefab)
        {
            string path = "Assets/Resources/PlayerTank.prefab";
            GameObject root = new GameObject("PlayerTank");

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.2f;
            rb.useGravity = false;
            rb.linearDamping = 0f;
            rb.angularDamping = 4f;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            SphereCollider sphereCol = root.AddComponent<SphereCollider>();
            sphereCol.radius = 0.65f;

            PhotonView pv = root.AddComponent<PhotonView>();
            pv.Synchronization = ViewSynchronization.UnreliableOnChange;
            PhotonTransformView ptv = root.AddComponent<PhotonTransformView>();

            PlayerTankController ctrl = root.AddComponent<PlayerTankController>();
            ctrl.rb = rb;
            ctrl.bulletPrefab = bulletPrefab;
            ctrl.arenaBoundLimit = 68.4f;
            ctrl.explosionVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/TronExplosion_Cyan.prefab");

            pv.ObservedComponents = new List<Component> { ptv, ctrl };

            // Build Tron 3D Car Visual (Assets/3D/Car Blue.fbx)
            BuildTronCarOrFallbackVisual(root, "Assets/3D/Car Blue.fbx", neonMat, chassisMat);

            // Shield Bubble (TronShieldVFX) & VFX Prefabs (Trail, Shield, EMP Bomb)
            AttachVehicleVfxAndShield(root, ctrl, shieldMat);

            SetupOverheadUI(root, ctrl);
            AttachOverheadBomb(root, ctrl);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            DestroyImmediate(root);
            return prefab;
        }

        private static GameObject CreateBotCyclePrefab(Material neonMat, Material chassisMat, Material shieldMat, GameObject bulletPrefab)
        {
            string path = "Assets/Resources/BotTank.prefab";
            GameObject root = new GameObject("BotTank");

            Rigidbody rb = root.AddComponent<Rigidbody>();
            rb.mass = 1.2f;
            rb.useGravity = false;
            rb.linearDamping = 0f;
            rb.angularDamping = 4f;
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            SphereCollider sphereCol = root.AddComponent<SphereCollider>();
            sphereCol.radius = 0.65f;

            PhotonView pv = root.AddComponent<PhotonView>();
            pv.Synchronization = ViewSynchronization.UnreliableOnChange;
            PhotonTransformView ptv = root.AddComponent<PhotonTransformView>();

            BotController ctrl = root.AddComponent<BotController>();
            ctrl.rb = rb;
            ctrl.bulletPrefab = bulletPrefab;
            ctrl.arenaBoundLimit = 68.4f;
            ctrl.explosionVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/TronExplosion_Cyan.prefab");

            pv.ObservedComponents = new List<Component> { ptv, ctrl };

            // Build Tron 3D Car Visual (Assets/3D/Car Red.fbx)
            BuildTronCarOrFallbackVisual(root, "Assets/3D/Car Red.fbx", neonMat, chassisMat);

            // Shield Bubble (TronShieldVFX) & VFX Prefabs (Trail, Shield, EMP Bomb)
            AttachVehicleVfxAndShield(root, ctrl, shieldMat);

            SetupOverheadUI(root, ctrl);
            AttachOverheadBomb(root, ctrl);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            DestroyImmediate(root);
            return prefab;
        }

        private static void AttachOverheadBomb(GameObject root, TankBase ctrl)
        {
            GameObject bombAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Bomb.fbx");
            GameObject bombContainer = new GameObject("OverheadBomb");
            bombContainer.transform.SetParent(root.transform, false);
            bombContainer.transform.localPosition = new Vector3(0f, 2.30f, 0f);
            bombContainer.transform.localRotation = Quaternion.identity;
            bombContainer.transform.localScale = Vector3.one;

            if (bombAsset != null)
            {
                GameObject bombInst = (GameObject)PrefabUtility.InstantiatePrefab(bombAsset);
                if (bombInst == null) bombInst = Object.Instantiate(bombAsset);
                bombInst.name = "BombMesh";
                bombInst.transform.SetParent(bombContainer.transform, false);
                bombInst.transform.localPosition = Vector3.zero;
                bombInst.transform.localRotation = Quaternion.identity;
                bombInst.transform.localScale = Vector3.one;

                foreach (var c in bombInst.GetComponentsInChildren<Collider>(true))
                    DestroyImmediate(c);
                foreach (var anim in bombInst.GetComponentsInChildren<Animator>(true))
                {
                    if (anim.runtimeAnimatorController == null) DestroyImmediate(anim);
                }

                if (TryCalculateCarMeshBounds(bombInst, out Bounds b))
                {
                    float maxDim = Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
                    float scaleFactor = 1.45f / maxDim;
                    bombInst.transform.localScale *= scaleFactor;
                    if (TryCalculateCarMeshBounds(bombInst, out Bounds scaledBounds))
                    {
                        // Pusatkan relatif terhadap bombContainer, bukan world origin (0,0,0), agar tidak tenggelam ke lantai.
                        bombInst.transform.position += bombContainer.transform.position - scaledBounds.center;
                    }
                }

                // Tambah cahaya merah/oranye agar aset bomb 3D terlihat jelas di atas kepala saat gelap.
                GameObject glowObj = new GameObject("BombDangerLight");
                glowObj.transform.SetParent(bombContainer.transform, false);
                glowObj.transform.localPosition = Vector3.zero;
                Light dangerLight = glowObj.AddComponent<Light>();
                dangerLight.type = LightType.Point;
                dangerLight.color = new Color(1f, 0.25f, 0.08f, 1f);
                dangerLight.range = 6.5f;
                dangerLight.intensity = 4.2f;
            }
            else
            {
                GameObject fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fallback.name = "BombFallback";
                fallback.transform.SetParent(bombContainer.transform, false);
                fallback.transform.localScale = Vector3.one * 1.1f;
                DestroyImmediate(fallback.GetComponent<Collider>());
            }

            bombContainer.SetActive(false);
            ctrl.overheadBombVisual = bombContainer;
        }

        private static void SetupOverheadUI(GameObject root, TankBase ctrl)
        {
            GameObject canvasObj = new GameObject("OverheadCanvas");
            canvasObj.transform.SetParent(root.transform);
            canvasObj.transform.localPosition = new Vector3(0, 2.4f, 0);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform crt = canvas.GetComponent<RectTransform>();
            crt.sizeDelta = new Vector2(200, 70);
            crt.localScale = Vector3.one * 0.015f;

            GameObject nameObj = new GameObject("NameText");
            nameObj.transform.SetParent(canvasObj.transform);
            TextMeshProUGUI nameTMP = nameObj.AddComponent<TextMeshProUGUI>();
            nameTMP.text = "LightCycle";
            nameTMP.fontSize = 20;
            nameTMP.alignment = TextAlignmentOptions.Center;
            nameTMP.color = Color.white;
            RectTransform nrt = nameTMP.GetComponent<RectTransform>();
            nrt.localPosition = new Vector3(0, 20, 0);
            nrt.sizeDelta = new Vector2(200, 30);
            nameObj.SetActive(false);

            GameObject sliderObj = new GameObject("HealthSlider");
            sliderObj.transform.SetParent(canvasObj.transform);
            Slider slider = sliderObj.AddComponent<Slider>();
            slider.maxValue = 100;
            slider.value = 100;

            GameObject ammoObj = new GameObject("AmmoText");
            ammoObj.transform.SetParent(canvasObj.transform);
            TextMeshProUGUI ammoTMP = ammoObj.AddComponent<TextMeshProUGUI>();
            ammoObj.SetActive(false);

            canvasObj.SetActive(false);

            if (ctrl is PlayerTankController pt)
            {
                pt.overheadCanvas = canvas;
                pt.nameText = nameTMP;
                pt.healthSlider = slider;
                pt.ammoText = ammoTMP;
            }
            else if (ctrl is BotController bt)
            {
                bt.overheadCanvas = canvas;
                bt.nameText = nameTMP;
                bt.healthSlider = slider;
                bt.ammoText = ammoTMP;
            }
        }

        private static void CreateGameScene(Material groundMat, Material wallMat, GameObject ammoOrbPrefab, GameObject powerUpPrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            string scenePath = "Assets/Scenes/GameScene.unity";

            Material skyboxMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D/TronGridSkybox.mat");
            if (skyboxMat == null) skyboxMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/TronGridSkybox.mat");
            if (skyboxMat != null)
            {
                RenderSettings.skybox = skyboxMat;
            }

            // 1. Directional Light
            GameObject lightObj = new GameObject("Directional Light");
            Light light = lightObj.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            // 2. Arena Floor (145 x 145)
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "ArenaFloor";
            floor.transform.position = Vector3.zero;
            floor.transform.localScale = new Vector3(14.5f, 1f, 14.5f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

            // 3. Boundary Walls (140 x 140)
            CreateArenaWalls(wallMat);

            // 4. Main Camera
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = skyboxMat != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.02f, 0.04f);
            camObj.AddComponent<AudioListener>();
            CameraFollow follow = camObj.AddComponent<CameraFollow>();
            follow.offset = new Vector3(0f, 22f, -16f);
            follow.pitchAngle = 54f;
            camObj.transform.position = new Vector3(0f, 22f, -16f);
            camObj.transform.rotation = Quaternion.Euler(54f, 0f, 0f);

            // 5. Spawner
            GameObject spawnerObj = new GameObject("ArenaSpawner");
            ArenaSpawner spawner = spawnerObj.AddComponent<ArenaSpawner>();
            spawner.ammoOrbPrefab = ammoOrbPrefab;
            spawner.powerUpPrefab = powerUpPrefab;
            spawner.tronSkyboxMaterial = skyboxMat;
            spawner.initialAmmoOrbCount = 0;
            spawner.initialPowerUpCount = 22;
            spawner.minX = -62f;
            spawner.maxX = 62f;
            spawner.minZ = -62f;
            spawner.maxZ = 62f;

            // 6. UI Canvas & EventSystem
            GameObject eventSystem = new GameObject("EventSystem");
            eventSystem.AddComponent<EventSystem>();
            eventSystem.AddComponent<InputSystemUIInputModule>();

            GameObject canvasObj = new GameObject("HUDCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler hudScaler = canvasObj.AddComponent<CanvasScaler>();
            hudScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            hudScaler.referenceResolution = new Vector2(1920f, 1080f);
            hudScaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            SetupSceneUI(canvasObj, out GameManager gm, out DancingLineModeController dlCtrl);
            gm.spawnAreaRadius = 52f;
            gm.tronSkyboxMaterial = skyboxMat;
            gm.explosionVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/TronExplosion_Cyan.prefab");
            gm.trailSegmentPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronTrailVfxPath);
            gm.shieldVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronShieldVfxPath);
            gm.empBombVfxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(TronEmpBombVfxPath);
            if (dlCtrl != null)
            {
                dlCtrl.skyboxMaterial = skyboxMat;
                dlCtrl.explosionVfxPrefab = gm.explosionVfxPrefab;
            }

            // Place OptionsOverlayCanvas directly in GameScene Hierarchy (editable in Edit Mode, no Lobby button during gameplay)
            BuildOptionsOverlayCanvasObject(false);

            EditorSceneManager.SaveScene(scene, scenePath);
        }

        private static void CreateArenaWalls(Material wallMat)
        {
            GameObject wallsRoot = new GameObject("ArenaWalls");
            float size = 140f;
            float thickness = 2f;
            float height = 5f;

            CreateWall(wallsRoot.transform, new Vector3(0, height / 2, size / 2), new Vector3(size + thickness, height, thickness), wallMat);
            CreateWall(wallsRoot.transform, new Vector3(0, height / 2, -size / 2), new Vector3(size + thickness, height, thickness), wallMat);
            CreateWall(wallsRoot.transform, new Vector3(size / 2, height / 2, 0), new Vector3(thickness, height, size + thickness), wallMat);
            CreateWall(wallsRoot.transform, new Vector3(-size / 2, height / 2, 0), new Vector3(thickness, height, size + thickness), wallMat);
        }

        private static void CreateWall(Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.tag = "Boundary";
            wall.transform.SetParent(parent);
            wall.transform.position = pos;
            wall.transform.localScale = scale;
            wall.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        private static void SetupSceneUI(GameObject canvasObj, out GameManager gm, out DancingLineModeController dlCtrl)
        {
            GameObject gmObj = new GameObject("GameManager");
            PhotonView gmPv = gmObj.AddComponent<PhotonView>();
            gmPv.sceneViewId = 1;
            gmPv.ViewID = 1;
            gm = gmObj.AddComponent<GameManager>();

            GameObject dlObj = new GameObject("DancingLineManager");
            PhotonView dlPv = dlObj.AddComponent<PhotonView>();
            dlPv.sceneViewId = 2;
            dlPv.ViewID = 2;
            dlCtrl = dlObj.AddComponent<DancingLineModeController>();

            GameObject lbObj = new GameObject("LeaderboardManager");
            LeaderboardManager lb = lbObj.AddComponent<LeaderboardManager>();

            // Top-Center Bomb Tag Countdown HUD Panel
            GameObject bombHudPanel = new GameObject("BombTagHUDPanel");
            bombHudPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform bhrt = bombHudPanel.AddComponent<RectTransform>();
            bhrt.anchorMin = new Vector2(0.5f, 1f);
            bhrt.anchorMax = new Vector2(0.5f, 1f);
            bhrt.pivot = new Vector2(0.5f, 1f);
            bhrt.anchoredPosition = new Vector2(0f, -22f);
            bhrt.sizeDelta = new Vector2(560f, 118f);

            Image bhBg = bombHudPanel.AddComponent<Image>();
            Sprite bombHudPill = LoadUISprite("Assets/UI/UI-cyber-panjang.png");
            if (bombHudPill != null)
            {
                bhBg.sprite = bombHudPill;
                bhBg.type = bombHudPill.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                bhBg.pixelsPerUnitMultiplier = 5.2f;
                bhBg.color = Color.white;
            }
            else
            {
                bhBg.color = new Color(0.08f, 0.09f, 0.14f, 0.85f);
            }

            GameObject cdObj = new GameObject("BombCountdownText");
            cdObj.transform.SetParent(bombHudPanel.transform, false);
            TextMeshProUGUI cdTMP = cdObj.AddComponent<TextMeshProUGUI>();
            cdTMP.text = "BOM MELEDAK: 15.0s";
            cdTMP.fontSize = 32f;
            cdTMP.fontStyle = FontStyles.Bold;
            cdTMP.color = new Color(1f, 0.9f, 0.15f);
            cdTMP.alignment = TextAlignmentOptions.Center;
            RectTransform cdrt = cdObj.GetComponent<RectTransform>();
            cdrt.anchoredPosition = new Vector2(0f, 20f);
            cdrt.sizeDelta = new Vector2(520f, 44f);
            gm.hudBombCountdownText = cdTMP;

            GameObject bhObj = new GameObject("BombHolderText");
            bhObj.transform.SetParent(bombHudPanel.transform, false);
            TextMeshProUGUI bhTMP = bhObj.AddComponent<TextMeshProUGUI>();
            bhTMP.text = "PEMBAWA BOM: --";
            bhTMP.fontSize = 21f;
            bhTMP.fontStyle = FontStyles.Bold;
            bhTMP.color = new Color(0f, 0.95f, 1f);
            bhTMP.alignment = TextAlignmentOptions.Center;
            RectTransform bhtrt = bhObj.GetComponent<RectTransform>();
            bhtrt.anchoredPosition = new Vector2(0f, -22f);
            bhtrt.sizeDelta = new Vector2(520f, 34f);
            gm.hudBombHolderText = bhTMP;

            gm.hudBombTagPanel = bombHudPanel;
            bombHudPanel.SetActive(false);

            // Top-Right Leaderboard Panel
            GameObject lbPanel = new GameObject("LeaderboardPanel");
            lbPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform lbrt = lbPanel.AddComponent<RectTransform>();
            lbrt.anchorMin = new Vector2(1, 1);
            lbrt.anchorMax = new Vector2(1, 1);
            lbrt.pivot = new Vector2(1, 1);
            lbrt.anchoredPosition = new Vector2(-24, -24);
            lbrt.sizeDelta = new Vector2(390, 300);

            Image lbBg = lbPanel.AddComponent<Image>();
            lbBg.color = new Color(0f, 0.03f, 0.08f, 0.65f);

            GameObject lbTextObj = new GameObject("LeaderboardText");
            lbTextObj.transform.SetParent(lbPanel.transform, false);
            TextMeshProUGUI lbTMP = lbTextObj.AddComponent<TextMeshProUGUI>();
            lbTMP.fontSize = 22;
            lbTMP.lineSpacing = 10;
            RectTransform lbtxtrt = lbTextObj.GetComponent<RectTransform>();
            lbtxtrt.anchorMin = Vector2.zero;
            lbtxtrt.anchorMax = Vector2.one;
            lbtxtrt.offsetMin = new Vector2(18, 16);
            lbtxtrt.offsetMax = new Vector2(-18, -16);
            lb.leaderboardText = lbTMP;

            // Bottom-Left Player HUD Panel
            GameObject hudPanel = new GameObject("PlayerHUDPanel");
            hudPanel.transform.SetParent(canvasObj.transform);
            RectTransform hudrt = hudPanel.AddComponent<RectTransform>();
            hudrt.anchorMin = new Vector2(0, 0);
            hudrt.anchorMax = new Vector2(0, 0);
            hudrt.pivot = new Vector2(0, 0);
            hudrt.anchoredPosition = new Vector2(25, 25);
            hudrt.sizeDelta = new Vector2(330, 140);

            Image hudBg = hudPanel.AddComponent<Image>();
            hudBg.color = new Color(0f, 0.03f, 0.08f, 0.7f);

            // Status Bar
            GameObject hpSliderObj = new GameObject("HUDHealthSlider");
            hpSliderObj.transform.SetParent(hudPanel.transform);
            Slider hpSlider = hpSliderObj.AddComponent<Slider>();
            hpSlider.maxValue = 100;
            hpSlider.value = 100;
            RectTransform hpsrt = hpSliderObj.GetComponent<RectTransform>();
            hpsrt.anchorMin = new Vector2(0, 1);
            hpsrt.anchorMax = new Vector2(1, 1);
            hpsrt.pivot = new Vector2(0.5f, 1);
            hpsrt.anchoredPosition = new Vector2(0, -20);
            hpsrt.sizeDelta = new Vector2(-30, 24);

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(hpSliderObj.transform);
            Image fillImage = fill.AddComponent<Image>();
            fillImage.color = new Color(0.0f, 0.9f, 1.0f);
            RectTransform fillrt = fill.GetComponent<RectTransform>();
            fillrt.anchorMin = Vector2.zero;
            fillrt.anchorMax = Vector2.one;
            fillrt.sizeDelta = Vector2.zero;
            hpSlider.fillRect = fillrt;
            gm.hudHealthSlider = hpSlider;

            // Status Text
            GameObject hpTextObj = new GameObject("HUDHealthText");
            hpTextObj.transform.SetParent(hudPanel.transform);
            TextMeshProUGUI hpTMP = hpTextObj.AddComponent<TextMeshProUGUI>();
            hpTMP.text = "STATUS: LIGHT CYCLE AKTIF";
            hpTMP.fontSize = 15;
            hpTMP.alignment = TextAlignmentOptions.Center;
            RectTransform hptxtrt = hpTextObj.GetComponent<RectTransform>();
            hptxtrt.anchoredPosition = new Vector2(0, 35);
            hptxtrt.sizeDelta = new Vector2(290, 25);
            gm.hudHealthText = hpTMP;

            // Kills & Trail Text
            GameObject ammoTextObj = new GameObject("HUDAmmoText");
            ammoTextObj.transform.SetParent(hudPanel.transform);
            TextMeshProUGUI ammoTMP = ammoTextObj.AddComponent<TextMeshProUGUI>();
            ammoTMP.text = "KILLS: 0  |  JEJAK: 4.5s";
            ammoTMP.fontSize = 18;
            ammoTMP.color = new Color(0.0f, 0.95f, 1.0f);
            ammoTMP.fontStyle = FontStyles.Bold;
            ammoTMP.alignment = TextAlignmentOptions.Center;
            RectTransform ammort = ammoTextObj.GetComponent<RectTransform>();
            ammort.anchoredPosition = new Vector2(0, 0);
            ammort.sizeDelta = new Vector2(290, 30);
            gm.hudAmmoText = ammoTMP;

            // Power-Up HUD Indicator
            GameObject puPanel = new GameObject("PowerUpHUDPanel");
            puPanel.transform.SetParent(hudPanel.transform);
            RectTransform purt = puPanel.AddComponent<RectTransform>();
            purt.anchoredPosition = new Vector2(0, -40);
            purt.sizeDelta = new Vector2(280, 30);
            gm.hudPowerUpPanel = puPanel;

            GameObject puNameObj = new GameObject("PowerUpName");
            puNameObj.transform.SetParent(puPanel.transform);
            TextMeshProUGUI puNameTMP = puNameObj.AddComponent<TextMeshProUGUI>();
            puNameTMP.text = "POWER UP";
            puNameTMP.fontSize = 14;
            puNameTMP.color = new Color(1f, 0.9f, 0.1f);
            puNameTMP.alignment = TextAlignmentOptions.Center;
            RectTransform punamert = puNameObj.GetComponent<RectTransform>();
            punamert.anchoredPosition = new Vector2(0, 10);
            punamert.sizeDelta = new Vector2(280, 20);
            gm.hudPowerUpNameText = puNameTMP;

            GameObject puSliderObj = new GameObject("PowerUpSlider");
            puSliderObj.transform.SetParent(puPanel.transform);
            Slider puSlider = puSliderObj.AddComponent<Slider>();
            puSlider.maxValue = 7;
            puSlider.value = 7;
            RectTransform pusrt = puSliderObj.GetComponent<RectTransform>();
            pusrt.anchoredPosition = new Vector2(0, -6);
            pusrt.sizeDelta = new Vector2(250, 10);
            GameObject puFill = new GameObject("PUFill");
            puFill.transform.SetParent(puSliderObj.transform);
            Image puFillImg = puFill.AddComponent<Image>();
            puFillImg.color = new Color(1f, 0.9f, 0.1f);
            RectTransform pufrt = puFill.GetComponent<RectTransform>();
            pufrt.anchorMin = Vector2.zero;
            pufrt.anchorMax = Vector2.one;
            pufrt.sizeDelta = Vector2.zero;
            puSlider.fillRect = pufrt;
            gm.hudPowerUpTimerSlider = puSlider;
            puPanel.SetActive(false);

            BuildDancingLineHUDPanel(canvasObj, dlCtrl);

            SetupPauseMenuUI(canvasObj);

            SetupGameOverModal(canvasObj, gm);
        }

        private static void BuildDancingLineHUDPanel(GameObject canvasObj, DancingLineModeController dlCtrl)
        {
            Sprite pillSprite = LoadUISprite("Assets/UI/UI-cyber-panjang.png");

            GameObject dlRoot = new GameObject("DancingLineHUDPanel", typeof(RectTransform));
            dlRoot.transform.SetParent(canvasObj.transform, false);
            RectTransform rootRt = dlRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // Center Vertical Split Screen Divider
            GameObject divider = new GameObject("SplitDivider", typeof(RectTransform));
            divider.transform.SetParent(dlRoot.transform, false);
            RectTransform divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.5f, 0f);
            divRt.anchorMax = new Vector2(0.5f, 1f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.offsetMin = new Vector2(-3f, 0f);
            divRt.offsetMax = new Vector2(3f, 0f);
            Image divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.22f, 0.92f, 1f, 0.85f);
            divImg.raycastTarget = false;

            // Top-Center Song Header Pill
            GameObject songBanner = new GameObject("SongBanner", typeof(RectTransform));
            songBanner.transform.SetParent(dlRoot.transform, false);
            RectTransform sbRt = songBanner.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.5f, 1f);
            sbRt.anchorMax = new Vector2(0.5f, 1f);
            sbRt.pivot = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, -14f);
            sbRt.sizeDelta = new Vector2(720f, 52f);
            Image sbImg = songBanner.AddComponent<Image>();
            if (pillSprite != null)
            {
                sbImg.sprite = pillSprite;
                sbImg.type = pillSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                sbImg.pixelsPerUnitMultiplier = 5.5f;
                sbImg.color = new Color(0.95f, 0.98f, 1f, 0.92f);
            }
            else
            {
                sbImg.color = new Color(0.05f, 0.08f, 0.16f, 0.88f);
            }
            sbImg.raycastTarget = false;

            GameObject songTxtObj = new GameObject("SongHeaderText", typeof(RectTransform));
            songTxtObj.transform.SetParent(songBanner.transform, false);
            RectTransform stRt = songTxtObj.GetComponent<RectTransform>();
            stRt.anchorMin = Vector2.zero;
            stRt.anchorMax = Vector2.one;
            stRt.offsetMin = new Vector2(18f, 4f);
            stRt.offsetMax = new Vector2(-18f, -4f);
            TextMeshProUGUI songTMP = songTxtObj.AddComponent<TextMeshProUGUI>();
            songTMP.text = "♪ Mr. Brightside — The Killers  |  [COPYRIGHT AUDIO]  |  148 BPM";
            songTMP.fontSize = 18f;
            songTMP.fontStyle = FontStyles.Bold;
            songTMP.color = Color.white;
            songTMP.alignment = TextAlignmentOptions.Center;
            songTMP.raycastTarget = false;

            // Left Split Player 1 Card (Cyan)
            BuildDancingLinePlayerCard(
                dlRoot.transform,
                "LeftHudCard",
                "P1NameText",
                "P1StatusText",
                "P1ProgressSlider",
                new Vector2(0f, 1f),
                new Vector2(22f, -16f),
                "PLAYER 1",
                new Color(0f, 0.92f, 1f),
                out TMP_Text p1Name,
                out TMP_Text p1Status,
                out Slider p1Slider
            );

            // Right Split Player 2 Card (Magenta/Red)
            BuildDancingLinePlayerCard(
                dlRoot.transform,
                "RightHudCard",
                "P2NameText",
                "P2StatusText",
                "P2ProgressSlider",
                new Vector2(1f, 1f),
                new Vector2(-22f, -16f),
                "PLAYER 2",
                new Color(1f, 0.25f, 0.56f),
                out TMP_Text p2Name,
                out TMP_Text p2Status,
                out Slider p2Slider
            );

            // Center Countdown Text
            GameObject cdObj = new GameObject("CountdownCenterText", typeof(RectTransform));
            cdObj.transform.SetParent(dlRoot.transform, false);
            RectTransform cdRt = cdObj.GetComponent<RectTransform>();
            cdRt.anchorMin = new Vector2(0.5f, 0.5f);
            cdRt.anchorMax = new Vector2(0.5f, 0.5f);
            cdRt.sizeDelta = new Vector2(760f, 120f);
            TextMeshProUGUI cdTMP = cdObj.AddComponent<TextMeshProUGUI>();
            cdTMP.text = "SIAP... 3";
            cdTMP.fontSize = 58f;
            cdTMP.fontStyle = FontStyles.Bold | FontStyles.Italic;
            cdTMP.color = new Color(0.36f, 0.96f, 1f);
            cdTMP.alignment = TextAlignmentOptions.Center;
            cdTMP.raycastTarget = false;

            // Bottom Control Hint Bar
            GameObject hintBg = new GameObject("ControlHintBanner", typeof(RectTransform));
            hintBg.transform.SetParent(dlRoot.transform, false);
            RectTransform hbRt = hintBg.GetComponent<RectTransform>();
            hbRt.anchorMin = new Vector2(0.5f, 0f);
            hbRt.anchorMax = new Vector2(0.5f, 0f);
            hbRt.pivot = new Vector2(0.5f, 0f);
            hbRt.anchoredPosition = new Vector2(0f, 18f);
            hbRt.sizeDelta = new Vector2(820f, 40f);
            Image hbImg = hintBg.AddComponent<Image>();
            hbImg.color = new Color(0.04f, 0.06f, 0.13f, 0.78f);
            hbImg.raycastTarget = false;

            GameObject hintTxtObj = new GameObject("ControlHintText", typeof(RectTransform));
            hintTxtObj.transform.SetParent(hintBg.transform, false);
            RectTransform htRt = hintTxtObj.GetComponent<RectTransform>();
            htRt.anchorMin = Vector2.zero;
            htRt.anchorMax = Vector2.one;
            htRt.offsetMin = new Vector2(14f, 2f);
            htRt.offsetMax = new Vector2(-14f, -2f);
            TextMeshProUGUI hintTMP = hintTxtObj.AddComponent<TextMeshProUGUI>();
            hintTMP.text = "KONTROL: Tekan [SPASI] / [W] / [KLIK KIRI] tepat pada beat untuk belok 90°!";
            hintTMP.fontSize = 16f;
            hintTMP.color = new Color(0.86f, 0.93f, 1f);
            hintTMP.alignment = TextAlignmentOptions.Center;
            hintTMP.raycastTarget = false;

            if (dlCtrl != null)
            {
                dlCtrl.dancingLineHudPanel = dlRoot;
                dlCtrl.songHeaderText = songTMP;
                dlCtrl.countdownCenterText = cdTMP;
                dlCtrl.p1NameText = p1Name;
                dlCtrl.p1StatusText = p1Status;
                dlCtrl.p1ProgressSlider = p1Slider;
                dlCtrl.p2NameText = p2Name;
                dlCtrl.p2StatusText = p2Status;
                dlCtrl.p2ProgressSlider = p2Slider;
                dlCtrl.controlHintText = hintTMP;
            }

            dlRoot.SetActive(false);
        }

        private static void BuildDancingLinePlayerCard(
            Transform parent,
            string cardName,
            string nameObjName,
            string statusObjName,
            string sliderObjName,
            Vector2 topAnchor,
            Vector2 anchoredPos,
            string defaultName,
            Color accentColor,
            out TMP_Text nameTMP,
            out TMP_Text statusTMP,
            out Slider progressSlider)
        {
            GameObject card = new GameObject(cardName, typeof(RectTransform));
            card.transform.SetParent(parent, false);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = topAnchor;
            crt.anchorMax = topAnchor;
            crt.pivot = topAnchor;
            crt.anchoredPosition = anchoredPos;
            crt.sizeDelta = new Vector2(430f, 98f);
            Image bg = card.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.06f, 0.14f, 0.80f);
            bg.raycastTarget = false;

            GameObject nameObj = new GameObject(nameObjName, typeof(RectTransform));
            nameObj.transform.SetParent(card.transform, false);
            RectTransform nrt = nameObj.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(1f, 1f);
            nrt.pivot = new Vector2(0.5f, 1f);
            nrt.offsetMin = new Vector2(16f, -34f);
            nrt.offsetMax = new Vector2(-16f, -8f);
            TextMeshProUGUI nTMP = nameObj.AddComponent<TextMeshProUGUI>();
            nTMP.text = defaultName;
            nTMP.fontSize = 20f;
            nTMP.fontStyle = FontStyles.Bold;
            nTMP.color = accentColor;
            nTMP.alignment = TextAlignmentOptions.Left;
            nTMP.raycastTarget = false;
            nameTMP = nTMP;

            GameObject statObj = new GameObject(statusObjName, typeof(RectTransform));
            statObj.transform.SetParent(card.transform, false);
            RectTransform srt = statObj.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 1f);
            srt.anchorMax = new Vector2(1f, 1f);
            srt.pivot = new Vector2(0.5f, 1f);
            srt.offsetMin = new Vector2(16f, -64f);
            srt.offsetMax = new Vector2(-16f, -36f);
            TextMeshProUGUI sTMP = statObj.AddComponent<TextMeshProUGUI>();
            sTMP.text = "SKOR: 0  |  x1  |  0%  |  ◆ 0";
            sTMP.fontSize = 17f;
            sTMP.fontStyle = FontStyles.Bold;
            sTMP.color = Color.white;
            sTMP.alignment = TextAlignmentOptions.Left;
            sTMP.raycastTarget = false;
            statusTMP = sTMP;

            GameObject sliderObj = new GameObject(sliderObjName, typeof(RectTransform));
            sliderObj.transform.SetParent(card.transform, false);
            RectTransform slrt = sliderObj.GetComponent<RectTransform>();
            slrt.anchorMin = new Vector2(0f, 0f);
            slrt.anchorMax = new Vector2(1f, 0f);
            slrt.pivot = new Vector2(0.5f, 0f);
            slrt.offsetMin = new Vector2(16f, 12f);
            slrt.offsetMax = new Vector2(-16f, 26f);

            Image trackImg = sliderObj.AddComponent<Image>();
            trackImg.color = new Color(0.14f, 0.18f, 0.28f, 0.9f);
            trackImg.raycastTarget = false;

            Slider sl = sliderObj.AddComponent<Slider>();
            sl.interactable = false;
            sl.minValue = 0f;
            sl.maxValue = 1f;
            sl.value = 0f;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform));
            fillObj.transform.SetParent(sliderObj.transform, false);
            RectTransform frt = fillObj.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = accentColor;
            fillImg.raycastTarget = false;
            sl.fillRect = frt;
            progressSlider = sl;
        }

        public static Sprite LoadUISprite(string path)
        {
            Sprite sp = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sp != null) return sp;

            Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(path);
            if (subAssets != null)
            {
                foreach (var obj in subAssets)
                {
                    if (obj is Sprite s) return s;
                }
            }
            return null;
        }

        public static GameObject CreatePauseOverlayPrefab()
        {
            EnsureDirectories();
            string path = "Assets/Resources/PauseOverlayPrefab.prefab";
            GameObject root = new GameObject("PauseOverlayRoot", typeof(RectTransform));
            SetupPauseMenuUI(root);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            DestroyImmediate(root);
            return prefab;
        }

        public static GameObject CreateOptionsOverlayPrefab()
        {
            string path = "Assets/Resources/OptionsOverlayPrefab.prefab";
            GameObject canvasObj = BuildOptionsOverlayCanvasObject(true);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(canvasObj, path);
            DestroyImmediate(canvasObj);
            return prefab;
        }

        public static GameObject BuildOptionsOverlayCanvasObject(bool includeLobbyButton)
        {
            CyberSpriteSlicer.OptimizeAll();

            Sprite frameSprite = LoadUISprite("Assets/UI/UI-cyber- gede(ga make glowing.png");
            Sprite pillSprite = LoadUISprite("Assets/UI/UI-cyber-panjang.png");
            Sprite boxSprite = LoadUISprite("Assets/UI/UI-cyber-kotak.png");
            Sprite settingSprite = LoadUISprite("Assets/UI/UI-cyber-setting.png");
            Sprite exitSprite = LoadUISprite("Assets/UI/UI-cyber-exit.png");

            GameObject canvasObj = new GameObject("OptionsOverlayCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 200;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            OptionsPanelUI optUI = canvasObj.AddComponent<OptionsPanelUI>();

            // 1. Option Button (visible in Lobby, hidden/omitted in GameScene until Game Over)
            GameObject lobbyBtnObj = new GameObject("LobbyOptionButton", typeof(RectTransform));
            lobbyBtnObj.transform.SetParent(canvasObj.transform, false);
            RectTransform lbrt = lobbyBtnObj.GetComponent<RectTransform>();
            lbrt.anchorMin = new Vector2(1f, 1f);
            lbrt.anchorMax = new Vector2(1f, 1f);
            lbrt.pivot = new Vector2(1f, 1f);
            lbrt.anchoredPosition = new Vector2(-478f, -24f);
            lbrt.sizeDelta = new Vector2(54f, 54f);

            Image lobbyBtnImg = lobbyBtnObj.AddComponent<Image>();
            if (settingSprite != null)
            {
                lobbyBtnImg.sprite = settingSprite;
                lobbyBtnImg.preserveAspect = true;
                lobbyBtnImg.color = Color.white;
            }
            else
            {
                lobbyBtnImg.color = new Color(0.18f, 0.22f, 0.30f, 0.95f);
            }
            Button lobbyBtn = lobbyBtnObj.AddComponent<Button>();
            optUI.lobbyOptionButton = lobbyBtn;

            GameObject lobbyLblObj = new GameObject("Text (TMP)", typeof(RectTransform));
            lobbyLblObj.transform.SetParent(lobbyBtnObj.transform, false);
            TextMeshProUGUI lobbyLbl = lobbyLblObj.AddComponent<TextMeshProUGUI>();
            lobbyLbl.text = "";
            lobbyLbl.fontSize = 18f;
            lobbyLbl.fontStyle = FontStyles.Bold;
            lobbyLbl.color = Color.white;
            lobbyLbl.alignment = TextAlignmentOptions.Center;
            RectTransform llrt = lobbyLblObj.GetComponent<RectTransform>();
            llrt.anchorMin = Vector2.zero;
            llrt.anchorMax = Vector2.one;
            llrt.sizeDelta = Vector2.zero;
            lobbyBtnObj.SetActive(includeLobbyButton);

            // 2. Backdrop
            GameObject backdropObj = new GameObject("OptionsBackdrop", typeof(RectTransform));
            backdropObj.transform.SetParent(canvasObj.transform, false);
            RectTransform bdrt = backdropObj.GetComponent<RectTransform>();
            bdrt.anchorMin = Vector2.zero;
            bdrt.anchorMax = Vector2.one;
            bdrt.sizeDelta = Vector2.zero;
            Image bdImg = backdropObj.AddComponent<Image>();
            bdImg.color = new Color(0.02f, 0.04f, 0.09f, 0.78f);
            optUI.optionsBackdrop = backdropObj;

            // 3. Main Options Modal (9-sliced cyber frame)
            GameObject modalObj = new GameObject("OptionsModal", typeof(RectTransform));
            modalObj.transform.SetParent(backdropObj.transform, false);
            RectTransform mrt = modalObj.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = Vector2.zero;
            mrt.sizeDelta = new Vector2(680f, 480f);

            Image modalImg = modalObj.AddComponent<Image>();
            if (frameSprite != null)
            {
                modalImg.sprite = frameSprite;
                modalImg.type = frameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                modalImg.pixelsPerUnitMultiplier = 4.2f;
                modalImg.color = Color.white;
            }
            else
            {
                modalImg.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);
            }
            optUI.optionsPanel = modalObj;

            // Title
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform));
            titleObj.transform.SetParent(modalObj.transform, false);
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.text = "SETTINGS";
            titleTMP.fontSize = 36f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = new Color(0.36f, 0.94f, 0.88f);
            titleTMP.alignment = TextAlignmentOptions.Center;
            RectTransform trt = titleObj.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(0f, 178f);
            trt.sizeDelta = new Vector2(400f, 50f);

            // Top-Right Close Button
            Button closeBtn = CreateSimpleButton(modalObj.transform, "CloseButton", new Vector2(280f, 178f), new Vector2(46f, 46f), new Color(0.75f, 0.25f, 0.25f), "", 20f, out _, exitSprite, null);
            optUI.closeButton = closeBtn;

            // Row 1: BGM Slider
            CreateOptionSliderRow(modalObj.transform, "BGMRow", new Vector2(0f, 92f), "MUSIK (BGM)", boxSprite, out Slider bgmSlider, out TMP_Text bgmValText);
            optUI.bgmSlider = bgmSlider;
            optUI.bgmValueText = bgmValText;

            // Row 2: SFX Slider
            CreateOptionSliderRow(modalObj.transform, "SFXRow", new Vector2(0f, 22f), "EFEK SUARA", boxSprite, out Slider sfxSlider, out TMP_Text sfxValText);
            optUI.sfxSlider = sfxSlider;
            optUI.sfxValueText = sfxValText;

            // Row 3: Mute Toggle Button
            GameObject muteLabelObj = new GameObject("MuteLabel", typeof(RectTransform));
            muteLabelObj.transform.SetParent(modalObj.transform, false);
            TextMeshProUGUI muteLbl = muteLabelObj.AddComponent<TextMeshProUGUI>();
            muteLbl.text = "SUARA GAME";
            muteLbl.fontSize = 21f;
            muteLbl.fontStyle = FontStyles.Bold;
            muteLbl.color = Color.white;
            muteLbl.alignment = TextAlignmentOptions.Left;
            RectTransform mlrt = muteLabelObj.GetComponent<RectTransform>();
            mlrt.anchoredPosition = new Vector2(-180f, -56f);
            mlrt.sizeDelta = new Vector2(210f, 40f);

            Button muteBtn = CreateSimpleButton(modalObj.transform, "MuteButton", new Vector2(105f, -56f), new Vector2(250f, 50f), Color.white, "AUDIO: AKTIF", 19f, out TMP_Text muteBtnTxt, pillSprite, null);
            optUI.muteButton = muteBtn;
            optUI.muteButtonText = muteBtnTxt;

            // Row 4: Fullscreen + Save & Close Buttons
            Button fsBtn = CreateSimpleButton(modalObj.transform, "FullscreenButton", new Vector2(-142f, -152f), new Vector2(255f, 54f), Color.white, "LAYAR: FULLSCREEN", 18f, out TMP_Text fsBtnTxt, pillSprite, settingSprite);
            optUI.fullscreenButton = fsBtn;
            optUI.fullscreenButtonText = fsBtnTxt;

            Button saveBtn = CreateSimpleButton(modalObj.transform, "SaveCloseButton", new Vector2(142f, -152f), new Vector2(255f, 54f), Color.white, "SIMPAN & TUTUP", 18f, out _, pillSprite, LoadUISprite("Assets/UI/UI-cyber-play.png"));
            optUI.saveCloseButton = saveBtn;

            backdropObj.SetActive(false);
            return canvasObj;
        }

        private static Button CreateSimpleButton(Transform parent, string name, Vector2 anchoredPos, Vector2 size, Color bgColor, string label, float fontSize, out TMP_Text labelTMP, Sprite slicedSprite = null, Sprite iconSprite = null)
        {
            GameObject btnObj = new GameObject(name, typeof(RectTransform));
            btnObj.transform.SetParent(parent, false);
            RectTransform brt = btnObj.GetComponent<RectTransform>();
            brt.anchoredPosition = anchoredPos;
            brt.sizeDelta = size;

            Image bgImg = btnObj.AddComponent<Image>();
            if (slicedSprite != null)
            {
                bgImg.sprite = slicedSprite;
                bgImg.type = slicedSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                bgImg.pixelsPerUnitMultiplier = 6f;
                bgImg.preserveAspect = (slicedSprite.border == Vector4.zero);
                bgImg.color = Color.white;
            }
            else
            {
                bgImg.color = bgColor;
            }
            Button btn = btnObj.AddComponent<Button>();

            if (iconSprite != null && slicedSprite != null)
            {
                GameObject icObj = new GameObject("Icon", typeof(RectTransform));
                icObj.transform.SetParent(btnObj.transform, false);
                Image icImg = icObj.AddComponent<Image>();
                icImg.sprite = iconSprite;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
                RectTransform irt = icObj.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 0.5f);
                irt.anchorMax = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(size.y * 0.52f, 0f);
                irt.sizeDelta = new Vector2(size.y * 0.54f, size.y * 0.54f);
            }

            GameObject txtObj = new GameObject("Text (TMP)", typeof(RectTransform));
            txtObj.transform.SetParent(btnObj.transform, false);
            labelTMP = txtObj.AddComponent<TextMeshProUGUI>();
            labelTMP.text = label;
            labelTMP.fontSize = fontSize;
            labelTMP.fontStyle = FontStyles.Bold;
            labelTMP.color = Color.white;
            labelTMP.alignment = TextAlignmentOptions.Center;
            labelTMP.raycastTarget = false;
            if (iconSprite != null && slicedSprite != null)
            {
                labelTMP.margin = new Vector4(size.y * 0.42f, 0f, 4f, 0f);
            }

            RectTransform trt = txtObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.sizeDelta = Vector2.zero;

            return btn;
        }

        private static void CreateOptionSliderRow(Transform parent, string name, Vector2 pos, string label, Sprite handleSprite, out Slider slider, out TMP_Text valueTMP)
        {
            GameObject row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rrt = row.GetComponent<RectTransform>();
            rrt.anchoredPosition = pos;
            rrt.sizeDelta = new Vector2(560f, 48f);

            GameObject lblObj = new GameObject("Label", typeof(RectTransform));
            lblObj.transform.SetParent(row.transform, false);
            TextMeshProUGUI lbl = lblObj.AddComponent<TextMeshProUGUI>();
            lbl.text = label;
            lbl.fontSize = 22f;
            lbl.fontStyle = FontStyles.Bold;
            lbl.color = Color.white;
            lbl.alignment = TextAlignmentOptions.Left;
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchoredPosition = new Vector2(-180f, 0f);
            lrt.sizeDelta = new Vector2(190f, 40f);

            GameObject sliderObj = new GameObject("Slider", typeof(RectTransform));
            sliderObj.transform.SetParent(row.transform, false);
            RectTransform srt = sliderObj.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(50f, 0f);
            srt.sizeDelta = new Vector2(230f, 24f);

            slider = sliderObj.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;

            // Track Background
            GameObject bgObj = new GameObject("Background", typeof(RectTransform));
            bgObj.transform.SetParent(sliderObj.transform, false);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.1f, 0.2f, 0.95f);
            RectTransform bgrt = bgObj.GetComponent<RectTransform>();
            bgrt.anchorMin = Vector2.zero;
            bgrt.anchorMax = Vector2.one;
            bgrt.sizeDelta = Vector2.zero;

            // Fill Area
            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderObj.transform, false);
            RectTransform fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = Vector2.zero;
            fart.anchorMax = Vector2.one;
            fart.sizeDelta = Vector2.zero;

            GameObject fillObj = new GameObject("Fill", typeof(RectTransform));
            fillObj.transform.SetParent(fillArea.transform, false);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = new Color(0f, 0.88f, 1f);
            RectTransform frt = fillObj.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.sizeDelta = Vector2.zero;
            slider.fillRect = frt;

            // Handle Slide Area
            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderObj.transform, false);
            RectTransform hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = Vector2.zero;
            hart.anchorMax = Vector2.one;
            hart.sizeDelta = Vector2.zero;

            GameObject handleObj = new GameObject("Handle", typeof(RectTransform));
            handleObj.transform.SetParent(handleArea.transform, false);
            Image handleImg = handleObj.AddComponent<Image>();
            if (handleSprite != null)
            {
                handleImg.sprite = handleSprite;
                handleImg.preserveAspect = true;
            }
            else
            {
                handleImg.color = Color.white;
            }
            RectTransform hrt = handleObj.GetComponent<RectTransform>();
            hrt.sizeDelta = new Vector2(30f, 30f);
            slider.handleRect = hrt;
            slider.targetGraphic = handleImg;

            // Value Percentage Text
            GameObject valObj = new GameObject("ValueText", typeof(RectTransform));
            valObj.transform.SetParent(row.transform, false);
            valueTMP = valObj.AddComponent<TextMeshProUGUI>();
            valueTMP.text = "50%";
            valueTMP.fontSize = 21f;
            valueTMP.fontStyle = FontStyles.Bold;
            valueTMP.color = new Color(0f, 0.95f, 1f);
            valueTMP.alignment = TextAlignmentOptions.Right;
            RectTransform vrt = valObj.GetComponent<RectTransform>();
            vrt.anchoredPosition = new Vector2(225f, 0f);
            vrt.sizeDelta = new Vector2(85f, 40f);
        }

        private static void SetupPauseMenuUI(GameObject canvasObj)
        {
            if (canvasObj == null) return;

            CyberSpriteSlicer.OptimizeAll();

            Transform oldBtn = canvasObj.transform.Find("PauseButton");
            if (oldBtn != null) DestroyImmediate(oldBtn.gameObject);
            Transform oldBd = canvasObj.transform.Find("PauseMenuBackdrop");
            if (oldBd != null) DestroyImmediate(oldBd.gameObject);

            GamePauseUI pauseUI = canvasObj.GetComponent<GamePauseUI>();
            if (pauseUI == null) pauseUI = canvasObj.AddComponent<GamePauseUI>();

            Sprite frameSprite = LoadUISprite("Assets/UI/UI-cyber- gede(ga make glowing.png");
            Sprite pillSprite = LoadUISprite("Assets/UI/UI-cyber-panjang.png");
            Sprite boxSprite = LoadUISprite("Assets/UI/UI-cyber-kotak.png");
            Sprite playIcon = LoadUISprite("Assets/UI/UI-cyber-play.png");
            Sprite settingIcon = LoadUISprite("Assets/UI/UI-cyber-setting.png");
            Sprite exitIcon = LoadUISprite("Assets/UI/UI-cyber-exit.png");

            // 1. HUD Pause Button using Assets/UI/UI-cyber-panjang.png + crisp neon || bars
            Button pauseBtn = CreateSimpleButton(
                canvasObj.transform,
                "PauseButton",
                Vector2.zero,
                new Vector2(166f, 48f),
                new Color(0.10f, 0.16f, 0.30f, 0.92f),
                "PAUSE",
                17f,
                out TMP_Text pauseBtnTxt,
                pillSprite,
                null
            );
            if (pauseBtnTxt != null)
            {
                pauseBtnTxt.margin = new Vector4(26f, 0f, 4f, 0f);
            }
            AddCyberPauseBarsIcon(pauseBtn.transform, boxSprite);

            RectTransform pbrt = pauseBtn.GetComponent<RectTransform>();
            pbrt.anchorMin = new Vector2(0f, 1f);
            pbrt.anchorMax = new Vector2(0f, 1f);
            pbrt.pivot = new Vector2(0f, 1f);
            pbrt.anchoredPosition = new Vector2(24f, -22f);
            pauseUI.pauseButton = pauseBtn;
            pauseUI.pauseButtonText = pauseBtnTxt;

            // 2. Dim Backdrop
            GameObject backdrop = new GameObject("PauseMenuBackdrop", typeof(RectTransform));
            backdrop.transform.SetParent(canvasObj.transform, false);
            RectTransform bdrt = backdrop.GetComponent<RectTransform>();
            bdrt.anchorMin = Vector2.zero;
            bdrt.anchorMax = Vector2.one;
            bdrt.sizeDelta = Vector2.zero;
            Image bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.02f, 0.04f, 0.09f, 0.76f);
            pauseUI.pauseBackdrop = backdrop;

            // 3. Cyber Pause Modal framed with UI-cyber- gede(ga make glowing.png
            GameObject panel = new GameObject("PauseMenuModal", typeof(RectTransform));
            panel.transform.SetParent(backdrop.transform, false);
            RectTransform prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(640f, 490f);

            Image panelBg = panel.AddComponent<Image>();
            if (frameSprite != null)
            {
                panelBg.sprite = frameSprite;
                panelBg.type = frameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                panelBg.pixelsPerUnitMultiplier = 4.2f;
                panelBg.color = Color.white;
            }
            else
            {
                panelBg.color = new Color(0.09f, 0.12f, 0.20f, 0.96f);
            }
            pauseUI.pausePanel = panel;

            // Top-Right Close Button using UI-cyber-exit.png (matches OptionsModal)
            pauseUI.closeButton = CreateSimpleButton(
                panel.transform,
                "PauseCloseButton",
                new Vector2(266f, 184f),
                new Vector2(46f, 46f),
                new Color(0.75f, 0.25f, 0.25f),
                "",
                20f,
                out _,
                exitIcon,
                null
            );

            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform));
            titleObj.transform.SetParent(panel.transform, false);
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.text = "PAUSE";
            titleTMP.fontSize = 36f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = new Color(0.36f, 0.94f, 1f);
            titleTMP.alignment = TextAlignmentOptions.Center;
            RectTransform trt = titleObj.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(0f, 184f);
            trt.sizeDelta = new Vector2(460f, 48f);
            pauseUI.titleText = titleTMP;

            GameObject subObj = new GameObject("SubtitleText", typeof(RectTransform));
            subObj.transform.SetParent(panel.transform, false);
            TextMeshProUGUI subTMP = subObj.AddComponent<TextMeshProUGUI>();
            subTMP.text = "Permainan dijeda.";
            subTMP.fontSize = 19f;
            subTMP.fontStyle = FontStyles.Bold;
            subTMP.color = new Color(0.84f, 0.92f, 1f);
            subTMP.alignment = TextAlignmentOptions.Center;
            subTMP.textWrappingMode = TextWrappingModes.Normal;
            RectTransform srt = subObj.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, 114f);
            srt.sizeDelta = new Vector2(540f, 72f);
            pauseUI.subtitleText = subTMP;

            pauseUI.resumeButton = CreateSimpleButton(panel.transform, "ResumeButton", new Vector2(0f, 12f), new Vector2(380f, 56f), Color.white, "RESUME", 20f, out _, pillSprite, playIcon);
            pauseUI.optionButton = CreateSimpleButton(panel.transform, "OptionButton", new Vector2(0f, -66f), new Vector2(380f, 56f), Color.white, "OPTION", 20f, out _, pillSprite, settingIcon);
            pauseUI.exitButton = CreateSimpleButton(panel.transform, "ExitMenuButton", new Vector2(0f, -144f), new Vector2(380f, 56f), Color.white, "MAIN MENU", 20f, out _, pillSprite, exitIcon);

            backdrop.SetActive(false);
        }

        private static void AddCyberPauseBarsIcon(Transform buttonParent, Sprite boxSprite)
        {
            GameObject badge = new GameObject("PauseIconBadge", typeof(RectTransform));
            badge.transform.SetParent(buttonParent, false);
            RectTransform brt = badge.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(26f, 0f);
            brt.sizeDelta = new Vector2(28f, 28f);

            if (boxSprite != null)
            {
                Image boxImg = badge.AddComponent<Image>();
                boxImg.sprite = boxSprite;
                boxImg.type = boxSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                boxImg.pixelsPerUnitMultiplier = 6f;
                boxImg.color = Color.white;
                boxImg.raycastTarget = false;
            }

            for (int i = 0; i < 2; i++)
            {
                GameObject bar = new GameObject(i == 0 ? "PauseBarLeft" : "PauseBarRight", typeof(RectTransform));
                bar.transform.SetParent(badge.transform, false);
                RectTransform barRt = bar.GetComponent<RectTransform>();
                barRt.anchoredPosition = new Vector2(i == 0 ? -4f : 4f, 0f);
                barRt.sizeDelta = new Vector2(4f, 14f);
                Image barImg = bar.AddComponent<Image>();
                barImg.color = new Color(0.36f, 0.96f, 1f, 1f);
                barImg.raycastTarget = false;
            }
        }

        private static void SetupGameOverModal(GameObject canvasObj, GameManager gm)
        {
            Sprite frameSprite = LoadUISprite("Assets/UI/UI-cyber- gede(ga make glowing.png");
            Sprite pillSprite = LoadUISprite("Assets/UI/UI-cyber-panjang.png");
            Sprite restartIcon = LoadUISprite("Assets/UI/UI-cyber-restart.png");
            Sprite settingIcon = LoadUISprite("Assets/UI/UI-cyber-setting.png");
            Sprite exitIcon = LoadUISprite("Assets/UI/UI-cyber-exit.png");

            GameObject goPanel = new GameObject("GameOverModal");
            goPanel.transform.SetParent(canvasObj.transform, false);
            RectTransform gort = goPanel.AddComponent<RectTransform>();
            gort.anchorMin = new Vector2(0.5f, 0.5f);
            gort.anchorMax = new Vector2(0.5f, 0.5f);
            gort.pivot = new Vector2(0.5f, 0.5f);
            gort.anchoredPosition = Vector2.zero;
            gort.sizeDelta = new Vector2(720f, 580f);

            Image goBg = goPanel.AddComponent<Image>();
            if (frameSprite != null)
            {
                goBg.sprite = frameSprite;
                goBg.type = frameSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                goBg.pixelsPerUnitMultiplier = 4.2f;
                goBg.color = Color.white;
            }
            else
            {
                goBg.color = new Color(0.10f, 0.12f, 0.16f, 0.95f);
            }

            GameOverUI goUI = goPanel.AddComponent<GameOverUI>();
            goUI.panel = goPanel;
            gm.gameOverUI = goUI;

            // Title
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(goPanel.transform, false);
            TextMeshProUGUI titleTMP = titleObj.AddComponent<TextMeshProUGUI>();
            titleTMP.text = "GAME OVER";
            titleTMP.fontSize = 38f;
            titleTMP.enableAutoSizing = true;
            titleTMP.fontSizeMin = 24f;
            titleTMP.fontSizeMax = 38f;
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.color = new Color(1f, 0.28f, 0.25f);
            titleTMP.alignment = TextAlignmentOptions.Center;
            RectTransform trt = titleObj.GetComponent<RectTransform>();
            trt.anchoredPosition = new Vector2(0f, 218f);
            trt.sizeDelta = new Vector2(640f, 52f);
            goUI.titleText = titleTMP;

            // Mode / Killer Text
            GameObject killerObj = new GameObject("KillerText");
            killerObj.transform.SetParent(goPanel.transform, false);
            TextMeshProUGUI killerTMP = killerObj.AddComponent<TextMeshProUGUI>();
            killerTMP.text = "Dikalahkan oleh: Tron Bot";
            killerTMP.fontSize = 21f;
            killerTMP.enableAutoSizing = true;
            killerTMP.fontSizeMin = 15f;
            killerTMP.fontSizeMax = 21f;
            killerTMP.fontStyle = FontStyles.Bold;
            killerTMP.color = Color.white;
            killerTMP.alignment = TextAlignmentOptions.Center;
            RectTransform krt = killerObj.GetComponent<RectTransform>();
            krt.anchoredPosition = new Vector2(0f, 162f);
            krt.sizeDelta = new Vector2(640f, 34f);
            goUI.killerText = killerTMP;

            // Multi-line Stats Text Container (generous height above buttons)
            GameObject statsObj = new GameObject("StatsText");
            statsObj.transform.SetParent(goPanel.transform, false);
            TextMeshProUGUI statsTMP = statsObj.AddComponent<TextMeshProUGUI>();
            statsTMP.text = "Total Kills: 0";
            statsTMP.fontSize = 19f;
            statsTMP.enableAutoSizing = true;
            statsTMP.fontSizeMin = 14f;
            statsTMP.fontSizeMax = 19f;
            statsTMP.lineSpacing = 6f;
            statsTMP.textWrappingMode = TextWrappingModes.Normal;
            statsTMP.color = new Color(0.55f, 0.90f, 1.0f);
            statsTMP.alignment = TextAlignmentOptions.Center;
            RectTransform srt = statsObj.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, 62f);
            srt.sizeDelta = new Vector2(620f, 148f);
            goUI.statsText = statsTMP;

            // Sliced Cyber Buttons safely placed below stats box
            Sprite playIcon = LoadUISprite("Assets/UI/UI-cyber-play.png");
            goUI.respawnButton = CreateSimpleButton(goPanel.transform, "RespawnButton", new Vector2(0f, -62f), new Vector2(380f, 52f), new Color(0.18f, 0.58f, 0.35f), "RESTART", 20f, out _, pillSprite, restartIcon);
            goUI.spectateButton = CreateSimpleButton(goPanel.transform, "SpectateButton", new Vector2(0f, -62f), new Vector2(380f, 52f), new Color(0.16f, 0.52f, 0.72f), "SPECTATE", 20f, out _, pillSprite, playIcon);
            goUI.spectateButton.gameObject.SetActive(false);

            goUI.optionButton = CreateSimpleButton(goPanel.transform, "OptionButton", new Vector2(0f, -132f), new Vector2(380f, 52f), new Color(0.22f, 0.42f, 0.70f), "OPTION", 20f, out _, pillSprite, settingIcon);
            goUI.exitButton = CreateSimpleButton(goPanel.transform, "ExitButton", new Vector2(0f, -202f), new Vector2(380f, 52f), new Color(0.72f, 0.24f, 0.24f), "MAIN MENU", 20f, out _, pillSprite, exitIcon);

            goPanel.SetActive(false);

            // Spectator HUD Bar (Bottom Center, shown while watching live arena in Bomb Tag)
            GameObject spectateBar = new GameObject("SpectateHUDPanel", typeof(RectTransform));
            spectateBar.transform.SetParent(canvasObj.transform, false);
            RectTransform sprt = spectateBar.GetComponent<RectTransform>();
            sprt.anchorMin = new Vector2(0.5f, 0f);
            sprt.anchorMax = new Vector2(0.5f, 0f);
            sprt.pivot = new Vector2(0.5f, 0f);
            sprt.anchoredPosition = new Vector2(0f, 24f);
            sprt.sizeDelta = new Vector2(720f, 76f);

            Image spBg = spectateBar.AddComponent<Image>();
            if (pillSprite != null)
            {
                spBg.sprite = pillSprite;
                spBg.type = pillSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
                spBg.pixelsPerUnitMultiplier = 5.5f;
                spBg.color = Color.white;
            }
            else
            {
                spBg.color = new Color(0.08f, 0.11f, 0.18f, 0.92f);
            }

            Sprite boxSprite = LoadUISprite("Assets/UI/UI-cyber-kotak.png");
            goUI.spectatePrevButton = CreateSimpleButton(spectateBar.transform, "PrevTargetButton", new Vector2(-296f, 0f), new Vector2(56f, 48f), new Color(0.2f, 0.35f, 0.55f), "<", 24f, out _, boxSprite, null);
            goUI.spectateNextButton = CreateSimpleButton(spectateBar.transform, "NextTargetButton", new Vector2(168f, 0f), new Vector2(56f, 48f), new Color(0.2f, 0.35f, 0.55f), ">", 24f, out _, boxSprite, null);
            goUI.spectateMenuButton = CreateSimpleButton(spectateBar.transform, "SpectateMenuButton", new Vector2(276f, 0f), new Vector2(126f, 46f), new Color(0.22f, 0.28f, 0.42f), "MENU", 17f, out _, pillSprite, null);

            GameObject spTxtObj = new GameObject("SpectateTargetText", typeof(RectTransform));
            spTxtObj.transform.SetParent(spectateBar.transform, false);
            TextMeshProUGUI spTMP = spTxtObj.AddComponent<TextMeshProUGUI>();
            spTMP.text = "SPECTATING: --";
            spTMP.fontSize = 18f;
            spTMP.fontStyle = FontStyles.Bold;
            spTMP.color = Color.white;
            spTMP.alignment = TextAlignmentOptions.Center;
            RectTransform strt = spTxtObj.GetComponent<RectTransform>();
            strt.anchoredPosition = new Vector2(-64f, 0f);
            strt.sizeDelta = new Vector2(390f, 58f);

            goUI.spectateHudPanel = spectateBar;
            goUI.spectateTargetText = spTMP;
            spectateBar.SetActive(false);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

            bool alreadyExists = false;
            foreach (var s in scenes)
            {
                if (s.path == scenePath)
                {
                    alreadyExists = true;
                    s.enabled = true;
                    break;
                }
            }

            if (!alreadyExists)
            {
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }

    [InitializeOnLoad]
    public static class DiepGameAutoInit
    {
        private const string NeonGameUIPrefKey = "TronGame_DancingLine_v4";
        private const string BombVisualPrefKey = "TronGame_BombVisual_v5";
        private const string VfxPrefabsKey = "TronGame_VfxPrefabs_v6";

        private static bool NeedsOverheadBombFix(GameObject prefab)
        {
            if (prefab == null) return true;
            Transform overheadBomb = prefab.transform.Find("OverheadBomb");
            if (overheadBomb == null) return true;
            Transform bombMesh = overheadBomb.Find("BombMesh");
            // Versi lama menyetel posisi lokal BombMesh ke ~ -2.308 sehingga tenggelam di bawah mobil.
            if (bombMesh == null || bombMesh.localPosition.y < -0.5f) return true;
            if (overheadBomb.Find("BombDangerLight") == null) return true;
            return false;
        }

        private static bool NeedsVfxPrefabWiring(GameObject prefab)
        {
            if (prefab == null) return true;
            TankBase tb = prefab.GetComponent<TankBase>();
            if (tb == null) return true;
            if (tb.trailSegmentPrefab == null || tb.shieldVfxPrefab == null || tb.empBombVfxPrefab == null)
                return true;
            if (tb.shieldBubble == null || tb.shieldBubble.GetComponent<TronShieldVFX>() == null)
                return true;
            return false;
        }

        private static bool GameSceneMissingVfxOrPause()
        {
            string scenePath = "Assets/Scenes/GameScene.unity";
            if (!File.Exists(scenePath)) return true;
            string yaml = File.ReadAllText(scenePath);
            return !yaml.Contains("252cd3d1156009f438a5cb30e96fd5f4")
                || !yaml.Contains("13086780605c3cf4aab19d90317aef74")
                || !yaml.Contains("a011564e0c7de2f48ae7991b48bfa476")
                || !yaml.Contains("PauseMenuBackdrop")
                || !yaml.Contains("PauseButton")
                || !yaml.Contains("PauseCloseButton");
        }

        static DiepGameAutoInit()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                if (!PlayerSettings.resizableWindow)
                {
                    PlayerSettings.resizableWindow = true;
                }

                GameObject powerUpPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PowerUpPrefab.prefab");
                GameObject playerPrefabCheck = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PlayerTank.prefab");
                bool missing3DPowerUp = (powerUpPrefab == null || powerUpPrefab.transform.Find("Visual_SpeedBoost") == null);
                bool missingOverheadBomb = (playerPrefabCheck == null || playerPrefabCheck.transform.Find("OverheadBomb") == null);
                bool missingDancingLineHud = !File.Exists("Assets/Scenes/GameScene.unity") ||
                                             !File.ReadAllText("Assets/Scenes/GameScene.unity").Contains("DancingLineHUDPanel");

                bool doneNeonReset = EditorPrefs.GetBool(NeonGameUIPrefKey, false);
                bool needOneTimeUpgrade = !doneNeonReset || missingDancingLineHud;

                if (!File.Exists("Assets/Resources/PlayerTank.prefab")
                    || !File.Exists("Assets/Resources/OptionsOverlayPrefab.prefab")
                    || !File.Exists("Assets/Scenes/GameScene.unity")
                    || !File.Exists("Assets/Materials/TronCycleChassis.mat")
                    || missing3DPowerUp
                    || missingOverheadBomb
                    || needOneTimeUpgrade)
                {
                    Debug.Log("[Tron Game] Menyiapkan Scene (Dancing Line Split Screen HUD, PhotonView ID 1 & 2, Bomb Tag, & Prefab Tron Car)...");
                    DiepGameSetup.SetupAll();
                    EditorPrefs.SetBool(NeonGameUIPrefKey, true);
                    EditorPrefs.SetBool(BombVisualPrefKey, true);
                    EditorPrefs.SetBool(VfxPrefabsKey, true);
                    return;
                }

                GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/PlayerTank.prefab");
                GameObject botPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/BotTank.prefab");
                bool missingCarModel = (playerPrefab == null || playerPrefab.transform.Find("TronCycleVisual/CarModel") == null)
                                    || (botPrefab == null || botPrefab.transform.Find("TronCycleVisual/CarModel") == null);
                bool needsBombPrefabFix = !EditorPrefs.GetBool(BombVisualPrefKey, false)
                                       || NeedsOverheadBombFix(playerPrefab)
                                       || NeedsOverheadBombFix(botPrefab);
                bool needsVfxPrefabs = !EditorPrefs.GetBool(VfxPrefabsKey, false)
                                    || NeedsVfxPrefabWiring(playerPrefab)
                                    || NeedsVfxPrefabWiring(botPrefab);

                if ((missingCarModel && (File.Exists("Assets/3D/Car Blue.fbx") || File.Exists("Assets/3D/Car Red.fbx")))
                    || needsBombPrefabFix
                    || needsVfxPrefabs)
                {
                    Debug.Log("[Tron Game] Memperbarui prefab PlayerTank & BotTank (VFX Bom EMP, Shield, Trail & 3D Bomb)...");
                    DiepGameSetup.SetupCarPrefabsOnly();
                    AssetDatabase.SaveAssets();
                    AssetDatabase.Refresh();
                    EditorPrefs.SetBool(BombVisualPrefKey, true);
                    EditorPrefs.SetBool(VfxPrefabsKey, true);
                }

                string pausePrefabPath = "Assets/Resources/PauseOverlayPrefab.prefab";
                bool needsPausePrefab = !File.Exists(pausePrefabPath)
                                     || !File.ReadAllText(pausePrefabPath).Contains("PauseCloseButton");
                if (needsPausePrefab)
                {
                    Debug.Log("[Tron Game] Membuat PauseOverlayPrefab menggunakan UI cyber dari Assets/UI...");
                    DiepGameSetup.CreatePauseOverlayPrefab();
                    AssetDatabase.SaveAssets();
                }

                if (GameSceneMissingVfxOrPause())
                {
                    Debug.Log("[Tron Game] Menautkan referensi VFX & Pause Menu UI ke GameScene...");
                    DiepGameSetup.EnsureGameSceneVfxReferences();
                    AssetDatabase.SaveAssets();
                }
            };
        }
    }
}
