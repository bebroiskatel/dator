using System.Collections.Generic;
using System.Globalization;
using Data;
using Logic.Model;
using TMPro;

namespace Visuals.UI
{
    internal static class BattleUi
    {
        private static readonly string[] NumberLabels = CreateNumberLabels();

        internal static string FormatResource(string format, int value, int maximum) =>
            format.Replace("{value}", FormatNumber(value)).Replace("{max}", FormatNumber(maximum));

        internal static void SetText(TMP_Text label, string value)
        {
            if (label.text != value)
                label.text = value;
        }

        internal static string FormatNumber(int value)
        {
            if (value >= 0 && value < NumberLabels.Length)
                return NumberLabels[value];

            return value.ToString(CultureInfo.InvariantCulture);
        }

        internal static string FormatRank(int rank) => rank switch
        {
            CardData.JackRank => "J",
            CardData.QueenRank => "Q",
            CardData.KingRank => "K",
            CardData.AceRank => "A",
            _ => FormatNumber(rank)
        };

        internal static string DescribeActionBlock(CardActionBlock block, long manaCost) => block switch
        {
            CardActionBlock.CombatNotStarted => "Start the battle first",
            CardActionBlock.WrongTurn => "Wait for your turn",
            CardActionBlock.CardUnavailable => "Card unavailable",
            CardActionBlock.NotEnoughMana => $"Requires {manaCost} MP",
            _ => "Action unavailable"
        };

        private static string DescribeItem(TableItem item)
        {
            var lines = new List<string> { $"<b>{item.DisplayName}</b>" };
            var effect = item.CreateEffect();
            var changes = effect.Recipient;
            if (effect.LimitScoreGainNearTarget && changes.Score > 1)
                lines.Add($"+1/{changes.Score}");
            else if (changes.Score != 0)
                lines.Add($"{changes.Score:+0;-0} points");
            if (changes.Health != 0)
                lines.Add($"{changes.Health:+0;-0} HP");
            if (effect.FillRecipientMana)
                lines.Add("Refill MP");
            else if (changes.Mana != 0)
                lines.Add($"{changes.Mana:+0;-0} MP");
            if (effect.ManaCost > 0)
                lines.Add(effect.RecipientPaysManaCost ? $"Target cost: {effect.ManaCost} MP" : $"Cost: {effect.ManaCost} MP");
            return string.Join("\n", lines);
        }

        internal static string DescribeCard(CardData card, TableItem item)
        {
            if (item != null)
                return DescribeItem(item);

            var points = card.IsAce ? "1 / 11" : FormatNumber(card.Value);
            return $"{points} points";
        }

        private static string[] CreateNumberLabels()
        {
            // переиспользуем строки чтобы хп и счета не выделяли память при каждом показе
            var labels = new string[BattleRules.TargetScore + 1];
            for (var value = 0; value < labels.Length; value++)
                labels[value] = value.ToString(CultureInfo.InvariantCulture);
            return labels;
        }
    }
}
