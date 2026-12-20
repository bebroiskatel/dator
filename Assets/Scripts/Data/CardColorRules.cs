using System;
using Logic.Model;
using UnityEngine;

namespace Data
{
    public sealed class CardColorRules : ScriptableObject
    {
        [Serializable]
        private struct ColorRule
        {
            [SerializeField] private CardColor color;
            [SerializeField, Min(CardData.MinimumRank)] private int minimumRank;
            [SerializeField, Min(CardData.MinimumRank)] private int maximumRank;
            [SerializeField] private Color tint;

            public CardColor Color => color;
            public CardColorRange Range => new CardColorRange(color, minimumRank, maximumRank);
            public Color Tint => tint;
        }

        [SerializeField]
        private ColorRule[] rules;

        public CardColorRanges CreateRanges()
        {
            var ranges = new CardColorRange[rules.Length];
            for (var index = 0; index < rules.Length; index++)
                ranges[index] = rules[index].Range;
            return new CardColorRanges(ranges);
        }

        internal Color GetTint(CardColor color)
        {
            foreach (var rule in rules)
            {
                if (rule.Color == color)
                    return rule.Tint;
            }

            return Color.white;
        }

        internal bool TryGetRankRange(CardColor color, out CardColorRange range)
        {
            foreach (var rule in rules)
            {
                if (rule.Color != color)
                    continue;

                range = rule.Range;
                return true;
            }

            range = default;
            return false;
        }
    }
}
