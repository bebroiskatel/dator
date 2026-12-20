using System;
using Data;
using Logic;
using Logic.Model;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Visuals.Cards;

namespace Visuals.UI
{
    public sealed class BattleHud : MonoBehaviour
    {
        [SerializeField] private BattleFighterHud player = new();
        [SerializeField] private BattleFighterHud dealer = new();
        [SerializeField] private TMP_Text status;
        [SerializeField] private TMP_Text cardsLeft;
        [SerializeField] private TMP_Text draftDeckCaption;
        [SerializeField] private CoinClockViewController coinClock;
        [SerializeField] private Button menuButton;
        [SerializeField] private TMP_Text menuCaption;
        [SerializeField] private Image statusPlate;
        [SerializeField] private Color playerStatusColor = new Color32(255, 221, 165, 255);
        [SerializeField] private Color dealerStatusColor = new Color32(127, 229, 210, 255);
        [SerializeField] private string dealLabel = "Deal";
        [SerializeField] private string playLabel = "Play";
        [SerializeField] private string nextBattleLabel = "New Battle";
        [SerializeField] private string retryLabel = "Retry";
        [SerializeField] private string dealingStatus = "Dealing cards...";
        [SerializeField] private string arrangeStatus = "Arrange your cards";
        [SerializeField] private string coinStatus = "Toss the coin";
        [SerializeField] private string playerStartsStatus = "You go first";
        [SerializeField] private string dealerStartsStatus = "Dealer goes first";
        [SerializeField] private string playerTurnStatus = "Player's turn";
        [SerializeField] private string dealerTurnStatus = "Dealer's turn";
        [SerializeField] private string battleWonStatus = "Player won the battle";
        [SerializeField] private string battleLostStatus = "Dealer won the battle";
        [SerializeField] private string runOverFormat = "Run over\nLaps cleared: {laps}";

        [SerializeField] private TMP_Text tooltipText;
        [SerializeField] private Sprite panelArtwork;
        [SerializeField] private BattleTooltip.Appearance tooltipAppearance = new();
        [SerializeField] private string draftCounterHint = "Draft size";

        [SerializeField] private BattleResultBanner resultBanner = new();
        [SerializeField] private RunProgressView runProgress = new();

        [SerializeField] private BattleDropPreview.Appearance dropAppearance = new();

        [SerializeField] private ShoeBonusAnimation bonusAnimation = new();

        private BattleTooltipHover _tooltipHover;
        private BattleDropPreview _dropPreview;
        private Canvas _overlayCanvas;
        [NonSerialized] private bool _isInitialized;
        internal CoinClockViewController Clock => coinClock;

        internal void Initialize(CardPoolManager cards, BattleStateMachine battle, Func<CardData, TableItem> resolveItem)
        {
            runProgress.Initialize();
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            var shoeHighlight = cards.Shoe.GetComponentInChildren<Image>();
            _overlayCanvas = CreateOverlay(canvas, cards.SortingLayerId);
            var tooltip = new BattleTooltip(_overlayCanvas, tooltipText, panelArtwork, tooltipAppearance);
            _tooltipHover = new BattleTooltipHover(canvas, tooltip, cards, battle, shoeHighlight.rectTransform, resolveItem);
            _dropPreview = new BattleDropPreview(canvas, tooltip, cards.PlayerZone.GetComponent<Image>(),
                cards.DealerZone.GetComponent<Image>(), shoeHighlight, dropAppearance, ShowHealthPreview);
            player.Initialize(_tooltipHover, bonusAnimation);
            dealer.Initialize(_tooltipHover, bonusAnimation);
            _tooltipHover.AddHudTarget(cardsLeft.rectTransform, draftCounterHint);
            resultBanner.Initialize(_overlayCanvas, panelArtwork, menuCaption.font);
            _overlayCanvas.gameObject.SetActive(isActiveAndEnabled);
            _isInitialized = true;
            if (isActiveAndEnabled)
                InputSystem.onAfterUpdate += RefreshTooltip;
        }

        private static Canvas CreateOverlay(Canvas battleCanvas, int cardSortingLayer)
        {
            var overlay = new GameObject("BattleOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler))
            {
                layer = battleCanvas.gameObject.layer
            };
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = battleCanvas.renderMode;
            canvas.worldCamera = battleCanvas.worldCamera;
            canvas.planeDistance = battleCanvas.planeDistance;
            canvas.sortingLayerID = cardSortingLayer;
            canvas.sortingOrder = short.MaxValue;
            canvas.targetDisplay = battleCanvas.targetDisplay;

            var battleScaler = battleCanvas.GetComponent<CanvasScaler>();
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = battleScaler.uiScaleMode;
            scaler.referenceResolution = battleScaler.referenceResolution;
            scaler.screenMatchMode = battleScaler.screenMatchMode;
            scaler.matchWidthOrHeight = battleScaler.matchWidthOrHeight;
            scaler.referencePixelsPerUnit = battleScaler.referencePixelsPerUnit;
            return canvas;
        }

        private void OnEnable()
        {
            if (!_isInitialized)
                return;

            if (_overlayCanvas)
                _overlayCanvas.gameObject.SetActive(true);
            player.ResumeFeedback();
            dealer.ResumeFeedback();
            InputSystem.onAfterUpdate += RefreshTooltip;
        }

        private void OnDisable()
        {
            InputSystem.onAfterUpdate -= RefreshTooltip;
            _tooltipHover?.Hide();
            _dropPreview?.End();
            if (_isInitialized)
            {
                player.PauseFeedback();
                dealer.PauseFeedback();
            }
            if (_overlayCanvas)
                _overlayCanvas.gameObject.SetActive(false);
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
                return;

            _tooltipHover?.Hide();
            _dropPreview?.ClearHover();
        }

        private void RefreshTooltip()
        {
            if (BattleTime.IsPaused || resultBanner.IsVisible)
                return;

            if (_dropPreview.IsActive)
                _dropPreview.RefreshTooltip();
            else
                _tooltipHover.Refresh();
        }

        internal void HideTooltip() => _tooltipHover.Hide();

        internal void HidePauseTooltips()
        {
            _tooltipHover.Hide();
            _dropPreview.ClearHover();
        }

        internal void BeginDropPreview(BattleStateMachine battle, int slotIndex) => _dropPreview.Begin(battle, slotIndex);

        internal CardAction? GetDropAction(Vector2 screenPosition, Camera eventCamera) =>
            _dropPreview.PickZone(screenPosition, eventCamera);

        internal void HoverDropZone(Vector2 screenPosition, Camera eventCamera) =>
            _dropPreview.Hover(screenPosition, eventCamera);

        internal void ClearDropZoneHover() => _dropPreview.ClearHover();

        internal void EndDropPreview() => _dropPreview.End();

        private void ShowHealthPreview(CardActionPreview? preview)
        {
            player.PreviewHealth(preview?.PlayerHealthAfterAction);
            dealer.PreviewHealth(preview?.DealerHealthAfterAction);
        }

        internal void RenderRunProgress(long clearedCycles) => runProgress.Render(clearedCycles);

        internal void Render(BattleStateMachine battle, bool buttonReady, bool cardsInFlight = false)
        {
            player?.Render(battle.Player, battle.GetRoundDamage(BattleSide.Player));
            dealer?.Render(battle.Dealer, battle.GetRoundDamage(BattleSide.Dealer));
            coinClock.RenderClock(battle.DamageProgress);
            ShowStatus(cardsInFlight ? dealingStatus : DescribePhase(battle),
                battle.Phase == BattlePhase.Action && battle.ActiveSide == BattleSide.Dealer
                    ? dealerStatusColor
                    : playerStatusColor);
            var isBuildingDeck = battle.Phase == BattlePhase.DeckBuild;
            cardsLeft.gameObject.SetActive(isBuildingDeck);
            draftDeckCaption.gameObject.SetActive(isBuildingDeck);
            if (isBuildingDeck)
                BattleUi.SetText(cardsLeft, BattleUi.FormatNumber(battle.DeckSize));
            RenderTurnControls(battle, buttonReady);
            if (battle.Phase == BattlePhase.RoundResult)
                _tooltipHover.Hide();
            resultBanner.Render(battle);
        }

        internal void RenderTurnControls(BattleStateMachine battle, bool buttonReady)
        {
            var label = battle.Phase switch
            {
                BattlePhase.DeckBuild => battle.DraftCount == 0 ? dealLabel : playLabel,
                BattlePhase.BossProgression => nextBattleLabel,
                BattlePhase.RunOver => retryLabel,
                _ => null
            };
            menuButton.gameObject.SetActive(label != null);
            menuButton.interactable = buttonReady;
            if (label != null)
                BattleUi.SetText(menuCaption, label);
        }

        internal void ShowOpeningResult(bool playerFirst) => ShowStatus(
            playerFirst ? playerStartsStatus : dealerStartsStatus, playerStatusColor);

        private void ShowStatus(string message, Color32 accent)
        {
            statusPlate.enabled = message.Length > 0;
            status.color = accent;
            BattleUi.SetText(status, message);
        }

        private string DescribePhase(BattleStateMachine battle) => battle.Phase switch
        {
            BattlePhase.DeckBuild => battle.DraftCount > 0 ? arrangeStatus : string.Empty,
            BattlePhase.BossProgression => battle.RoundWinner.Value == BattleSide.Player ? battleWonStatus : battleLostStatus,
            BattlePhase.RunOver => runOverFormat.Replace("{laps}", battle.ClearedCycles.ToString()),
            BattlePhase.AwaitingCoinToss => coinStatus,
            BattlePhase.RoundResult or BattlePhase.CoinToss or BattlePhase.ReturningItems => string.Empty,
            _ => battle.ActiveSide == BattleSide.Player ? playerTurnStatus : dealerTurnStatus
        };

        private void OnDestroy()
        {
            _tooltipHover?.Dispose();
            _dropPreview?.Dispose();
            player.DisposeFeedback();
            dealer.DisposeFeedback();
            if (_overlayCanvas)
                Destroy(_overlayCanvas.gameObject);
        }
    }
}
