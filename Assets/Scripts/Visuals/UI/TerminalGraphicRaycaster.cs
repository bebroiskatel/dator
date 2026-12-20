using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Visuals.UI
{
    public sealed class TerminalGraphicRaycaster : GraphicRaycaster
    {
        public override void Raycast(PointerEventData eventData, List<RaycastResult> results)
        {
            var screenPoint = eventData.position;
            if (!TerminalCrt.TryScreenToScenePoint(screenPoint, out var scenePoint))
                return;

            eventData.position = scenePoint;
            try
            {
                base.Raycast(eventData, results);
            }
            finally
            {
                eventData.position = screenPoint;
            }
        }
    }
}
