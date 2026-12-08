using System;
using System.IO;
using MarbleCraft.Sim;
using UnityEngine;

namespace MarbleCraft.Data
{
    /// <summary>Persistent JSON file store under Application.persistentDataPath/Tracks/*.json for M3 Track Editor save/load.</summary>
    public static class TrackJsonStorage
    {
        [Serializable]
        private sealed class TrackJsonDocument
        {
            public string trackName;
            public int mode;
            public int budgetKp;
            public int flags;
            public PlacedPieceJson[] pieces;
        }

        [Serializable]
        private sealed class PlacedPieceJson
        {
            public int paletteIndex;
            public int x;
            public int y;
            public int z;
            public int rotStepsY;
            public int ownerSlot;
            public int flags;
        }

        /// <summary>Returns the canonical Tracks save folder inside persistentDataPath.</summary>
        public static string GetTracksDirectory()
            => Path.Combine(Application.persistentDataPath, "Tracks");

        /// <summary>Saves a TrackData snapshot as formatted JSON under Application.persistentDataPath/Tracks/&lt;sanitized&gt;.json.</summary>
        public static string SaveJson(string trackName, TrackData data, string overrideDirectory = null)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            string dir = string.IsNullOrEmpty(overrideDirectory) ? GetTracksDirectory() : overrideDirectory;
            Directory.CreateDirectory(dir);

            string safeName = SanitizeFileName(trackName);
            string fullPath = Path.Combine(dir, $"{safeName}.json");

            var doc = new TrackJsonDocument
            {
                trackName = safeName,
                mode = (int)data.Mode,
                budgetKp = data.BudgetKp,
                flags = data.Flags,
                pieces = new PlacedPieceJson[data.Pieces != null ? data.Pieces.Length : 0]
            };

            for (int i = 0; i < doc.pieces.Length; i++)
            {
                PlacedPieceRecord r = data.Pieces[i];
                doc.pieces[i] = new PlacedPieceJson
                {
                    paletteIndex = r.PaletteIndex,
                    x = r.X,
                    y = r.Y,
                    z = r.Z,
                    rotStepsY = r.RotStepsY,
                    ownerSlot = r.OwnerSlot,
                    flags = r.Flags
                };
            }

            File.WriteAllText(fullPath, JsonUtility.ToJson(doc, true));
            return fullPath;
        }

        /// <summary>Loads a saved track JSON file back into canonical TrackData.</summary>
        public static bool TryLoadJson(string trackNameOrPath, out TrackData trackData, string overrideDirectory = null)
        {
            trackData = null;
            if (string.IsNullOrWhiteSpace(trackNameOrPath))
            {
                return false;
            }

            string path = File.Exists(trackNameOrPath)
                ? trackNameOrPath
                : Path.Combine(
                    string.IsNullOrEmpty(overrideDirectory) ? GetTracksDirectory() : overrideDirectory,
                    $"{SanitizeFileName(trackNameOrPath)}.json");

            if (!File.Exists(path))
            {
                return false;
            }

            string json = File.ReadAllText(path);
            TrackJsonDocument doc = JsonUtility.FromJson<TrackJsonDocument>(json);
            if (doc == null || doc.pieces == null)
            {
                return false;
            }

            var records = new PlacedPieceRecord[doc.pieces.Length];
            for (int i = 0; i < records.Length; i++)
            {
                PlacedPieceJson p = doc.pieces[i];
                records[i] = new PlacedPieceRecord(
                    (ushort)Mathf.Clamp(p.paletteIndex, 0, ushort.MaxValue),
                    (byte)Mathf.Clamp(p.x, 0, 255),
                    (byte)Mathf.Clamp(p.y, 0, 255),
                    (byte)Mathf.Clamp(p.z, 0, 255),
                    (byte)(p.rotStepsY & 3),
                    (byte)Mathf.Clamp(p.ownerSlot, 0, 255),
                    (byte)Mathf.Clamp(p.flags, 0, 255));
            }

            trackData = new TrackData((GameMode)doc.mode, (ushort)Mathf.Clamp(doc.budgetKp, 0, ushort.MaxValue), records, (byte)doc.flags);
            return true;
        }

        /// <summary>Lists saved track names (without extension) sorted alphabetically.</summary>
        public static string[] ListSavedTracks(string overrideDirectory = null)
        {
            string dir = string.IsNullOrEmpty(overrideDirectory) ? GetTracksDirectory() : overrideDirectory;
            if (!Directory.Exists(dir))
            {
                return Array.Empty<string>();
            }

            string[] files = Directory.GetFiles(dir, "*.json");
            var names = new string[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                names[i] = Path.GetFileNameWithoutExtension(files[i]);
            }

            Array.Sort(names, StringComparer.OrdinalIgnoreCase);
            return names;
        }

        private static string SanitizeFileName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return "CustomTrack";
            }

            char[] invalid = Path.GetInvalidFileNameChars();
            char[] chars = raw.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (Array.IndexOf(invalid, chars[i]) >= 0 || chars[i] == ' ')
                {
                    chars[i] = '_';
                }
            }

            return new string(chars);
        }
    }
}
