using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    public class TronTrailVFX : MonoBehaviour
    {
        public class MaterialSet
        {
            public Material wallMat;
            public Material coreMat;
            public Material floorMat;

            public void DestroyAll()
            {
                if (wallMat != null) { Object.Destroy(wallMat); wallMat = null; }
                if (coreMat != null) { Object.Destroy(coreMat); coreMat = null; }
                if (floorMat != null) { Object.Destroy(floorMat); floorMat = null; }
            }
        }

        [Header("Tron Trail Colors")]
        public Color neonColor = new Color(0.0f, 0.95f, 1.0f);
        public bool isBoosted = false;

        [Header("Materials (Assigned on Prefab or Auto-Created)")]
        public Material wallMaterial;
        public Material coreMaterial;
        public Material floorGlowMaterial;

        [Header("Hierarchy References")]
        public Transform lightWallBody;
        public Transform coreLaserCrest;
        public Transform floorReflectionGlow;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int CoreColorId = Shader.PropertyToID("_CoreColor");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");
        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
        private static readonly int WallOpacityId = Shader.PropertyToID("_WallOpacity");
        private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
        private static readonly int GridDensityId = Shader.PropertyToID("_GridDensity");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int BoostedId = Shader.PropertyToID("_Boosted");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");

        private static readonly Dictionary<PrimitiveType, Mesh> CachedMeshes = new Dictionary<PrimitiveType, Mesh>();

        private Material _dissolveWallMat;
        private Material _dissolveCoreMat;
        private Material _dissolveFloorMat;
        private bool _usingDissolveInstances = false;
        private float _currentFade = 1f;

        private void Awake()
        {
            EnsureHierarchyBuilt();
        }

        private void OnDestroy()
        {
            DestroyMaterial(ref _dissolveWallMat);
            DestroyMaterial(ref _dissolveCoreMat);
            DestroyMaterial(ref _dissolveFloorMat);
        }

        public static MaterialSet CreateMaterialSet(Color primaryNeon, bool boosted = false)
        {
            Shader trailShader = Shader.Find("Custom/URP_TronTrailVFX");
            if (trailShader == null) trailShader = Shader.Find("Universal Render Pipeline/Unlit");

            MaterialSet set = new MaterialSet();
            if (trailShader == null) return set;

            Color hotCore = Color.Lerp(primaryNeon, Color.white, 0.82f);
            float boostVal = boosted ? 1.0f : 0.0f;

            // 1. Translucent Hard-Light Ribbon Wall (Alpha-Blended)
            set.wallMat = new Material(trailShader);
            ConfigureWallMaterial(set.wallMat, primaryNeon, hotCore, boostVal);

            // 2. Razor-Sharp Core Laser Crest (Additive)
            set.coreMat = new Material(trailShader);
            ConfigureCoreMaterial(set.coreMat, primaryNeon, hotCore, boostVal);

            // 3. Soft Floor Reflection Glow (Additive)
            set.floorMat = new Material(trailShader);
            ConfigureFloorMaterial(set.floorMat, primaryNeon, hotCore, boostVal);

            return set;
        }

        public static void ConfigureWallMaterial(Material mat, Color primaryNeon, Color hotCore, float boosted)
        {
            if (mat == null) return;
            mat.SetColor(BaseColorId, primaryNeon);
            mat.SetColor(CoreColorId, hotCore);
            mat.SetFloat(ModeId, 0f);
            mat.SetFloat(EmissionStrengthId, boosted > 0.5f ? 3.2f : 2.35f);
            mat.SetFloat(WallOpacityId, boosted > 0.5f ? 0.38f : 0.30f);
            mat.SetFloat(PulseSpeedId, boosted > 0.5f ? 11.5f : 7.5f);
            mat.SetFloat(GridDensityId, 0.95f);
            mat.SetFloat(FadeId, 1f);
            mat.SetFloat(BoostedId, boosted);
            mat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        }

        public static void ConfigureCoreMaterial(Material mat, Color primaryNeon, Color hotCore, float boosted)
        {
            if (mat == null) return;
            mat.SetColor(BaseColorId, primaryNeon);
            mat.SetColor(CoreColorId, hotCore);
            mat.SetFloat(ModeId, 1f);
            mat.SetFloat(EmissionStrengthId, boosted > 0.5f ? 2.6f : 1.85f);
            mat.SetFloat(PulseSpeedId, boosted > 0.5f ? 12.0f : 8.0f);
            mat.SetFloat(FadeId, 1f);
            mat.SetFloat(BoostedId, boosted);
            mat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.One);
        }

        public static void ConfigureFloorMaterial(Material mat, Color primaryNeon, Color hotCore, float boosted)
        {
            if (mat == null) return;
            mat.SetColor(BaseColorId, primaryNeon);
            mat.SetColor(CoreColorId, hotCore);
            mat.SetFloat(ModeId, 2f);
            mat.SetFloat(EmissionStrengthId, boosted > 0.5f ? 2.6f : 1.9f);
            mat.SetFloat(PulseSpeedId, boosted > 0.5f ? 10.0f : 7.0f);
            mat.SetFloat(FadeId, 1f);
            mat.SetFloat(BoostedId, boosted);
            mat.SetFloat(SrcBlendId, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(DstBlendId, (float)UnityEngine.Rendering.BlendMode.One);
        }

        public void EnsureHierarchyBuilt()
        {
            EnsureFallbackMaterials();

            if (lightWallBody == null)
            {
                lightWallBody = FindOrCreatePrimitiveMesh(
                    "LightWallBody",
                    PrimitiveType.Cube,
                    Vector3.zero,
                    Quaternion.identity,
                    Vector3.one,
                    wallMaterial
                );
            }

            if (coreLaserCrest == null)
            {
                coreLaserCrest = FindOrCreatePrimitiveMesh(
                    "CoreLaserCrest",
                    PrimitiveType.Cube,
                    new Vector3(0f, 0.02f, 0f),
                    Quaternion.identity,
                    new Vector3(0.28f, 0.96f, 1.0f),
                    coreMaterial
                );
            }

            if (floorReflectionGlow == null)
            {
                floorReflectionGlow = FindOrCreatePrimitiveMesh(
                    "FloorReflectionGlow",
                    PrimitiveType.Quad,
                    new Vector3(0f, -0.47f, 0f),
                    Quaternion.Euler(90f, 0f, 0f),
                    new Vector3(3.6f, 1.06f, 1f),
                    floorGlowMaterial
                );
            }

            BoxCollider col = GetComponent<BoxCollider>();
            if (col == null) col = gameObject.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = Vector3.zero;
            col.size = Vector3.one;
        }

        public void ApplySharedMaterials(MaterialSet sharedSet, Color color, bool boosted)
        {
            neonColor = color;
            isBoosted = boosted;
            _currentFade = 1f;
            _usingDissolveInstances = false;

            EnsureHierarchyBuilt();

            if (sharedSet != null)
            {
                wallMaterial = sharedSet.wallMat;
                coreMaterial = sharedSet.coreMat;
                floorGlowMaterial = sharedSet.floorMat;

                AssignMaterial(lightWallBody, wallMaterial);
                AssignMaterial(coreLaserCrest, coreMaterial);
                AssignMaterial(floorReflectionGlow, floorGlowMaterial);
            }
            else
            {
                ApplyStandaloneColor(color, boosted);
            }
        }

        public void ApplyStandaloneColor(Color color, bool boosted)
        {
            neonColor = color;
            isBoosted = boosted;
            EnsureHierarchyBuilt();
            EnsureDissolveMaterialInstances();

            Color hotCore = Color.Lerp(color, Color.white, 0.82f);
            float boostVal = boosted ? 1f : 0f;
            ConfigureWallMaterial(_dissolveWallMat, color, hotCore, boostVal);
            ConfigureCoreMaterial(_dissolveCoreMat, color, hotCore, boostVal);
            ConfigureFloorMaterial(_dissolveFloorMat, color, hotCore, boostVal);
            SetDissolve(_currentFade);
        }

        public void SetDissolve(float fade01)
        {
            _currentFade = Mathf.Clamp01(fade01);
            if (_currentFade >= 0.995f && !_usingDissolveInstances) return;

            EnsureDissolveMaterialInstances();

            if (_dissolveWallMat != null) _dissolveWallMat.SetFloat(FadeId, _currentFade);
            if (_dissolveCoreMat != null) _dissolveCoreMat.SetFloat(FadeId, _currentFade);
            if (_dissolveFloorMat != null) _dissolveFloorMat.SetFloat(FadeId, _currentFade);
        }

        public static GameObject CreateRuntimeSegment(Vector3 midPos, Quaternion rot, Vector3 scale, MaterialSet sharedSet, Color color, bool boosted)
        {
            GameObject go = new GameObject("TronTrailVFX_Seg");
            go.transform.position = midPos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;

            TronTrailVFX vfx = go.AddComponent<TronTrailVFX>();
            vfx.ApplySharedMaterials(sharedSet, color, boosted);
            return go;
        }

        private void EnsureDissolveMaterialInstances()
        {
            if (_usingDissolveInstances) return;
            if (!Application.isPlaying) return;

            EnsureFallbackMaterials();

            if (wallMaterial != null)
            {
                _dissolveWallMat = new Material(wallMaterial);
                AssignMaterial(lightWallBody, _dissolveWallMat);
            }
            if (coreMaterial != null)
            {
                _dissolveCoreMat = new Material(coreMaterial);
                AssignMaterial(coreLaserCrest, _dissolveCoreMat);
            }
            if (floorGlowMaterial != null)
            {
                _dissolveFloorMat = new Material(floorGlowMaterial);
                AssignMaterial(floorReflectionGlow, _dissolveFloorMat);
            }

            _usingDissolveInstances = true;
        }

        private void EnsureFallbackMaterials()
        {
            if (wallMaterial != null && coreMaterial != null && floorGlowMaterial != null) return;

            Shader trailShader = Shader.Find("Custom/URP_TronTrailVFX");
            if (trailShader == null) trailShader = Shader.Find("Universal Render Pipeline/Unlit");
            if (trailShader == null) return;

            Color hotCore = Color.Lerp(neonColor, Color.white, 0.82f);
            float boostVal = isBoosted ? 1f : 0f;

            if (wallMaterial == null)
            {
                wallMaterial = new Material(trailShader);
                ConfigureWallMaterial(wallMaterial, neonColor, hotCore, boostVal);
            }
            if (coreMaterial == null)
            {
                coreMaterial = new Material(trailShader);
                ConfigureCoreMaterial(coreMaterial, neonColor, hotCore, boostVal);
            }
            if (floorGlowMaterial == null)
            {
                floorGlowMaterial = new Material(trailShader);
                ConfigureFloorMaterial(floorGlowMaterial, neonColor, hotCore, boostVal);
            }
        }

        private Transform FindOrCreatePrimitiveMesh(string childName, PrimitiveType type, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null) go = child.gameObject;
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetPrimitiveMesh(type);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            return go.transform;
        }

        private static void AssignMaterial(Transform t, Material mat)
        {
            if (t == null || mat == null) return;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static void DestroyMaterial(ref Material mat)
        {
            if (mat != null)
            {
                Destroy(mat);
                mat = null;
            }
        }

        private static Mesh GetPrimitiveMesh(PrimitiveType type)
        {
            if (CachedMeshes.TryGetValue(type, out Mesh existing) && existing != null)
                return existing;

            GameObject temp = GameObject.CreatePrimitive(type);
            MeshFilter mf = temp.GetComponent<MeshFilter>();
            Mesh mesh = mf != null ? mf.sharedMesh : null;
            if (Application.isPlaying) Destroy(temp);
            else DestroyImmediate(temp);

            if (mesh != null) CachedMeshes[type] = mesh;
            return mesh;
        }
    }
}
