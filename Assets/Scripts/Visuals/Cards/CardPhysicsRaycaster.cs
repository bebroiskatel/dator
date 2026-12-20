using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Visuals.Cards
{
    public sealed class CardPhysicsRaycaster : Physics2DRaycaster
    {
        private readonly List<RaycastHit2D> physicsHits = new(8);

        internal bool DraggingCombatCard { get; set; }
        internal CardInteraction[] CombatCards { get; set; }
        internal DraftHand Draft { get; set; }
        internal PlayedCardSleeve PlayerSleeve { get; set; }
        internal PlayedCardSleeve DealerSleeve { get; set; }

        public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
        {
            Vector2 screenPoint = eventData.position;
            if (!TerminalCrt.TryScreenToScenePoint(screenPoint, out Vector2 scenePoint))
                return;

            eventData.position = scenePoint;
            try
            {
                RaycastTable(eventData, results);
            }
            finally
            {
                eventData.position = screenPoint;
            }
        }

        private void RaycastTable(PointerEventData eventData, List<RaycastResult> results)
        {
            Ray ray = default;
            int display = 0;
            float clipDistance = 0f;
            if (!ComputeRayAndDistance(eventData, ref ray, ref display, ref clipDistance))
                return;

            int layerMask = finalEventMask;
            int hitCount = Physics2D.GetRayIntersection(ray, clipDistance, physicsHits, layerMask);
            if (maxRayIntersections > 0)
                hitCount = Mathf.Min(hitCount, maxRayIntersections);

            // коллайдеры оставляем зонам а карты проверяем по видимому ряду
            for (int index = 0; index < hitCount; index++)
            {
                RaycastHit2D hit = physicsHits[index];
                results.Add(new RaycastResult
                {
                    gameObject = hit.collider.gameObject,
                    module = this,
                    distance = hit.distance,
                    worldPosition = hit.point,
                    worldNormal = hit.normal,
                    screenPosition = eventData.position,
                    displayIndex = display,
                    index = results.Count
                });
            }

            if (Draft == null || DraggingCombatCard || Draft.IsDragging || PlayerSleeve.IsDragging || DealerSleeve.IsDragging)
                return;

            // наклон карты не должен сам уводить курсор с ее слота
            if (!Draft.IsActive)
            {
                for (int index = CombatCards.Length - 1; index >= 0; index--)
                {
                    CardInteraction candidate = CombatCards[index];
                    if (!candidate.CanPickCombatCard || !candidate.isActiveAndEnabled ||
                        (layerMask & (1 << candidate.gameObject.layer)) == 0 ||
                        !candidate.TryHitSlot(ray, clipDistance, out float hitDistance))
                        continue;
                    AddRowHit(candidate, hitDistance);
                    break;
                }
            }

            if (Draft.CanConfirm && Draft.TryPickCard(ray, clipDistance, layerMask, out CardInteraction card,
                    out float distance))
                AddRowHit(card, distance);
            if (PlayerSleeve.TryPickCard(ray, clipDistance, layerMask, out card, out distance))
                AddRowHit(card, distance);
            if (DealerSleeve.TryPickCard(ray, clipDistance, layerMask, out card, out distance))
                AddRowHit(card, distance);

            void AddRowHit(CardInteraction pickedCard, float hitDistance) => results.Add(new RaycastResult
            {
                gameObject = pickedCard.gameObject,
                module = this,
                distance = hitDistance,
                worldPosition = ray.GetPoint(hitDistance),
                screenPosition = eventData.position,
                displayIndex = display,
                index = results.Count,
                sortingLayer = pickedCard.View.SortingLayerId,
                sortingOrder = pickedCard.View.SortingOrder
            });
        }
    }
}
