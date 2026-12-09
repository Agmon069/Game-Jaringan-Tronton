using UnityEngine;

namespace DiepMultiplayer
{
    public class TronTrailSegment : MonoBehaviour
    {
        public TankBase ownerTank;
        public string ownerName = "";
        public int ownerActorNumber = -1;
        public bool ownerIsBot = false;
        public float spawnTime;
        public float lifetime = 4.5f;
        public float initialHeight = 1.15f;
        public Vector3 initialScale;
        public float dissolveDuration = 0.55f;
        public TronTrailVFX trailVfx;

        public void Initialize(TankBase owner, float duration, float height)
        {
            ownerTank = owner;
            ownerName = owner != null ? owner.tankName : "LightCycle";
            ownerActorNumber = owner != null ? owner.actorNumber : -1;
            ownerIsBot = owner != null && owner.isBot;
            spawnTime = Time.time;
            lifetime = duration;
            initialHeight = height;
            initialScale = transform.localScale;
            if (trailVfx == null) trailVfx = GetComponent<TronTrailVFX>();
        }

        private void Update()
        {
            float elapsed = Time.time - spawnTime;
            if (elapsed >= lifetime)
            {
                Destroy(gameObject);
                return;
            }

            // Digital Tron pixel-dissolve in the final dissolveDuration before disappearing
            float remaining = lifetime - elapsed;
            if (trailVfx != null)
            {
                if (remaining < dissolveDuration)
                {
                    float ratio = Mathf.Clamp01(remaining / dissolveDuration);
                    trailVfx.SetDissolve(ratio);
                }
            }
            else if (remaining < 0.35f)
            {
                float ratio = Mathf.Clamp01(remaining / 0.35f);
                transform.localScale = new Vector3(initialScale.x * ratio, initialScale.y * ratio, initialScale.z);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TankBase hitTank = other.GetComponentInParent<TankBase>();
            if (hitTank != null)
            {
                hitTank.OnHitTrailSegment(this);
            }
        }
    }
}
