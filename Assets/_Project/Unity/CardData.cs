using System.Collections.Generic;
using UnityEngine;

namespace Meowzooka
{
    [CreateAssetMenu(menuName = "Meowzooka/Card")]
    public sealed class CardData : ScriptableObject
    {
        public int cardId, iconId;
        [Range(0, 999)] public int soundId;
        public bool projectile, special, blank;
        [Range(0, 2)] public int extraDraws;
        [Min(0)] public int damagePercent, shield, nextShotPercent, attackBonus;
        [Min(1)] public int turns = 1;

        public CardDefinition Build()
        {
            var tags = projectile ? CardTag.Projectile : CardTag.None;
            if (special) tags |= CardTag.Special;
            if (blank) tags |= CardTag.Blank;
            var effects = new List<ICardEffect>();
            if (damagePercent > 0) effects.Add(new Damage(damagePercent));
            if (shield > 0) effects.Add(new AddShield(shield));
            if (nextShotPercent > 0 || attackBonus > 0)
                effects.Add(new Buff(nextShotPercent, attackBonus, turns));
            return new CardDefinition(cardId, tags, extraDraws, iconId, soundId, effects.ToArray());
        }
    }
}
