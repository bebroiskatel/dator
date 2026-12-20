using UnityEngine;

namespace Visuals
{
    internal readonly struct CoinFlightTiming
    {
        private const float ApexStart = 0.37f;
        private const float ApexEnd = 0.63f;
        private readonly float _flightDuration;
        private readonly float _takeoff;
        private readonly float _slowMotion;
        private readonly float _landing;

        internal CoinFlightTiming(float flightDuration, float apexSpeed)
        {
            _flightDuration = flightDuration;
            _takeoff = flightDuration * ApexStart;
            _slowMotion = flightDuration * (ApexEnd - ApexStart) / Mathf.Clamp(apexSpeed, 0.01f, 1f);
            _landing = _takeoff + _slowMotion;
        }

        internal float Duration => _landing + _flightDuration * (1f - ApexEnd);

        // замедляем только монетку у верхней точки чтобы часы и карты шли в своем темпе
        internal float GetProgress(float elapsed) => elapsed < _takeoff ? elapsed / _flightDuration :
            elapsed < _landing ? Mathf.Lerp(ApexStart, ApexEnd, (elapsed - _takeoff) / _slowMotion) :
            ApexEnd + (elapsed - _landing) / _flightDuration;
    }
}
