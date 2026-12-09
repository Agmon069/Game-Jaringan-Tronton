using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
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
        public static bool IsDancingLineMode => Instance != null && Instance.currentGameMode == GameModeType.DancingLine;

        [Header("Game Mode")]
        public GameModeType currentGameMode = GameModeType.Tron;

        [Header("Spawn & Arena Settings")]
        public float spawnAreaRadius = 52f;
        public float tronArenaSize = 140f;
        public float bombTagArenaSize = 84f;
        public float currentArenaBoundLimit { get; private set; } = 68.4f;
        public int maxCombatants = 6;

        [Header("VFX & Skybox")]
        public GameObject explosionVfxPrefab;
        public GameObject trailSegmentPrefab;
        public GameObject shieldVfxPrefab;
        public GameObject empBombVfxPrefab;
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

        public bool isBombTagResettingMatch { get; private set; } = false;
        public bool isLocalSpectating { get; private set; } = false;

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
        private bool initialBombAssigned = false;
        private float lastBombTransferTime = -10f;
        private float lastShieldBlockSfxTime = -10f;
        private float timerSyncAccumulator = 0f;
        private const float BombTagCooldown = 1.05f;

        private int spectateTargetIndex = 0;
        private TankBase currentSpectateTank = null;

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else
            {
                Destroy(gameObject);
                return;
            }

            Time.timeScale = 1f;

            // Pastikan scene PhotonView selalu punya ViewID valid agar semua RPC Bomb Tag terkirim di Room multiplayer
            PhotonView pv = GetComponent<PhotonView>();
            if (pv != null && pv.ViewID <= 0)
            {
                if (pv.sceneViewId <= 0) pv.sceneViewId = 1;
                pv.ViewID = pv.sceneViewId;
            }

            DetermineGameMode();
            ConfigureArenaForGameMode();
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

        private void ConfigureArenaForGameMode()
        {
            if (IsDancingLineMode)
            {
                return;
            }

            float arenaSize = IsBombTagMode ? bombTagArenaSize : tronArenaSize;
            float half = arenaSize * 0.5f;

            currentArenaBoundLimit = half - 1.6f;
            spawnAreaRadius = IsBombTagMode ? Mathf.Max(20f, half - 10f) : 52f;

            GameObject wallsRoot = GameObject.Find("ArenaWalls");
            if (wallsRoot != null)
            {
                for (int i = 0; i < wallsRoot.transform.childCount; i++)
                {
                    Transform wall = wallsRoot.transform.GetChild(i);
                    Vector3 p = wall.position;
                    Vector3 s = wall.localScale;
                    if (Mathf.Abs(p.z) >= Mathf.Abs(p.x))
                    {
                        float signZ = p.z >= 0f ? 1f : -1f;
                        float thickness = Mathf.Max(1f, s.z);
                        wall.position = new Vector3(0f, p.y, signZ * half);
                        wall.localScale = new Vector3(arenaSize + thickness, s.y, thickness);
                    }
                    else
                    {
                        float signX = p.x >= 0f ? 1f : -1f;
                        float thickness = Mathf.Max(1f, s.x);
                        wall.position = new Vector3(signX * half, p.y, 0f);
                        wall.localScale = new Vector3(thickness, s.y, arenaSize + thickness);
                    }
                }
            }

            GameObject floor = GameObject.Find("ArenaFloor");
            if (floor != null)
            {
                float planeScale = (arenaSize + 5f) / 10f;
                floor.transform.localScale = new Vector3(planeScale, 1f, planeScale);
            }

            ArenaSpawner spawner = FindFirstObjectByType<ArenaSpawner>();
            if (spawner != null)
            {
                float itemBound = Mathf.Max(15f, half - 7f);
                spawner.minX = -itemBound;
                spawner.maxX = itemBound;
                spawner.minZ = -itemBound;
                spawner.maxZ = itemBound;
                spawner.initialPowerUpCount = IsBombTagMode ? 12 : 22;
                spawner.gridTiling = IsBombTagMode ? 28f : 48f;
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

            if (IsDancingLineMode)
            {
                if (hudBombTagPanel != null) hudBombTagPanel.SetActive(false);

                DancingLineModeController dlController = FindFirstObjectByType<DancingLineModeController>(FindObjectsInactive.Include);
                if (dlController == null)
                {
                    GameObject dlObj = new GameObject("DancingLineManager");
                    PhotonView dlPv = dlObj.AddComponent<PhotonView>();
                    dlPv.sceneViewId = 2;
                    dlPv.ViewID = 2;
                    dlController = dlObj.AddComponent<DancingLineModeController>();
                }
                dlController.BeginDancingLineMode(tronSkyboxMaterial, explosionVfxPrefab);
                return;
            }

            if (hudBombTagPanel != null)
            {
                hudBombTagPanel.SetActive(IsBombTagMode);
            }

            GamePauseUI.EnsureOnCanvas(GameObject.Find("HUDCanvas"));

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
            if (IsDancingLineMode) return;

            if (isLocalSpectating)
            {
                HandleSpectateUpdate();
            }

            if (!IsBombTagMode || bombTagMatchEnded) return;

            if (bombRoundRunning)
            {
                bombTimer = Mathf.Max(0f, bombTimer - Time.deltaTime);
                UpdateBombTagHUD();

                CheckBombTagProximityTransfers();

                if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
                {
                    // Failsafe: jika pembawa bom tiba-tiba hilang/disconnect/mati tanpa ledakan resmi, langsung lempar bom ke target hidup lain
                    TankBase currentHolder = GetBombHolderTank();
                    if (currentHolder == null || !currentHolder.gameObject.activeInHierarchy || currentHolder.currentHealth <= 0)
                    {
                        bombRoundRunning = false;
                        AssignNextBombOrEndMatch();
                        return;
                    }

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
            else if ((!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient) && initialBombAssigned && !bombExplosionPending)
            {
                // Failsafe pemulihan otomatis apabila ronde sempat kosong sebelum pembawa baru ditunjuk
                AssignNextBombOrEndMatch();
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
            Debug.Log($"Player {otherPlayer.NickName} keluar room.");

            if (PhotonNetwork.IsMasterClient && !IsBombTagMode)
            {
                SpawnSingleBot();
            }

            if (IsBombTagMode && PhotonNetwork.IsMasterClient && !bombTagMatchEnded)
            {
                if (!bombHolderIsBot && bombHolderActorNumber == otherPlayer.ActorNumber)
                {
                    bombRoundRunning = false;
                    bombExplosionPending = false;
                    StartCoroutine(BeginBombTagAfterSpawnDelay(0.2f));
                }
            }

            if (isLocalSpectating)
            {
                EnsureValidSpectateTarget();
            }

            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
            }
        }

        public override void OnMasterClientSwitched(Player newMasterClient)
        {
            if (IsBombTagMode && !bombTagMatchEnded && PhotonNetwork.IsMasterClient)
            {
                TankBase holder = GetBombHolderTank();
                if (!bombRoundRunning || holder == null || !holder.gameObject.activeInHierarchy || holder.currentHealth <= 0)
                {
                    bombExplosionPending = false;
                    AssignNextBombOrEndMatch();
                }
            }
        }

        // ==================== BOMB TAG ORCHESTRATION ====================

        private IEnumerator BeginBombTagAfterSpawnDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            if (!bombTagMatchEnded)
            {
                bombExplosionPending = false;
                AssignRandomBombHolder(bombRoundDuration);
            }
        }

        public List<TankBase> GetLivingCombatants()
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

            initialBombAssigned = true;
            TankBase chosen = living[Random.Range(0, living.Count)];
            BroadcastBombHolder(chosen.actorNumber, chosen.isBot, chosen.tankName, duration, false);
        }

        private void AssignNextBombOrEndMatch()
        {
            if (bombTagMatchEnded) return;
            if (PhotonNetwork.IsConnected && !PhotonNetwork.IsMasterClient) return;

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

        private void CheckBombTagProximityTransfers()
        {
            if (!IsBombTagMode || bombTagMatchEnded || !bombRoundRunning || bombExplosionPending) return;
            if (Time.time - lastBombTransferTime < BombTagCooldown) return;

            TankBase holder = GetBombHolderTank();
            if (holder == null || !holder.gameObject.activeInHierarchy || holder.currentHealth <= 0) return;

            // Only evaluate proximity when this peer is authoritative over the holder or is MasterClient
            bool isMaster = !PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient;
            bool isLocalHolder = (localPlayerTank != null && holder == localPlayerTank);
            if (!isMaster && !isLocalHolder) return;

            List<TankBase> living = GetLivingCombatants();
            Vector3 hPos = holder.transform.position;
            const float touchRadiusSq = 2.55f * 2.55f;

            for (int i = 0; i < living.Count; i++)
            {
                TankBase candidate = living[i];
                if (candidate == null || candidate == holder) continue;
                Vector3 cPos = candidate.transform.position;
                float dx = hPos.x - cPos.x;
                float dz = hPos.z - cPos.z;
                if (dx * dx + dz * dz <= touchRadiusSq)
                {
                    if (TryHandleBombTagTouch(holder, candidate))
                    {
                        break;
                    }
                }
            }
        }

        public bool TryHandleBombTagTouch(TankBase a, TankBase b)
        {
            if (!IsBombTagMode || bombTagMatchEnded || !bombRoundRunning || bombExplosionPending) return false;
            if (a == null || b == null || a == b) return false;
            if (a.currentHealth <= 0 || b.currentHealth <= 0 || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy) return false;
            if (Time.time - lastBombTransferTime < BombTagCooldown) return false;

            // Match either local .hasBomb flag OR GameManager's authoritative bombHolder identity
            bool aIsHolder = a.hasBomb || (a.actorNumber == bombHolderActorNumber && a.isBot == bombHolderIsBot);
            bool bIsHolder = b.hasBomb || (b.actorNumber == bombHolderActorNumber && b.isBot == bombHolderIsBot);

            TankBase holder = null;
            TankBase target = null;

            if (aIsHolder && !bIsHolder)
            {
                holder = a;
                target = b;
            }
            else if (bIsHolder && !aIsHolder)
            {
                holder = b;
                target = a;
            }
            else
            {
                return false;
            }

            if (target.isShieldActive)
            {
                if (Time.time - lastShieldBlockSfxTime >= 0.45f)
                {
                    lastShieldBlockSfxTime = Time.time;
                    if (SoundManager.Instance != null)
                    {
                        SoundManager.Instance.PlayShieldBlock(target.transform.position);
                    }
                    holder.PushAwayFromContact(target.transform.position);
                }
                return false;
            }

            lastBombTransferTime = Time.time;
            holder.PushAwayFromContact(target.transform.position);

            if (!PhotonNetwork.IsConnected || PhotonNetwork.IsMasterClient)
            {
                float newTimer = Mathf.Max(bombTimer, 1.5f);
                BroadcastBombHolder(target.actorNumber, target.isBot, target.tankName, newTimer, true);
            }
            else if (photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_RequestBombTransfer), RpcTarget.MasterClient, target.actorNumber, target.isBot);
            }
            return true;
        }

        [PunRPC]
        public void RPC_RequestBombTransfer(int targetActor, bool targetIsBot, PhotonMessageInfo info)
        {
            if (!PhotonNetwork.IsMasterClient || !IsBombTagMode || bombTagMatchEnded || bombExplosionPending) return;
            if (Time.time - lastBombTransferTime < BombTagCooldown) return;
            if (bombHolderIsBot) return;
            if (info.Sender != null && info.Sender.ActorNumber != bombHolderActorNumber) return;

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
            TankBase prevHolder = (isTagTransfer && bombHolderActorNumber != -1) ? GetBombHolderTank() : null;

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

            if (isTagTransfer)
            {
                TankBase holder = FindTankByIdentity(actorNum, isBotFlag);
                if (holder != null)
                {
                    if (prevHolder != null && prevHolder != holder)
                    {
                        prevHolder.PushAwayFromContact(holder.transform.position);
                    }
                    if (holder is BotController botCtrl)
                    {
                        botCtrl.NotifyReceivedBombCooldown(0.75f);
                    }
                    if (SoundManager.Instance != null)
                    {
                        SoundManager.Instance.PlayHit(holder.transform.position);
                    }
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
            int victimActor = bombHolderActorNumber;
            bool victimIsBot = bombHolderIsBot;

            if (PhotonNetwork.IsConnected && PhotonNetwork.InRoom && photonView != null && photonView.ViewID > 0)
            {
                photonView.RPC(nameof(RPC_ExplodeBombHolder), RpcTarget.All, victimActor, victimIsBot);
            }
            else
            {
                RPC_ExplodeBombHolder(victimActor, victimIsBot);
            }

            // Segera pilih pembawa bom acak berikutnya (player/bot) atau umumkan pemenang jika tinggal 1
            AssignNextBombOrEndMatch();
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

                GameObject bombPrefab = victim.empBombVfxPrefab != null ? victim.empBombVfxPrefab : empBombVfxPrefab;
                Color bombPrimary = new Color(1.0f, 0.24f, 0.08f);
                TronEMPBombVFX.Spawn(
                    bombPrefab,
                    new Vector3(victim.transform.position.x, 0.15f, victim.transform.position.z),
                    18f,
                    bombPrimary,
                    victim.cycleNeonColor,
                    false);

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

            if (isLocalSpectating)
            {
                EnsureValidSpectateTarget();
            }

            UpdateBombTagHUD();
            if (LeaderboardManager.Instance != null)
            {
                LeaderboardManager.Instance.RefreshLeaderboard();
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
            bombExplosionPending = false;
            bombHolderActorNumber = -1;
            bombTimer = 0f;

            StopSpectating();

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
                GamePauseUI.Instance?.HideAllModals();
                gameOverUI.ShowBombTagWinner(winnerName, isLocalWinner);
            }
        }

        public void OnLocalPlayerEliminatedInBombTag(string reason)
        {
            if (bombTagMatchEnded) return;
            List<TankBase> living = GetLivingCombatants();
            if (living.Count <= 1) return; // Pertandingan segera selesai dan menampilkan panel pemenang

            // Arahkan kamera langsung ke survivor arena sambil memunculkan modal tereliminasi + tombol Spectate
            StartSpectatingInternal(false);

            if (gameOverUI != null)
            {
                GamePauseUI.Instance?.HideAllModals();
                gameOverUI.ShowBombTagEliminated(reason, living.Count);
            }
        }

        // ==================== SPECTATOR SYSTEM (BOMB TAG) ====================

        public void StartSpectating()
        {
            StartSpectatingInternal(true);
        }

        private void StartSpectatingInternal(bool showHudBar)
        {
            if (!IsBombTagMode || bombTagMatchEnded) return;
            List<TankBase> living = GetLivingCombatants();
            if (living.Count == 0) return;

            isLocalSpectating = true;

            // Prioritaskan target pembawa bom jika sedang hidup agar mudah dipantau
            int preferredIdx = 0;
            TankBase holder = GetBombHolderTank();
            if (holder != null)
            {
                int found = living.IndexOf(holder);
                if (found >= 0) preferredIdx = found;
            }

            spectateTargetIndex = preferredIdx;
            ApplySpectateTarget(living[spectateTargetIndex], true);

            if (gameOverUI != null)
            {
                gameOverUI.SetSpectateHudVisible(showHudBar);
            }
        }

        public void StopSpectating()
        {
            isLocalSpectating = false;
            currentSpectateTank = null;

            CameraFollow camFollow = FindFirstObjectByType<CameraFollow>();
            if (camFollow != null)
            {
                camFollow.StopSpectating();
            }

            if (gameOverUI != null)
            {
                gameOverUI.SetSpectateHudVisible(false);
            }
        }

        public void CycleSpectateTarget(int delta)
        {
            if (!isLocalSpectating) return;
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayButtonClick();
            }
            List<TankBase> living = GetLivingCombatants();
            if (living.Count == 0)
            {
                StopSpectating();
                return;
            }

            spectateTargetIndex = ((spectateTargetIndex + delta) % living.Count + living.Count) % living.Count;
            ApplySpectateTarget(living[spectateTargetIndex], false);
        }

        public void EnsureValidSpectateTarget()
        {
            if (!isLocalSpectating || bombTagMatchEnded) return;

            if (currentSpectateTank != null && currentSpectateTank.gameObject.activeInHierarchy && currentSpectateTank.currentHealth > 0)
            {
                RefreshSpectateHUDLabel();
                return;
            }

            List<TankBase> living = GetLivingCombatants();
            if (living.Count == 0)
            {
                currentSpectateTank = null;
                return;
            }

            spectateTargetIndex = Mathf.Clamp(spectateTargetIndex, 0, living.Count - 1);
            ApplySpectateTarget(living[spectateTargetIndex], false);
        }

        private void ApplySpectateTarget(TankBase targetTank, bool snap)
        {
            currentSpectateTank = targetTank;
            CameraFollow camFollow = FindFirstObjectByType<CameraFollow>();
            if (camFollow != null && targetTank != null)
            {
                camFollow.SetSpectateTarget(targetTank.transform, snap);
            }
            RefreshSpectateHUDLabel();
        }

        private void RefreshSpectateHUDLabel()
        {
            if (!isLocalSpectating || gameOverUI == null) return;
            List<TankBase> living = GetLivingCombatants();
            string targetLabel = currentSpectateTank != null ? currentSpectateTank.tankName : "--";
            bool targetHoldsBomb = currentSpectateTank != null && currentSpectateTank.hasBomb;
            gameOverUI.UpdateSpectateTarget(targetLabel, targetHoldsBomb, living.Count);
        }

        private void HandleSpectateUpdate()
        {
            EnsureValidSpectateTarget();
            RefreshSpectateHUDLabel();

            if (hudAmmoText != null && IsBombTagMode)
            {
                int survivors = GetLivingCombatants().Count;
                string watchName = currentSpectateTank != null ? currentSpectateTank.tankName : "--";
                hudAmmoText.text = $"SURVIVOR: {survivors}  |  WATCH: {watchName}";
            }

            if (Keyboard.current == null || gameOverUI == null) return;

            bool modalOpen = (gameOverUI.panel != null && gameOverUI.panel.activeSelf);
            bool optionsOpen = (OptionsPanelUI.Instance != null && OptionsPanelUI.Instance.optionsBackdrop != null && OptionsPanelUI.Instance.optionsBackdrop.activeSelf);
            if (optionsOpen) return;

            if (!modalOpen)
            {
                if (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame)
                {
                    CycleSpectateTarget(-1);
                }
                else if (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame)
                {
                    CycleSpectateTarget(1);
                }
                else if (Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    gameOverUI.ReopenEliminatedModalFromSpectate(GetLivingCombatants().Count);
                }
            }
        }

        public void RequestRestartBombTagMatch()
        {
            // Hanya MasterClient/Offline dan hanya setelah ronde selesai (pemenang ditemukan)
            if (!bombTagMatchEnded) return;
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
            StopSpectating();

            isBombTagResettingMatch = true;
            bombTagMatchEnded = false;
            bombRoundRunning = false;
            bombExplosionPending = false;
            initialBombAssigned = false;
            bombHolderActorNumber = -1;
            bombTimer = bombRoundDuration;

            if (gameOverUI != null)
            {
                gameOverUI.Hide();
            }

            // Aktifkan kembali seluruh kendaraan pemain dan bot di semua client saat ronde baru dimulai
            TankBase[] allTanks = FindObjectsByType<TankBase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var t in allTanks)
            {
                if (t == null) continue;
                t.ClearAllTrails();
                t.SetBombActive(false);
                t.ResetPowerUps();
                t.currentHealth = t.maxHealth;
                t.gameObject.SetActive(true);
            }

            if (localPlayerTank != null)
            {
                localPlayerTank.Respawn();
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

            isBombTagResettingMatch = false;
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
                GamePauseUI.Instance?.HideAllModals();
                gameOverUI.Show(killerName, myKills);
            }
        }

        public void RespawnLocalPlayer()
        {
            if (IsBombTagMode || IsDancingLineMode) return;
            if (localPlayerTank != null)
            {
                localPlayerTank.Respawn();
            }
        }

        public void RequestRestartDancingLineMatch()
        {
            if (!IsDancingLineMode) return;

            if (!PhotonNetwork.IsConnected || !PhotonNetwork.InRoom)
            {
                SceneManager.LoadScene("GameScene");
                return;
            }

            if (PhotonNetwork.IsMasterClient)
            {
                PhotonNetwork.LoadLevel("GameScene");
            }
        }

        public void LeaveGameToLobby()
        {
            Time.timeScale = 1f;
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
            float safeRadius = Mathf.Min(spawnAreaRadius, Mathf.Max(14f, currentArenaBoundLimit - 5f));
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
