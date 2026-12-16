using System.Collections.Generic;
using Game.World;
using UnityEngine;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Puts outdoor things back on the ground (D-157). Palms, lamps, bins and benches are placed on a lot's level; where
    /// the land falls away beside the lot they would hang in the air.
    /// </summary>
    static class LooseThings
    {
        static readonly HashSet<string> k_Standing = new HashSet<string> { "street_lamp_01", "metal_trash_can", "painted_wooden_bench", "fire_hydrant", "potted_plant_01", "potted_plant_02" };

        public static void Settle(WorldPlan plan)
        {
            Physics.SyncTransforms();
            int moved = 0, hidden = 0;
            foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("P_Tree") && !k_Standing.Contains(t.name)) continue;
                if (t.GetComponentInParent<BuildingInterior>() != null && !t.name.StartsWith("P_Tree") && Indoors(t)) continue;
                Vector3 p = t.position;
                float ground = plan.Map.Sample(p.x, p.z);
                foreach (RaycastHit hit in Physics.RaycastAll(p + Vector3.up * 0.4f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.collider.transform.IsChildOf(t)) ground = Mathf.Max(ground, hit.point.y);
                float gap = p.y - ground;
                if (gap < 0.12f) continue;
                if (gap > 7f || ground < 0.3f) { t.gameObject.SetActive(false); hidden++; continue; } // over a cliff or the sea
                t.position = new Vector3(p.x, ground - (t.name.StartsWith("P_Tree") ? 0.08f : 0.01f), p.z);
                moved++;
            }
            Physics.SyncTransforms();
            Debug.Log($"[WorldBuilder] {moved} loose palms, lamps and bins set on the ground, {hidden} over cliffs removed");
        }

        static bool Indoors(Transform t)
        {
            var building = t.GetComponentInParent<BuildingInterior>();
            foreach (BuildingInterior.Storey s in building.Storeys)
                if (building.Distance(s, t.position + Vector3.up * 0.2f) < 0.05f) return true;
            return false;
        }
    }
}
