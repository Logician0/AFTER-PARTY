using System;
using System.Collections.Generic;
using System.IO;
using Game.Inventory;
using Game.Story;
using UnityEngine;

namespace Game.Save
{
    /// <summary>Id and count pair (JsonUtility cannot serialise dictionaries).</summary>
    [Serializable]
    public struct IdCount
    {
        public string Id;
        public int Count;
        public IdCount(string id, int count) { Id = id; Count = count; }
    }

    /// <summary>A stack lying on the ground where the player dropped it.</summary>
    [Serializable]
    public struct SavedDrop
    {
        public string Id;
        public int Count;
        public Vector3 Position;
    }

    /// <summary>
    /// One save slot (master spec section 6): versioned, flags are the single source of story truth, items and
    /// weapons by id, player position. Pickups and one time interactions read "taken:" and set flags on load,
    /// so nothing is duplicated. Version 2 adds health, food, water and dropped items; version 1 still loads, with full vitals.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int k_Version = 2;

        public int Version = k_Version;
        public string Scene = "";
        public List<string> Flags = new List<string>();
        public List<IdCount> Items = new List<IdCount>();
        public List<string> Weapons = new List<string>();
        public List<IdCount> Ammo = new List<IdCount>();
        public Vector3 Position;
        public float Yaw;
        public bool InVehicle;
        public bool HasVehicle;
        public string VehicleName;
        public Vector3 VehiclePosition;
        public float VehicleYaw;
        public bool HasMarker;
        public Vector2 Marker; // the player's own mark on the map (world x, z)
        public bool HasVitals;
        public float Health;
        public float Food;
        public float Water;
        public List<SavedDrop> Dropped = new List<SavedDrop>();

        /// <summary>Copies story flags and bag contents (pure, tested).</summary>
        public static SaveData Capture(StoryState state, ItemBag bag)
        {
            var data = new SaveData();
            if (state != null) data.Flags.AddRange(state.Flags);
            data.Flags.Sort(StringComparer.Ordinal);
            if (bag != null)
                foreach (string id in bag.Ids) data.Items.Add(new IdCount(id, bag.Count(id)));
            data.Items.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            return data;
        }

        /// <summary>Restores flags and bag contents into fresh objects; doing it twice changes nothing (pure, tested).</summary>
        public void ApplyTo(StoryState state, ItemBag bag)
        {
            if (state != null) foreach (string flag in Flags) state.Set(flag);
            if (bag != null) foreach (IdCount item in Items) if (bag.Count(item.Id) < item.Count) bag.Add(item.Id, item.Count - bag.Count(item.Id));
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Parses a save and drops entries that make no sense. Returns null for empty, broken or newer saves.</summary>
        public static SaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                return data != null && data.Version >= 1 && data.Version <= k_Version && data.Repair() ? data : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Removes what cannot be right. Returns false when the player's place is lost, as nothing could be loaded then.</summary>
        bool Repair()
        {
            if (!Finite(Position) || !float.IsFinite(Yaw)) return false;
            Scene ??= "";
            (Flags ??= new List<string>()).RemoveAll(string.IsNullOrEmpty);
            (Weapons ??= new List<string>()).RemoveAll(string.IsNullOrEmpty);
            (Items ??= new List<IdCount>()).RemoveAll(i => string.IsNullOrEmpty(i.Id) || i.Count <= 0);
            (Ammo ??= new List<IdCount>()).RemoveAll(a => string.IsNullOrEmpty(a.Id) || a.Count <= 0);
            (Dropped ??= new List<SavedDrop>()).RemoveAll(d => string.IsNullOrEmpty(d.Id) || d.Count <= 0 || !Finite(d.Position));
            if (!Finite(VehiclePosition) || !float.IsFinite(VehicleYaw)) HasVehicle = InVehicle = false;
            if (!float.IsFinite(Marker.x) || !float.IsFinite(Marker.y)) HasMarker = false;
            if (!float.IsFinite(Health) || !float.IsFinite(Food) || !float.IsFinite(Water)) HasVitals = false;
            return true;
        }

        static bool Finite(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);
    }

    /// <summary>Save files under persistentDataPath (one slot until the menu has more). The save before the last is kept as a backup.</summary>
    public static class SaveFiles
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "save_slot1.json");

        public static string BackupPath(string path) => path + ".bak";

        public static void Write(SaveData data, string path = null)
        {
            path ??= DefaultPath;
            string temp = path + ".tmp";
            File.WriteAllText(temp, data.ToJson());
            if (Parse(path) != null) File.Copy(path, BackupPath(path), true); // a broken file never replaces a good backup
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path); // never leave a half written slot behind
        }

        /// <summary>The save, or the one before it when the file is missing or broken. Null when there is neither.</summary>
        public static SaveData Read(string path = null)
        {
            path ??= DefaultPath;
            return Parse(path) ?? Parse(BackupPath(path));
        }

        static SaveData Parse(string path)
        {
            try { return File.Exists(path) ? SaveData.FromJson(File.ReadAllText(path)) : null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[SaveFiles] Could not read " + path + ": " + e.Message);
                return null;
            }
        }
    }
}
