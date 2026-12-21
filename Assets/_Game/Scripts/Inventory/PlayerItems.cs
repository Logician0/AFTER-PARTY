using Game.Combat;
using Game.Player;
using Game.Survival;
using Game.UI;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>
    /// The player's bag. On a playable character it also brings the rest of the survival loop with it (hunger and thirst,
    /// searching furniture, the bag screen), so scenes made before these existed need no rebuild.
    /// </summary>
    public class PlayerItems : MonoBehaviour
    {
        ItemBag m_Bag;

        // Made on first use: SaveManager fills it before this component wakes up.
        public ItemBag Bag => m_Bag ??= new ItemBag(SurvivalData.Items);

        void Awake()
        {
            if (!GetComponent<FirstPersonController>()) return;
            Ensure<PlayerVitals>();
            Ensure<LootFinder>();
            Ensure<VitalsHud>();
            Ensure<InventoryScreen>();
        }

        void Ensure<T>() where T : Component
        {
            if (!GetComponent<T>()) gameObject.AddComponent<T>();
        }

        /// <summary>Uses one item of a slot. Nothing is used up when it would do no good. The message is for the player.</summary>
        public bool TryUse(int slot, out string message)
        {
            message = "";
            if (slot < 0 || slot >= Bag.Slots.Count || Bag.Slots[slot].IsEmpty) return false;
            ItemDefinition item = Bag.Catalogue.Find(Bag.Slots[slot].Id);
            TryGetComponent(out Health health);
            TryGetComponent(out PlayerVitals vitals);
            TryGetComponent(out PlayerWeapons weapons);
            if (health != null && health.IsDead) return false;
            if (!item.IsUsable) { message = "This cannot be used on its own"; return false; }

            bool feeds = vitals != null && vitals.Wants(item.Food, item.Water);
            bool heals = item.Health > 0f && health != null && health.Current < health.Max;
            bool loads = item.AmmoCount > 0 && weapons != null;
            if (!feeds && !heals && !loads)
            {
                message = item.Health > 0f ? "You are not hurt" : item.Water > item.Food ? "You are not thirsty" : "You are not hungry";
                return false;
            }
            Bag.RemoveAt(slot, 1);
            if (vitals != null) vitals.Consume(item.Food, item.Water);
            if (health != null && item.Health > 0f) health.Heal(item.Health);
            if (health != null && item.Health < 0f) health.TakeDamage(new DamageInfo(-item.Health, null, transform.position, Vector3.zero));
            if (loads) weapons.AddAmmo(item.AmmoId, item.AmmoCount);
            message = "Used " + item.Name.ToLowerInvariant();
            return true;
        }

        /// <summary>Puts a whole slot on the ground in front of the player.</summary>
        public bool Drop(int slot)
        {
            if (slot < 0 || slot >= Bag.Slots.Count) return false;
            ItemStack stack = Bag.RemoveAt(slot, int.MaxValue);
            if (stack.IsEmpty) return false;
            DroppedItem.Spawn(stack, DropPoint());
            return true;
        }

        Vector3 DropPoint()
        {
            Vector3 chest = transform.position + Vector3.up;
            float reach = Physics.SphereCast(chest, 0.15f, transform.forward, out RaycastHit wall, 0.9f, ~0, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, wall.distance - 0.15f) : 0.9f;
            Vector3 above = chest + transform.forward * reach;
            return Physics.Raycast(above, Vector3.down, out RaycastHit ground, 6f, ~0, QueryTriggerInteraction.Ignore)
                ? ground.point : transform.position;
        }
    }
}
