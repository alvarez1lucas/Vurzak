using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    [RequireComponent(typeof(StatBlock))]
    public class Inventory : MonoBehaviour
    {
        private readonly Dictionary<ItemSlot, ItemDefinition> equipped = new Dictionary<ItemSlot, ItemDefinition>();
        private StatBlock stats;

        public event Action<ItemSlot, ItemDefinition> ItemEquipped;

        private void Awake() => stats = GetComponent<StatBlock>();

        public ItemDefinition GetEquipped(ItemSlot slot)
        {
            equipped.TryGetValue(slot, out var item);
            return item;
        }

        public void Equip(ItemDefinition item)
        {
            if (item == null) return;

            // Si ya había algo en ese slot, primero se quitan sus modificadores.
            if (equipped.TryGetValue(item.slot, out var previous) && previous != null)
            {
                stats.RemoveModifiersFromSource(previous);
            }

            equipped[item.slot] = item;

            foreach (var bonus in item.statBonuses)
            {
                stats.AddModifier(new StatModifier(bonus.type, ModifierType.Flat, bonus.value, item));
            }

            ItemEquipped?.Invoke(item.slot, item);
        }

        public void Unequip(ItemSlot slot)
        {
            if (!equipped.TryGetValue(slot, out var item) || item == null) return;
            stats.RemoveModifiersFromSource(item);
            equipped[slot] = null;
            ItemEquipped?.Invoke(slot, null);
        }
    }
}