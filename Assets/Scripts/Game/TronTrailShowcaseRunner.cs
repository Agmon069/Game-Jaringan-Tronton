using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    public class TronTrailShowcaseRunner : MonoBehaviour
    {
        [System.Serializable]
        public class DemoLightCycle
        {
            public string label = "LightCycle";
            public Transform vehicleRoot;
            public ParticleSystem rearSparksPS;
            public Light rearEmitterLight;
            public Color neonColor = new Color(0.0f, 0.95f, 1.0f);
            public Vector3[] waypoints;
            public float speed = 10.5f;
            public float trailLifetime = 3.2f;
            public float trailWidth = 0.30f;
            public float trailHeight = 1.05f;
            public float rearEmitterOffset = 1.35f;

            [System.NonSerialized] public int waypointIndex;
            [System.NonSerialized] public Vector3 lastTrailPoint;
            [System.NonSerialized] public bool trailStarted;
            [System.NonSerialized] public TronTrailVFX.MaterialSet normalMats;
            [System.NonSerialized] public TronTrailVFX.MaterialSet boostedMats;
            [System.NonSerialized] public readonly List<TronTrailSegment> spawnedSegments = new List<TronTrailSegment>();
        }

        [Header("Trail Prefab (Assets/Prefabs/VFX/TronTrailVFX.prefab)")]
        public GameObject trailSegmentPrefab;
        public Material sparkMaterial;

        [Header("Showcase State")]
        public bool isRunning = true;
        public bool trailBoostActive = false;
        public float segmentStep = 0.50f;

        [Header("Demo Light Cycles")]
        public DemoLightCycle[] cycles;

        private void Start()
        {
            InitializeCycles();
        }

        private void OnDestroy()
        {
            ClearAllDemoTrails();
            if (cycles == null) return;
            foreach (var c in cycles)
            {
                if (c == null) continue;
                c.normalMats?.DestroyAll();
                c.boostedMats?.DestroyAll();
            }
        }

        private void Update()
        {
            if (!isRunning || cycles == null) return;

            float dt = Time.deltaTime;
            for (int i = 0; i < cycles.Length; i++)
            {
                UpdateCycle(cycles[i], dt);
            }
        }

        public void InitializeCycles()
        {
            if (cycles == null) return;

            for (int i = 0; i < cycles.Length; i++)
            {
                DemoLightCycle c = cycles[i];
                if (c == null || c.vehicleRoot == null || c.waypoints == null || c.waypoints.Length < 2) continue;

                RebuildCycleMaterials(c);
                c.waypointIndex = 1;
                c.vehicleRoot.position = c.waypoints[0];
                Vector3 dir = (c.waypoints[1] - c.waypoints[0]).normalized;
                if (dir.sqrMagnitude > 0.001f)
                {
                    c.vehicleRoot.rotation = Quaternion.LookRotation(dir);
                }

                c.lastTrailPoint = GetRearPoint(c);
                c.trailStarted = true;
                UpdateRearEmitterColor(c);
            }
        }

        public void SetHeroColor(Color newColor)
        {
            if (cycles == null || cycles.Length == 0 || cycles[0] == null) return;
            cycles[0].neonColor = newColor;
            RebuildCycleMaterials(cycles[0]);
            UpdateRearEmitterColor(cycles[0]);

            TronTrailVFX.MaterialSet activeMats = trailBoostActive ? cycles[0].boostedMats : cycles[0].normalMats;
            for (int i = cycles[0].spawnedSegments.Count - 1; i >= 0; i--)
            {
                TronTrailSegment seg = cycles[0].spawnedSegments[i];
                if (seg == null) { cycles[0].spawnedSegments.RemoveAt(i); continue; }
                if (seg.trailVfx != null)
                {
                    seg.trailVfx.ApplySharedMaterials(activeMats, newColor, trailBoostActive);
                }
            }
        }

        public void SetTrailBoost(bool boosted)
        {
            trailBoostActive = boosted;
        }

        public void ClearAllDemoTrails()
        {
            if (cycles == null) return;
            for (int i = 0; i < cycles.Length; i++)
            {
                DemoLightCycle c = cycles[i];
                if (c == null) continue;
                for (int s = c.spawnedSegments.Count - 1; s >= 0; s--)
                {
                    if (c.spawnedSegments[s] != null)
                    {
                        Destroy(c.spawnedSegments[s].gameObject);
                    }
                }
                c.spawnedSegments.Clear();
                if (c.vehicleRoot != null)
                {
                    c.lastTrailPoint = GetRearPoint(c);
                }
            }
        }

        private void RebuildCycleMaterials(DemoLightCycle c)
        {
            c.normalMats?.DestroyAll();
            c.boostedMats?.DestroyAll();
            c.normalMats = TronTrailVFX.CreateMaterialSet(c.neonColor, false);
            c.boostedMats = TronTrailVFX.CreateMaterialSet(c.neonColor, true);
        }

        private void UpdateRearEmitterColor(DemoLightCycle c)
        {
            if (c.rearEmitterLight != null)
            {
                c.rearEmitterLight.color = c.neonColor;
            }
            if (c.rearSparksPS != null)
            {
                var main = c.rearSparksPS.main;
                main.startColor = new ParticleSystem.MinMaxGradient(Color.white, c.neonColor);
                if (sparkMaterial != null)
                {
                    var pr = c.rearSparksPS.GetComponent<ParticleSystemRenderer>();
                    if (pr != null) pr.sharedMaterial = sparkMaterial;
                }
                if (Application.isPlaying && !c.rearSparksPS.isPlaying)
                {
                    c.rearSparksPS.Play(true);
                }
            }
        }

        private void UpdateCycle(DemoLightCycle c, float dt)
        {
            if (c == null || c.vehicleRoot == null || c.waypoints == null || c.waypoints.Length < 2) return;

            float currentSpeed = trailBoostActive ? c.speed * 1.25f : c.speed;
            Vector3 target = c.waypoints[c.waypointIndex];
            Vector3 toTarget = target - c.vehicleRoot.position;
            toTarget.y = 0f;
            float distToTarget = toTarget.magnitude;
            float step = currentSpeed * dt;

            if (distToTarget <= step + 0.02f)
            {
                // Snap cleanly to the 90-degree corner and seal trail up to the exact corner point
                c.vehicleRoot.position = target;
                Vector3 cornerAnchor = target;
                cornerAnchor.y = 0.5f;
                if (Vector3.Distance(c.lastTrailPoint, cornerAnchor) > 0.08f)
                {
                    SpawnDemoSegment(c, c.lastTrailPoint, cornerAnchor);
                }

                c.waypointIndex = (c.waypointIndex + 1) % c.waypoints.Length;
                Vector3 nextDir = (c.waypoints[c.waypointIndex] - target).normalized;
                if (nextDir.sqrMagnitude > 0.001f)
                {
                    c.vehicleRoot.rotation = Quaternion.LookRotation(nextDir);
                }

                c.lastTrailPoint = cornerAnchor;
            }
            else
            {
                Vector3 moveDir = toTarget / distToTarget;
                c.vehicleRoot.position += moveDir * step;
                c.vehicleRoot.rotation = Quaternion.LookRotation(moveDir);

                Vector3 rearPos = GetRearPoint(c);
                // Only advance along the current forward direction so we never backtrack behind a fresh corner
                Vector3 delta = rearPos - c.lastTrailPoint;
                delta.y = 0f;
                float forwardProgress = Vector3.Dot(delta, moveDir);
                if (forwardProgress >= segmentStep && forwardProgress < 6f)
                {
                    Vector3 clampedEnd = c.lastTrailPoint + moveDir * forwardProgress;
                    clampedEnd.y = 0.5f;
                    SpawnDemoSegment(c, c.lastTrailPoint, clampedEnd);
                    c.lastTrailPoint = clampedEnd;
                }
            }
        }

        private Vector3 GetRearPoint(DemoLightCycle c)
        {
            Vector3 p = c.vehicleRoot.position - c.vehicleRoot.forward * c.rearEmitterOffset;
            p.y = 0.5f;
            return p;
        }

        private void SpawnDemoSegment(DemoLightCycle c, Vector3 startPos, Vector3 endPos)
        {
            Vector3 diff = endPos - startPos;
            diff.y = 0f;
            float length = diff.magnitude;
            if (length < 0.08f) return;

            float width = trailBoostActive ? c.trailWidth * 1.9f : c.trailWidth;
            float height = trailBoostActive ? c.trailHeight * 1.18f : c.trailHeight;
            float duration = trailBoostActive ? c.trailLifetime * 1.45f : c.trailLifetime;

            Vector3 mid = (startPos + endPos) * 0.5f;
            mid.y = height * 0.5f;
            Quaternion rot = Quaternion.LookRotation(diff.normalized);
            Vector3 scale = new Vector3(width, height, length + 0.04f);

            TronTrailVFX.MaterialSet mats = trailBoostActive ? c.boostedMats : c.normalMats;
            GameObject segObj;

            if (trailSegmentPrefab != null)
            {
                segObj = Instantiate(trailSegmentPrefab, mid, rot);
                segObj.transform.localScale = scale;
                TronTrailVFX vfx = segObj.GetComponent<TronTrailVFX>();
                if (vfx != null) vfx.ApplySharedMaterials(mats, c.neonColor, trailBoostActive);
            }
            else
            {
                segObj = TronTrailVFX.CreateRuntimeSegment(mid, rot, scale, mats, c.neonColor, trailBoostActive);
            }

            segObj.name = "TronTrailDemo_" + c.label;
            TronTrailSegment seg = segObj.GetComponent<TronTrailSegment>();
            if (seg == null) seg = segObj.AddComponent<TronTrailSegment>();
            seg.trailVfx = segObj.GetComponent<TronTrailVFX>();
            seg.Initialize(null, duration, height);
            seg.ownerName = c.label;
            seg.ownerActorNumber = 999;

            c.spawnedSegments.Add(seg);
        }
    }
}
