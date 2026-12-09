using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiepMultiplayer.Editor
{
    public static class TronShieldVFXSetup
    {
        private const string ShieldShaderPath = "Assets/Shaders/TronShieldVFX.shader";
        private const string ShieldShaderName = "Custom/URP_TronShieldVFX";
        private const string PrefabPath = "Assets/Resources/TronShieldVFX.prefab";
        private const string VfxScenePath = "Assets/Scenes/VFX.unity";
        private const string CarBluePath = "Assets/3D/Car Blue.fbx";

        [MenuItem("Tron Game/4. Setup Shield VFX Prefab & Scene", false, 4)]
        public static void SetupMenu()
        {
            SetupShieldVFX(true);
        }

        public static string SetupShieldVFX(bool showDialog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "SKIPPED: Editor is in Play Mode";

            EnsureFolder("Assets", "Shaders");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Resources");

            if (File.Exists(ShieldShaderPath))
            {
                AssetDatabase.ImportAsset(ShieldShaderPath, ImportAssetOptions.ForceUpdate);
            }

            Shader shieldShader = Shader.Find(ShieldShaderName);
            if (shieldShader == null)
            {
                Debug.LogError($"[TronShieldVFXSetup] Shader '{ShieldShaderName}' not found at '{ShieldShaderPath}'.");
                return "ERROR: Shield shader not found";
            }

            Color goldPrimary = new Color(1.0f, 0.86f, 0.12f, 1.0f);
            Color cyanSecondary = new Color(0.0f, 0.95f, 1.0f, 1.0f);

            // 1. Hex Shield Material
            Material hexMat = CreateOrLoadMat("Assets/Materials/VFX_TronShieldHex.mat", shieldShader);
            hexMat.SetColor("_BaseColor", goldPrimary);
            hexMat.SetColor("_SecondaryColor", cyanSecondary);
            hexMat.SetFloat("_EmissionStrength", 3.2f);
            hexMat.SetFloat("_CoreOpacity", 0.08f);
            hexMat.SetFloat("_BackfaceOpacity", 0.24f);
            hexMat.SetFloat("_FresnelPower", 2.8f);
            hexMat.SetFloat("_FresnelIntensity", 2.2f);
            hexMat.SetFloat("_HexScale", 10.5f);
            hexMat.SetFloat("_HexLineWidth", 0.075f);
            hexMat.SetFloat("_HexIntensity", 1.35f);
            hexMat.SetFloat("_ScanSpeed", 2.2f);
            hexMat.SetFloat("_ScanIntensity", 1.15f);
            hexMat.SetFloat("_DeployProgress", 1.0f);
            hexMat.SetFloat("_HitFlash", 0.0f);
            hexMat.SetFloat("_WarningPulse", 0.0f);
            EditorUtility.SetDirty(hexMat);

            // 2. Remove unused ring material if left over from an earlier setup
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronShieldRing.mat") != null)
            {
                AssetDatabase.DeleteAsset("Assets/Materials/VFX_TronShieldRing.mat");
            }

            Material sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronSpark.mat");

            // 3. Build & Save Prefab at Assets/Resources/TronShieldVFX.prefab
            GameObject prefabRoot = new GameObject("TronShieldVFX");
            TronShieldVFX shieldVfx = prefabRoot.AddComponent<TronShieldVFX>();
            shieldVfx.primaryColor = goldPrimary;
            shieldVfx.secondaryColor = cyanSecondary;
            shieldVfx.shellScale = new Vector3(2.45f, 1.95f, 3.75f);
            shieldVfx.shellOffset = new Vector3(0f, 0.45f, 0f);
            shieldVfx.hexShieldMaterial = hexMat;
            shieldVfx.sparkParticleMaterial = sparkMat;
            shieldVfx.EnsureHierarchyBuilt();

            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);

            // 4. Place Showcase on a 3D Tron Car in VFX.unity
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != VfxScenePath && File.Exists(VfxScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(VfxScenePath, OpenSceneMode.Single);
            }

            GameObject oldShowcase = GameObject.Find("ShieldShowcaseRoot");
            if (oldShowcase != null) Object.DestroyImmediate(oldShowcase);

            GameObject showcaseRoot = new GameObject("ShieldShowcaseRoot");
            showcaseRoot.transform.position = new Vector3(0f, 0f, -5.8f);
            showcaseRoot.transform.rotation = Quaternion.Euler(0f, 145f, 0f);

            // Car visual inside the shield so user sees exact fit around vehicle
            GameObject carAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CarBluePath);
            if (carAsset != null)
            {
                GameObject carInst = (GameObject)PrefabUtility.InstantiatePrefab(carAsset);
                carInst.name = "ShieldShowcaseCar";
                carInst.transform.SetParent(showcaseRoot.transform, false);
                carInst.transform.localPosition = Vector3.zero;
                carInst.transform.localScale = Vector3.one * 30f;
            }

            GameObject shieldGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
            shieldGo.name = "TronShieldVFX_Showcase";
            shieldGo.transform.SetParent(showcaseRoot.transform, false);
            shieldGo.transform.localPosition = Vector3.zero;
            shieldGo.transform.localRotation = Quaternion.identity;
            shieldGo.transform.localScale = Vector3.one;

            TronShieldVFX showcaseShield = shieldGo.GetComponent<TronShieldVFX>();
            EditorUtility.SetDirty(showcaseShield);

            // Pause EMP Bomb auto-loop so Shield showcase is clean (EMP still triggerable with 'E')
            TronEMPBombVFX empShowcase = Object.FindFirstObjectByType<TronEMPBombVFX>();
            if (empShowcase != null)
            {
                empShowcase.playOnStart = false;
                empShowcase.loopInShowcase = false;
                EditorUtility.SetDirty(empShowcase);
            }

            TronVFXShowcaseController controller = Object.FindFirstObjectByType<TronVFXShowcaseController>();
            if (controller == null)
            {
                GameObject mgr = new GameObject("TronVFXShowcaseManager");
                controller = mgr.AddComponent<TronVFXShowcaseController>();
                controller.targetCamera = Camera.main;
            }
            controller.shieldShowcase = showcaseShield;
            controller.focusShieldMode = true;
            controller.focusEMPBombMode = false;
            EditorUtility.SetDirty(controller);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[TronShieldVFXSetup] TronShieldVFX prefab & VFX.unity showcase ready!");

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Tron Shield VFX Siap!",
                    "VFX Hex Energy Shield berhasil dibuat di 'Assets/Resources/TronShieldVFX.prefab', dipasang pada mobil demo di VFX.unity, dan terintegrasi menggantikan ShieldBubble di TankBase.cs!",
                    "OK"
                );
            }

            return $"OK | scene={activeScene.path} | prefab={PrefabPath}";
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        private static Material CreateOrLoadMat(string path, Shader shader)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }
    }
}
