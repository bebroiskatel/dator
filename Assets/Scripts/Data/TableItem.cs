using Logic.Model;
using UnityEngine;

namespace Data
{
    public sealed class TableItem : ScriptableObject
    {
        [SerializeField] private string cardName;
        [SerializeField] private Sprite faceSprite;

        [SerializeField] private int scoreChange;
        [SerializeField] private bool limitScoreGainNearTarget;
        [SerializeField] private int healthChange;
        [SerializeField] private int manaChange;
        [SerializeField] private bool fillMana;

        [SerializeField, Min(0)] private int manaCost;
        [SerializeField] private bool recipientPaysManaCost;

        public string DisplayName => string.IsNullOrWhiteSpace(cardName) ? name : cardName;
        public Sprite CardSprite => faceSprite;
        public BattleItem CreateEffect() =>
            new(new ItemStatChanges(scoreChange, healthChange, manaChange), fillMana, manaCost,
                limitScoreGainNearTarget, recipientPaysManaCost);
    }
}
