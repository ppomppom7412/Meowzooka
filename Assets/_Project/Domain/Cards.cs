using System;
using System.Collections.Generic;

namespace Meowzooka
{
    [Flags]
    public enum CardTag
    {
        None = 0, Projectile = 1, Attack = 2, Draw = 4, Buff = 8,
        Shield = 16, Special = 32, Blank = 64
    }

    // Values are stable sound IDs, independent of tag priority.
    public enum CardType { Normal = 1, Buff, Extra, Shield, Special, Blank }

    public sealed class CardDefinition
    {
        public readonly int Id, IconId, SoundId, ExtraDraws;
        public readonly CardTag Tags;
        public readonly CardType Type;
        public readonly IReadOnlyList<ICardEffect> Effects;
        public bool Projectile => (Tags & CardTag.Projectile) != 0;

        public CardDefinition(int id, CardTag flags, int draws = 0, int icon = 0,
            int sound = 0, params ICardEffect[] effects)
        {
            const CardTag manual = CardTag.Projectile | CardTag.Special | CardTag.Blank;
            if ((flags & ~manual) != 0 || draws < 0 || sound < 0 || sound > 999)
                throw new ArgumentException($"Invalid card {id}");

            Id = id;
            IconId = icon;
            ExtraDraws = draws;
            Effects = Array.AsReadOnly((ICardEffect[])effects.Clone());
            Tags = draws > 0 ? flags | CardTag.Draw : flags;
            foreach (var effect in Effects) Tags |= effect.Tag;

            if (Tags == CardTag.Blank) Type = CardType.Blank;
            else if ((Tags & CardTag.Blank) != 0) throw new ArgumentException("Blank must be alone");
            else if ((Tags & CardTag.Special) != 0) Type = CardType.Special;
            else if ((Tags & CardTag.Shield) != 0) Type = CardType.Shield;
            else if ((Tags & CardTag.Buff) != 0) Type = CardType.Buff;
            else if ((Tags & CardTag.Draw) != 0) Type = CardType.Extra;
            else if ((Tags & CardTag.Attack) != 0) Type = CardType.Normal;
            else throw new ArgumentException($"Missing color tag on card {id}");

            SoundId = sound == 0 ? (int)Type : sound;
        }

        public int SoundKey(int bazooka) => checked(bazooka * 1000 + SoundId);
    }

    public interface IRandomSource { int Next(int exclusiveMax); }

    public sealed class SeededRandom : IRandomSource
    {
        readonly Random random;
        public SeededRandom(int seed) { random = new Random(seed); }
        public int Next(int exclusiveMax) => random.Next(exclusiveMax);
    }

    public sealed class Deck
    {
        readonly List<CardDefinition> pile, discard;
        readonly IRandomSource random;
        public int Remaining => pile.Count;
        public int DiscardCount => discard.Count;

        public Deck(IEnumerable<CardDefinition> cards, IRandomSource random)
        {
            this.random = random;
            pile = new List<CardDefinition>(cards);
            discard = new List<CardDefinition>();
            Shuffle();
        }

        void Shuffle()
        {
            for (int i = pile.Count - 1; i > 0; --i)
            {
                int j = random.Next(i + 1);
                var temp = pile[i];
                pile[i] = pile[j];
                pile[j] = temp;
            }
        }

        public IReadOnlyList<CardDefinition> Load(int capacity)
        {
            if (capacity < 1 || capacity > 20) throw new ArgumentOutOfRangeException(nameof(capacity));
            var magazine = new List<CardDefinition>();
            int target = capacity;
            while (magazine.Count < target)
            {
                if (pile.Count == 0)
                {
                    if (discard.Count == 0) break;
                    pile.AddRange(discard);
                    discard.Clear();
                    Shuffle();
                }
                var card = pile[0];
                pile.RemoveAt(0);
                magazine.Add(card);
                target = Math.Min(capacity + 2, target + Math.Min(2, card.ExtraDraws));
            }
            return magazine.AsReadOnly();
        }

        public void Discard(IEnumerable<CardDefinition> cards) => discard.AddRange(cards);
    }
}
