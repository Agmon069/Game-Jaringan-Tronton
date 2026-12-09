using UnityEngine;
using Photon.Pun;
using System.Collections;
using System.Collections.Generic;

namespace DiepMultiplayer
{
    public class TronEMPShockwave : MonoBehaviour
    {
        public float duration = 0.45f;
        public float maxRadius = 34f;
        private float startTime;

        private void Start()
        {
            startTime = Time.time;
        }

        private void Update()
        {
            float t = (Time.time - startTime) / duration;
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            float radius = Mathf.Lerp(1.5f, maxRadius * 2f, t);
            transform.localScale = new Vector3(radius, 0.12f, radius);
        }
    }

    public abstract class TankBase : MonoBehaviourPunCallbacks
    {
        [Header("Light Cycle Identity")]
        public string tankName = "LightCycle";
        public int actorNumber = -1;
        public bool isBot = false;

        [Header("Stats")]
        public int maxHealth = 100;
        public int currentHealth = 100;
        public int ammo = 0;
        public int kills = 0;
        public float baseMoveSpeed = 20f;
        public float currentMoveSpeed = 20f;

        [Header("Legacy Shooting Config (Unused in Tron)")]
        public float baseFireRate = 0.28f;
        public float currentFireRate = 0.28f;
        protected float nextFireTime = 0f;

        [Header("Visual References")]
        public GameObject bodySphere;
        public Transform turretPivot;
        public GameObject defaultBarrel;
        public GameObject tripleBarrels;
        public GameObject bigBarrel;
        public GameObject shieldBubble;

        [Header("Legacy Fire Points")]
        public Transform defaultFirePoint;
        public Transform[] tripleFirePoints;
        public Transform bigFirePoint;

        [Header("Power-Up State")]
        public PowerUpType currentPowerUp = PowerUpType.None;
        public float powerUpTimer = 0f;
        public bool isShieldActive = false;

        [Header("Tron Grid & Trail Settings")]
        public Vector3 moveDirection = Vector3.forward;
        protected Vector3 queuedTurnDirection = Vector3.zero;
        protected Vector3 lastTurnPosition;
        public float minDistanceBetweenTurns = 1.35f;
        public float baseTrailLifetime = 4.5f;
        public float boostedTrailLifetime = 9.0f;
        public float baseTrailWidth = 0.36f;
        public float boostedTrailWidth = 0.80f;
        public float trailHeight = 1.1f;
        public float segmentStepDistance = 0.65f;
        public float arenaBoundLimit = 68.4f;
        public float spawnGraceTimer = 0.5f;

        [Header("VFX & Bomb Tag")]
        public GameObject explosionVfxPrefab;
        public GameObject trailSegmentPrefab;
        public GameObject shieldVfxPrefab;
        public GameObject empBombVfxPrefab;
        public GameObject overheadBombVisual;
        public bool hasBomb = false;
        private Vector3 baseOverheadBombScale = Vector3.one;

        public Color cycleNeonColor = new Color(0f, 0.95f, 1f);
        protected Vector3 lastTrailPoint;
        protected bool trailInitialized = false;
        protected List<TronTrailSegment> activeTrailSegments = new List<TronTrailSegment>();
        protected Material cachedTrailMat;
        protected Material cachedDarkMat;
        protected TronTrailVFX.MaterialSet cachedTrailVfxMats;
        protected TronTrailVFX.MaterialSet cachedBoostedTrailVfxMats;
        protected GameObject tronVisualRoot;

        private static readonly Color[] EnemyNeonPalette = new Color[]
        {
            new Color(1.0f, 0.32f, 0.0f),   // Classic Tron Orange-Red
            new Color(1.0f, 0.08f, 0.68f),  // Neon Magenta
            new Color(0.15f, 1.0f, 0.25f),  // Neon Lime
            new Color(1.0f, 0.85f, 0.05f),  // Neon Gold
            new Color(0.65f, 0.25f, 1.0f),  // Electric Purple
            new Color(1.0f, 0.12f, 0.22f)   // Neon Crimson
        };

        protected virtual void Awake()
        {
            baseMoveSpeed = 20f;
            currentHealth = maxHealth;
            currentMoveSpeed = baseMoveSpeed;
            currentFireRate = baseFireRate;
            if (GameManager.Instance != null)
            {
                arenaBoundLimit = GameManager.Instance.currentArenaBoundLimit;
            }
            SetWeaponVisual(PowerUpType.None);
            EnsureOverheadBombVisualSetup();
            if (overheadBombVisual != null)
            {
                overheadBombVisual.SetActive(false);
            }
        }

        protected void ConfigureColliderForGameMode()
        {
            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                bool isBombTag = GameManager.IsBombTagMode;
                col.isTrigger = isBombTag;
                if (col is SphereCollider sc)
                {
                    sc.radius = isBombTag ? 1.25f : 0.65f;
                }
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            HandleBombTagTriggerContact(other);
        }

        private void OnTriggerStay(Collider other)
        {
            HandleBombTagTriggerContact(other);
        }

        private void HandleBombTagTriggerContact(Collider other)
        {
            if (!GameManager.IsBombTagMode || other == null || currentHealth <= 0 || !gameObject.activeInHierarchy)
                return;
            if (!IsAuthoritativeInstance())
                return;

            TankBase otherCycle = other.GetComponentInParent<TankBase>();
            if (otherCycle != null && otherCycle != this && otherCycle.currentHealth > 0 && otherCycle.gameObject.activeInHierarchy)
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TryHandleBombTagTouch(this, otherCycle);
                }
            }
        }

        private const float DefaultOverheadBombHeight = 2.30f;
        private const float TargetOverheadBombSize = 1.45f;
        private bool overheadBombInitialized = false;
        private Transform cachedOverheadCanvas;
        private float defaultOverheadCanvasY = 2.4f;
        private Light cachedBombDangerLight;

        /// <summary>
        /// Ensures the overhead 3D bomb visual exists, is centered above the vehicle roof,
        /// uses URP-compatible shaders, and has a visible danger point light.
        /// </summary>
        private void EnsureOverheadBombVisualSetup()
        {
            if (overheadBombInitialized && overheadBombVisual != null)
                return;

            if (cachedOverheadCanvas == null)
            {
                cachedOverheadCanvas = transform.Find("OverheadCanvas");
                if (cachedOverheadCanvas != null)
                {
                    defaultOverheadCanvasY = cachedOverheadCanvas.localPosition.y;
                }
            }

            if (overheadBombVisual == null)
            {
                Transform existing = transform.Find("OverheadBomb");
                if (existing != null)
                {
                    overheadBombVisual = existing.gameObject;
                }
                else
                {
                    overheadBombVisual = new GameObject("OverheadBomb");
                    overheadBombVisual.transform.SetParent(transform, false);
                }
            }

            overheadBombVisual.transform.localPosition = new Vector3(0f, DefaultOverheadBombHeight, 0f);
            if (overheadBombVisual.transform.localScale.sqrMagnitude < 0.0001f)
            {
                overheadBombVisual.transform.localScale = Vector3.one;
            }
            baseOverheadBombScale = overheadBombVisual.transform.localScale;

            Transform primaryMeshRoot = FindPrimaryChildWithMesh(overheadBombVisual.transform);
            if (primaryMeshRoot == null)
            {
                primaryMeshRoot = CreateProceduralBombVisual(overheadBombVisual.transform);
            }
            else
            {
                UpgradeBombMaterialsToURP(overheadBombVisual);
                if (TryCalculateBoundsInContainer(overheadBombVisual.transform, out Bounds localBounds))
                {
                    float maxDim = Mathf.Max(localBounds.size.x, localBounds.size.y, localBounds.size.z, 0.001f);
                    if (maxDim < 0.75f || maxDim > 2.25f)
                    {
                        primaryMeshRoot.localScale *= TargetOverheadBombSize / maxDim;
                        TryCalculateBoundsInContainer(overheadBombVisual.transform, out localBounds);
                    }

                    // Koreksi offset lama yang menenggelamkan BombMesh hingga y ~ -2.30 di bawah lantai.
                    if (localBounds.center.magnitude > 0.2f)
                    {
                        primaryMeshRoot.localPosition -= localBounds.center;
                    }
                }
            }

            cachedBombDangerLight = overheadBombVisual.GetComponentInChildren<Light>(true);
            if (cachedBombDangerLight == null)
            {
                GameObject glowObj = new GameObject("BombDangerLight");
                glowObj.transform.SetParent(overheadBombVisual.transform, false);
                glowObj.transform.localPosition = Vector3.zero;
                cachedBombDangerLight = glowObj.AddComponent<Light>();
                cachedBombDangerLight.type = LightType.Point;
                cachedBombDangerLight.color = new Color(1f, 0.25f, 0.08f, 1f);
                cachedBombDangerLight.range = 6.5f;
                cachedBombDangerLight.intensity = 4.2f;
            }

            overheadBombInitialized = true;
        }

        private static Transform FindPrimaryChildWithMesh(Transform container)
        {
            MeshFilter[] filters = container.GetComponentsInChildren<MeshFilter>(true);
            foreach (var mf in filters)
            {
                if (mf == null || mf.sharedMesh == null || mf.transform == container) continue;
                Transform cur = mf.transform;
                while (cur.parent != null && cur.parent != container)
                {
                    cur = cur.parent;
                }
                if (cur.parent == container) return cur;
            }
            return null;
        }

        private static bool TryCalculateBoundsInContainer(Transform container, out Bounds localBounds)
        {
            localBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool hasBounds = false;
            Matrix4x4 containerWorldToLocal = container.worldToLocalMatrix;

            foreach (var mf in container.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds meshB = mf.sharedMesh.bounds;
                Vector3 c = meshB.center;
                Vector3 e = meshB.extents;
                Matrix4x4 toContainer = containerWorldToLocal * mf.transform.localToWorldMatrix;

                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sy = -1; sy <= 1; sy += 2)
                    {
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            Vector3 pt = toContainer.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                            if (!hasBounds)
                            {
                                localBounds = new Bounds(pt, Vector3.zero);
                                hasBounds = true;
                            }
                            else
                            {
                                localBounds.Encapsulate(pt);
                            }
                        }
                    }
                }
            }
            return hasBounds;
        }

        private static void UpgradeBombMaterialsToURP(GameObject root)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return;

            foreach (var mr in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = mr.materials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material mat = mats[i];
                    if (mat != null && mat.shader != null &&
                        (mat.shader.name == "Standard" || mat.shader.name.Contains("Error")))
                    {
                        Material upgraded = new Material(urpLit);
                        if (mat.HasProperty("_Color")) upgraded.SetColor("_BaseColor", mat.GetColor("_Color"));
                        if (mat.HasProperty("_MainTex")) upgraded.SetTexture("_BaseMap", mat.GetTexture("_MainTex"));
                        mats[i] = upgraded;
                        changed = true;
                    }
                }
                if (changed) mr.materials = mats;
            }
        }

        private static Transform CreateProceduralBombVisual(Transform parent)
        {
            GameObject holder = new GameObject("BombFallback");
            holder.transform.SetParent(parent, false);

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "BombBody";
            sphere.transform.SetParent(holder.transform, false);
            sphere.transform.localScale = Vector3.one * 1.05f;
            Destroy(sphere.GetComponent<Collider>());
            Renderer bodyRend = sphere.GetComponent<Renderer>();
            if (bodyRend != null && urpLit != null)
            {
                Material bodyMat = new Material(urpLit);
                bodyMat.SetColor("_BaseColor", new Color(0.12f, 0.12f, 0.15f));
                bodyMat.SetColor("_Color", new Color(0.12f, 0.12f, 0.15f));
                bodyRend.material = bodyMat;
            }

            GameObject spark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            spark.name = "BombSpark";
            spark.transform.SetParent(holder.transform, false);
            spark.transform.localPosition = new Vector3(0f, 0.68f, 0f);
            spark.transform.localScale = Vector3.one * 0.34f;
            Destroy(spark.GetComponent<Collider>());
            Renderer sparkRend = spark.GetComponent<Renderer>();
            if (sparkRend != null && urpLit != null)
            {
                Material sparkMat = new Material(urpLit);
                sparkMat.SetColor("_BaseColor", new Color(1f, 0.28f, 0.05f));
                sparkMat.SetColor("_Color", new Color(1f, 0.28f, 0.05f));
                sparkMat.EnableKeyword("_EMISSION");
                sparkMat.SetColor("_EmissionColor", new Color(1f, 0.35f, 0.05f) * 3.5f);
                sparkRend.material = sparkMat;
            }

            return holder.transform;
        }

        public void SetBombActive(bool active)
        {
            hasBomb = active;
            EnsureOverheadBombVisualSetup();
            if (overheadBombVisual != null)
            {
                overheadBombVisual.SetActive(active);
                overheadBombVisual.transform.localScale = baseOverheadBombScale;
            }
            if (cachedOverheadCanvas != null)
            {
                Vector3 canvasPos = cachedOverheadCanvas.localPosition;
                canvasPos.y = active ? (defaultOverheadCanvasY + 0.90f) : defaultOverheadCanvasY;
                cachedOverheadCanvas.localPosition = canvasPos;
            }
        }

        protected virtual void Update()
        {
            if (spawnGraceTimer > 0f)
            {
                spawnGraceTimer -= Time.deltaTime;
            }

            UpdatePowerUpTimer();
            UpdateOverheadBombVisual();
        }

        private void UpdateOverheadBombVisual()
        {
            if (overheadBombVisual == null && !hasBomb) return;
            if (hasBomb) EnsureOverheadBombVisualSetup();
            if (overheadBombVisual == null) return;

            if (overheadBombVisual.activeSelf != hasBomb)
            {
                overheadBombVisual.SetActive(hasBomb);
                if (cachedOverheadCanvas != null)
                {
                    Vector3 canvasPos = cachedOverheadCanvas.localPosition;
                    canvasPos.y = hasBomb ? (defaultOverheadCanvasY + 0.90f) : defaultOverheadCanvasY;
                    cachedOverheadCanvas.localPosition = canvasPos;
                }
            }
            if (!hasBomb) return;

            overheadBombVisual.transform.Rotate(Vector3.up, 150f * Time.deltaTime, Space.World);
            float tLeft = GameManager.Instance != null ? GameManager.Instance.bombTimer : 10f;
            float pulseSpeed = tLeft < 4f ? 14f : 5f;
            float pulseAmp = tLeft < 4f ? 0.22f : 0.08f;
            float factor = 1f + Mathf.Sin(Time.time * pulseSpeed) * pulseAmp;
            overheadBombVisual.transform.localScale = baseOverheadBombScale * factor;

            Vector3 bombLocalPos = overheadBombVisual.transform.localPosition;
            bombLocalPos.y = DefaultOverheadBombHeight + Mathf.Sin(Time.time * 4.5f) * 0.12f;
            overheadBombVisual.transform.localPosition = bombLocalPos;

            if (cachedBombDangerLight != null)
            {
                cachedBombDangerLight.intensity = 3.2f + (Mathf.Sin(Time.time * pulseSpeed) * 0.5f + 0.5f) * 3.0f;
            }
        }

        protected virtual void OnDisable()
        {
            ClearAllTrails();
        }

        protected virtual void OnDestroy()
        {
            ClearAllTrails();
            cachedTrailVfxMats?.DestroyAll();
            cachedBoostedTrailVfxMats?.DestroyAll();
        }

        public Color GetAssignedNeonColor(bool isLocalPlayer, int id)
        {
            if (isLocalPlayer)
            {
                return new Color(0.0f, 0.95f, 1.0f); // Iconic Tron Cyan for local player
            }
            int idx = Mathf.Abs(id) % EnemyNeonPalette.Length;
            return EnemyNeonPalette[idx];
        }

        public void SetupTronCycleVisuals(Color neonColor)
        {
            cycleNeonColor = neonColor;

            // Hide legacy tank visuals
            if (bodySphere != null) bodySphere.SetActive(false);
            if (turretPivot != null) turretPivot.gameObject.SetActive(false);
            if (defaultBarrel != null) defaultBarrel.SetActive(false);
            if (tripleBarrels != null) tripleBarrels.SetActive(false);
            if (bigBarrel != null) bigBarrel.SetActive(false);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            cachedTrailMat = new Material(shader);
            cachedTrailMat.color = neonColor;
            if (cachedTrailMat.HasProperty("_EmissionColor"))
            {
                cachedTrailMat.EnableKeyword("_EMISSION");
                cachedTrailMat.SetColor("_EmissionColor", neonColor * 1.8f);
            }

            cachedDarkMat = new Material(shader);
            cachedDarkMat.color = new Color(0.07f, 0.08f, 0.12f);

            // Build shared Tron Light-Ribbon trail VFX materials for this vehicle
            cachedTrailVfxMats?.DestroyAll();
            cachedBoostedTrailVfxMats?.DestroyAll();
            cachedTrailVfxMats = TronTrailVFX.CreateMaterialSet(neonColor, false);
            cachedBoostedTrailVfxMats = TronTrailVFX.CreateMaterialSet(neonColor, true);

            Transform existingVisual = transform.Find("TronCycleVisual");
            if (existingVisual != null)
            {
                tronVisualRoot = existingVisual.gameObject;
                // Keep custom 3D Car FBX materials (Car.shader) intact; only recolor legacy primitive parts
                if (existingVisual.Find("CarModel") == null)
                {
                    ApplyNeonMaterialToVisual(tronVisualRoot.transform);
                }
            }
            else
            {
                BuildProceduralTronCycle();
            }

            UpgradeShieldBubbleToTronVFX(neonColor);
        }

        private void UpgradeShieldBubbleToTronVFX(Color accentColor)
        {
            bool wasActive = shieldBubble != null && shieldBubble.activeSelf;

            TronShieldVFX existingVfx = shieldBubble != null ? shieldBubble.GetComponent<TronShieldVFX>() : null;
            if (existingVfx != null)
            {
                existingVfx.SetColors(new Color(1.0f, 0.86f, 0.12f), accentColor);
                shieldBubble.transform.localScale = Vector3.one;
                return;
            }

            if (shieldBubble != null)
            {
                Destroy(shieldBubble);
            }

            GameObject prefab = shieldVfxPrefab != null
                ? shieldVfxPrefab
                : (GameManager.Instance != null && GameManager.Instance.shieldVfxPrefab != null
                    ? GameManager.Instance.shieldVfxPrefab
                    : Resources.Load<GameObject>("TronShieldVFX"));
            GameObject newShield = prefab != null
                ? Instantiate(prefab, transform)
                : new GameObject("ShieldBubble");

            if (prefab == null)
            {
                newShield.transform.SetParent(transform, false);
                newShield.AddComponent<TronShieldVFX>();
            }

            newShield.name = "ShieldBubble";
            newShield.transform.localPosition = Vector3.zero;
            newShield.transform.localRotation = Quaternion.identity;
            newShield.transform.localScale = Vector3.one;

            TronShieldVFX shieldVfx = newShield.GetComponent<TronShieldVFX>();
            if (shieldVfx != null)
            {
                shieldVfx.SetColors(new Color(1.0f, 0.86f, 0.12f), accentColor);
            }

            newShield.SetActive(wasActive);
            shieldBubble = newShield;
        }

        private void ApplyNeonMaterialToVisual(Transform root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in renderers)
            {
                if (mr.gameObject.name.Contains("Neon") || mr.gameObject.name.Contains("Wheel") || mr.gameObject.name.Contains("Canopy"))
                {
                    mr.sharedMaterial = cachedTrailMat;
                }
                else
                {
                    mr.sharedMaterial = cachedDarkMat;
                }
            }
        }

        private void BuildProceduralTronCycle()
        {
            tronVisualRoot = new GameObject("TronCycleVisual");
            tronVisualRoot.transform.SetParent(transform);
            tronVisualRoot.transform.localPosition = Vector3.zero;
            tronVisualRoot.transform.localRotation = Quaternion.identity;

            // 1. Dark Cyber Chassis Core
            GameObject chassis = GameObject.CreatePrimitive(PrimitiveType.Cube);
            chassis.name = "ChassisCore";
            chassis.transform.SetParent(tronVisualRoot.transform);
            chassis.transform.localPosition = new Vector3(0f, 0.25f, 0f);
            chassis.transform.localScale = new Vector3(0.72f, 0.48f, 2.0f);
            chassis.GetComponent<MeshRenderer>().sharedMaterial = cachedDarkMat;
            Destroy(chassis.GetComponent<Collider>());

            // 2. Glowing Neon Canopy Spine
            GameObject canopy = GameObject.CreatePrimitive(PrimitiveType.Cube);
            canopy.name = "NeonCanopy";
            canopy.transform.SetParent(tronVisualRoot.transform);
            canopy.transform.localPosition = new Vector3(0f, 0.52f, -0.05f);
            canopy.transform.localScale = new Vector3(0.46f, 0.28f, 1.45f);
            canopy.GetComponent<MeshRenderer>().sharedMaterial = cachedTrailMat;
            Destroy(canopy.GetComponent<Collider>());

            // 3. Glowing Side Neon Rails
            GameObject sideRails = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sideRails.name = "NeonRails";
            sideRails.transform.SetParent(tronVisualRoot.transform);
            sideRails.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            sideRails.transform.localScale = new Vector3(0.86f, 0.14f, 1.75f);
            sideRails.GetComponent<MeshRenderer>().sharedMaterial = cachedTrailMat;
            Destroy(sideRails.GetComponent<Collider>());

            // 4. Front Light Wheel
            GameObject frontWheel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            frontWheel.name = "FrontWheelNeon";
            frontWheel.transform.SetParent(tronVisualRoot.transform);
            frontWheel.transform.localPosition = new Vector3(0f, 0.24f, 0.92f);
            frontWheel.transform.localScale = new Vector3(0.45f, 0.72f, 0.78f);
            frontWheel.GetComponent<MeshRenderer>().sharedMaterial = cachedTrailMat;
            Destroy(frontWheel.GetComponent<Collider>());

            // 5. Rear Light Wheel
            GameObject rearWheel = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rearWheel.name = "RearWheelNeon";
            rearWheel.transform.SetParent(tronVisualRoot.transform);
            rearWheel.transform.localPosition = new Vector3(0f, 0.24f, -0.92f);
            rearWheel.transform.localScale = new Vector3(0.48f, 0.72f, 0.78f);
            rearWheel.GetComponent<MeshRenderer>().sharedMaterial = cachedTrailMat;
            Destroy(rearWheel.GetComponent<Collider>());
        }

        public void InitializeDirectionAndTrail(Vector3 initialDir)
        {
            if (GameManager.Instance != null)
            {
                arenaBoundLimit = GameManager.Instance.currentArenaBoundLimit;
            }
            moveDirection = SnapToCardinal(initialDir);
            queuedTurnDirection = Vector3.zero;
            transform.rotation = Quaternion.LookRotation(moveDirection);
            lastTurnPosition = transform.position;
            lastTrailPoint = GetRearEmitterPosition();
            trailInitialized = true;
            spawnGraceTimer = 0.55f;
        }

        public static Vector3 SnapToCardinal(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.001f) return Vector3.forward;
            if (Mathf.Abs(dir.x) > Mathf.Abs(dir.z))
            {
                return dir.x >= 0f ? Vector3.right : Vector3.left;
            }
            return dir.z >= 0f ? Vector3.forward : Vector3.back;
        }

        public Vector3 GetRearEmitterPosition()
        {
            Vector3 pos = transform.position;
            pos.y = 0.5f;
            return pos;
        }

        public bool RequestTurn90(Vector3 desiredDir)
        {
            desiredDir = SnapToCardinal(desiredDir);

            // Only allow 90-degree perpendicular turns (prevents 180-degree instant self-collision)
            if (Mathf.Abs(Vector3.Dot(desiredDir, moveDirection)) > 0.1f)
            {
                // If we already have a queued perpendicular turn, allow queuing a second turn perpendicular to the queued turn (for fast U-turns)
                if (queuedTurnDirection != Vector3.zero && Mathf.Abs(Vector3.Dot(desiredDir, queuedTurnDirection)) < 0.1f)
                {
                    return false;
                }
                return false;
            }

            float distSinceLastTurn = Vector3.Distance(transform.position, lastTurnPosition);
            if (distSinceLastTurn >= minDistanceBetweenTurns)
            {
                ExecuteTurn(desiredDir);
                return true;
            }
            else
            {
                queuedTurnDirection = desiredDir;
                return false;
            }
        }

        protected void ProcessQueuedTurn()
        {
            if (queuedTurnDirection != Vector3.zero)
            {
                float distSinceLastTurn = Vector3.Distance(transform.position, lastTurnPosition);
                if (distSinceLastTurn >= minDistanceBetweenTurns)
                {
                    Vector3 turnDir = queuedTurnDirection;
                    queuedTurnDirection = Vector3.zero;
                    if (Mathf.Abs(Vector3.Dot(turnDir, moveDirection)) < 0.1f)
                    {
                        ExecuteTurn(turnDir);
                    }
                }
            }
        }

        protected void ExecuteTurn(Vector3 newCardinalDir)
        {
            // Seal trail segment right up to the turn corner (Tron mode only)
            if (!GameManager.IsBombTagMode && trailInitialized && spawnGraceTimer <= 0.25f)
            {
                Vector3 cornerPos = transform.position;
                cornerPos.y = 0.5f;
                if (Vector3.Distance(lastTrailPoint, cornerPos) > 0.15f)
                {
                    SpawnTrailSegmentBetween(lastTrailPoint, cornerPos);
                }
                lastTrailPoint = cornerPos;
            }

            moveDirection = newCardinalDir;
            transform.rotation = Quaternion.LookRotation(moveDirection);
            lastTurnPosition = transform.position;
            queuedTurnDirection = Vector3.zero;
        }

        protected void UpdateTrailSpawning()
        {
            if (GameManager.IsBombTagMode) return;
            if (currentHealth <= 0 || !gameObject.activeInHierarchy) return;

            Vector3 rearPos = GetRearEmitterPosition();
            if (!trailInitialized)
            {
                lastTrailPoint = rearPos;
                trailInitialized = true;
                return;
            }

            float dist = Vector3.Distance(lastTrailPoint, rearPos);
            if (dist >= segmentStepDistance)
            {
                // Avoid spawning huge teleport segments on respawn
                if (dist < 8f)
                {
                    SpawnTrailSegmentBetween(lastTrailPoint, rearPos);
                }
                lastTrailPoint = rearPos;
            }
        }

        protected void SpawnTrailSegmentBetween(Vector3 startPos, Vector3 endPos)
        {
            Vector3 diff = endPos - startPos;
            diff.y = 0f;
            float length = diff.magnitude;
            if (length < 0.08f) return;

            bool isTrailBoosted = (currentPowerUp == PowerUpType.TrailBoost);
            float width = isTrailBoosted ? boostedTrailWidth : baseTrailWidth;
            float height = isTrailBoosted ? trailHeight * 1.15f : trailHeight;
            float duration = isTrailBoosted ? boostedTrailLifetime : baseTrailLifetime;

            Vector3 mid = (startPos + endPos) * 0.5f;
            mid.y = height * 0.5f;
            Quaternion rot = Quaternion.LookRotation(diff.normalized);
            Vector3 scale = new Vector3(width, height, length + 0.04f);

            if (cachedTrailVfxMats == null)
            {
                cachedTrailVfxMats = TronTrailVFX.CreateMaterialSet(cycleNeonColor, false);
                cachedBoostedTrailVfxMats = TronTrailVFX.CreateMaterialSet(cycleNeonColor, true);
            }

            TronTrailVFX.MaterialSet activeMats = isTrailBoosted ? cachedBoostedTrailVfxMats : cachedTrailVfxMats;
            GameObject prefab = trailSegmentPrefab != null
                ? trailSegmentPrefab
                : (GameManager.Instance != null ? GameManager.Instance.trailSegmentPrefab : null);

            GameObject segObj;
            if (prefab != null)
            {
                segObj = Instantiate(prefab, mid, rot);
                segObj.transform.localScale = scale;
                TronTrailVFX vfx = segObj.GetComponent<TronTrailVFX>();
                if (vfx != null)
                {
                    vfx.ApplySharedMaterials(activeMats, cycleNeonColor, isTrailBoosted);
                }
            }
            else
            {
                segObj = TronTrailVFX.CreateRuntimeSegment(mid, rot, scale, activeMats, cycleNeonColor, isTrailBoosted);
            }

            segObj.name = "TronTrail_" + tankName;

            BoxCollider col = segObj.GetComponent<BoxCollider>();
            if (col == null) col = segObj.AddComponent<BoxCollider>();
            col.isTrigger = true;

            TronTrailSegment seg = segObj.GetComponent<TronTrailSegment>();
            if (seg == null) seg = segObj.AddComponent<TronTrailSegment>();
            seg.trailVfx = segObj.GetComponent<TronTrailVFX>();
            seg.Initialize(this, duration, height);
            activeTrailSegments.Add(seg);
        }

        public void ClearAllTrails()
        {
            for (int i = activeTrailSegments.Count - 1; i >= 0; i--)
            {
                if (activeTrailSegments[i] != null)
                {
                    Destroy(activeTrailSegments[i].gameObject);
                }
            }
            activeTrailSegments.Clear();
            trailInitialized = false;
        }

        public void TriggerEMPBlast(float radius = 34f)
        {
            // Destroy all enemy trail segments within radius
            TronTrailSegment[] allSegments = FindObjectsByType<TronTrailSegment>(FindObjectsSortMode.None);
            foreach (var seg in allSegments)
            {
                if (seg == null) continue;
                bool isOwnTrail = (seg.ownerActorNumber == actorNumber && seg.ownerIsBot == isBot);
                if (!isOwnTrail)
                {
                    float d = Vector3.Distance(transform.position, seg.transform.position);
                    if (d <= radius)
                    {
                        Destroy(seg.gameObject);
                    }
                }
            }

            // Spawn Tron EMP Bomb Power-Up explosion VFX (replaces legacy primitive cylinder EMPShockwave)
            Color empPrimary = new Color(0.95f, 0.18f, 0.90f);
            Color empSecondary = cycleNeonColor;
            GameObject bombPrefab = empBombVfxPrefab != null
                ? empBombVfxPrefab
                : (GameManager.Instance != null ? GameManager.Instance.empBombVfxPrefab : null);
            TronEMPBombVFX.Spawn(bombPrefab, new Vector3(transform.position.x, 0.15f, transform.position.z), radius, empPrimary, empSecondary, false);
        }

        protected void CheckAuthoritativeCollisions()
        {
            if (currentHealth <= 0 || !gameObject.activeInHierarchy) return;

            Vector3 pos = transform.position;

            // 1. Check Arena Outer Boundary Walls
            if (Mathf.Abs(pos.x) >= arenaBoundLimit || Mathf.Abs(pos.z) >= arenaBoundLimit)
            {
                if (isShieldActive || spawnGraceTimer > 0f || GameManager.IsBombTagMode)
                {
                    // Auto-bounce / turn 90 degrees inside arena when Shielded or in Bomb Tag
                    pos.x = Mathf.Clamp(pos.x, -arenaBoundLimit + 0.6f, arenaBoundLimit - 0.6f);
                    pos.z = Mathf.Clamp(pos.z, -arenaBoundLimit + 0.6f, arenaBoundLimit - 0.6f);
                    transform.position = pos;

                    Vector3 safeTurn = GetSafeBounceDirection(pos);
                    ExecuteTurn(safeTurn);
                    return;
                }
                else
                {
                    CrashIntoWallOrSelf("Dinding Arena");
                    return;
                }
            }

            if (spawnGraceTimer > 0f && !GameManager.IsBombTagMode) return;

            if (GameManager.IsBombTagMode)
            {
                // Generous full-body & front bumper detection in Bomb Tag so side/rear/diagonal bumps always transfer cleanly
                Collider[] bodyHits = Physics.OverlapSphere(transform.position, 1.55f, ~0, QueryTriggerInteraction.Collide);
                if (ProcessBombTagColliderHits(bodyHits)) return;

                Vector3 frontPos = transform.position + moveDirection * 0.95f;
                Collider[] frontHits = Physics.OverlapSphere(frontPos, 1.25f, ~0, QueryTriggerInteraction.Collide);
                ProcessBombTagColliderHits(frontHits);
                return;
            }

            // 2. Check Overlap at Front Nose of Light Cycle / Car (Tron Mode)
            Vector3 nosePos = transform.position + moveDirection * 0.85f;
            Collider[] hits = Physics.OverlapSphere(nosePos, 0.45f);
            foreach (Collider hit in hits)
            {
                if (hit == null) continue;

                TronTrailSegment seg = hit.GetComponent<TronTrailSegment>();
                if (seg != null)
                {
                    OnHitTrailSegment(seg);
                    if (currentHealth <= 0) return;
                    continue;
                }

                TankBase otherCycle = hit.GetComponentInParent<TankBase>();
                if (otherCycle != null && otherCycle != this && otherCycle.currentHealth > 0 && otherCycle.gameObject.activeInHierarchy)
                {
                    OnHitOtherCycle(otherCycle);
                    if (currentHealth <= 0) return;
                }
            }
        }

        private bool ProcessBombTagColliderHits(Collider[] hits)
        {
            if (hits == null || GameManager.Instance == null) return false;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider hit = hits[i];
                if (hit == null) continue;
                TankBase otherCycle = hit.GetComponentInParent<TankBase>();
                if (otherCycle != null && otherCycle != this && otherCycle.currentHealth > 0 && otherCycle.gameObject.activeInHierarchy)
                {
                    if (GameManager.Instance.TryHandleBombTagTouch(this, otherCycle))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Steers/pushes a tank briefly away after passing or blocking a bomb so cars separate cleanly.
        /// </summary>
        public void PushAwayFromContact(Vector3 otherPos)
        {
            if (!IsAuthoritativeInstance() || currentHealth <= 0) return;
            Vector3 away = transform.position - otherPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = -moveDirection;
            away.Normalize();

            Vector3 newPos = transform.position + away * 1.15f;
            newPos.x = Mathf.Clamp(newPos.x, -arenaBoundLimit + 1.0f, arenaBoundLimit - 1.0f);
            newPos.z = Mathf.Clamp(newPos.z, -arenaBoundLimit + 1.0f, arenaBoundLimit - 1.0f);
            transform.position = newPos;

            // Turn 90 deg or away from target if heading directly at them
            if (Vector3.Dot(moveDirection, -away) > 0.45f)
            {
                Vector3 bounceDir = SnapToCardinal(away);
                if (Mathf.Abs(Vector3.Dot(bounceDir, moveDirection)) > 0.1f)
                {
                    Vector3 left = SnapToCardinal(Vector3.Cross(moveDirection, Vector3.up));
                    bounceDir = Vector3.Dot(left, away) >= 0f ? left : -left;
                }
                ExecuteTurn(bounceDir);
            }
        }

        private Vector3 GetSafeBounceDirection(Vector3 pos)
        {
            if (Mathf.Abs(moveDirection.x) > 0.5f)
            {
                // Currently moving East/West -> turn North or South towards center
                return pos.z > 0f ? Vector3.back : Vector3.forward;
            }
            else
            {
                // Currently moving North/South -> turn East or West towards center
                return pos.x > 0f ? Vector3.left : Vector3.right;
            }
        }

        public virtual void OnHitTrailSegment(TronTrailSegment seg)
        {
            if (seg == null || currentHealth <= 0 || spawnGraceTimer > 0f) return;
            if (!IsAuthoritativeInstance()) return;

            bool isOwnSegment = (seg.ownerTank == this) || (seg.ownerActorNumber == actorNumber && seg.ownerIsBot == isBot);

            // Own trail never kills the owner
            if (isOwnSegment)
            {
                return;
            }

            if (isShieldActive)
            {
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayShieldBlock(transform.position);
                }
                if (shieldBubble != null)
                {
                    TronShieldVFX sVfx = shieldBubble.GetComponent<TronShieldVFX>();
                    if (sVfx != null) sVfx.TriggerBlockFlash();
                }
                Destroy(seg.gameObject);
                return;
            }

            currentHealth = 0;
            Die(seg.ownerName, seg.ownerActorNumber, seg.ownerIsBot);
        }

        public virtual void OnHitOtherCycle(TankBase otherCycle)
        {
            if (otherCycle == null || otherCycle == this || currentHealth <= 0) return;
            if (!IsAuthoritativeInstance()) return;

            if (GameManager.IsBombTagMode)
            {
                if (GameManager.Instance != null)
                {
                    GameManager.Instance.TryHandleBombTagTouch(this, otherCycle);
                }
                return;
            }

            if (spawnGraceTimer > 0f) return;

            if (isShieldActive)
            {
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayShieldBlock(transform.position);
                }
                if (shieldBubble != null)
                {
                    TronShieldVFX sVfx = shieldBubble.GetComponent<TronShieldVFX>();
                    if (sVfx != null) sVfx.TriggerBlockFlash();
                }
                return;
            }

            currentHealth = 0;
            Die(otherCycle.tankName, otherCycle.actorNumber, otherCycle.isBot);
        }

        protected void CrashIntoWallOrSelf(string defaultCause)
        {
            if (currentHealth <= 0) return;
            currentHealth = 0;

            // Check if an opponent trapped/forced us within 8 units so they get credit for the trap kill!
            string killerName = defaultCause;
            int killerActor = -1;
            bool killerIsBot = false;
            float closestDist = 8.0f;

            TronTrailSegment[] allSegs = FindObjectsByType<TronTrailSegment>(FindObjectsSortMode.None);
            foreach (var seg in allSegs)
            {
                if (seg == null) continue;
                if (seg.ownerActorNumber == actorNumber && seg.ownerIsBot == isBot) continue;

                float d = Vector3.Distance(transform.position, seg.transform.position);
                if (d < closestDist)
                {
                    closestDist = d;
                    killerName = seg.ownerName;
                    killerActor = seg.ownerActorNumber;
                    killerIsBot = seg.ownerIsBot;
                }
            }

            Die(killerName, killerActor, killerIsBot);
        }

        protected virtual bool IsAuthoritativeInstance()
        {
            return true;
        }

        protected void UpdatePowerUpTimer()
        {
            if (currentPowerUp != PowerUpType.None)
            {
                powerUpTimer -= Time.deltaTime;
                if (isShieldActive && shieldBubble != null)
                {
                    TronShieldVFX sVfx = shieldBubble.GetComponent<TronShieldVFX>();
                    if (sVfx != null) sVfx.SetLowTimeWarning(powerUpTimer <= 1.5f);
                }
                if (powerUpTimer <= 0f)
                {
                    ResetPowerUps();
                }
            }
        }

        public virtual void AddAmmo(int amount)
        {
            ammo += amount;
        }

        public virtual void ApplyPowerUp(PowerUpType type, float duration)
        {
            if (type == PowerUpType.EMP)
            {
                TriggerEMPBlast(36f);
                currentPowerUp = PowerUpType.EMP;
                powerUpTimer = 2.0f;
                return;
            }

            ResetPowerUps();
            currentPowerUp = type;
            powerUpTimer = duration;

            switch (type)
            {
                case PowerUpType.SpeedBoost:
                    currentMoveSpeed = baseMoveSpeed * 1.65f;
                    break;

                case PowerUpType.Shield:
                    isShieldActive = true;
                    if (shieldBubble == null || shieldBubble.GetComponent<TronShieldVFX>() == null)
                    {
                        UpgradeShieldBubbleToTronVFX(cycleNeonColor);
                    }
                    if (shieldBubble != null) shieldBubble.SetActive(true);
                    break;

                case PowerUpType.TrailBoost:
                    // Trail segments spawned while active are thicker and last 2x longer
                    break;
            }
        }

        public virtual void ResetPowerUps()
        {
            currentPowerUp = PowerUpType.None;
            powerUpTimer = 0f;
            currentMoveSpeed = baseMoveSpeed;
            currentFireRate = baseFireRate;
            isShieldActive = false;

            if (shieldBubble != null)
            {
                TronShieldVFX sVfx = shieldBubble.GetComponent<TronShieldVFX>();
                if (sVfx != null) sVfx.SetLowTimeWarning(false);
                shieldBubble.SetActive(false);
            }
            SetWeaponVisual(PowerUpType.None);
        }

        protected void SetWeaponVisual(PowerUpType type)
        {
            if (defaultBarrel != null) defaultBarrel.SetActive(false);
            if (tripleBarrels != null) tripleBarrels.SetActive(false);
            if (bigBarrel != null) bigBarrel.SetActive(false);
        }

        public virtual void TakeDamage(int damage, string attackerName, int attackerActorNumber, bool attackerIsBot)
        {
            if (isShieldActive || spawnGraceTimer > 0f)
            {
                return;
            }

            currentHealth -= damage;
            if (currentHealth <= 0)
            {
                currentHealth = 0;
                Die(attackerName, attackerActorNumber, attackerIsBot);
            }
        }

        public abstract void Die(string attackerName, int attackerActorNumber, bool attackerIsBot);
        public abstract void Respawn();
    }
}
