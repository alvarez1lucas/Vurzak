using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Gameplay
{
    public enum ItemSlot { Weapon, Armor, Trinket }
    public enum ItemRarity { Common, Rare, Epic, Legendary }

    /// Un item es un dato: stats que modifica al equiparse. Nada de lógica propia.
    [CreateAssetMenu(menuName = "Game/Item")]
    public class ItemDefinition : ScriptableObject
    {
        public string displayName = "New Item";
        public ItemSlot slot = ItemSlot.Weapon;
        public ItemRarity rarity = ItemRarity.Common;
        public Color rarityColorOverride = Color.white;
        public List<BaseStat> statBonuses = new List<BaseStat>();

        public Color GetRarityColor()
        {
            return rarity switch
            {
                ItemRarity.Rare => new Color(0.3f, 0.5f, 1f),
                ItemRarity.Epic => new Color(0.7f, 0.3f, 1f),
                ItemRarity.Legendary => new Color(1f, 0.6f, 0.1f),
                _ => Color.white,
            };
        }
    }
}