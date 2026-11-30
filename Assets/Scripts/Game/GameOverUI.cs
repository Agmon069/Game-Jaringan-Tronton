using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DiepMultiplayer
{
    public class GameOverUI : MonoBehaviour
    {
        [Header("UI References")]
        public GameObject panel;
        public TMP_Text titleText;
        public TMP_Text killerText;
        public TMP_Text statsText;
        public Button respawnButton;
        public Button exitButton;
        public Button optionButton;

        private bool buttonsInitialized = false;

        private void Awake()
        {
            InitButtons();
        }

        private void InitButtons()
        {
            if (buttonsInitialized) return;

            if (respawnButton != null)
            {
                respawnButton.onClick.RemoveAllListeners();
                respawnButton.onClick.AddListener(OnRestartClicked);
                EnsureWhiteLabel(respawnButton, "RESTART");
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(OnExitClicked);
                EnsureWhiteLabel(exitButton, "MAIN MENU");
            }

            if (optionButton != null)
            {
                optionButton.onClick.RemoveAllListeners();
                optionButton.onClick.AddListener(OnOptionClicked);
                EnsureWhiteLabel(optionButton, "OPTION");
            }

            buttonsInitialized = true;
        }

        private void EnsureWhiteLabel(Button btn, string text)
        {
            if (btn == null) return;
            TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnText != null)
            {
                btnText.text = text;
                btnText.color = Color.white;
            }
        }

        public void Show(string killerName, int kills)
        {
            InitButtons();

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = "GAME OVER";
                titleText.color = new Color(1f, 0.25f, 0.2f);
            }

            if (killerText != null)
            {
                killerText.text = "Dikalahkan oleh: <color=#FF4444>" + killerName + "</color>";
            }

            if (statsText != null)
            {
                statsText.text = "Total Kills: <color=#FFD700>" + kills + "</color>";
            }

            if (respawnButton != null)
            {
                respawnButton.gameObject.SetActive(true);
                EnsureWhiteLabel(respawnButton, "RESTART");
            }
        }

        public void ShowBombTagEliminated(string reason, int survivorsRemaining)
        {
            InitButtons();

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = "TERELIMINASI!";
                titleText.color = new Color(1f, 0.3f, 0.2f);
            }

            if (killerText != null)
            {
                killerText.text = reason;
            }

            if (statsText != null)
            {
                statsText.text = $"Sisa Pemain Bertahan: <color=#00F0FF>{survivorsRemaining}</color>\nMenunggu pemenang terakhir...";
            }

            if (respawnButton != null)
            {
                bool canRestart = !Photon.Pun.PhotonNetwork.IsConnected || Photon.Pun.PhotonNetwork.IsMasterClient;
                respawnButton.gameObject.SetActive(canRestart);
                EnsureWhiteLabel(respawnButton, "RESTART RONDE");
            }
        }

        public void ShowBombTagWinner(string winnerName, bool isLocalWinner)
        {
            InitButtons();

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = isLocalWinner ? "KAMU MENANG!" : "RONDE SELESAI";
                titleText.color = isLocalWinner ? new Color(0.15f, 1f, 0.45f) : new Color(1f, 0.85f, 0.1f);
            }

            if (killerText != null)
            {
                killerText.text = "Pemenang Terakhir: <color=#00F0FF>" + winnerName + "</color>";
            }

            if (statsText != null)
            {
                statsText.text = isLocalWinner
                    ? "<color=#00FF88>Selamat! Kamu bertahan terakhir dari ledakan bom!</color>"
                    : "Mode Bomb Tag selesai.";
            }

            if (respawnButton != null)
            {
                bool canRestart = !Photon.Pun.PhotonNetwork.IsConnected || Photon.Pun.PhotonNetwork.IsMasterClient;
                respawnButton.gameObject.SetActive(canRestart);
                EnsureWhiteLabel(respawnButton, "MAIN LAGI");
            }
        }

        public void Hide()
        {
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.CloseOptions();
            }

            if (panel != null) panel.SetActive(false);
            else gameObject.SetActive(false);
        }

        private void OnRestartClicked()
        {
            Hide();
            if (GameManager.Instance != null)
            {
                if (GameManager.IsBombTagMode)
                {
                    GameManager.Instance.RequestRestartBombTagMatch();
                }
                else
                {
                    GameManager.Instance.RespawnLocalPlayer();
                }
            }
        }

        private void OnOptionClicked()
        {
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.OpenOptions();
            }
        }

        private void OnExitClicked()
        {
            Hide();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LeaveGameToLobby();
            }
        }
    }
}
