using System;
using System.Collections.Generic;
using UnityEngine;

namespace DiepMultiplayer
{
    [Serializable]
    public class DancingLineSongEntry
    {
        public string songId = "mr_brightside";
        public string title = "Mr. Brightside";
        public string artist = "The Killers";
        public AudioClip audioClip;
        public bool isCopyright = true;
        public string copyrightNote = "Lagu ini memiliki hak cipta (Copyrighted). Matikan BGM saat streaming/rekam.";
        public float bpm = 148f;
        public float firstBeatOffset = 0.24f;
        public float trackDurationSeconds = 95f;
        public float moveSpeed = 14f;
        public bool useFrequencyAutoMap = true;
        public List<float> turnTimestamps = new List<float>();
        /// <summary>Cardinal direction (0:+Z, 1:+X, 2:-Z, 3:-X) for each segment [0 .. turnTimestamps.Count].</summary>
        public List<int> turnDirections = new List<int>();
        /// <summary>Dominant frequency band at each turn (0:Low/Bass, 1:Mid/Vocal, 2:High/HiHat).</summary>
        public List<int> turnFrequencyBands = new List<int>();
        /// <summary>Beat percussion trigger at each turn (0:Kick, 1:Snare, 2:HiHat).</summary>
        public List<int> turnBeatTriggers = new List<int>();
        /// <summary>Music intensity section at each turn (0:Intro, 1:Verse, 2:Chorus, 3:Drop).</summary>
        public List<int> turnSections = new List<int>();
        /// <summary>Normalized beat spectral energy [0..1] for each turn.</summary>
        public List<float> beatEnergies = new List<float>();

        public string GetDisplayLabel()
        {
            string tag = isCopyright ? "[Copyright]" : "[Bebas Copyright]";
            return $"{title} {tag}";
        }
    }

    [CreateAssetMenu(fileName = "DancingLineCatalog", menuName = "Tron Game/Dancing Line Song Catalog")]
    public class DancingLineSongCatalog : ScriptableObject
    {
        public List<DancingLineSongEntry> songs = new List<DancingLineSongEntry>();

        public List<DancingLineSongEntry> GetFilteredSongs(SongCopyrightFilter filter)
        {
            List<DancingLineSongEntry> result = new List<DancingLineSongEntry>();
            foreach (DancingLineSongEntry entry in songs)
            {
                if (entry == null) continue;
                if (filter == SongCopyrightFilter.All) result.Add(entry);
                else if (filter == SongCopyrightFilter.Copyright && entry.isCopyright) result.Add(entry);
                else if (filter == SongCopyrightFilter.NonCopyright && !entry.isCopyright) result.Add(entry);
            }
            return result;
        }

        public DancingLineSongEntry FindById(string songId)
        {
            if (string.IsNullOrEmpty(songId))
            {
                return songs.Count > 0 ? songs[0] : null;
            }
            foreach (DancingLineSongEntry entry in songs)
            {
                if (entry != null && entry.songId == songId) return entry;
            }
            return songs.Count > 0 ? songs[0] : null;
        }
    }
}
