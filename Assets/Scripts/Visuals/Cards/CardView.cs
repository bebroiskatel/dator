using Data;
using Logic.Model;
using UnityEngine;

namespace Visuals.Cards
{
    [DisallowMultipleComponent]
    public sealed class CardView : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer faceImage;
        [SerializeField] private Sprite backSprite;
        [SerializeField]
        private Sprite[] faceSpritesByValue;
        [SerializeField] private Color backTint = new Color32(62, 67, 79, 255);

        private Sprite defaultFaceSprite;
        private int defaultSortingOrder;
        private CardColorRules cardColors;
        private CardData? revealedCard;

        internal int SortingLayerId => faceImage.sortingLayerID;
        internal int SortingOrder => faceImage.sortingOrder;
        internal CardData? RevealedCard => revealedCard;
        internal CardColor? DraftColor { get; private set; }
        internal int TooltipRevision { get; private set; }

        internal void Initialize(CardColorRules cardColors)
        {
            this.cardColors = cardColors;
            defaultFaceSprite = faceImage.sprite;
            defaultSortingOrder = faceImage.sortingOrder;
        }

        internal void SetSortingOrder(int order) => faceImage.sortingOrder = order;
        internal void RestoreSortingOrder() => SetSortingOrder(defaultSortingOrder);

        internal float GetWidthIn(RectTransform zone)
        {
            Vector3 spriteWidth = transform.TransformVector(Vector3.right * faceImage.localBounds.size.x);
            return Mathf.Abs(zone.InverseTransformVector(spriteWidth).x);
        }

        internal void GetSpriteWorldCorners(Vector3[] corners)
        {
            Bounds bounds = faceImage.localBounds;
            Vector3 min = bounds.min;
            Vector3 max = bounds.max;
            float depth = bounds.center.z;
            Transform face = faceImage.transform;
            corners[0] = face.TransformPoint(min.x, min.y, depth);
            corners[1] = face.TransformPoint(min.x, max.y, depth);
            corners[2] = face.TransformPoint(max.x, max.y, depth);
            corners[3] = face.TransformPoint(max.x, min.y, depth);
        }

        internal bool TryHitSprite(Ray ray, float clipDistance, out float distance)
        {
            distance = 0f;
            if (!faceImage.enabled || !faceImage.gameObject.activeInHierarchy || faceImage.sprite == null)
                return false;

            Matrix4x4 toSprite = faceImage.transform.worldToLocalMatrix;
            Vector3 localOrigin = toSprite.MultiplyPoint3x4(ray.origin);
            Vector3 localDirection = toSprite.MultiplyVector(ray.direction);
            if (Mathf.Approximately(localDirection.z, 0f))
                return false;

            Bounds bounds = faceImage.localBounds;
            distance = (bounds.center.z - localOrigin.z) / localDirection.z;
            if (distance < 0f || distance > clipDistance)
                return false;

            Vector3 localHit = localOrigin + localDirection * distance;
            localHit.z = bounds.center.z;
            return bounds.Contains(localHit);
        }

        internal void ShowBack()
        {
            ForgetCard();
            faceImage.sprite = backSprite;
            faceImage.color = backTint;
        }

        internal void ShowDraftColor(CardColor color)
        {
            ShowBack();
            DraftColor = color;
            faceImage.color = cardColors.GetTint(color);
        }

        internal void Reveal(CardData cardData, Sprite itemSprite = null)
        {
            revealedCard = cardData;
            DraftColor = null;
            TooltipRevision++;
            Sprite itemFace = itemSprite != null ? itemSprite : backSprite;
            faceImage.sprite = cardData.IsItem ? itemFace : GetFaceSprite(cardData.Rank);
            faceImage.color = cardData.IsItem && itemSprite ? Color.white : cardColors.GetTint(cardData.Color);
        }

        internal bool ShowsCard(CardData card) => revealedCard.HasValue &&
            revealedCard.Value.Rank == card.Rank && revealedCard.Value.Color == card.Color &&
            revealedCard.Value.ItemIndex == card.ItemIndex;

        internal void ForgetCard()
        {
            revealedCard = null;
            DraftColor = null;
            TooltipRevision++;
        }

        internal bool TryGetDraftRankRange(CardColor color, out CardColorRange range) =>
            cardColors.TryGetRankRange(color, out range);

        private Sprite GetFaceSprite(int rank)
        {
            // туз лежит первым на префабе хотя для правил это номинал 14
            int spriteIndex = rank == CardData.AceRank ? 0 : rank - 1;
            if (faceSpritesByValue == null || spriteIndex < 0 || spriteIndex >= faceSpritesByValue.Length)
                return defaultFaceSprite;

            Sprite faceSprite = faceSpritesByValue[spriteIndex];
            return faceSprite != null ? faceSprite : defaultFaceSprite;
        }
    }
}
