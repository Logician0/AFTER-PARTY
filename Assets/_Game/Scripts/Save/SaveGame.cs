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

    /// <summary>
    /// One save slot (master spec section 6): versioned, flags are the single source of story truth, items and
    /// weapons by id, player position. Pickups and one time interactions read "taken:" and set flags on load,
    /// so nothing is duplicated.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const int k_Version = 1;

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

        /// <summary>Restores flags and bag contents into fresh objects (pure, tested).</summary>
        public void ApplyTo(StoryState state, ItemBag bag)
        {
            if (state != null) foreach (string flag in Flags) state.Set(flag);
            if (bag != null) foreach (IdCount item in Items) if (bag.Count(item.Id) < item.Count) bag.Add(item.Id, item.Count - bag.Count(item.Id));
        }

        public string ToJson() => JsonUtility.ToJson(this, true);

        /// <summary>Parses a save. Returns null for empty, broken or newer saves.</summary>
        public static SaveData FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                return data != null && data.Version >= 1 && data.Version <= k_Version ? data : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    /// <summary>Save files under persistentDataPath (one slot until the menu has more).</summary>
    public static class SaveFiles
    {
        public static string DefaultPath => Path.Combine(Application.persistentDataPath, "save_slot1.json");

        public static void Write(SaveData data, string path = null)
        {
            path ??= DefaultPath;
            string temp = path + ".tmp";
            File.WriteAllText(temp, data.ToJson());
            if (File.Exists(path)) File.Delete(path);
            File.Move(temp, path); // never leave a half written slot behind
        }

        public static SaveData Read(string path = null)
        {
            path ??= DefaultPath;
            return File.Exists(path) ? SaveData.FromJson(File.ReadAllText(path)) : null;
        }
    }
}
