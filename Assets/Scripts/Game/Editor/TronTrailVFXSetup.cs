using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DiepMultiplayer.Editor
{
    public static class TronTrailVFXSetup
    {
        private const string TrailShaderPath = "Assets/Shaders/TronTrailVFX.shader";
        private const string TrailShaderName = "Custom/URP_TronTrailVFX";
        private const string PrefabPath = "Assets/Prefabs/VFX/TronTrailVFX.prefab";
        private const string VfxScenePath = "Assets/Scenes/VFX.unity";
        private const string CarBluePath = "Assets/3D/Car Blue.fbx";
        private const string CarRedPath = "Assets/3D/Car Red.fbx";

        [MenuItem("Tron Game/5. Setup Tron Trail VFX Prefab & Scene", false, 5)]
        public static void SetupMenu()
        {
            SetupTrailVFX(true);
        }

        public static string SetupTrailVFX(bool showDialog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return "SKIPPED: Editor is in Play Mode";

            EnsureFolder("Assets", "Shaders");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets", "Prefabs");
            EnsureFolder("Assets/Prefabs", "VFX");

            if (File.Exists(TrailShaderPath))
            {
                AssetDatabase.ImportAsset(TrailShaderPath, ImportAssetOptions.ForceUpdate);
            }

            Shader trailShader = Shader.Find(TrailShaderName);
            if (trailShader == null)
            {
                Debug.LogError($"[TronTrailVFXSetup] Shader '{TrailShaderName}' not found at '{TrailShaderPath}'.");
                return "ERROR: Trail shader not found";
            }

            Color defaultCyan = new Color(0.0f, 0.95f, 1.0f, 1.0f);
            Color defaultHotCore = Color.Lerp(defaultCyan, Color.white, 0.82f);

            // 1. Create / Update persistent URP Trail Materials
            Material wallMat = CreateOrLoadMat("Assets/Materials/VFX_TronTrailWall.mat", trailShader);
            TronTrailVFX.ConfigureWallMaterial(wallMat, defaultCyan, defaultHotCore, 0f);
            EditorUtility.SetDirty(wallMat);

            Material coreMat = CreateOrLoadMat("Assets/Materials/VFX_TronTrailCore.mat", trailShader);
            TronTrailVFX.ConfigureCoreMaterial(coreMat, defaultCyan, defaultHotCore, 0f);
            EditorUtility.SetDirty(coreMat);

            Material floorMat = CreateOrLoadMat("Assets/Materials/VFX_TronTrailFloorGlow.mat", trailShader);
            TronTrailVFX.ConfigureFloorMaterial(floorMat, defaultCyan, defaultHotCore, 0f);
            EditorUtility.SetDirty(floorMat);

            // 2. Build & Save Prefab at Assets/Prefabs/VFX/TronTrailVFX.prefab
            GameObject prefabRoot = new GameObject("TronTrailVFX");
            BoxCollider col = prefabRoot.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = Vector3.zero;
            col.size = Vector3.one;

            TronTrailVFX trailVfx = prefabRoot.AddComponent<TronTrailVFX>();
            trailVfx.neonColor = defaultCyan;
            trailVfx.isBoosted = false;
            trailVfx.wallMaterial = wallMat;
            trailVfx.coreMaterial = coreMat;
            trailVfx.floorGlowMaterial = floorMat;
            trailVfx.EnsureHierarchyBuilt();

            TronTrailSegment segment = prefabRoot.AddComponent<TronTrailSegment>();
            segment.trailVfx = trailVfx;
            segment.dissolveDuration = 0.55f;

            GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);

            // 3. Auto-wire trailSegmentPrefab onto any TankBase prefabs in the project
            int wiredTankPrefabs = WireTankPrefabs(prefabAsset);

            // 4. Build Live 2-Car Tron Light-Ribbon Showcase in VFX.unity
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != VfxScenePath && File.Exists(VfxScenePath))
            {
                activeScene = EditorSceneManager.OpenScene(VfxScenePath, OpenSceneMode.Single);
            }

            // Keep ShieldShowcaseRoot in scene but hide it so the Trail circuit stage is unobstructed
            GameObject shieldRoot = GameObject.Find("ShieldShowcaseRoot");
            if (shieldRoot != null)
            {
                shieldRoot.SetActive(false);
                EditorUtility.SetDirty(shieldRoot);
            }

            // Pause EMP Bomb auto-loop so Trail showcase is clean (EMP still triggerable with 'E')
            TronEMPBombVFX empShowcase = Object.FindFirstObjectByType<TronEMPBombVFX>();
            if (empShowcase != null)
            {
                empShowcase.playOnStart = false;
                empShowcase.loopInShowcase = false;
                EditorUtility.SetDirty(empShowcase);
            }

            GameObject oldTrailShowcase = GameObject.Find("TrailShowcaseRoot");
            if (oldTrailShowcase != null) Object.DestroyImmediate(oldTrailShowcase);

            GameObject showcaseRoot = new GameObject("TrailShowcaseRoot");
            TronTrailShowcaseRunner runner = showcaseRoot.AddComponent<TronTrailShowcaseRunner>();
            runner.trailSegmentPrefab = prefabAsset;
            runner.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronSpark.mat");
            runner.isRunning = true;
            runner.trailBoostActive = false;
            runner.segmentStep = 0.50f;

            Color cyanNeon = new Color(0.0f, 0.95f, 1.0f);
            Color orangeNeon = new Color(1.0f, 0.32f, 0.0f);

            TronTrailShowcaseRunner.DemoLightCycle cyanCycle = BuildDemoCycle(
                showcaseRoot.transform,
                "TrailCycle_Cyan",
                CarBluePath,
                cyanNeon,
                runner.sparkMaterial,
                new Vector3[]
                {
                    new Vector3(-5.6f, 0f, -7.2f),
                    new Vector3( 5.6f, 0f, -7.2f),
                    new Vector3( 5.6f, 0f,  0.2f),
                    new Vector3(-5.6f, 0f,  0.2f)
                },
                11.0f,
                2.5f,
                0.30f,
                1.08f
            );

            TronTrailShowcaseRunner.DemoLightCycle orangeCycle = BuildDemoCycle(
                showcaseRoot.transform,
                "TrailCycle_Orange",
                CarRedPath,
                orangeNeon,
                runner.sparkMaterial,
                new Vector3[]
                {
                    new Vector3( 3.0f, 0f, -1.8f),
                    new Vector3(-3.0f, 0f, -1.8f),
                    new Vector3(-3.0f, 0f, -5.4f),
                    new Vector3( 3.0f, 0f, -5.4f)
                },
                9.2f,
                1.85f,
                0.30f,
                1.08f
            );

            runner.cycles = new[] { cyanCycle, orangeCycle };
            EditorUtility.SetDirty(runner);

            // Wire Showcase Controller to Focus Trail Mode
            TronVFXShowcaseController controller = Object.FindFirstObjectByType<TronVFXShowcaseController>();
            if (controller == null)
            {
                GameObject mgr = new GameObject("TronVFXShowcaseManager");
                controller = mgr.AddComponent<TronVFXShowcaseController>();
                controller.targetCamera = Camera.main;
            }
            controller.trailShowcase = runner;
            controller.focusTrailMode = true;
            controller.focusShieldMode = false;
            controller.focusEMPBombMode = false;
            controller.autoLoop = true;
            EditorUtility.SetDirty(controller);

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[TronTrailVFXSetup] Prefab saved to '{PrefabPath}' (wired {wiredTankPrefabs} Tank prefabs) and VFX.unity Trail Showcase ready!");

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Tron Trail VFX Siap!",
                    $"VFX Tron Light-Ribbon Trail berhasil dibuat di '{PrefabPath}', di-wire ke prefab kendaraan, dan dipasang pada demo sirkuit 2 mobil di VFX.unity!",
                    "OK"
                );
            }

            return $"OK | prefab={PrefabPath} | wiredTanks={wiredTankPrefabs} | scene={activeScene.path}";
        }

        private static int WireTankPrefabs(GameObject trailPrefab)
        {
            int count = 0;
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (string.IsNullOrEmpty(path) || path == PrefabPath) continue;

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) continue;

                TankBase tank = asset.GetComponent<TankBase>();
                if (tank != null && tank.trailSegmentPrefab != trailPrefab)
                {
                    tank.trailSegmentPrefab = trailPrefab;
                    EditorUtility.SetDirty(asset);
                    PrefabUtility.SavePrefabAsset(asset);
                    count++;
                }
            }
            return count;
        }

        private static TronTrailShowcaseRunner.DemoLightCycle BuildDemoCycle(
            Transform parent,
            string cycleName,
            string carAssetPath,
            Color neonColor,
            Material sparkMat,
            Vector3[] waypoints,
            float speed,
            float trailLifetime,
            float trailWidth,
            float trailHeight)
        {
            GameObject root = new GameObject(cycleName);
            root.transform.SetParent(parent, false);
            root.transform.position = waypoints[0];
            Vector3 initialDir = (waypoints[1] - waypoints[0]).normalized;
            if (initialDir.sqrMagnitude > 0.001f)
            {
                root.transform.rotation = Quaternion.LookRotation(initialDir);
            }

            // Car 3D model child preserving FBX upright orientation
            GameObject carAsset = AssetDatabase.LoadAssetAtPath<GameObject>(carAssetPath);
            if (carAsset != null)
            {
                GameObject carInst = (GameObject)PrefabUtility.InstantiatePrefab(carAsset);
                carInst.name = "CarVisual";
                carInst.transform.SetParent(root.transform, false);
                carInst.transform.localPosition = Vector3.zero;
                carInst.transform.localScale = Vector3.one * 26f;
            }

            // Rear hard-light ignition spark emitter
            GameObject sparksGo = new GameObject("RearEmitterSparksPS");
            sparksGo.transform.SetParent(root.transform, false);
            sparksGo.transform.localPosition = new Vector3(0f, 0.42f, -1.35f);
            sparksGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            ParticleSystem ps = sparksGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 1.0f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, neonColor);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 36f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 22f;
            shape.radius = 0.14f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f)
            ));

            var psRenderer = sparksGo.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.lengthScale = 2.6f;
            psRenderer.velocityScale = 0.05f;
            if (sparkMat != null) psRenderer.sharedMaterial = sparkMat;

            // Subtle rear light-ribbon emitter point light
            GameObject lightGo = new GameObject("RearEmitterLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.65f, -1.35f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = neonColor;
            l.intensity = 5.0f;
            l.range = 4.8f;
            l.shadows = LightShadows.None;

            return new TronTrailShowcaseRunner.DemoLightCycle
            {
                label = cycleName,
                vehicleRoot = root.transform,
                rearSparksPS = ps,
                rearEmitterLight = l,
                neonColor = neonColor,
                waypoints = waypoints,
                speed = speed,
                trailLifetime = trailLifetime,
                trailWidth = trailWidth,
                trailHeight = trailHeight,
                rearEmitterOffset = 1.35f
            };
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
