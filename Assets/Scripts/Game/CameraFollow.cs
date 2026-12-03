using UnityEngine;

namespace DiepMultiplayer
{
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0f, 22f, -16f);
        public float pitchAngle = 54f;
        public float smoothTime = 0.10f;
        public bool isSpectating = false;

        private Vector3 currentVelocity = Vector3.zero;

        private void Start()
        {
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);
        }

        public void SetTarget(Transform newTarget)
        {
            isSpectating = false;
            target = newTarget;
            if (target != null)
            {
                transform.position = target.position + offset;
            }
        }

        public void SetSpectateTarget(Transform newTarget, bool snap = false)
        {
            isSpectating = true;
            target = newTarget;
            if (target != null && snap)
            {
                transform.position = target.position + offset;
                currentVelocity = Vector3.zero;
            }
        }

        public void StopSpectating()
        {
            isSpectating = false;
        }

        private void LateUpdate()
        {
            if (isSpectating)
            {
                if ((target == null || !target.gameObject.activeInHierarchy) && GameManager.Instance != null)
                {
                    GameManager.Instance.EnsureValidSpectateTarget();
                }
            }
            else if (target == null)
            {
                // Jika target belum diset atau hilang, otomatis cari player lokal kita
                PlayerTankController[] players = FindObjectsByType<PlayerTankController>(FindObjectsSortMode.None);
                foreach (var p in players)
                {
                    if ((p.photonView == null || !Photon.Pun.PhotonNetwork.IsConnected || p.photonView.IsMine) && p.gameObject.activeInHierarchy)
                    {
                        target = p.transform;
                        transform.position = target.position + offset;
                        break;
                    }
                }
            }

            if (target == null) return;

            Vector3 desiredPosition = target.position + offset;
            transform.position = Vector3.SmoothDamp(transform.position, desiredPosition, ref currentVelocity, smoothTime);
            transform.rotation = Quaternion.Euler(pitchAngle, 0f, 0f);
        }
    }
}
