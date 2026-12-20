using TMPro;
using UnityEngine;

namespace Visuals.UI
{
    [RequireComponent(typeof(BattleCoinGraphic))]
    public sealed class BattleCoinButton : UnityEngine.UI.Button
    {
        [SerializeField] private BattleCoinGraphic coinGraphic;
        [SerializeField] private TMP_Text caption;

        internal void SetTossInput(bool enabled)
        {
            interactable = enabled;
            coinGraphic.raycastTarget = enabled;
        }

        internal void SetFace(float angle, float size, float lift)
        {
            coinGraphic.SetPose(angle, size, lift);
            var captionRect = caption.rectTransform;
            captionRect.anchoredPosition = coinGraphic.CaptionOffset;
            captionRect.localScale = (Vector3)coinGraphic.CaptionScale + Vector3.forward;
            var face = coinGraphic.ShowsPlayer ? "P" : "D";
            if (caption.text != face)
                caption.text = face;
        }
    }
}
