using System;
using UnityEngine;
using System.IO;
using CultivationGame.Data;

namespace CultivationGame.Systems
{
    /// <summary>What the title screen shows for one save slot, read without loading the world.</summary>
    public class SaveSlotInfo
    {
        public int Slot;
        public bool Exists;
        public bool Corrupt;
        public int RealmIndex;
        public string RealmName;
        public double Cultivation;
        public string Scene;
        public DateTime SavedAtLocal;
        public double PlaySeconds;
        public int Seals;
        public bool HasOath;
    }

    public static class SaveSystem
    {
        /// <summary>Save slots the title screen offers.</summary>
        public const int SlotCount = 3;

#if UNITY_EDITOR
        public static string ValidationSlotDirectory { private get; set; }
        private static string SlotDirectory => ValidationSlotDirectory ?? Application.persistentDataPath;
#else
        private static string SlotDirectory => Application.persistentDataPath;
#endif
        public static string ValidationSavePath { private get; set; }
        private static int _activeSlot;
        private static bool _writeBlocked;

        /// <summary>
        /// The slot every save, load and autosave goes to. Slot 0 keeps the original file
        /// name, so a save written before slots existed simply appears as Slot 1.
        /// </summary>
        public static int ActiveSlot
        {
            get => _activeSlot;
            set { _activeSlot = Mathf.Clamp(value, 0, SlotCount - 1); _writeBlocked = false; }
        }

        public static string SlotPath(int slot) => Path.Combine(SlotDirectory,
            slot <= 0 ? "cultivator_save.json" : $"cultivator_save_{slot + 1}.json");

        private static string SavePath => ValidationSavePath ?? SlotPath(_activeSlot);

        public static void SaveGame(SaveData data)
        {
            if (_writeBlocked) { Debug.LogWarning("Save was not overwritten because it could not be loaded. Start New Game to replace it."); return; }
            try
            {
                data.schemaVersion = SaveData.CurrentVersion;
                string json = JsonUtility.ToJson(data, true);

                // Write to temp file first, then rename atomically
                // so a crash mid-write never corrupts the existing save.
                WriteAtomically(SavePath, json);

                Debug.Log($"Spiel gespeichert unter: {SavePath}");
            }
            catch (Exception e)
            {
                Debug.LogError($"Speichern fehlgeschlagen: {e.Message}");
            }
        }

        private static void WriteAtomically(string path, string json)
        {
            string tempPath = path + ".tmp";
            try
            {
                File.WriteAllText(tempPath, json);
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }

        public static SaveData LoadGame()
        {
            _writeBlocked = false;
            if (!File.Exists(SavePath)) return null;

            try
            {
                string json = File.ReadAllText(SavePath);
                var data = JsonUtility.FromJson<SaveData>(json);
                Validate(data);
                return data;
            }
            catch (Exception e)
            {
                _writeBlocked = true;
                Debug.LogError($"Laden fehlgeschlagen: {e.Message}");
                return null;
            }
        }

        public static void DeleteSave()
        {
            _writeBlocked = false;
            if (File.Exists(SavePath)) File.Delete(SavePath);
        }

        public static void DeleteSlot(int slot)
        {
            if (slot == _activeSlot) _writeBlocked = false;
            string path = SlotPath(slot);
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>Summarises one slot for the title screen. Never throws: a damaged file reads as Corrupt.</summary>
        public static SaveSlotInfo ReadSlot(int slot)
        {
            var info = new SaveSlotInfo { Slot = slot };
            string path = SlotPath(slot);
            if (!File.Exists(path)) return info;
            info.Exists = true;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                Validate(data);
                info.RealmIndex = data.currentRealmIndex;
                info.RealmName = data.realmName;
                info.Cultivation = data.cultivationProgress;
                info.Scene = data.currentScene;
                info.PlaySeconds = data.playTimeSeconds;
                if (data.journey != null)
                {
                    for (int i = 0; i < ValleyJourney.Sites.Count; i++)
                        if ((data.journey.seals & (1 << i)) != 0) info.Seals++;
                    info.HasOath = data.journey.oath;
                }
                info.SavedAtLocal = data.savedAtUtcTicks > 0
                    ? new DateTime(data.savedAtUtcTicks, DateTimeKind.Utc).ToLocalTime()
                    : File.GetLastWriteTime(path);   // saves from before slots carry no timestamp
            }
            catch (Exception)
            {
                info.Corrupt = true;
                info.SavedAtLocal = File.GetLastWriteTime(path);
            }
            return info;
        }

        /// <summary>The slot played most recently — what "Continue" resumes. -1 when there is none.</summary>
        public static int MostRecentSlot()
        {
            int best = -1;
            DateTime newest = DateTime.MinValue;
            for (int slot = 0; slot < SlotCount; slot++)
            {
                var info = ReadSlot(slot);
                if (!info.Exists || info.Corrupt) continue;
                if (info.SavedAtLocal > newest) { newest = info.SavedAtLocal; best = slot; }
            }
            return best;
        }

        /// <summary>
        /// Rejects saves from a newer build and fills in any list a hand-edited or truncated
        /// file left out, so restore code never meets a null collection.
        /// </summary>
        public static void Validate(SaveData data)
        {
            if (data == null) throw new FormatException("Save data is empty.");
            if (data.schemaVersion > SaveData.CurrentVersion || data.schemaVersion < 0)
                throw new NotSupportedException("This save uses a newer or unsupported format.");
            data.inventoryEntries ??= new();
            data.collectedEssenceIds ??= new();
            data.spawnerEntries ??= new();
            data.buildingEntries ??= new();
            data.pipeConnections ??= new();
            data.machineInventories ??= new();
            data.oreVeinEntries ??= new();
            data.objectiveProgress ??= new();
            data.pillBuffs ??= new();
            data.pillTolerance ??= new();
            data.schemaVersion = SaveData.CurrentVersion;
        }
    }

    /// <summary>
    /// What the title screen asked for, handed across the scene load to the SaveManager that
    /// wakes up in the world scene. Direct means the world was opened without the title (from
    /// the editor or a test) and keeps the old behaviour: load the active slot if it exists.
    /// </summary>
    public static class GameLaunch
    {
        public enum Mode { Direct, Continue, NewGame }

        private static Mode _mode = Mode.Direct;
        private static int _slot;

        public static void Request(Mode mode, int slot) { _mode = mode; _slot = slot; }

        /// <summary>Returns the pending request once, then reverts to Direct.</summary>
        public static (Mode mode, int slot) Consume()
        {
            var result = (_mode, _slot);
            _mode = Mode.Direct;
            return result;
        }
    }
}
