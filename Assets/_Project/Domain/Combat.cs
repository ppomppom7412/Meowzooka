using System;
using System.Collections.Generic;

namespace Meowzooka
{
    public sealed class Fighter
    {
        public readonly int Health, Attack, Defense, CritPercent, Capacity, Bazooka;
        public readonly IReadOnlyList<CardDefinition> Cards;

        public Fighter(IEnumerable<CardDefinition> cards, int health = 50, int attack = 10,
            int defense = 0, int crit = 0, int capacity = 3, int bazooka = 1)
        {
            var deck = new List<CardDefinition>(cards);
            if (deck.Count != 20 || deck.Contains(null) || health <= 0 || attack < 0 ||
                defense < 0 || crit < 0 || crit > 100 || capacity < 1 || capacity > 20 || bazooka < 0)
                throw new ArgumentException("Check fighter stats and 20-card deck");
            Cards = deck.AsReadOnly();
            Health = health;
            Attack = attack;
            Defense = defense;
            CritPercent = crit;
            Capacity = capacity;
            Bazooka = bazooka;
        }
    }

    public interface ICardEffect
    {
        CardTag Tag { get; }
        void Apply(Combatant source, Combatant target, int shotBonus, IRandomSource random);
    }

    public sealed class Damage : ICardEffect
    {
        public CardTag Tag => CardTag.Attack;
        readonly int percent;
        public Damage(int percent = 100) { this.percent = percent; }

        public void Apply(Combatant source, Combatant target, int shotBonus, IRandomSource random)
        {
            int crit = random.Next(100) < source.Stats.CritPercent ? 2 : 1;
            decimal raw = (decimal)source.Attack * percent * (100m + shotBonus) * crit / 10000m;
            target.Hit((int)Math.Min(int.MaxValue, Math.Max(0m, raw - target.Stats.Defense)));
        }
    }

    public sealed class AddShield : ICardEffect
    {
        public CardTag Tag => CardTag.Shield;
        readonly int amount;
        public AddShield(int amount) { this.amount = amount; }
        public void Apply(Combatant source, Combatant target, int shotBonus, IRandomSource random)
            => source.Shield += amount;
    }

    public sealed class Buff : ICardEffect
    {
        public CardTag Tag => CardTag.Buff;
        public readonly int NextPercent, Attack, Turns;
        public Buff(int nextPercent = 0, int attack = 0, int turns = 1)
        {
            if (turns < 1) throw new ArgumentOutOfRangeException(nameof(turns));
            NextPercent = nextPercent;
            Attack = attack;
            Turns = turns;
        }

        public void Apply(Combatant source, Combatant target, int shotBonus, IRandomSource random)
            => source.Grant(this);
    }

    public sealed class Combatant
    {
        public readonly Fighter Stats;
        public readonly Deck Deck;
        readonly List<(int expires, int amount)> buffs = new List<(int, int)>();
        public int Health { get; private set; }
        public int Shield { get; internal set; }
        public int Attack { get; private set; }
        public int NextPercent { get; private set; }
        public int Turn { get; private set; }

        public Combatant(Fighter stats, IRandomSource random)
        {
            Stats = stats;
            Health = stats.Health;
            Attack = stats.Attack;
            Deck = new Deck(stats.Cards, random);
        }

        public void BeginTurn()
        {
            Turn++;
            Shield = 0;
            for (int i = buffs.Count - 1; i >= 0; --i)
            {
                if (buffs[i].expires > Turn) continue;
                Attack -= buffs[i].amount;
                buffs.RemoveAt(i);
            }
        }

        internal void Grant(Buff buff)
        {
            NextPercent += buff.NextPercent;
            if (buff.Attack == 0) return;
            Attack += buff.Attack;
            buffs.Add((Turn + buff.Turns, buff.Attack));
        }

        internal void Hit(int damage)
        {
            int absorbed = Math.Min(Shield, damage);
            Shield -= absorbed;
            Health = Math.Max(0, Health - (damage - absorbed));
        }

        public void Fire(CardDefinition card, Combatant target, IRandomSource random)
        {
            int bonus = card.Projectile ? NextPercent : 0;
            if (card.Projectile) NextPercent = 0;
            // Buffs granted by this slot affect later slots only.
            foreach (var effect in card.Effects)
                if (effect.Tag != CardTag.Buff) effect.Apply(this, target, bonus, random);
            foreach (var effect in card.Effects)
                if (effect.Tag == CardTag.Buff) effect.Apply(this, target, bonus, random);
        }
    }
}
