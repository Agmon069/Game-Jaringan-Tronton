using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

namespace DiepMultiplayer
{
    public class GameManager : MonoBehaviourPunCallbacks
    {
        public static GameManager Instance { get; private set; }
        public static bool IsBombTagMode => Instance != null && Instance.currentGameMode == GameModeType.BombTag;

        [Header("Game Mode")]
        public GameModeType currentGameMode = GameModeType.Tron;

        [Header("Spawn Settings")]
        public float spawnAreaRadius = 52f;
        public int maxCombatants = 6;

        [Header("VFX & Skybox")]
        public GameObject explosionVfxPrefab;
        public GameObject trailSegmentPrefab;
        public Material tronSkyboxMaterial;

        [Header("HUD References")]
        public Slider hudHealthSlider;
        public TMP_Text hudHealthText;
        public TMP_Text hudAmmoText;
        public GameObject hudPowerUpPanel;
        public TMP_Text hudPowerUpNameText;
        public Slider hudPowerUpTimerSlider;

        [Header("Bomb Tag HUD")]
        public GameObject hudBombTagPanel;
        public TMP_Text hudBombCountdownText;
        public TMP_Text hudBombHolderText;

        [Header("Bomb Tag Settings")]
        public float bombRoundDuration = 15f;
        public float bombTimer = 0f;
        public int bombHolderActorNumber = -1;
        public bool bombHolderIsBot = false;
        public string bombHolderName = "";
        public bool bombTagMatchEnded = false;

        [Header("Game Over UI")]
        public GameOverUI gameOverUI;

        [Header("Local Player")]
        public PlayerTankController localPlayerTank;

        private List<string> botNamesPool = new List<string>
        {
            "Tron Alpha", "Tron Bravo", "Tron Charlie", "Tron Delta", "Tron Echo", "Tron Foxtrot"
        };
        private int botSpawnCounter = 0;

        private bool bombRoundRunning = false;
        private bool bombExplosionPending = false;
        private float lastBombTransferTime = -10f;
        private float timerSyncAccumulator = 0f;
        private const float BombTagCooldown = 0.85f;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            DetermineGameMode();
        }

        private void DetermineGameMode()
        {
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom &&
                PhotonNetwork.CurrentRoom != null &&
                PhotonNetwork.CurrentRoom.CustomProperties != null &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue("GameMode", out object gmVal))
            {
                currentGameMode = (GameModeType)(int)gmVal;
            }
            else
            {
                currentGameMode = (GameModeType)PlayerPrefs.GetInt("Tron_SelectedGameMode", 0);
            }
        }

        private void Start()
        {
            if (tronSkyboxMaterial != null)
            {
                RenderSettings.skybox = tronSkyboxMaterial;
                if (Camera.main != null)
                {
                    Camera.main.clearFlags = CameraClearFlags.Skybox;
                }
            }

            if (hudBombTagPanel != null)
            {
                hudBombTagPanel.SetActive(IsBombTagMode);
            }

            // Spawn local player vehicle
            SpawnLocalPlayer();

            // If Master Client (or offline testing), fill remaining slots with Bots
            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                SpawnBotsToFillArena();
            }

            if (IsBombTagMode && (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient))
            {
                StartCoroutine(BeginBombTagAfterSpawnDelay(1.2f));
            }
        }

        private void Update()
        {
            if (!IsBombTagMode || bombTagMatchEnded) return;

            if (bombRoundRunning)
            {
                bombTimer = Mathf.Max(0f, bombTimer - Time.deltaTime);
                UpdateBombTagHUD();

                if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
                {
                    timerSyncAccumulator += Time.deltaTime;
                    if (timerSyncAccumulator >= 1.0f && bombTimer > 0.2f)
                    {
                        timerSyncAccumulator = 0f;
                        if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
                        {
                            photonView.RPC(nameof(RPC_SyncBombTimer), RpcTarget.Others, bombTimer);
                        }
                    }

                    if (bombTimer <= 0f && !bombExplosionPending)
                    {
                        bombExplosionPending = true;
                        bombRoundRunning = false;
                        ExplodeCurrentBombHolder();
                    }
                }
            }
        }

        public void SpawnLocalPlayer()
        {
            Vector3 spawnPos = GetRandomSpawnPosition();

            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
            {
                GameObject playerObj = PhotonNetwork.Instantiate("PlayerTank", spawnPos, Quaternion.identity);
                localPlayerTank = playerObj.GetComponent<PlayerTankController>();
            }
            else
            {
                GameObject prefab = Resources.Load<GameObject>("PlayerTank");
                if (prefab != null)
                {
                    GameObject p = Instantiate(prefab, spawnPos, Quaternion.identity);
                    localPlayerTank = p.GetComponent<PlayerTankController>();
                }
            }
        }

        public void SpawnBotsToFillArena()
        {
            int currentPlayers = (PhotonNetwork.IsConnected && PhotonNetwork.CurrentRoom != null)
                ? PhotonNetwork.CurrentRoom.PlayerCount
                : 1;
            int botsNeeded = maxCombatants - currentPlayers;

            if (botsNeeded < 0) botsNeeded = 0;

            for (int i = 0; i < botsNeeded; i++)
            {
                SpawnSingleBot();
            }
        }

        public void SpawnSingleBot()
        {
            Vector3 spawnPos = GetRandomSpawnPosition();
            string bName = botSpawnCounter < botNamesPool.Count ? botNamesPool[botSpawnCounter] : ("Tron Bot #" + (botSpawnCounter + 1));
            int botId = 1000 + botSpawnCounter;
            botSpawnCounter++;

            GameObject botObj = null;
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom)
            {
                botObj = PhotonNetwork.Instantiate("BotTank", spawnPos, Quaternion.identity);
            }
            else
            {
                GameObject prefab = Resources.Load<GameObject>("BotTank");
                if (prefab != null)
                {
                    botObj = Instantiate(prefab, spawnPos, Quaternion.identity);
                }
            }

            if (botObj != null)
            {
                BotController botCtrl = botObj.GetComponent<BotController>();
                if (botCtrl != null)
                {
                    botCtrl.InitializeBot(bName, botId);
                }
            }
        }

        public override void OnPlayerLeftRoom(Player otherPlayer)
        {
            Debug.Log($"Player {otherPlayer.NickName} keluar room. Master Client menggantikannya dengan bot baru.");

            if (PhotonNetwork.IsMasterClient && !IsBombTagMode)
            {
                SpawnSingleBot();
            }

            if (IsBombTagMode && PhotonNetwork.IsMasterClient && !bombTagMatchEnded)
            {
                if (!bombHolderIsBot && bombHolderActorNumber == otherPlayer.ActorNumber)
                {
                    StartCoroutine(BeginBombTagAfterSpawnDelay(0.5f));
                }
            }

            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
            }
        }

        // ==================== BOMB TAG ORCHESTRATION ====================

        private IEnumerator BeginBombTagAfterSpawnDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!bombTagMatchEnded)
            {
                AssignRandomBombHolder(bombRoundDuration);
            }
        }

        private List<TankBase> GetLivingCombatants()
        {
            TankBase[] all = FindObjectsByType<TankBase>(FindObjectsSortMode.None);
            List<TankBase> living = new List<TankBase>();
            foreach (var t in all)
            {
                if (t != null && t.gameObject.activeInHierarchy && t.currentHealth > 0)
                {
                    living.Add(t);
                }
            }
            return living;
        }

        public TankBase FindTankByIdentity(int actorNum, bool isBotFlag)
        {
            TankBase[] all = FindObjectsByType<TankBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t != null && t.actorNumber == actorNum && t.isBot == isBotFlag)
                {
                    return t;
                }
            }
            return null;
        }

        public TankBase GetBombHolderTank()
        {
            if (bombHolderActorNumber == -1) return null;
            return FindTankByIdentity(bombHolderActorNumber, bombHolderIsBot);
        }

        private void AssignRandomBombHolder(float duration)
        {
            List<TankBase> living = GetLivingCombatants();
            if (living.Count <= 1)
            {
                AnnounceWinnerFromLiving(living);
                return;
            }

            TankBase chosen = living[Random.Range(0, living.Count)];
            BroadcastBombHolder(chosen.actorNumber, chosen.isBot, chosen.tankName, duration, false);
        }

        public void TryHandleBombTagTouch(TankBase a, TankBase b)
        {
            if (!IsBombTagMode || bombTagMatchEnded || !bombRoundRunning || bombExplosionPending) return;
            if (a == null || b == null || a == b) return;
            if (Time.time - lastBombTransferTime < BombTagCooldown) return;

            TankBase holder = null;
            TankBase target = null;

            if (a.hasBomb && !b.hasBomb)
            {
                holder = a;
                target = b;
            }
            else if (b.hasBomb && !a.hasBomb)
            {
                holder = b;
                target = a;
            }
            else
            {
                return;
            }

            if (target.isShieldActive)
            {
                lastBombTransferTime = Time.time;
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayShieldBlock(target.transform.position);
                }
                return;
            }

            lastBombTransferTime = Time.time;

            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                float newTimer = Mathf.Max(bombTimer, 1.5f);
                BroadcastBombHolder(target.actorNumber, target.isBot, target.tankName, newTimer, true);
            }
            else if (photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_RequestBombTransfer), RpcTarget.MasterClient, target.actorNumber, target.isBot);
            }
        }

        [PunRPC]
        public void RPC_RequestBombTransfer(int targetActor, bool targetIsBot)
        {
            if (!PhotonNetwork.IsMasterClient || !IsBombTagMode || bombTagMatchEnded || bombExplosionPending) return;
            if (Time.time - lastBombTransferTime < BombTagCooldown) return;

            TankBase target = FindTankByIdentity(targetActor, targetIsBot);
            if (target == null || !target.gameObject.activeInHierarchy || target.currentHealth <= 0) return;
            if (target.isShieldActive) return;

            lastBombTransferTime = Time.time;
            float newTimer = Mathf.Max(bombTimer, 1.5f);
            BroadcastBombHolder(target.actorNumber, target.isBot, target.tankName, newTimer, true);
        }

        private void BroadcastBombHolder(int actorNum, bool isBotFlag, string holderName, float timerVal, bool isTagTransfer)
        {
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_SetBombHolder), RpcTarget.All, actorNum, isBotFlag, holderName, timerVal, isTagTransfer);
            }
            else
            {
                RPC_SetBombHolder(actorNum, isBotFlag, holderName, timerVal, isTagTransfer);
            }
        }

        [PunRPC]
        public void RPC_SetBombHolder(int actorNum, bool isBotFlag, string holderName, float timerVal, bool isTagTransfer)
        {
            bombHolderActorNumber = actorNum;
            bombHolderIsBot = isBotFlag;
            bombHolderName = holderName;
            bombTimer = timerVal;
            bombRoundRunning = true;
            bombExplosionPending = false;
            lastBombTransferTime = Time.time;

            TankBase[] all = FindObjectsByType<TankBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t == null) continue;
                bool isHolder = (t.actorNumber == actorNum && t.isBot == isBotFlag && t.gameObject.activeInHierarchy && t.currentHealth > 0);
                t.SetBombActive(isHolder);
            }

            if (isTagTransfer && SoundManager.Instance != null)
            {
                TankBase holder = FindTankByIdentity(actorNum, isBotFlag);
                if (holder != null)
                {
                    SoundManager.Instance.PlayHit(holder.transform.position);
                }
            }

            UpdateBombTagHUD();
            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
            }
        }

        [PunRPC]
        public void RPC_SyncBombTimer(float syncedTimer)
        {
            bombTimer = syncedTimer;
        }

        private void ExplodeCurrentBombHolder()
        {
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_ExplodeBombHolder), RpcTarget.All, bombHolderActorNumber, bombHolderIsBot);
            }
            else
            {
                RPC_ExplodeBombHolder(bombHolderActorNumber, bombHolderIsBot);
            }
            StartCoroutine(AdvanceBombTagAfterExplosion());
        }

        [PunRPC]
        public void RPC_ExplodeBombHolder(int actorNum, bool isBotFlag)
        {
            bombRoundRunning = false;
            bombHolderActorNumber = -1;
            bombTimer = 0f;

            TankBase victim = FindTankByIdentity(actorNum, isBotFlag);
            if (victim != null)
            {
                if (SoundManager.Instance != null)
                {
                    SoundManager.Instance.PlayExplosion(victim.transform.position);
                }

                GameObject vfxPrefab = victim.explosionVfxPrefab != null ? victim.explosionVfxPrefab : explosionVfxPrefab;
                TronExplosionVFX.SpawnCrashFromPrefab(vfxPrefab, victim.transform.position, victim.moveDirection, false);

                victim.SetBombActive(false);
                victim.ClearAllTrails();
                victim.currentHealth = 0;
                victim.gameObject.SetActive(false);

                if (victim is PlayerTankController pt && (pt.photonView == null || !PhotonNetwork.IsConnected || pt.photonView.IsMine))
                {
                    if (SoundManager.Instance != null)
                    {
                        SoundManager.Instance.PlayGameOver();
                    }
                    OnLocalPlayerEliminatedInBombTag("Ledakan Bom Waktu!");
                }
            }

            UpdateBombTagHUD();
            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
            }
        }

        private IEnumerator AdvanceBombTagAfterExplosion()
        {
            yield return new WaitForSeconds(1.8f);

            List<TankBase> living = GetLivingCombatants();
            if (living.Count <= 1)
            {
                AnnounceWinnerFromLiving(living);
            }
            else
            {
                AssignRandomBombHolder(bombRoundDuration);
            }
        }

        private void AnnounceWinnerFromLiving(List<TankBase> living)
        {
            string winnerName = living.Count == 1 ? living[0].tankName : "Tidak Ada";
            int winnerActor = living.Count == 1 ? living[0].actorNumber : -1;
            bool winnerIsBot = living.Count == 1 && living[0].isBot;
            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_AnnounceBombTagWinner), RpcTarget.All, winnerName, winnerActor, winnerIsBot);
            }
            else
            {
                RPC_AnnounceBombTagWinner(winnerName, winnerActor, winnerIsBot);
            }
        }

        [PunRPC]
        public void RPC_AnnounceBombTagWinner(string winnerName, int winnerActor, bool winnerIsBot)
        {
            bombTagMatchEnded = true;
            bombRoundRunning = false;
            bombHolderActorNumber = -1;
            bombTimer = 0f;

            TankBase[] all = FindObjectsByType<TankBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in all)
            {
                if (t != null) t.SetBombActive(false);
            }

            UpdateBombTagHUD();
            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
            }

            bool isLocalWinner = false;
            if (!winnerIsBot && localPlayerTank != null)
            {
                isLocalWinner = (localPlayerTank.actorNumber == winnerActor);
            }

            if (gameOverUI != null)
            {
                gameOverUI.ShowBombTagWinner(winnerName, isLocalWinner);
            }
        }

        public void OnLocalPlayerEliminatedInBombTag(string reason)
        {
            if (bombTagMatchEnded) return;
            int survivors = GetLivingCombatants().Count;
            if (gameOverUI != null)
            {
                gameOverUI.ShowBombTagEliminated(reason, survivors);
            }
        }

        public void RequestRestartBombTagMatch()
        {
            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
                {
                    photonView.RPC(nameof(RPC_RestartBombTagMatch), RpcTarget.All);
                }
                else
                {
                    RPC_RestartBombTagMatch();
                }
            }
        }

        [PunRPC]
        public void RPC_RestartBombTagMatch()
        {
            StopAllCoroutines();
            bombTagMatchEnded = false;
            bombRoundRunning = false;
            bombExplosionPending = false;
            bombHolderActorNumber = -1;
            bombTimer = bombRoundDuration;

            if (gameOverUI != null)
            {
                gameOverUI.Hide();
            }

            if (localPlayerTank != null)
            {
                Vector3 pos = GetRandomSpawnPosition();
                localPlayerTank.RPC_RespawnPlayer(pos);
            }

            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                BotController[] bots = FindObjectsByType<BotController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var b in bots)
                {
                    if (b != null) b.RPC_RespawnBot();
                }

                StartCoroutine(BeginBombTagAfterSpawnDelay(1.0f));
            }
        }

        private void UpdateBombTagHUD()
        {
            if (hudBombTagPanel == null) return;
            if (!IsBombTagMode)
            {
                hudBombTagPanel.SetActive(false);
                return;
            }

            hudBombTagPanel.SetActive(true);

            if (bombTagMatchEnded)
            {
                if (hudBombCountdownText != null)
                {
                    hudBombCountdownText.text = "RONDE SELESAI";
                    hudBombCountdownText.color = new Color(0.15f, 1f, 0.5f);
                }
                if (hudBombHolderText != null)
                {
                    hudBombHolderText.text = "PEMENANG DITEMUKAN!";
                    hudBombHolderText.color = Color.white;
                }
                return;
            }

            if (!bombRoundRunning && bombExplosionPending)
            {
                if (hudBombCountdownText != null)
                {
                    hudBombCountdownText.text = "DUARRR!!";
                    hudBombCountdownText.color = new Color(1f, 0.2f, 0.2f);
                }
                if (hudBombHolderText != null)
                {
                    hudBombHolderText.text = "MEMILIH PEMBAWA BOM BERIKUTNYA...";
                    hudBombHolderText.color = Color.yellow;
                }
                return;
            }

            bool localHasBomb = (localPlayerTank != null && localPlayerTank.hasBomb && localPlayerTank.currentHealth > 0);

            if (hudBombCountdownText != null)
            {
                hudBombCountdownText.text = $"BOM MELEDAK: {bombTimer:0.0}s";
                if (bombTimer <= 4.0f)
                {
                    bool blink = Mathf.FloorToInt(Time.time * 8f) % 2 == 0;
                    hudBombCountdownText.color = blink ? new Color(1f, 0.2f, 0.2f) : new Color(1f, 0.85f, 0.1f);
                }
                else
                {
                    hudBombCountdownText.color = localHasBomb ? new Color(1f, 0.4f, 0.2f) : new Color(1f, 0.9f, 0.15f);
                }
            }

            if (hudBombHolderText != null)
            {
                if (localHasBomb)
                {
                    hudBombHolderText.text = "KAMU BAWA BOM! TABRAK LAWAN!";
                    hudBombHolderText.color = new Color(1f, 0.28f, 0.28f);
                }
                else if (bombHolderActorNumber != -1)
                {
                    hudBombHolderText.text = $"PEMBAWA BOM: {bombHolderName}";
                    hudBombHolderText.color = new Color(0f, 0.95f, 1f);
                }
                else
                {
                    hudBombHolderText.text = "MENYIAPKAN BOM...";
                    hudBombHolderText.color = Color.white;
                }
            }
        }

        // ==================== STANDARD / TRON METHODS ====================

        public void AddBotKill(int botActorNumber)
        {
            BotController[] bots = FindObjectsByType<BotController>(FindObjectsSortMode.None);
            foreach (var b in bots)
            {
                if (b.actorNumber == botActorNumber)
                {
                    b.kills++;
                    break;
                }
            }
        }

        public void RespawnBotAfterDelay(BotController bot, float delay = 3.0f)
        {
            if (IsBombTagMode) return;
            StartCoroutine(RespawnBotRoutine(bot, delay));
        }

        private IEnumerator RespawnBotRoutine(BotController bot, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (bot != null)
            {
                if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && bot.photonView != null)
                {
                    bot.photonView.RPC(nameof(BotController.RPC_RespawnBot), RpcTarget.All);
                }
                else
                {
                    bot.RPC_RespawnBot();
                }
            }
        }

        public void UpdateHUD(int health, int maxHealth, int currentKills, PowerUpType activePowerUp, float powerUpTimer)
        {
            if (hudHealthSlider != null)
            {
                hudHealthSlider.maxValue = maxHealth;
                hudHealthSlider.value = health > 0 ? maxHealth : 0;
            }

            if (hudHealthText != null)
            {
                if (health <= 0)
                {
                    hudHealthText.text = "STATUS: HANCUR";
                }
                else if (IsBombTagMode && localPlayerTank != null && localPlayerTank.hasBomb)
                {
                    hudHealthText.text = "STATUS: BAWA BOM! OPER SECEPATNYA!";
                }
                else
                {
                    switch (activePowerUp)
                    {
                        case PowerUpType.Shield:
                            hudHealthText.text = IsBombTagMode ? "STATUS: SHIELD (KEBAL BOM)" : "STATUS: SHIELD (TEMBUS JEJAK)";
                            break;
                        case PowerUpType.SpeedBoost:
                            hudHealthText.text = "STATUS: SPEED UP (TURBO)";
                            break;
                        case PowerUpType.TrailBoost:
                            hudHealthText.text = "STATUS: LENGTH UP";
                            break;
                        case PowerUpType.EMP:
                            hudHealthText.text = "STATUS: EMP BLAST!";
                            break;
                        default:
                            hudHealthText.text = IsBombTagMode ? "MODE: BOMB TAG (HINDARI BOM)" : "STATUS: LIGHT CYCLE AKTIF";
                            break;
                    }
                }
            }

            if (hudAmmoText != null)
            {
                if (IsBombTagMode)
                {
                    int survivors = GetLivingCombatants().Count;
                    hudAmmoText.text = $"SURVIVOR: {survivors}  |  BOM: {(bombRoundRunning ? bombTimer.ToString("0.0") + "s" : "--")}";
                }
                else
                {
                    string trailDur = (activePowerUp == PowerUpType.TrailBoost) ? "9.0s (TEBAL)" : "4.5s";
                    hudAmmoText.text = $"KILLS: {currentKills}  |  JEJAK: {trailDur}";
                }
            }

            if (hudPowerUpPanel != null)
            {
                if (activePowerUp != PowerUpType.None)
                {
                    hudPowerUpPanel.SetActive(true);
                    if (hudPowerUpNameText != null)
                    {
                        hudPowerUpNameText.text = GetPowerUpDisplayName(activePowerUp);
                    }
                    if (hudPowerUpTimerSlider != null)
                    {
                        float maxDur = 6f;
                        if (activePowerUp == PowerUpType.Shield) maxDur = 4f;
                        else if (activePowerUp == PowerUpType.TrailBoost) maxDur = 7f;
                        else if (activePowerUp == PowerUpType.EMP) maxDur = 2f;

                        hudPowerUpTimerSlider.maxValue = maxDur;
                        hudPowerUpTimerSlider.value = powerUpTimer;
                    }
                }
                else
                {
                    hudPowerUpPanel.SetActive(false);
                }
            }
        }

        private string GetPowerUpDisplayName(PowerUpType type)
        {
            switch (type)
            {
                case PowerUpType.SpeedBoost: return "SPEED UP (TURBO)";
                case PowerUpType.Shield: return IsBombTagMode ? "SHIELD (ANTI OPER BOM)" : "SHIELD (TEMBUS JEJAK)";
                case PowerUpType.TrailBoost: return "LENGTH UP (JEJAK PANJANG)";
                case PowerUpType.EMP: return "BOMB (EMP HAPUS JEJAK)";
                default: return type.ToString();
            }
        }

        public void OnLocalPlayerDied(string killerName)
        {
            int myKills = localPlayerTank != null ? localPlayerTank.kills : 0;
            if (gameOverUI != null)
            {
                gameOverUI.Show(killerName, myKills);
            }
        }

        public void RespawnLocalPlayer()
        {
            if (localPlayerTank != null)
            {
                localPlayerTank.Respawn();
            }
        }

        public void LeaveGameToLobby()
        {
            if (PhotonNetwork.InRoom)
            {
                PhotonNetwork.LeaveRoom();
            }
            else
            {
                SceneManager.LoadScene("Lobby Scene");
            }
        }

        public override void OnLeftRoom()
        {
            SceneManager.LoadScene("Lobby Scene");
        }

        public Vector3 GetRandomSpawnPosition()
        {
            float safeRadius = Mathf.Min(spawnAreaRadius, 56f);
            TronTrailSegment[] segs = FindObjectsByType<TronTrailSegment>(FindObjectsSortMode.None);

            for (int attempt = 0; attempt < 15; attempt++)
            {
                Vector3 candidate = new Vector3(
                    Random.Range(-safeRadius, safeRadius),
                    0.5f,
                    Random.Range(-safeRadius, safeRadius)
                );

                bool tooCloseToTrail = false;
                foreach (var s in segs)
                {
                    if (s != null && Vector3.Distance(candidate, s.transform.position) < 4.5f)
                    {
                        tooCloseToTrail = true;
                        break;
                    }
                }

                if (!tooCloseToTrail)
                {
                    return candidate;
                }
            }

            return new Vector3(
                Random.Range(-safeRadius, safeRadius),
                0.5f,
                Random.Range(-safeRadius, safeRadius)
            );
        }
    }
}
