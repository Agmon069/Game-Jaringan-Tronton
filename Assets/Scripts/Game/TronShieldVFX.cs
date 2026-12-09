using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    public class TronShieldVFX : MonoBehaviour
    {
        [Header("Tron Shield Colors")]
        public Color primaryColor = new Color(1.0f, 0.86f, 0.12f);  // Shield Power-Up Tron Gold
        public Color secondaryColor = new Color(0.0f, 0.95f, 1.0f); // Electric Tron Cyan Accent

        [Header("Shield Geometry & Motion")]
        public Vector3 shellScale = new Vector3(2.45f, 1.95f, 3.75f);
        public Vector3 shellOffset = new Vector3(0f, 0.45f, 0f);
        public float deployDuration = 0.28f;

        [Header("Runtime State")]
        public bool lowTimeWarning = false;

        [Header("Procedural Materials (Auto-created if empty)")]
        public Material hexShieldMaterial;
        public Material sparkParticleMaterial;

        [Header("Hierarchy References")]
        public Transform hexShieldShell;
        public ParticleSystem orbitSparksPS;
        public ParticleSystem impactFlashPS;
        public Light shieldPointLight;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");
        private static readonly int DeployProgressId = Shader.PropertyToID("_DeployProgress");
        private static readonly int HitFlashId = Shader.PropertyToID("_HitFlash");
        private static readonly int WarningPulseId = Shader.PropertyToID("_WarningPulse");

        private static readonly Dictionary<PrimitiveType, Mesh> CachedMeshes = new Dictionary<PrimitiveType, Mesh>();

        private Material _instShellMat;

        private float _deployProgress = 1f;
        private float _hitFlash = 0f;
        private float _warningBlend = 0f;

        private void Awake()
        {
            EnsureHierarchyBuilt();
            CreateInstanceMaterials();
        }

        private void OnEnable()
        {
            EnsureHierarchyBuilt();
            CreateInstanceMaterials();

            _deployProgress = Application.isPlaying ? 0f : 1f;
            _hitFlash = Application.isPlaying ? 0.45f : 0f;
            _warningBlend = lowTimeWarning ? 1f : 0f;

            ApplyVisualState();

            if (Application.isPlaying && orbitSparksPS != null)
            {
                orbitSparksPS.Play(true);
            }
        }

        private void OnDisable()
        {
            if (orbitSparksPS != null)
            {
                orbitSparksPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
            if (impactFlashPS != null)
            {
                impactFlashPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private void OnDestroy()
        {
            DestroyRuntimeMaterial(ref _instShellMat);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_deployProgress < 1f)
            {
                _deployProgress = Mathf.Min(1f, _deployProgress + dt / Mathf.Max(0.05f, deployDuration));
            }

            if (_hitFlash > 0f)
            {
                _hitFlash = Mathf.Max(0f, _hitFlash - dt * 3.4f);
            }

            float targetWarn = lowTimeWarning ? 1f : 0f;
            _warningBlend = Mathf.MoveTowards(_warningBlend, targetWarn, dt * 6f);

            ApplyVisualState();
        }

        public void TriggerBlockFlash()
        {
            _hitFlash = 1.0f;
            if (impactFlashPS != null && Application.isPlaying)
            {
                impactFlashPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                impactFlashPS.Play(true);
            }
            ApplyVisualState();
        }

        public void ReplayDeployAnimation()
        {
            _deployProgress = 0f;
            _hitFlash = 0.55f;
            ApplyVisualState();
        }

        public void SetLowTimeWarning(bool warning)
        {
            lowTimeWarning = warning;
        }

        public void SetColors(Color primary, Color secondary)
        {
            primaryColor = primary;
            secondaryColor = secondary;
            ApplyParticleColors();
            ApplyVisualState();
        }

        public void EnsureHierarchyBuilt()
        {
            EnsureMaterials();

            if (hexShieldShell == null)
                hexShieldShell = FindOrCreatePrimitiveMesh("HexShieldShell", PrimitiveType.Sphere, shellOffset, Quaternion.identity, shellScale, hexShieldMaterial);
            else
            {
                hexShieldShell.localPosition = shellOffset;
                hexShieldShell.localScale = shellScale;
            }

            RemoveChildIfExists("OrbitalRingOuter");
            RemoveChildIfExists("OrbitalRingInner");
            RemoveChildIfExists("GroundHaloRing");

            if (orbitSparksPS == null)
                orbitSparksPS = FindOrCreateChildParticleSystem("ShieldOrbitSparksPS");
            ConfigureOrbitSparksPS(orbitSparksPS);

            if (impactFlashPS == null)
                impactFlashPS = FindOrCreateChildParticleSystem("ShieldImpactFlashPS");
            ConfigureImpactFlashPS(impactFlashPS);

            if (shieldPointLight == null)
                shieldPointLight = FindOrCreatePointLight("ShieldPointLight");

            ApplyParticleColors();
        }

        private void RemoveChildIfExists(string childName)
        {
            Transform child = transform.Find(childName);
            if (child == null) return;
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }

        private void EnsureMaterials()
        {
            Shader shieldShader = Shader.Find("Custom/URP_TronShieldVFX");
            if (shieldShader == null) shieldShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (hexShieldMaterial == null && shieldShader != null)
            {
                hexShieldMaterial = new Material(shieldShader);
                hexShieldMaterial.SetColor(BaseColorId, primaryColor);
                hexShieldMaterial.SetColor(SecondaryColorId, secondaryColor);
                hexShieldMaterial.SetFloat(EmissionStrengthId, 3.2f);
            }

            Shader sparkShader = Shader.Find("Custom/URP_TronExplosionVFX");
            if (sparkShader == null) sparkShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

            if (sparkParticleMaterial == null && sparkShader != null)
            {
                sparkParticleMaterial = new Material(sparkShader);
                sparkParticleMaterial.SetColor(BaseColorId, Color.white);
                sparkParticleMaterial.SetFloat(ModeId, 0f);
                sparkParticleMaterial.SetFloat(EmissionStrengthId, 4.0f);
            }
        }

        private void CreateInstanceMaterials()
        {
            if (!Application.isPlaying) return;

            if (_instShellMat == null && hexShieldMaterial != null)
            {
                _instShellMat = new Material(hexShieldMaterial);
                AssignRendererMaterial(hexShieldShell, _instShellMat);
            }
        }

        private void ApplyVisualState()
        {
            float easeDeploy = 1f - Mathf.Pow(1f - _deployProgress, 3f);
            float breathe = 1f + Mathf.Sin(Time.time * 4.5f) * 0.025f;
            float hitPop = 1f + _hitFlash * 0.08f;

            if (hexShieldShell != null)
            {
                hexShieldShell.localScale = shellScale * (breathe * hitPop);
            }

            float warnStrobe = _warningBlend > 0.01f
                ? Mathf.Lerp(1f, 0.35f + (Mathf.Sin(Time.time * 28f) * 0.5f + 0.5f) * 0.9f, _warningBlend)
                : 1f;

            if (_instShellMat != null)
            {
                _instShellMat.SetColor(BaseColorId, primaryColor);
                _instShellMat.SetColor(SecondaryColorId, secondaryColor);
                _instShellMat.SetFloat(DeployProgressId, _deployProgress);
                _instShellMat.SetFloat(HitFlashId, _hitFlash);
                _instShellMat.SetFloat(WarningPulseId, _warningBlend);
            }

            Color lightColor = Color.Lerp(primaryColor, Color.white, _hitFlash * 0.7f);
            if (_warningBlend > 0.01f)
                lightColor = Color.Lerp(lightColor, new Color(1f, 0.22f, 0.05f), _warningBlend * 0.6f);

            if (shieldPointLight != null)
            {
                shieldPointLight.color = lightColor;
                shieldPointLight.range = 6.5f + _hitFlash * 4.0f;
                shieldPointLight.intensity = (6.5f + _hitFlash * 14f) * easeDeploy * warnStrobe;
            }
        }

        private void ConfigureOrbitSparksPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = shellOffset;

            var main = ps.main;
            main.duration = 2.0f;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 45;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 24f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.45f;
            shape.radiusThickness = 0.08f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.2f);
            vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            vel.x = new ParticleSystem.MinMaxCurve(0f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f);
            vel.z = new ParticleSystem.MinMaxCurve(0f);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.25f, 1f),
                new Keyframe(1f, 0f)
            ));

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sharedMaterial = sparkParticleMaterial;
        }

        private void ConfigureImpactFlashPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = shellOffset;

            var main = ps.main;
            main.duration = 0.6f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f, 16f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 48;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.25f;
            shape.radiusThickness = 0.05f;

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.lengthScale = 3.2f;
            psRenderer.velocityScale = 0.06f;
            psRenderer.sharedMaterial = sparkParticleMaterial;
        }

        private void ApplyParticleColors()
        {
            if (orbitSparksPS != null)
            {
                var main = orbitSparksPS.main;
                main.startColor = new ParticleSystem.MinMaxGradient(primaryColor, secondaryColor);
            }

            if (impactFlashPS != null)
            {
                var main = impactFlashPS.main;
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, primaryColor);

                var col = impactFlashPS.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(primaryColor, 0.35f),
                        new GradientColorKey(secondaryColor, 1f)
                    },
                    new[] {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.8f, 0.5f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = new ParticleSystem.MinMaxGradient(g);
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

        private ParticleSystem FindOrCreateChildParticleSystem(string childName)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null) go = child.gameObject;
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
            }

            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            if (ps == null) ps = go.AddComponent<ParticleSystem>();
            return ps;
        }

        private Light FindOrCreatePointLight(string childName)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null) go = child.gameObject;
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
            }

            go.transform.localPosition = shellOffset + new Vector3(0f, 0.5f, 0f);

            Light l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = primaryColor;
            l.intensity = 6.5f;
            l.range = 6.5f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void AssignRendererMaterial(Transform t, Material mat)
        {
            if (t == null || mat == null) return;
            Renderer r = t.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = mat;
        }

        private static void DestroyRuntimeMaterial(ref Material mat)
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
