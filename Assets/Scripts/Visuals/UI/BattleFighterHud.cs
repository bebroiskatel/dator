using System;
using DG.Tweening;
using Logic;
using Logic.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class ShoeBonusAnimation
    {
        [SerializeField, Min(0f)] private float floatHeight = 10f;
        internal float FloatHeight => floatHeight;
        [SerializeField, Min(0f)] private float rockAngle = 8f;
        internal float RockAngle => rockAngle;
        [SerializeField, Min(0.01f)] private float halfCycleDuration = 0.9f;
        internal float HalfCycleDuration => halfCycleDuration;

        [SerializeField, Min(0f)] private float bounceHeight = 15f;
        internal float BounceHeight => bounceHeight;
        [SerializeField, Min(0f)] private float scaleBoost = 0.18f;
        internal float ScaleBoost => scaleBoost;
        [SerializeField, Min(0.01f)] private float bounceDuration = 0.28f;
        internal float BounceDuration => bounceDuration;
    }

    [Serializable]
    internal sealed class BattleFighterHud
    {
        [SerializeField] private Slider healthBar;
        [SerializeField] private TMP_Text healthValue;
        [SerializeField] private bool showHealthValue = true;
        [SerializeField] private string healthFormat = "{value}/{max}";
        [SerializeField] private string healthHintFormat = "{value}/{max} HP";
        [SerializeField] private string roundDamageHintFormat = "Round win: {damage} damage";
        [SerializeField] private Image healthPreview;

        [SerializeField] private Slider manaBar;
        [SerializeField] private TMP_Text manaValue;
        [SerializeField] private bool showManaValue;
        [SerializeField] private string manaFormat = "{value}/{max}";
        [SerializeField] private string manaHintFormat = "{value}/{max} MP";
        [SerializeField] private TMP_Text score;
        [SerializeField] private bool showScore = true;
        [SerializeField] private string scoreFormat = "{value}";
        [SerializeField] private string scoreHint = "Reach {target} to win. Going over costs HP.";
        [SerializeField] private TMP_Text shoeBonusLabel;

        private ResourceBarDividers _healthDividers;
        private RectTransform _shoeBonusBubble;
        private Tween _shoeBonusMotion;
        private Tween _shoeBonusBump;
        private ShoeBonusAnimation _shoeBonusStyle;
        private Vector2 _shoeBonusHome;
        private float _shoeBonusBob;
        private float _shoeBonusBounce;
        private Tween _healthPreviewPulse;
        private int _displayedHealth;
        private int _displayedMaximumHealth;
        private int _displayedRoundDamage;
        private int _displayedMana;
        private int _displayedShoeBonus;
        private string _healthTooltip;
        private string[] _manaTooltips;

        public void Render(FighterStatus fighter, int roundDamage)
        {
            RenderHealth(fighter.Health, fighter.MaximumHealth, roundDamage);
            _displayedMana = fighter.Mana;
            manaBar.SetValueWithoutNotify(Mathf.Lerp(manaBar.minValue, manaBar.maxValue, (float)_displayedMana / BattleRules.MaximumMana));
            if (showManaValue)
                BattleUi.SetText(manaValue, BattleUi.FormatResource(manaFormat, _displayedMana, BattleRules.MaximumMana));
            if (showScore)
                BattleUi.SetText(score, BattleUi.FormatResource(scoreFormat, fighter.Score, BattleRules.TargetScore));
            RenderShoeBonus(fighter.ShoeBonus);
        }

        private void RenderShoeBonus(int points)
        {
            if (_displayedShoeBonus == points)
                return;

            var wasVisible = _displayedShoeBonus > 0;
            _displayedShoeBonus = points;
            _shoeBonusBubble.gameObject.SetActive(points > 0);
            if (points <= 0)
            {
                _shoeBonusMotion.Rewind();
                _shoeBonusBump.Rewind();
                return;
            }

            shoeBonusLabel.text = "+" + BattleUi.FormatNumber(points);
            if (!wasVisible)
                _shoeBonusMotion.Restart();
            _shoeBonusBump.Restart();
        }

        private void RenderHealth(int health, int maximum, int roundDamage)
        {
            if (_displayedMaximumHealth != maximum)
            {
                healthBar.maxValue = maximum;
                _healthDividers.SetSegmentCount(maximum);
            }
            else if (_displayedHealth == health && _displayedRoundDamage == roundDamage)
                return;

            _displayedHealth = health;
            _displayedMaximumHealth = maximum;
            _displayedRoundDamage = roundDamage;
            healthBar.SetValueWithoutNotify(health);
            _healthTooltip = BattleUi.FormatResource(healthHintFormat, health, maximum) + "\n" +
                roundDamageHintFormat.Replace("{damage}", BattleUi.FormatNumber(roundDamage));
            if (showHealthValue)
                BattleUi.SetText(healthValue, BattleUi.FormatResource(healthFormat, health, maximum));
        }

        public void Initialize(BattleTooltipHover hover, ShoeBonusAnimation bonusAnimation)
        {
            var healthTrack = (RectTransform)healthBar.fillRect.parent;
            var manaTrack = (RectTransform)manaBar.fillRect.parent;
            _healthDividers = healthTrack.GetComponentInChildren<ResourceBarDividers>();
            _healthDividers.Bind(healthBar);
            var manaDividers = manaTrack.GetComponentInChildren<ResourceBarDividers>();
            manaDividers.Bind(manaBar);
            manaDividers.SetSegmentCount(BattleRules.MaximumMana);
            healthValue.gameObject.SetActive(showHealthValue);
            if (manaValue)
                manaValue.gameObject.SetActive(showManaValue);
            score.gameObject.SetActive(showScore);
            _shoeBonusBubble = (RectTransform)shoeBonusLabel.rectTransform.parent;
            _shoeBonusBubble.gameObject.SetActive(false);
            _shoeBonusHome = _shoeBonusBubble.anchoredPosition;
            _shoeBonusStyle = bonusAnimation;
            _shoeBonusMotion = DOVirtual.Float(0f, 1f, _shoeBonusStyle.HalfCycleDuration, AnimateShoeBonusIdle)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).Pause();
            _shoeBonusBump = DOVirtual.Float(0f, 1f, _shoeBonusStyle.BounceDuration, AnimateShoeBonusBump)
                .SetEase(Ease.Linear).SetUpdate(true).SetAutoKill(false).Pause();

            healthPreview.gameObject.SetActive(false);
            _healthPreviewPulse = DOVirtual.Float(0.92f, 0.24f, 0.35f, healthPreview.canvasRenderer.SetAlpha)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).Pause();
            _manaTooltips = CreateResourceTooltips(BattleRules.MaximumMana, manaHintFormat);
            hover.AddHudTarget(healthTrack, () => _healthTooltip);
            hover.AddHudTarget(manaTrack, () => _manaTooltips[_displayedMana]);
            hover.AddHudTarget(score.rectTransform, scoreHint.Replace("{target}", BattleUi.FormatNumber(BattleRules.TargetScore)));
        }

        internal void PreviewHealth(int? projectedHealth)
        {
            if (!projectedHealth.HasValue || projectedHealth.Value == _displayedHealth || _displayedMaximumHealth <= 0)
            {
                _healthPreviewPulse.Pause();
                healthPreview.gameObject.SetActive(false);
                return;
            }

            var projected = Mathf.Clamp(projectedHealth.Value, 0, _displayedMaximumHealth);
            var start = (float)Mathf.Min(_displayedHealth, projected) / _displayedMaximumHealth;
            var end = (float)Mathf.Max(_displayedHealth, projected) / _displayedMaximumHealth;
            var direction = healthBar.direction;
            if (direction is Slider.Direction.RightToLeft or Slider.Direction.TopToBottom)
                (start, end) = (1f - end, 1f - start);

            var range = healthPreview.rectTransform;
            var vertical = direction is Slider.Direction.BottomToTop or Slider.Direction.TopToBottom;
            range.anchorMin = vertical ? new Vector2(0f, start) : new Vector2(start, 0f);
            range.anchorMax = vertical ? new Vector2(1f, end) : new Vector2(end, 1f);
            healthPreview.color = projected > _displayedHealth
                ? new Color32(125, 255, 200, 255)
                : new Color32(255, 192, 106, 255);
            healthPreview.gameObject.SetActive(true);
            healthPreview.canvasRenderer.SetAlpha(0.92f);
            _healthPreviewPulse.Restart();
        }

        private void AnimateShoeBonusIdle(float progress)
        {
            _shoeBonusBob = _shoeBonusStyle.FloatHeight * progress;
            var angle = _shoeBonusStyle.RockAngle;
            _shoeBonusBubble.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-angle, angle, progress));
            PositionShoeBonus();
        }

        private void AnimateShoeBonusBump(float progress)
        {
            _shoeBonusBounce = 4f * progress * (1f - progress);
            _shoeBonusBubble.localScale = Vector3.one * (1f + _shoeBonusStyle.ScaleBoost * _shoeBonusBounce);
            PositionShoeBonus();
        }

        private void PositionShoeBonus() =>
            _shoeBonusBubble.anchoredPosition =
                _shoeBonusHome + Vector2.up * (_shoeBonusBob + _shoeBonusStyle.BounceHeight * _shoeBonusBounce);

        internal void PauseFeedback()
        {
            _shoeBonusMotion.Pause();
            _shoeBonusBump.Rewind();
        }

        internal void ResumeFeedback()
        {
            if (_displayedShoeBonus > 0)
                _shoeBonusMotion.Play();
        }

        internal void DisposeFeedback()
        {
            _shoeBonusMotion?.Kill();
            _shoeBonusBump?.Kill();
            _healthPreviewPulse?.Kill();
        }

        private static string[] CreateResourceTooltips(int maximum, string format)
        {
            var tooltips = new string[maximum + 1];
            for (var value = 0; value <= maximum; value++)
                tooltips[value] = BattleUi.FormatResource(format, value, maximum);
            return tooltips;
        }
    }
}
