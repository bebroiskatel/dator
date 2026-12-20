using System;
using Logic;
using Logic.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class BattleResultBanner
    {
        [SerializeField] private Sprite resultArtwork;
        [SerializeField] private TMP_FontAsset resultFont;
        [SerializeField] private Color resultBackdropColor = new Color32(17, 12, 27, 194);
        [SerializeField] private Color resultPanelColor = Color.white;
        [SerializeField] private Color resultTextColor = new Color32(255, 232, 198, 255);
        [SerializeField] private Color winAccent = new Color32(255, 209, 133, 255);
        [SerializeField] private Color lossAccent = new Color32(255, 132, 144, 255);
        [SerializeField] private Vector2 resultAnchorMin = new(0.29f, 0.34f);
        [SerializeField] private Vector2 resultAnchorMax = new(0.71f, 0.66f);
        [SerializeField] private Vector2 resultTextAnchorMin = new(0.08f, 0.15f);
        [SerializeField] private Vector2 resultTextAnchorMax = new(0.92f, 0.85f);
        [SerializeField, Min(0.01f)] private float resultBorderScale = 0.25f;
        [SerializeField, Min(1f)] private float resultFontSize = 40f;
        [SerializeField, Min(1f)] private float resultMinimumFontSize = 18f;
        [SerializeField, Min(1)] private int resultTitleSizePercent = 210;
        [SerializeField] private bool resultAutoSize = true;
        [SerializeField] private TextAlignmentOptions resultAlignment = TextAlignmentOptions.Center;
        [SerializeField] private string winTitle = "WIN";
        [SerializeField] private string bustTitle = "BUST";
        [SerializeField] private string lossTitle = "LOSS";
        [SerializeField] private string dealerDamageFormat = "Dealer -{damage} HP";
        [SerializeField] private string playerDamageFormat = "You -{damage} HP";
        [SerializeField] private string combinedDamageFormat = "You -{player} HP / Dealer -{dealer} HP";

        private Image _panel;
        private TMP_Text _label;

        internal bool IsVisible => _panel.gameObject.activeSelf;

        internal void Initialize(Canvas canvas, Sprite fallbackArtwork, TMP_FontAsset fallbackFont)
        {
            _panel = CreateGraphic<Image>("RoundResultOverlay", (RectTransform)canvas.transform, Vector2.zero, Vector2.one);
            _panel.color = resultBackdropColor;
            var plaque = CreateGraphic<Image>("ResultPlaque", _panel.rectTransform, resultAnchorMin, resultAnchorMax);
            plaque.sprite = resultArtwork ? resultArtwork : fallbackArtwork;
            plaque.type = Image.Type.Sliced;
            plaque.pixelsPerUnitMultiplier = resultBorderScale;
            plaque.color = resultPanelColor;

            _label = CreateGraphic<TextMeshProUGUI>("RoundResultText", plaque.rectTransform, resultTextAnchorMin, resultTextAnchorMax);
            _label.font = resultFont ? resultFont : fallbackFont;
            _label.fontSize = _label.fontSizeMax = resultFontSize;
            _label.enableAutoSizing = resultAutoSize;
            _label.fontSizeMin = Mathf.Min(resultMinimumFontSize, resultFontSize);
            _label.alignment = resultAlignment;
            _label.color = resultTextColor;
            _panel.gameObject.SetActive(false);
        }

        private static T CreateGraphic<T>(string name, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax) where T : Graphic
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(T)) { layer = parent.gameObject.layer };
            var graphic = node.GetComponent<T>();
            var rect = graphic.rectTransform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            graphic.raycastTarget = false;
            return graphic;
        }

        internal void Render(BattleStateMachine battle)
        {
            if (battle.Phase != BattlePhase.RoundResult)
            {
                _panel.gameObject.SetActive(false);
                return;
            }

            if (battle.Result != null)
            {
                var result = battle.Result.Value;
                var outcome = result.Winner == BattleSide.Player ? winTitle :
                    battle.Player.Score > BattleRules.TargetScore ? bustTitle : lossTitle;
                var damage = result.Winner == BattleSide.Player
                    ? dealerDamageFormat.Replace("{damage}", result.DealerHealthLost.ToString())
                    : playerDamageFormat.Replace("{damage}", result.PlayerHealthLost.ToString());
                if (result.PlayerHealthLost > 0 && result.DealerHealthLost > 0)
                    damage = combinedDamageFormat.Replace("{player}", result.PlayerHealthLost.ToString())
                        .Replace("{dealer}", result.DealerHealthLost.ToString());
                var accent = ColorUtility.ToHtmlStringRGBA(result.Winner == BattleSide.Player ? winAccent : lossAccent);
                _label.text = $"<color=#{accent}><size={resultTitleSizePercent}%>{outcome}</size></color>\n{damage}";
            }

            _panel.gameObject.SetActive(true);
        }
    }
}
