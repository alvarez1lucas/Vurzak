using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay
{
    public enum TargetingMode { Self, MeleeArc, Projectile }

    /// Una habilidad es un dato: agregar una nueva es crear un asset, no programar.
    [CreateAssetMenu(menuName = "Game/Ability")]
    public class AbilityDefinition : ScriptableObject
    {
        public string displayName = "New Ability";
        public float cooldown = 1f;
        public TargetingMode targeting = TargetingMode.MeleeArc;

        [Header("Melee Arc")]
        public float range = 1.8f;
        [Range(10f, 360f)] public float arcAngle = 120f;

        [Header("Projectile")]
        public Projectile projectilePrefab;
        public float projectileSpeed = 12f;
        public float projectileLifetime = 2f;

        [Header("Effects")]
        [Tooltip("Se aplican a cada enemigo alcanzado")]
        public List<AbilityEffect> hitEffects = new List<AbilityEffect>();
        [Tooltip("Se aplican al que lanza la habilidad (dash, buffs)")]
        public List<AbilityEffect> selfEffects = new List<AbilityEffect>();

        public void ApplyHitEffects(AbilityContext ctx, GameObject target)
        {
            foreach (var effect in hitEffects)
                if (effect != null) effect.Apply(ctx, target);
        }
    }
}