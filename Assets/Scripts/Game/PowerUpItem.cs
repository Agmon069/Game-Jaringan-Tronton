using UnityEngine;
using TMPro;

namespace DiepMultiplayer
{
    public class PowerUpItem : MonoBehaviour
    {
        public PowerUpType powerUpType = PowerUpType.SpeedBoost;
        public float duration = 6f;
        public MeshRenderer meshRenderer;
        public TMP_Text labelText;

        [Header("3D Power-Up Visuals")]
        public GameObject speedUpVisual;
        public GameObject shieldVisual;
        public GameObject lengthUpVisual;
        public GameObject bombVisual;
        public Material hologramBaseMaterial;

        private Vector3 startPos;
        private float bobSpeed = 3f;
        private float bobHeight = 0.35f;

        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
        private MaterialPropertyBlock _mpb;

        private void Start()
        {
            startPos = transform.position;
            UpdateVisual();
        }

        private void Update()
        {
            transform.Rotate(Vector3.up, 75f * Time.deltaTime, Space.World);
            float newY = startPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            transform.position = new Vector3(transform.position.x, newY, transform.position.z);

            if (labelText != null && Camera.main != null)
            {
                labelText.transform.rotation = Camera.main.transform.rotation;
            }
        }

        public void SetPowerUpType(PowerUpType type)
        {
            powerUpType = type;
            switch (type)
            {
                case PowerUpType.SpeedBoost:
                    duration = 6f;
                    break;
                case PowerUpType.Shield:
                    duration = 4f;
                    break;
                case PowerUpType.TrailBoost:
                    duration = 7f;
                    break;
                case PowerUpType.EMP:
                    duration = 2f;
                    break;
                default:
                    duration = 6f;
                    break;
            }
            UpdateVisual();
        }

        public void UpdateVisual()
        {
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();

            Color boxColor;
            string text = "";

            switch (powerUpType)
            {
                case PowerUpType.SpeedBoost:
                    boxColor = new Color(0.1f, 1.0f, 0.35f);
                    text = "SPEED UP";
                    break;
                case PowerUpType.Shield:
                    boxColor = new Color(1.0f, 0.88f, 0.1f);
                    text = "SHIELD";
                    break;
                case PowerUpType.TrailBoost:
                    boxColor = new Color(0.0f, 0.9f, 1.0f);
                    text = "LENGTH UP";
                    break;
                case PowerUpType.EMP:
                    boxColor = new Color(1.0f, 0.2f, 0.85f);
                    text = "BOMB (EMP)";
                    break;
                default:
                    boxColor = Color.white;
                    break;
            }

            bool has3DVisuals = (speedUpVisual != null || shieldVisual != null || lengthUpVisual != null || bombVisual != null);

            if (speedUpVisual != null) speedUpVisual.SetActive(powerUpType == PowerUpType.SpeedBoost);
            if (shieldVisual != null) shieldVisual.SetActive(powerUpType == PowerUpType.Shield);
            if (lengthUpVisual != null) lengthUpVisual.SetActive(powerUpType == PowerUpType.TrailBoost);
            if (bombVisual != null) bombVisual.SetActive(powerUpType == PowerUpType.EMP);

            if (has3DVisuals)
            {
                if (meshRenderer != null) meshRenderer.enabled = false;
                ApplyColorToActiveVisual(boxColor);
            }
            else if (meshRenderer != null)
            {
                meshRenderer.enabled = true;
                meshRenderer.material.color = boxColor;
                if (meshRenderer.material.HasProperty("_EmissionColor"))
                {
                    meshRenderer.material.EnableKeyword("_EMISSION");
                    meshRenderer.material.SetColor("_EmissionColor", boxColor * 1.4f);
                }
            }

            if (labelText != null)
            {
                labelText.text = text;
                labelText.color = boxColor;
            }
        }

        private void ApplyColorToActiveVisual(Color itemColor)
        {
            GameObject activeObj = null;
            switch (powerUpType)
            {
                case PowerUpType.SpeedBoost: activeObj = speedUpVisual; break;
                case PowerUpType.Shield: activeObj = shieldVisual; break;
                case PowerUpType.TrailBoost: activeObj = lengthUpVisual; break;
                case PowerUpType.EMP: activeObj = bombVisual; break;
            }

            if (activeObj == null) return;

            if (_mpb == null) _mpb = new MaterialPropertyBlock();

            MeshRenderer[] renderers = activeObj.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in renderers)
            {
                if (mr == null) continue;
                if (hologramBaseMaterial != null)
                {
                    Material[] mats = new Material[mr.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = hologramBaseMaterial;
                    mr.sharedMaterials = mats;
                }

                mr.GetPropertyBlock(_mpb);
                _mpb.SetColor(ColorId, itemColor);
                _mpb.SetColor(RimColorId, itemColor * 2.1f);
                mr.SetPropertyBlock(_mpb);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            TankBase tank = other.GetComponentInParent<TankBase>();
            if (tank != null && tank.currentHealth > 0)
            {
                bool isLocal = (tank is PlayerTankController pt && (pt.photonView == null || !Photon.Pun.PhotonNetwork.IsConnected || pt.photonView.IsMine));
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayPowerUp(powerUpType, transform.position, isLocal);
                }

                tank.ApplyPowerUp(powerUpType, duration);

                if (ArenaSpawner.Instance != null)
                {
                    ArenaSpawner.Instance.RespawnPowerUp(this);
                }
            }
        }

        public void Relocate(Vector3 newPosition, PowerUpType newType)
        {
            transform.position = newPosition;
            startPos = newPosition;
            SetPowerUpType(newType);
        }
    }
}
