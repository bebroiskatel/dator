using System.Collections.Generic;
using UnityEngine;
using Logic.Model;

namespace Visuals.Cards
{
    internal static class CardRowDrop
    {
        // до отпускания двигаем только картинку чтобы порядок колоды не менялся заранее
        internal static void Preview(IList<CardInteraction> cards, int count, int source, int target,
            CardReorderMode mode, ref int previous)
        {
            if (!CardRowOrder.CanMove(source, target, count, mode))
                target = -1;
            if (previous == target)
                return;

            for (int index = 0; index < count; index++)
            {
                if (index == source || !cards[index].isActiveAndEnabled || cards[index].Motion.IsFlying)
                    continue;

                int before = previous < 0 ? index :
                    CardRowOrder.GetDestinationSlot(index, source, previous, mode);
                int after = target < 0 ? index :
                    CardRowOrder.GetDestinationSlot(index, source, target, mode);
                if (before != after)
                    cards[index].Motion.PreviewSlot(cards[after].Rect.position, after != index);
            }
            previous = target;
        }

        internal static int FindVisibleCard(IList<CardInteraction> cards, int count,
            Vector2 point, Camera eventCamera)
        {
            Ray ray = eventCamera.ScreenPointToRay(point);
            float clipDistance = (eventCamera.farClipPlane - eventCamera.nearClipPlane) /
                                 Vector3.Dot(eventCamera.transform.forward, ray.direction);
            for (int index = count - 1; index >= 0; index--)
            {
                CardInteraction card = cards[index];
                if (card.isActiveAndEnabled && card.TryHitSlot(ray, clipDistance, out _))
                    return index;
            }
            return -1;
        }

        internal static int FindSlot(RectTransform zone, Vector2? screenPosition, Camera eventCamera, int count,
            float spacing, IList<CardInteraction> cards)
        {
            if (count < 2 || spacing <= 0f || screenPosition is not Vector2 point ||
                !RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, point, eventCamera,
                    out Vector2 localPosition))
                return -1;

            // видимый край соседней карты должен выбирать одно место на любой высоте
            localPosition.y = zone.rect.center.y;
            Vector2 projected = RectTransformUtility.WorldToScreenPoint(eventCamera, zone.TransformPoint(localPosition));
            int visibleCard = FindVisibleCard(cards, count, projected, eventCamera);
            if (visibleCard >= 0)
                return visibleCard;

            float index = (localPosition.x - zone.rect.center.x) / spacing + (count - 1) * 0.5f;
            return Mathf.Clamp(Mathf.RoundToInt(index), 0, count - 1);
        }
    }
}
