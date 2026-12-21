using System.Collections.Generic;
using Game.Core;
using Game.Interaction;
using Game.Survival;
using Game.Util;
using UnityEngine;

namespace Game.Inventory
{
    /// <summary>A stack the player put down. Lies there until it is taken again; saved with the game.</summary>
    public class DroppedItem : MonoBehaviour, IInteractable
    {
        static readonly List<DroppedItem> s_All = new List<DroppedItem>();

        /// <summary>Everything lying about now (saving).</summary>
        public static IReadOnlyList<DroppedItem> All => s_All;

        public ItemStack Stack { get; private set; }
        /// <summary>Where it was put down.</summary>
        public Vector3 Ground { get; private set; }
        public string Prompt => $"Take {SurvivalData.Items.NameOf(Stack.Id).ToLowerInvariant()} ({Stack.Count})";
        public float HoldSeconds => 0f;

        public static DroppedItem Spawn(ItemStack stack, Vector3 ground)
        {
            if (stack.IsEmpty) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Dropped " + stack.Id;
            go.transform.position = ground + Vector3.up * 0.1f;
            go.transform.localScale = new Vector3(0.3f, 0.2f, 0.22f);
            go.GetComponent<Collider>().isTrigger = true; // found by looking at it, never in the way
            PlaceholderMaterial.Apply(go.GetComponent<Renderer>(), new Color(0.45f, 0.36f, 0.24f));
            var item = go.AddComponent<DroppedItem>();
            item.Stack = stack;
            item.Ground = ground;
            return item;
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public bool CanInteract(GameObject interactor) => !Stack.IsEmpty && interactor != null && interactor.GetComponent<PlayerItems>() != null;

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            int taken = interactor.GetComponent<PlayerItems>().Bag.Add(Stack.Id, Stack.Count);
            Stack = new ItemStack(Stack.Id, Stack.Count - taken);
            if (!Stack.IsEmpty) { GameEvents.RaiseNotice("Your bag is full"); return; }
            gameObject.SetActive(false); // off the list at once, so a save this frame cannot hold it twice
            Destroy(gameObject);
        }
    }
}
