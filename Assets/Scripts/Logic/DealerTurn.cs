using System;
using Logic.Model;

namespace Logic
{
    internal static class DealerTurn
    {
        private static readonly CardAction[] ItemActions = { CardAction.Take, CardAction.Push };
        private static readonly CardAction[] LegalActions = { CardAction.Take, CardAction.Push, CardAction.Bottom };

        internal static (int slot, CardAction action) ChooseCard(BattleStateMachine battle)
        {
            var best = ChooseBestCard(battle);
            var skill = battle.DealerSkillPercent;
            if (skill >= 100 || battle.RollDealerDecision(100) < skill)
                return best;

            Span<(int slot, CardAction action)> alternatives = stackalloc (int, CardAction)[BattleRules.ActiveCardSlots * 3];
            var count = 0;
            for (var slot = 0; slot < BattleRules.ActiveCardSlots; slot++)
            foreach (var action in LegalActions)
            {
                if ((slot, action) == best)
                    continue;

                var preview = battle.PreviewCardAction(BattleSide.Dealer, slot, action);
                // слабый дилер может пропустить лучший ход без намеренного проигрыша
                if (preview.Block == CardActionBlock.None && preview.RoundWinner != BattleSide.Player)
                    alternatives[count++] = (slot, action);
            }

            return count > 0 ? alternatives[battle.RollDealerDecision(count)] : best;
        }

        private static (int slot, CardAction action) ChooseBestCard(BattleStateMachine battle)
        {
            var bestSlot = -1;
            var bestScore = -1;
            var pushSlot = -1;
            var itemSlot = -1;
            var bestItemAction = CardAction.Take;
            (int priority, int health, long resources) bestItemRating = default;

            for (var slot = 0; slot < BattleRules.ActiveCardSlots; slot++)
            {
                var card = battle.GetSlotCard(slot);
                if (!card.HasValue)
                    continue;

                if (card.Value.IsItem)
                {
                    foreach (var action in ItemActions)
                    {
                        var preview = battle.PreviewCardAction(BattleSide.Dealer, slot, action);
                        var priority = ItemPriority(battle, preview);
                        if (priority == 0)
                            continue;

                        var health = preview.Dealer.Health - battle.Dealer.Health + battle.Player.Health - preview.Player.Health;
                        var resources = (long)preview.Dealer.Score - battle.Dealer.Score +
                            battle.Player.Score - preview.Player.Score +
                            preview.Dealer.Mana - battle.Dealer.Mana + battle.Player.Mana - preview.Player.Mana;
                        var rating = (priority, health, resources);
                        if (rating.CompareTo(bestItemRating) <= 0)
                            continue;

                        bestItemRating = rating;
                        itemSlot = slot;
                        bestItemAction = action;
                    }
                    continue;
                }

                var dealerScore = ScoreWithCard(battle.Dealer, card.Value);
                if (dealerScore == BattleRules.TargetScore)
                    return (slot, CardAction.Take);

                if (pushSlot < 0 && battle.CanPush && ScoreWithCard(battle.Player, card.Value) > BattleRules.TargetScore)
                    pushSlot = slot;

                if (dealerScore < BattleRules.TargetScore && dealerScore > bestScore)
                {
                    bestSlot = slot;
                    bestScore = dealerScore;
                }
            }

            if (itemSlot >= 0 && bestItemRating.priority == 3)
                return (itemSlot, bestItemAction);
            if (pushSlot >= 0)
                return (pushSlot, CardAction.Push);
            if (itemSlot >= 0)
                return (itemSlot, bestItemAction);
            if (bestSlot >= 0)
                return (bestSlot, CardAction.Take);

            return (battle.OpenSlot, CardAction.Bottom);
        }

        private static int ScoreWithCard(FighterStatus fighter, CardData card)
        {
            // проверяем на копии чтобы оценка дилера учитывала тузы по тем же правилам
            fighter.AddCard(card);
            return fighter.Score;
        }

        private static int ItemPriority(BattleStateMachine battle, CardActionPreview preview)
        {
            if (preview.Block != CardActionBlock.None)
                return 0;

            if (preview.RoundWinner is { } winner)
                return winner == BattleSide.Dealer ? 3 : 0;

            var health = (long)preview.Dealer.Health - battle.Dealer.Health + battle.Player.Health - preview.Player.Health;
            var mana = (long)preview.Dealer.Mana - battle.Dealer.Mana + battle.Player.Mana - preview.Player.Mana;
            var score = (long)preview.Dealer.Score - battle.Dealer.Score + battle.Player.Score - preview.Player.Score;
            // для передачи важны изменения у обеих сторон
            var value = health * 5 + mana * 2 + score;
            return value <= 0 ? 0 : health > 0 ? 2 : 1;
        }
    }
}
