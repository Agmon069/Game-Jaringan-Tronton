using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DiepMultiplayer.Editor
{
    /// <summary>
    /// Automatically wires uploaded audio files in Assets/Audio/Game Audio/ into
    /// Assets/Resources/GameAudioConfig.asset, configures Assets/Audio/Music Audio/
    /// into Assets/Resources/DancingLineCatalog.asset, and applies optimal AudioImporter load types.
    /// </summary>
    [InitializeOnLoad]
    public static class AudioAssetSetup
    {
        private const string ConfigAssetPath = "Assets/Resources/GameAudioConfig.asset";
        private const string CatalogAssetPath = "Assets/Resources/DancingLineCatalog.asset";

        private const string BgmMainMenuPath = "Assets/Audio/Game Audio/bgm main menu.mp3";
        private const string BgmInGamePath = "Assets/Audio/Game Audio/bgm ingame.ogg";
        private const string SfxClickChoicePath = "Assets/Audio/Game Audio/any click choice.mp3";
        private const string SfxCrashPath = "Assets/Audio/Game Audio/crash tabrakan.ogg";
        private const string SfxPowerUpPath = "Assets/Audio/Game Audio/pick item_power up.wav";

        private const string MrBrightsidePath = "Assets/Audio/Music Audio/Mr Brightside.wav";
        private const string KissOfDeathPath = "Assets/Audio/Music Audio/Kiss of Death.wav";
        private const string RinduSemalamPath = "Assets/Audio/Music Audio/Rindu_Semalam.wav";
        private const string OnOnFreePath = "Assets/Audio/Non copyright music/On On - Copyright Free.wav";

        private static readonly float[] MrBrightsideTurnTimestamps =
        {
            1.890f, 3.512f, 5.133f, 6.755f, 7.566f, 9.187f, 10.809f, 12.431f,
            14.052f, 15.674f, 16.485f, 18.106f, 19.728f, 21.349f, 22.971f, 24.593f,
            26.214f, 27.836f, 29.458f, 31.079f, 32.701f, 34.322f, 35.944f, 37.566f,
            39.187f, 40.809f, 41.620f, 43.241f, 44.458f, 45.268f, 46.890f, 48.512f,
            50.133f, 51.755f, 53.376f, 54.998f, 56.620f, 58.241f, 59.052f, 60.674f,
            62.295f, 63.917f, 65.539f, 67.160f, 68.782f, 70.404f, 72.025f, 73.647f,
            75.268f, 76.079f, 77.701f, 79.322f, 80.539f, 82.160f, 83.782f, 85.404f,
            87.025f, 88.647f, 90.268f, 91.890f
        };

        private static readonly float[] KissOfDeathTurnTimestamps =
        {
            1.695f, 2.679f, 3.663f, 4.646f, 5.630f, 6.613f, 7.597f, 8.581f,
            9.564f, 10.548f, 12.023f, 13.007f, 13.990f, 14.974f, 15.958f, 16.941f,
            17.925f, 18.909f, 19.892f, 21.859f, 22.843f, 23.827f, 25.302f, 26.286f,
            27.269f, 28.253f, 29.236f, 30.220f, 31.204f, 32.187f, 33.171f, 34.154f,
            35.138f, 36.122f, 37.105f, 38.089f, 39.072f, 40.056f, 41.040f, 42.023f,
            43.007f, 43.990f, 44.974f, 45.958f, 46.941f, 47.925f, 48.909f, 49.892f,
            50.876f, 51.859f, 52.843f, 53.827f, 54.810f, 55.794f, 57.269f, 58.253f,
            59.236f, 60.712f, 61.695f, 63.171f, 65.138f, 66.122f, 67.105f, 68.089f,
            69.072f, 71.040f, 72.023f, 73.007f, 74.482f, 75.466f, 76.450f, 77.433f,
            79.400f, 80.876f, 81.859f, 82.843f, 83.827f, 84.810f, 85.794f, 86.777f,
            87.761f, 88.745f, 89.728f, 90.712f, 91.695f
        };

        private static readonly float[] OnOnTurnTimestamps =
        {
            3.039f, 5.797f, 8.556f, 9.935f, 12.694f, 15.452f, 18.211f, 20.970f,
            23.728f, 26.487f, 29.246f, 32.694f, 35.452f, 38.211f, 40.280f, 42.349f,
            43.728f, 46.487f, 47.866f, 50.625f, 53.383f, 55.452f, 56.832f, 58.901f,
            60.280f, 61.659f, 63.039f, 64.418f, 65.797f, 67.866f, 69.246f, 70.625f,
            72.694f, 74.073f, 76.142f, 77.521f, 80.280f, 83.039f, 85.797f, 88.556f,
            90.625f, 92.694f
        };

        static AudioAssetSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                SyncAudioConfigIfNeeded();
            };
        }

        [MenuItem("Tron Game/Utilities/Sync Game Audio Config", false, 51)]
        public static void SyncAudioConfigMenu()
        {
            SyncAudioConfig(true);
        }

        private static void SyncAudioConfigIfNeeded()
        {
            GameAudioConfig existing = AssetDatabase.LoadAssetAtPath<GameAudioConfig>(ConfigAssetPath);
            bool needGameAudio = existing == null
                || existing.bgmMainMenu == null
                || existing.bgmInGame == null
                || existing.uiClickChoice == null
                || existing.crashCollision == null
                || existing.powerUpPickup == null;

            DancingLineSongCatalog catalog = AssetDatabase.LoadAssetAtPath<DancingLineSongCatalog>(CatalogAssetPath);
            bool needCatalog = catalog == null
                || catalog.songs == null
                || catalog.songs.Count < 4;

            if (!needCatalog)
            {
                for (int i = 0; i < catalog.songs.Count; i++)
                {
                    var s = catalog.songs[i];
                    if (s == null || s.audioClip == null ||
                        s.turnDirections == null ||
                        s.turnTimestamps == null ||
                        s.turnDirections.Count != s.turnTimestamps.Count + 1 ||
                        s.turnFrequencyBands == null || s.turnFrequencyBands.Count == 0 ||
                        s.turnSections == null || s.turnSections.Count == 0 ||
                        s.turnBeatTriggers == null || s.turnBeatTriggers.Count == 0 ||
                        s.trackDurationSeconds < 140f)
                    {
                        needCatalog = true;
                        break;
                    }
                }
            }

            if (needGameAudio || needCatalog)
            {
                SyncAudioConfig(false);
            }
        }

        public static void SyncAudioConfig(bool showDialog)
        {
            if (!Directory.Exists("Assets/Resources"))
            {
                Directory.CreateDirectory("Assets/Resources");
            }

            // Stream long BGM tracks to minimize startup hitch/memory; keep short SFX decompressed
            ConfigureImporter(BgmMainMenuPath, AudioClipLoadType.Streaming, true);
            ConfigureImporter(BgmInGamePath, AudioClipLoadType.Streaming, true);
            ConfigureImporter(SfxClickChoicePath, AudioClipLoadType.DecompressOnLoad, false);
            ConfigureImporter(SfxCrashPath, AudioClipLoadType.DecompressOnLoad, false);
            ConfigureImporter(SfxPowerUpPath, AudioClipLoadType.DecompressOnLoad, false);

            GameAudioConfig config = AssetDatabase.LoadAssetAtPath<GameAudioConfig>(ConfigAssetPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameAudioConfig>();
                AssetDatabase.CreateAsset(config, ConfigAssetPath);
            }

            config.bgmMainMenu = AssetDatabase.LoadAssetAtPath<AudioClip>(BgmMainMenuPath);
            config.bgmInGame = AssetDatabase.LoadAssetAtPath<AudioClip>(BgmInGamePath);
            config.uiClickChoice = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxClickChoicePath);
            config.crashCollision = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxCrashPath);
            config.powerUpPickup = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxPowerUpPath);

            EditorUtility.SetDirty(config);

            SyncDancingLineCatalog();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[AudioAssetSetup] GameAudioConfig & DancingLineCatalog berhasil disinkronkan.");

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Audio & Musik Tersinkron",
                    "GameAudioConfig dan DancingLineCatalog (Mr. Brightside) berhasil dipetakan ke Resources.",
                    "OK"
                );
            }
        }

        public static void SyncDancingLineCatalog()
        {
            DancingLineSongCatalog catalog = AssetDatabase.LoadAssetAtPath<DancingLineSongCatalog>(CatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<DancingLineSongCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogAssetPath);
            }

            if (catalog.songs == null) catalog.songs = new List<DancingLineSongEntry>();

            UpsertSongEntry(
                catalog,
                MrBrightsidePath,
                "mr_brightside",
                "Mr. Brightside",
                "The Killers",
                true,
                "Lagu berhak cipta (The Killers - Mr. Brightside). Nonaktifkan BGM bila melakukan streaming atau rekaman publik.",
                148f,
                0.24f,
                95f,
                14f,
                MrBrightsideTurnTimestamps
            );

            UpsertSongEntry(
                catalog,
                KissOfDeathPath,
                "kiss_of_death",
                "Kiss of Death",
                "Mika Nakashima",
                true,
                "Lagu berhak cipta (Kiss of Death). Nonaktifkan BGM bila melakukan streaming atau rekaman publik.",
                122f,
                0.22f,
                95f,
                13.5f,
                KissOfDeathTurnTimestamps
            );

            UpsertSongEntry(
                catalog,
                RinduSemalamPath,
                "rindu_semalam",
                "Rindu Semalam",
                "Music Audio Track",
                true,
                "Lagu berhak cipta (Rindu Semalam). Nonaktifkan BGM bila melakukan streaming atau rekaman publik.",
                110f,
                0.25f,
                0f,
                14f,
                MrBrightsideTurnTimestamps
            );

            UpsertSongEntry(
                catalog,
                OnOnFreePath,
                "on_on",
                "On & On",
                "Cartoon (NCS Free)",
                false,
                "Lagu bebas copyright (Copyright Free Music). Aman untuk rekaman dan live streaming.",
                174f,
                0.28f,
                0f,
                18f,
                OnOnTurnTimestamps
            );

            EditorUtility.SetDirty(catalog);
        }

        private static void UpsertSongEntry(
            DancingLineSongCatalog catalog,
            string assetPath,
            string songId,
            string title,
            string artist,
            bool isCopyright,
            string copyrightNote,
            float bpm,
            float firstBeatOffset,
            float durationSeconds,
            float moveSpeed,
            float[] turnTimestamps)
        {
            if (File.Exists(assetPath))
            {
                ConfigureImporter(assetPath, AudioClipLoadType.Streaming, true);
            }

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
            if (clip == null) return;

            DancingLineSongEntry entry = catalog.songs.Find(s => s != null && s.songId == songId);
            if (entry == null)
            {
                entry = new DancingLineSongEntry();
                catalog.songs.Add(entry);
            }

            entry.songId = songId;
            entry.title = title;
            entry.artist = artist;
            entry.audioClip = clip;
            entry.isCopyright = isCopyright;
            entry.copyrightNote = copyrightNote;
            entry.bpm = bpm;
            entry.firstBeatOffset = firstBeatOffset;
            entry.trackDurationSeconds = durationSeconds;
            entry.moveSpeed = moveSpeed;
            entry.useFrequencyAutoMap = true;

            if (!DancingLineFrequencyAutoMapper.AnalyzeWavIntoEntry(assetPath, entry, 0f))
            {
                entry.trackDurationSeconds = durationSeconds > 0f ? durationSeconds : 210f;
                entry.turnTimestamps = new List<float>(turnTimestamps);
                DancingLineFrequencyAutoMapper.EnsureNonZigZagDirections(entry);
            }
        }

        private static void ConfigureImporter(string assetPath, AudioClipLoadType loadType, bool loadInBackground)
        {
            if (!File.Exists(assetPath)) return;

            AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (importer == null) return;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool changed = false;

            if (settings.loadType != loadType)
            {
                settings.loadType = loadType;
                importer.defaultSampleSettings = settings;
                changed = true;
            }

            if (importer.loadInBackground != loadInBackground)
            {
                importer.loadInBackground = loadInBackground;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }
    }
}
