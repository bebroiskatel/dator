using System;
using Data;
using Logic;
using Logic.Model;
using UnityEngine;
using Visuals.Cards;
using Visuals.UI;

namespace Visuals
{
    [DisallowMultipleComponent]
    public sealed class BattleBootstrap : MonoBehaviour
    {
        [SerializeField] private BattleHud battleHud;
        [SerializeField] private CardPoolManager cardPool;
        [SerializeField] private RectTransform playerDropZone;
        [SerializeField] private RectTransform dealerDropZone;
        [SerializeField] private TableItem[] tableItems = Array.Empty<TableItem>();
        [SerializeField] private CardColorRules cardColors;
        [SerializeField] private BattleTableMotion tableMotion;
        [SerializeField] private BattleAudio sounds = new();
        [SerializeField] private BattleTurnSchedule turnSchedule = new();

        private BattleTableFlow _flow;

        private void Awake()
        {
            var effects = Array.ConvertAll(tableItems, item => item == null ? null : item.CreateEffect());
            var battle = new BattleStateMachine(Environment.TickCount, cardColors.CreateRanges(), effects, battleHud.Clock.Progression);
            _flow = new BattleTableFlow(this, battle, battleHud, cardPool, sounds, tableMotion, turnSchedule);
            cardPool.Initialize(playerDropZone, dealerDropZone, _flow.Drag, cardColors, sounds, tableMotion, GetCardItem, battleHud.HideTooltip);
            battleHud.Initialize(cardPool, battle, GetCardItem);
            _flow.Start();
        }

        public void Next() => _flow.Next();

        private TableItem GetCardItem(CardData card) =>
            card.ItemIndex is { } index and >= 0 && index < tableItems.Length ? tableItems[index] : null;

        private void OnEnable() => _flow?.Resume();
        private void OnDisable() => _flow?.Suspend();
        private void OnDestroy() => _flow?.Dispose();
    }
}
