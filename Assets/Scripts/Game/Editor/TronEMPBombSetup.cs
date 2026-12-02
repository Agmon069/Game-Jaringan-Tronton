using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiepMultiplayer.Editor
{
    public static class TronEMPBombSetup
    {
        private const string ShaderPath = "Assets/Shaders/TronEMPBombVFX.shader";
        private const string ShaderName = "Custom/URP_TronEMPBombVFX";
        private const string PrefabPath = "Assets/Resources/TronEMPBombVFX.prefab";
        private const string VfxScenePath = "Assets/Scenes/VFX.unity";

        [MenuItem("Tron Game/3. Setup EMP Bomb VFX Prefab & Scene", false, 3)]
        public static void SetupMenu()
        {
            SetupEMPBombVFX(true);
        }

        public static string SetupEMPBombVFX(bool showDialog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "SKIPPED: Editor is in Play Mode";

            EnsureFolder("Assets", "Shaders");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Resources");

            if (File.Exists(ShaderPath))
            {
                AssetDatabase.ImportAsset(ShaderPath, ImportAssetOptions.ForceUpdate);
            }

            Shader empShader = Shader.Find(ShaderName);
            if (empShader == null)
            {
                Debug.LogError($"[TronEMPBombSetup] Shader '{ShaderName}' not found at '{ShaderPath}'.");
                return "ERROR: Shader not found";
            }

            Material domeMat = CreateOrUpdateMat("Assets/Materials/VFX_EMPDome.mat", empShader, 0f, 3.6f, 20f);
            Material shockwaveMat = CreateOrUpdateMat("Assets/Materials/VFX_EMPShockwave.mat", empShader, 1f, 4.8f, 18f);
            Material spireMat = CreateOrUpdateMat("Assets/Materials/VFX_EMPSpire.mat", empShader, 2f, 4.4f, 18f);
            Material ionMat = CreateOrUpdateMat("Assets/Materials/VFX_EMPIonParticle.mat", empShader, 3f, 4.5f, 18f);
            Material voxelMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronVoxel.mat");
            if (voxelMat == null) voxelMat = ionMat;

            // Build & save Prefab at Assets/Resources/TronEMPBombVFX.prefab
            GameObject prefabRoot = new GameObject("TronEMPBombVFX");
            TronEMPBombVFX vfx = prefabRoot.AddComponent<TronEMPBombVFX>();
            vfx.primaryColor = new Color(0.95f, 0.18f, 0.90f);
            vfx.secondaryColor = new Color(0.0f, 0.95f, 1.0f);
            vfx.maxRadius = 15f;
            vfx.duration = 0.85f;
            vfx.playOnStart = true;
            vfx.loopInShowcase = false;
            vfx.autoDestroyWhenFinished = false;
            vfx.playSound = true;

            vfx.domeMaterial = domeMat;
            vfx.shockwaveMaterial = shockwaveMat;
            vfx.spireMaterial = spireMat;
            vfx.ionParticleMaterial = ionMat;
            vfx.voxelShardMaterial = voxelMat;
            vfx.EnsureHierarchyBuilt();

            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);

            // Place in VFX.unity (preserving user's current scene layout)
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != VfxScenePath && File.Exists(VfxScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(VfxScenePath, OpenSceneMode.Single);
            }

            GameObject existing = GameObject.Find("TronEMPBombVFX_Showcase");
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            GameObject showcaseGo = (GameObject)PrefabUtility.InstantiatePrefab(prefabAsset);
            showcaseGo.name = "TronEMPBombVFX_Showcase";
            showcaseGo.transform.position = new Vector3(0f, 0.15f, -2.5f);
            showcaseGo.transform.rotation = Quaternion.identity;

            TronEMPBombVFX showcaseVfx = showcaseGo.GetComponent<TronEMPBombVFX>();
            showcaseVfx.primaryColor = new Color(0.95f, 0.18f, 0.90f);
            showcaseVfx.secondaryColor = new Color(0.0f, 0.95f, 1.0f);
            showcaseVfx.maxRadius = 15f;
            showcaseVfx.duration = 0.85f;
            showcaseVfx.playOnStart = true;
            showcaseVfx.loopInShowcase = true;
            showcaseVfx.loopInterval = 2.4f;
            showcaseVfx.playSound = false;
            EditorUtility.SetDirty(showcaseVfx);

            TronVFXShowcaseController controller = Object.FindFirstObjectByType<TronVFXShowcaseController>();
            if (controller == null)
            {
                GameObject mgr = new GameObject("TronVFXShowcaseManager");
                controller = mgr.AddComponent<TronVFXShowcaseController>();
                controller.targetCamera = Camera.main;
            }
            controller.empBombShowcase = showcaseVfx;
            controller.focusEMPBombMode = true;
            controller.autoLoop = true;
            EditorUtility.SetDirty(controller);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[TronEMPBombSetup] TronEMPBombVFX prefab & VFX.unity showcase ready!");

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Tron EMP Bomb VFX Siap!",
                    "Prefab 'Assets/Resources/TronEMPBombVFX.prefab' berhasil dibuat dan dipasang di scene VFX.unity (menggantikan EMPShockwave di TankBase.cs).\nTekan Play untuk melihat ledakan EMP Bomb!",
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

        private static Material CreateOrUpdateMat(string path, Shader shader, float mode, float emissionStrength, float gridDensity)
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

            mat.SetColor("_BaseColor", new Color(0.95f, 0.18f, 0.90f, 1.0f));
            mat.SetColor("_SecondaryColor", new Color(0.0f, 0.95f, 1.0f, 1.0f));
            mat.SetFloat("_Mode", mode);
            mat.SetFloat("_EmissionStrength", emissionStrength);
            mat.SetFloat("_GridDensity", gridDensity);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
