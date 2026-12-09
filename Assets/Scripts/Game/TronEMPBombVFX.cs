using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    public class TronEMPBombVFX : MonoBehaviour
    {
        [Header("Tron EMP Bomb Appearance")]
        public Color primaryColor = new Color(0.95f, 0.18f, 0.90f); // Classic EMP Power-Up Magenta
        public Color secondaryColor = new Color(0.0f, 0.95f, 1.0f); // Tron Grid Cyan
        [Range(4f, 60f)]
        public float maxRadius = 15f;
        [Range(0.4f, 2.5f)]
        public float duration = 0.85f;

        [Header("Playback Behavior")]
        public bool playOnStart = true;
        public bool loopInShowcase = false;
        [Range(1.2f, 6.0f)]
        public float loopInterval = 2.4f;
        public bool autoDestroyWhenFinished = false;
        public bool playSound = true;

        [Header("Procedural Materials (Auto-created if empty)")]
        public Material domeMaterial;
        public Material shockwaveMaterial;
        public Material spireMaterial;
        public Material ionParticleMaterial;
        public Material voxelShardMaterial;

        [Header("Hierarchy References")]
        public Transform coreImplosionSphere;
        public Transform empDomeMesh;
        public Transform groundShockwavePrimary;
        public Transform groundShockwaveSecondary;
        public Transform empVerticalSpire;
        public ParticleSystem coreFlashPS;
        public ParticleSystem electricArcsPS;
        public ParticleSystem ionSparksPS;
        public ParticleSystem digitalShardsPS;
        public Light empPointLight;

        private const float ImplosionDuration = 0.08f;
        private const float DestroyExtraDelay = 0.75f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int SecondaryColorId = Shader.PropertyToID("_SecondaryColor");
        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int GridDensityId = Shader.PropertyToID("_GridDensity");
        private static readonly int ModeId = Shader.PropertyToID("_Mode");

        private static readonly Dictionary<PrimitiveType, Mesh> CachedMeshes = new Dictionary<PrimitiveType, Mesh>();

        private Material _instCoreMat;
        private Material _instDomeMat;
        private Material _instPrimaryRingMat;
        private Material _instSecondaryRingMat;
        private Material _instSpireMat;

        private float _elapsed;
        private float _loopTimer;
        private bool _isPlayingEffect;
        private bool _blastParticlesFired;

        public static TronEMPBombVFX Spawn(Vector3 position, float radius, Color primary, Color secondary, bool playAudio = false)
        {
            return Spawn(null, position, radius, primary, secondary, playAudio);
        }

        public static TronEMPBombVFX Spawn(GameObject prefab, Vector3 position, float radius, Color primary, Color secondary, bool playAudio = false)
        {
            if (prefab == null && GameManager.Instance != null)
            {
                prefab = GameManager.Instance.empBombVfxPrefab;
            }
            if (prefab == null)
            {
                prefab = Resources.Load<GameObject>("TronEMPBombVFX");
            }

            GameObject instance;
            if (prefab != null)
            {
                instance = Instantiate(prefab, position, Quaternion.identity);
            }
            else
            {
                instance = new GameObject("TronEMPBombVFX");
                instance.transform.position = position;
            }

            TronEMPBombVFX vfx = instance.GetComponent<TronEMPBombVFX>();
            if (vfx == null)
            {
                vfx = instance.AddComponent<TronEMPBombVFX>();
            }

            vfx.playOnStart = false;
            vfx.loopInShowcase = false;
            vfx.autoDestroyWhenFinished = true;
            vfx.TriggerEMPDetonation(radius, primary, secondary, playAudio);
            return vfx;
        }

        private void Awake()
        {
            EnsureHierarchyBuilt();
            CreateInstanceMaterials();
        }

        private void Start()
        {
            if (playOnStart)
            {
                TriggerEMPDetonation(maxRadius, primaryColor, secondaryColor, playSound);
            }
            else
            {
                SetDynamicVisualsVisible(false);
                if (empPointLight != null) empPointLight.intensity = 0f;
            }
        }

        private void OnDestroy()
        {
            DestroyRuntimeMaterial(ref _instCoreMat);
            DestroyRuntimeMaterial(ref _instDomeMat);
            DestroyRuntimeMaterial(ref _instPrimaryRingMat);
            DestroyRuntimeMaterial(ref _instSecondaryRingMat);
            DestroyRuntimeMaterial(ref _instSpireMat);
        }

        private void Update()
        {
            if (loopInShowcase)
            {
                _loopTimer += Time.deltaTime;
                if (_loopTimer >= loopInterval)
                {
                    _loopTimer = 0f;
                    TriggerEMPDetonation(maxRadius, primaryColor, secondaryColor, playSound);
                }
            }

            if (!_isPlayingEffect) return;

            _elapsed += Time.deltaTime;

            // Fire outward shockwave particles right as the brief implosion charge snaps
            if (!_blastParticlesFired && _elapsed >= ImplosionDuration)
            {
                _blastParticlesFired = true;
                FireBlastParticles();
            }

            UpdateDetonationVisuals(_elapsed);

            float totalVisualDur = ImplosionDuration + duration + 0.25f;
            if (_elapsed >= totalVisualDur)
            {
                SetDynamicVisualsVisible(false);
                if (empPointLight != null) empPointLight.intensity = 0f;

                if (autoDestroyWhenFinished && _elapsed >= totalVisualDur + DestroyExtraDelay)
                {
                    _isPlayingEffect = false;
                    Destroy(gameObject);
                }
                else if (!autoDestroyWhenFinished)
                {
                    _isPlayingEffect = false;
                }
            }
        }

        public void TriggerEMPDetonation()
        {
            TriggerEMPDetonation(maxRadius, primaryColor, secondaryColor, playSound);
        }

        public void TriggerEMPDetonation(float radius, Color primary, Color secondary, bool triggerAudio = true)
        {
            maxRadius = Mathf.Clamp(radius, 4f, 65f);
            primaryColor = primary;
            secondaryColor = secondary;

            EnsureHierarchyBuilt();
            CreateInstanceMaterials();
            ApplyParticleColorsAndScale(maxRadius, primaryColor, secondaryColor);

            _elapsed = 0f;
            _loopTimer = 0f;
            _isPlayingEffect = true;
            _blastParticlesFired = false;

            StopAllParticleSystems();
            SetDynamicVisualsVisible(true);
            UpdateDetonationVisuals(0f);

            if (triggerAudio && Application.isPlaying && SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayPowerUp(PowerUpType.EMP, transform.position, true);
                SoundManager.Instance.PlayExplosion(transform.position);
            }
        }

        public void EnsureHierarchyBuilt()
        {
            EnsureMaterials();

            if (coreImplosionSphere == null)
                coreImplosionSphere = FindOrCreatePrimitiveMesh("CoreImplosionSphere", PrimitiveType.Sphere, new Vector3(0f, 0.7f, 0f), Quaternion.identity, domeMaterial);

            if (empDomeMesh == null)
                empDomeMesh = FindOrCreatePrimitiveMesh("EMPDomeMesh", PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), Quaternion.identity, domeMaterial);

            if (groundShockwavePrimary == null)
                groundShockwavePrimary = FindOrCreatePrimitiveMesh("GroundShockwavePrimary", PrimitiveType.Quad, new Vector3(0f, 0.08f, 0f), Quaternion.Euler(90f, 0f, 0f), shockwaveMaterial);

            if (groundShockwaveSecondary == null)
                groundShockwaveSecondary = FindOrCreatePrimitiveMesh("GroundShockwaveSecondary", PrimitiveType.Quad, new Vector3(0f, 0.11f, 0f), Quaternion.Euler(90f, 0f, 0f), shockwaveMaterial);

            if (empVerticalSpire == null)
                empVerticalSpire = FindOrCreateCrossedSpire("EMPVerticalSpire", spireMaterial);

            if (coreFlashPS == null)
                coreFlashPS = FindOrCreateChildParticleSystem("CoreFlashPS");
            ConfigureCoreFlashPS(coreFlashPS);

            if (electricArcsPS == null)
                electricArcsPS = FindOrCreateChildParticleSystem("EMPElectricArcsPS");
            ConfigureElectricArcsPS(electricArcsPS);

            if (ionSparksPS == null)
                ionSparksPS = FindOrCreateChildParticleSystem("EMPIonSparksPS");
            ConfigureIonSparksPS(ionSparksPS);

            if (digitalShardsPS == null)
                digitalShardsPS = FindOrCreateChildParticleSystem("EMPDigitalShardsPS");
            ConfigureDigitalShardsPS(digitalShardsPS);

            if (empPointLight == null)
                empPointLight = FindOrCreatePointLight("EMPPointLight");

            ApplyParticleColorsAndScale(maxRadius, primaryColor, secondaryColor);

            if (!Application.isPlaying)
            {
                SetDynamicVisualsVisible(false);
                if (empPointLight != null) empPointLight.intensity = 0f;
            }
        }

        private void EnsureMaterials()
        {
            Shader empShader = Shader.Find("Custom/URP_TronEMPBombVFX");
            if (empShader == null) empShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (empShader == null) empShader = Shader.Find("Sprites/Default");

            if (domeMaterial == null)
                domeMaterial = CreateRuntimeMaterial(empShader, 0f, 3.6f, 20f);

            if (shockwaveMaterial == null)
                shockwaveMaterial = CreateRuntimeMaterial(empShader, 1f, 4.8f, 18f);

            if (spireMaterial == null)
                spireMaterial = CreateRuntimeMaterial(empShader, 2f, 4.4f, 18f);

            if (ionParticleMaterial == null)
                ionParticleMaterial = CreateRuntimeMaterial(empShader, 3f, 4.5f, 18f);

            if (voxelShardMaterial == null)
            {
                Shader voxelShader = Shader.Find("Custom/URP_TronExplosionVFX");
                if (voxelShader != null)
                {
                    voxelShardMaterial = new Material(voxelShader);
                    voxelShardMaterial.SetColor(BaseColorId, Color.white);
                    voxelShardMaterial.SetFloat(ModeId, 2f);
                    voxelShardMaterial.SetFloat(EmissionStrengthId, 4.0f);
                }
                else
                {
                    voxelShardMaterial = ionParticleMaterial;
                }
            }
        }

        private static Material CreateRuntimeMaterial(Shader shader, float mode, float emissionStrength, float gridDensity)
        {
            Material mat = new Material(shader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, Color.white);
            if (mat.HasProperty(SecondaryColorId)) mat.SetColor(SecondaryColorId, new Color(0f, 0.95f, 1f, 1f));
            if (mat.HasProperty(ModeId)) mat.SetFloat(ModeId, mode);
            if (mat.HasProperty(EmissionStrengthId)) mat.SetFloat(EmissionStrengthId, emissionStrength);
            if (mat.HasProperty(GridDensityId)) mat.SetFloat(GridDensityId, gridDensity);
            return mat;
        }

        private void CreateInstanceMaterials()
        {
            if (!Application.isPlaying) return;

            if (_instCoreMat == null && domeMaterial != null)
            {
                _instCoreMat = new Material(domeMaterial);
                AssignRendererMaterial(coreImplosionSphere, _instCoreMat);
            }
            if (_instDomeMat == null && domeMaterial != null)
            {
                _instDomeMat = new Material(domeMaterial);
                AssignRendererMaterial(empDomeMesh, _instDomeMat);
            }
            if (_instPrimaryRingMat == null && shockwaveMaterial != null)
            {
                _instPrimaryRingMat = new Material(shockwaveMaterial);
                AssignRendererMaterial(groundShockwavePrimary, _instPrimaryRingMat);
            }
            if (_instSecondaryRingMat == null && shockwaveMaterial != null)
            {
                _instSecondaryRingMat = new Material(shockwaveMaterial);
                AssignRendererMaterial(groundShockwaveSecondary, _instSecondaryRingMat);
            }
            if (_instSpireMat == null && spireMaterial != null)
            {
                _instSpireMat = new Material(spireMaterial);
                if (empVerticalSpire != null)
                {
                    Renderer[] spireRenderers = empVerticalSpire.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < spireRenderers.Length; i++)
                    {
                        spireRenderers[i].sharedMaterial = _instSpireMat;
                    }
                }
            }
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

        private void FireBlastParticles()
        {
            RestartPS(coreFlashPS);
            RestartPS(electricArcsPS);
            RestartPS(ionSparksPS);
            RestartPS(digitalShardsPS);
        }

        private void StopAllParticleSystems()
        {
            StopPS(coreFlashPS);
            StopPS(electricArcsPS);
            StopPS(ionSparksPS);
            StopPS(digitalShardsPS);
        }

        private static void StopPS(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private static void RestartPS(ParticleSystem ps)
        {
            if (ps == null) return;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            ps.Play(true);
        }

        private void SetDynamicVisualsVisible(bool visible)
        {
            if (coreImplosionSphere != null) coreImplosionSphere.gameObject.SetActive(visible);
            if (empDomeMesh != null) empDomeMesh.gameObject.SetActive(visible);
            if (groundShockwavePrimary != null) groundShockwavePrimary.gameObject.SetActive(visible);
            if (groundShockwaveSecondary != null) groundShockwaveSecondary.gameObject.SetActive(visible);
            if (empVerticalSpire != null) empVerticalSpire.gameObject.SetActive(visible);
        }

        private void UpdateDetonationVisuals(float time)
        {
            float blastTime = time - ImplosionDuration;

            // 1. Pre-detonation Core Implosion Charge (0 .. ImplosionDuration)
            if (coreImplosionSphere != null)
            {
                bool active = time <= ImplosionDuration + 0.08f;
                coreImplosionSphere.gameObject.SetActive(active);
                if (active)
                {
                    if (time <= ImplosionDuration)
                    {
                        float t = Mathf.Clamp01(time / ImplosionDuration);
                        float scale = Mathf.Lerp(2.4f, 0.3f, t * t);
                        coreImplosionSphere.localScale = Vector3.one * scale;
                        SetMatColors(_instCoreMat, Color.Lerp(primaryColor, Color.white, t), secondaryColor, 1f, t);
                    }
                    else
                    {
                        float t = Mathf.Clamp01((time - ImplosionDuration) / 0.08f);
                        float scale = Mathf.Lerp(0.3f, 5.5f, t);
                        coreImplosionSphere.localScale = Vector3.one * scale;
                        SetMatColors(_instCoreMat, Color.white, primaryColor, 1f - t, t);
                    }
                }
            }

            // 2. Expanding 3D EMP Force-Field Dome
            if (empDomeMesh != null)
            {
                float domeDur = duration * 0.92f;
                bool active = blastTime >= 0f && blastTime <= domeDur;
                empDomeMesh.gameObject.SetActive(active);
                if (active)
                {
                    float t = Mathf.Clamp01(blastTime / domeDur);
                    float ease = 1f - Mathf.Pow(1f - t, 3f);
                    // Sphere primitive diameter = 1 -> scale = maxRadius * 2 gives radius = maxRadius
                    float diameter = Mathf.Lerp(1.2f, maxRadius * 1.65f, ease);
                    float height = Mathf.Lerp(1.0f, maxRadius * 0.95f, ease);
                    empDomeMesh.localScale = new Vector3(diameter, height, diameter);
                    empDomeMesh.Rotate(Vector3.up, 70f * Time.deltaTime, Space.Self);

                    float alpha = Mathf.Pow(1f - t, 1.55f) * 0.95f;
                    SetMatColors(_instDomeMat, primaryColor, secondaryColor, alpha, t);
                }
            }

            // 3. Primary Ground Cyber Shockwave (exact diameter = 2 * maxRadius)
            if (groundShockwavePrimary != null)
            {
                bool active = blastTime >= 0f && blastTime <= duration;
                groundShockwavePrimary.gameObject.SetActive(active);
                if (active)
                {
                    float t = Mathf.Clamp01(blastTime / duration);
                    float ease = 1f - Mathf.Pow(1f - t, 2.6f);
                    float diameter = Mathf.Lerp(1.2f, maxRadius * 2.0f, ease);
                    groundShockwavePrimary.position = new Vector3(transform.position.x, 0.08f, transform.position.z);
                    groundShockwavePrimary.localScale = new Vector3(diameter, diameter, 1f);

                    float alpha = 1f - Mathf.Pow(t, 2.2f);
                    SetMatColors(_instPrimaryRingMat, primaryColor, secondaryColor, alpha, t);
                }
            }

            // 4. Secondary Trailing Cyan Echo Shockwave (delayed 0.11s)
            if (groundShockwaveSecondary != null)
            {
                float t2Time = blastTime - 0.11f;
                float dur2 = duration * 0.95f;
                bool active = t2Time >= 0f && t2Time <= dur2;
                groundShockwaveSecondary.gameObject.SetActive(active);
                if (active)
                {
                    float t = Mathf.Clamp01(t2Time / dur2);
                    float ease = 1f - Mathf.Pow(1f - t, 2.2f);
                    float diameter = Mathf.Lerp(1.0f, maxRadius * 1.75f, ease);
                    groundShockwaveSecondary.position = new Vector3(transform.position.x, 0.11f, transform.position.z);
                    groundShockwaveSecondary.localScale = new Vector3(diameter, diameter, 1f);

                    float alpha = (1f - Mathf.Pow(t, 1.8f)) * 0.9f;
                    SetMatColors(_instSecondaryRingMat, secondaryColor, primaryColor, alpha, t);
                }
            }

            // 5. Vertical EMP Plasma Spire (fast electromagnetic surge at center)
            if (empVerticalSpire != null)
            {
                const float spireDur = 0.42f;
                bool active = blastTime >= 0f && blastTime <= spireDur;
                empVerticalSpire.gameObject.SetActive(active);
                if (active)
                {
                    float t = Mathf.Clamp01(blastTime / spireDur);
                    float width = Mathf.Lerp(2.4f, 0.04f, t);
                    float height = Mathf.Lerp(8f, 16f, Mathf.Sqrt(t));
                    empVerticalSpire.localScale = new Vector3(width, height, width);

                    float alpha = 1f - Mathf.Pow(t, 1.4f);
                    SetMatColors(_instSpireMat, primaryColor, secondaryColor, alpha, t);
                }
            }

            // 6. Dynamic EMP Flash Point Light
            if (empPointLight != null)
            {
                if (blastTime < 0f)
                {
                    float charge = Mathf.Clamp01(time / ImplosionDuration);
                    empPointLight.color = Color.Lerp(primaryColor, Color.white, charge);
                    empPointLight.range = maxRadius * 0.6f;
                    empPointLight.intensity = Mathf.Lerp(6f, 26f, charge);
                }
                else
                {
                    float lightDur = duration * 0.72f;
                    float t = Mathf.Clamp01(blastTime / lightDur);
                    empPointLight.color = Color.Lerp(primaryColor, secondaryColor, t * 0.6f);
                    empPointLight.range = Mathf.Lerp(maxRadius * 0.6f, maxRadius * 1.15f, t);
                    empPointLight.intensity = 28f * Mathf.Pow(1f - t, 2.0f);
                }
            }
        }

        private static void SetMatColors(Material mat, Color primary, Color secondary, float alpha, float progress)
        {
            if (mat == null) return;
            Color p = new Color(primary.r, primary.g, primary.b, Mathf.Clamp01(alpha));
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, p);
            if (mat.HasProperty(SecondaryColorId)) mat.SetColor(SecondaryColorId, secondary);
            if (mat.HasProperty(ProgressId)) mat.SetFloat(ProgressId, progress);
        }

        private ParticleSystem FindOrCreateChildParticleSystem(string childName)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null)
            {
                go = child.gameObject;
            }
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

        private void ConfigureCoreFlashPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.28f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(4.5f, 7.0f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 10;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 4) });

            var shape = ps.shape;
            shape.enabled = false;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.5f),
                new Keyframe(0.18f, 1.25f),
                new Keyframe(1f, 0f)
            ));

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sharedMaterial = ionParticleMaterial;
        }

        private void ConfigureElectricArcsPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var main = ps.main;
            main.duration = 1.0f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.78f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(16f, 28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.30f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 64;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 42) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.8f;
            shape.radiusThickness = 0.1f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 7.5f;
            noise.frequency = 4.2f;
            noise.scrollSpeed = 2.0f;
            noise.octaveCount = 2;

            var trails = ps.trails;
            trails.enabled = true;
            trails.mode = ParticleSystemTrailMode.PerParticle;
            trails.ratio = 1.0f;
            trails.lifetime = 0.24f;
            trails.minVertexDistance = 0.18f;
            trails.worldSpace = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(0.22f, new AnimationCurve(
                new Keyframe(0f, 1f),
                new Keyframe(1f, 0f)
            ));

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            psRenderer.sharedMaterial = ionParticleMaterial;
            psRenderer.trailMaterial = ionParticleMaterial;
        }

        private void ConfigureIonSparksPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            ps.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            var main = ps.main;
            main.duration = 1.0f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.40f, 0.82f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 34f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.32f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 180;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 140) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.9f;
            shape.radiusThickness = 0.2f;

            var limitVel = ps.limitVelocityOverLifetime;
            limitVel.enabled = true;
            limitVel.separateAxes = false;
            limitVel.limit = 4.5f;
            limitVel.dampen = 0.12f;

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            psRenderer.lengthScale = 4.2f;
            psRenderer.velocityScale = 0.08f;
            psRenderer.sharedMaterial = ionParticleMaterial;
        }

        private void ConfigureDigitalShardsPS(ParticleSystem ps)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            ps.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var main = ps.main;
            main.duration = 1.1f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 9.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.gravityModifier = -0.35f;
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 85;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0.03f, 65) });

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 32f;
            shape.radius = 4.5f;

            var rotOverLifetime = ps.rotationOverLifetime;
            rotOverLifetime.enabled = true;
            rotOverLifetime.separateAxes = true;
            float maxRad = 420f * Mathf.Deg2Rad;
            rotOverLifetime.x = new ParticleSystem.MinMaxCurve(-maxRad, maxRad);
            rotOverLifetime.y = new ParticleSystem.MinMaxCurve(-maxRad, maxRad);
            rotOverLifetime.z = new ParticleSystem.MinMaxCurve(-maxRad, maxRad);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.25f),
                new Keyframe(0.18f, 1.0f),
                new Keyframe(0.78f, 0.85f),
                new Keyframe(1f, 0f)
            ));

            var psRenderer = ps.GetComponent<ParticleSystemRenderer>();
            psRenderer.renderMode = ParticleSystemRenderMode.Mesh;
            psRenderer.mesh = GetPrimitiveMesh(PrimitiveType.Cube);
            psRenderer.sharedMaterial = voxelShardMaterial;
        }

        public void ApplyParticleColorsAndScale(float radius, Color primary, Color secondary)
        {
            float speedScale = Mathf.Clamp(radius / 15f, 0.6f, 2.5f);

            if (coreFlashPS != null)
            {
                var main = coreFlashPS.main;
                main.startColor = Color.white;

                var col = coreFlashPS.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(primary, 0.35f),
                        new GradientColorKey(secondary, 1f)
                    },
                    new[] {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.85f, 0.35f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = new ParticleSystem.MinMaxGradient(g);
            }

            if (electricArcsPS != null)
            {
                var main = electricArcsPS.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(16f * speedScale, 28f * speedScale);
                main.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);

                var col = electricArcsPS.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(secondary, 0.3f),
                        new GradientColorKey(primary, 1f)
                    },
                    new[] {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.9f, 0.55f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = new ParticleSystem.MinMaxGradient(g);
                var trails = electricArcsPS.trails;
                trails.colorOverLifetime = new ParticleSystem.MinMaxGradient(g);
            }

            if (ionSparksPS != null)
            {
                var main = ionSparksPS.main;
                main.startSpeed = new ParticleSystem.MinMaxCurve(18f * speedScale, 34f * speedScale);
                main.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);

                var col = ionSparksPS.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(primary, 0.35f),
                        new GradientColorKey(secondary, 1f)
                    },
                    new[] {
                        new GradientAlphaKey(1f, 0f),
                        new GradientAlphaKey(0.85f, 0.6f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = new ParticleSystem.MinMaxGradient(g);
            }

            if (digitalShardsPS != null)
            {
                var shape = digitalShardsPS.shape;
                shape.radius = Mathf.Clamp(radius * 0.38f, 2f, 14f);

                var main = digitalShardsPS.main;
                main.startColor = new ParticleSystem.MinMaxGradient(primary, secondary);

                var col = digitalShardsPS.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] {
                        new GradientColorKey(Color.white, 0f),
                        new GradientColorKey(Color.white, 1f)
                    },
                    new[] {
                        new GradientAlphaKey(0f, 0f),
                        new GradientAlphaKey(1f, 0.15f),
                        new GradientAlphaKey(0.85f, 0.7f),
                        new GradientAlphaKey(0f, 1f)
                    }
                );
                col.color = new ParticleSystem.MinMaxGradient(g);
            }
        }

        private Transform FindOrCreatePrimitiveMesh(string childName, PrimitiveType type, Vector3 localPos, Quaternion localRot, Material mat)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null)
            {
                go = child.gameObject;
            }
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
            }

            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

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

        private Transform FindOrCreateCrossedSpire(string childName, Material mat)
        {
            Transform child = transform.Find(childName);
            GameObject root;
            if (child != null)
            {
                root = child.gameObject;
            }
            else
            {
                root = new GameObject(childName);
                root.transform.SetParent(transform, false);
            }

            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            CreateSpirePlane(root.transform, "SpirePlaneA", Quaternion.identity, mat);
            CreateSpirePlane(root.transform, "SpirePlaneB", Quaternion.Euler(0f, 90f, 0f), mat);
            return root.transform;
        }

        private void CreateSpirePlane(Transform parent, string planeName, Quaternion rot, Material mat)
        {
            Transform t = parent.Find(planeName);
            GameObject go;
            if (t != null)
            {
                go = t.gameObject;
            }
            else
            {
                go = new GameObject(planeName);
                go.transform.SetParent(parent, false);
            }

            go.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one;

            MeshFilter mf = go.GetComponent<MeshFilter>();
            if (mf == null) mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetPrimitiveMesh(PrimitiveType.Quad);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr == null) mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private Light FindOrCreatePointLight(string childName)
        {
            Transform child = transform.Find(childName);
            GameObject go;
            if (child != null)
            {
                go = child.gameObject;
            }
            else
            {
                go = new GameObject(childName);
                go.transform.SetParent(transform, false);
            }

            go.transform.localPosition = new Vector3(0f, 1.5f, 0f);

            Light l = go.GetComponent<Light>();
            if (l == null) l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = primaryColor;
            l.intensity = 24f;
            l.range = 18f;
            l.shadows = LightShadows.None;
            return l;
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
