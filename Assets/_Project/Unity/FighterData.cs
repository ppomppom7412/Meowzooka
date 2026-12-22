using System.Collections.Generic;
using UnityEngine;

namespace Meowzooka
{
    [CreateAssetMenu(menuName = "Meowzooka/Fighter")]
    public sealed class FighterData : ScriptableObject
    {
        public int health = 50, attack = 10, defense, bazooka = 1;
        [Range(0, 100)] public int criticalChance;
        [Range(1, 20)] public int capacity = 3;
        public CardData[] deck = new CardData[20];

        public Fighter Build()
        {
            var definitions = new Dictionary<CardData, CardDefinition>();
            var cards = new List<CardDefinition>();
            foreach (var data in deck)
            {
                if (!data) throw new System.ArgumentException($"Missing card in {name}");
                if (!definitions.TryGetValue(data, out var card))
                    definitions.Add(data, card = data.Build());
                cards.Add(card);
            }
            return new Fighter(cards, health, attack, defense, criticalChance, capacity, bazooka);
        }
    }
}
