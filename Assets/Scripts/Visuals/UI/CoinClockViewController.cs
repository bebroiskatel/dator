using System;
using Logic.Model;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Visuals.UI
{
    [DisallowMultipleComponent]
    public sealed class CoinClockViewController : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        [SerializeField] private RectTransform clockFace;
        [SerializeField] private AnimationCurve slideCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Min(0f)] private float[] playerChances = ClockProgressionModel.CreateDefaultPlayerChances();
        [SerializeField, Min(1)] private int playerStartingDamage = BattleRules.PlayerStartingRoundDamage;
        [SerializeField, Min(1)] private int dealerStartingDamage = BattleRules.DealerStartingRoundDamage;
        [SerializeField] private ClockDial dial = new();
        [SerializeField] private ClockWheelSpin wheel = new();
        [SerializeField] private CoinTossSequence coin = new();

        private readonly System.Random _standaloneRandom = new();
        private ClockProgressionModel _progression;
        private Action _advanceBattleSector;

        internal CoinTossSequence Coin => coin;
        internal ClockProgressionModel Progression =>
            _progression ??= new ClockProgressionModel(playerChances, playerStartingDamage, dealerStartingDamage);

        private void Awake()
        {
            var frame = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            clockFace.GetComponent<Graphic>().raycastTarget = true;
            wheel.Initialize(this, frame, (RectTransform)canvas.transform, clockFace, CanSpin);
            coin.Initialize(this, frame, (RectTransform)canvas.transform, clockFace, slideCurve, wheel.Interrupt, RollStandaloneToss);
            if (_advanceBattleSector == null)
                RenderClock(0f);
        }

        private void OnEnable()
        {
            wheel.Enable();
            dial.Restore();
            coin.Resume();
        }

        private void OnDisable()
        {
            wheel.Suspend();
            coin.Suspend();
            dial.Stop(this);
        }

        private void OnDestroy()
        {
            wheel.Dispose();
            coin.Dispose();
        }

        internal void BindBattle(Func<bool> canPresentCoin, Func<bool> canOfferToss, Func<bool?> rollToss, Action advanceSector)
        {
            coin.BindBattle(canPresentCoin, canOfferToss, rollToss);
            _advanceBattleSector = advanceSector;
        }

        internal void RenderClock(float damageProgress) => dial.Render(this, Progression, damageProgress, slideCurve);

        public void AdvanceClockSector()
        {
            if (!Application.isPlaying || !CanSpin())
                return;
            if (_advanceBattleSector != null)
                _advanceBattleSector();
            else
            {
                Progression.AdvanceClockSector();
                RenderClock(0f);
            }
        }

        public void StartCoinTossSequence() => coin.Start();
        private bool RollStandaloneToss() => Progression.RollPlayerFirst(_standaloneRandom);
        private bool CanSpin() => coin.State == CoinTossSequence.PresentationState.ClockMode;

        public void OnBeginDrag(PointerEventData eventData) => wheel.OnBeginDrag(eventData);
        public void OnDrag(PointerEventData eventData) => wheel.OnDrag(eventData);
        public void OnEndDrag(PointerEventData eventData) => wheel.OnEndDrag(eventData);
        public void OnPointerClick(PointerEventData eventData) => wheel.OnPointerClick(eventData);
    }
}
