using System;
using System.Collections;
using Logic.Model;
using TMPro;
using UnityEngine;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class ClockDial
    {
        [SerializeField] private RectTransform pointer;
        [SerializeField] private TMP_Text[] sectorLabels = new TMP_Text[ClockProgressionModel.SectorCount];
        [SerializeField, Min(0.01f)] private float pointerDuration = 0.3f;
        [SerializeField, Min(0f)] private float pointerTravel = 90f;

        private Coroutine _pointerMotion;
        private int _displayedSector = -1;
        private float _pointerAngle;
        private float _pointerTarget;
        private float _sectorAngle;

        internal void Restore() => SetPointerAngle(_pointerTarget);

        internal void Stop(MonoBehaviour owner)
        {
            if (_pointerMotion != null)
                owner.StopCoroutine(_pointerMotion);
            _pointerMotion = null;
        }

        internal void Render(MonoBehaviour owner, ClockProgressionModel progression, float damageProgress, AnimationCurve curve)
        {
            var sector = (int)progression.Sector;
            var firstRender = _displayedSector < 0;
            if (_displayedSector != sector)
            {
                for (var step = 0; step < ClockProgressionModel.SectorCount; step++)
                {
                    var label = (sector + step) % ClockProgressionModel.SectorCount;
                    sectorLabels[label].text = progression.GetUpcomingHP(step).ToString();
                }

                if (firstRender)
                    _sectorAngle = -90f * sector;
                else
                {
                    var steps = (sector - _displayedSector + ClockProgressionModel.SectorCount) %
                        ClockProgressionModel.SectorCount;
                    _sectorAngle -= 90f * steps;
                }

                _displayedSector = sector;
            }

            // стрелка смотрит вниз поэтому начало зеленого сектора смещено на 30 градусов
            var target = _sectorAngle + 30f - Mathf.Clamp01(damageProgress) * Mathf.Clamp(pointerTravel, 0f, 90f);
            if (!firstRender && Mathf.Approximately(target, _pointerTarget))
                return;

            _pointerTarget = target;
            Stop(owner);
            if (firstRender || !owner.isActiveAndEnabled)
                SetPointerAngle(_pointerTarget);
            else
                _pointerMotion = owner.StartCoroutine(TurnPointer(curve));
        }

        private IEnumerator TurnPointer(AnimationCurve curve)
        {
            var start = _pointerAngle;
            var elapsed = 0f;
            while (elapsed < pointerDuration)
            {
                SetPointerAngle(Mathf.Lerp(start, _pointerTarget, curve.Evaluate(elapsed / pointerDuration)));
                yield return null;
                elapsed += BattleTime.DeltaTime;
            }

            // сбрасываем полные обороты вместе чтобы стрелка продолжала идти по часовой
            var fullTurns = (int)(_sectorAngle / 360f) * 360f;
            _sectorAngle -= fullTurns;
            _pointerTarget -= fullTurns;
            SetPointerAngle(_pointerTarget);
            _pointerMotion = null;
        }

        private void SetPointerAngle(float angle)
        {
            _pointerAngle = angle;
            pointer.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
