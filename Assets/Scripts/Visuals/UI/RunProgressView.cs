using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class RunProgressView
    {
        private const string BestRunKey = "Dator.BestRunCycles64";
        private const string PreviousBestRunKey = "Dator.BestRunCycles";

        [SerializeField] private TMP_Text runProgressLabel;
        [SerializeField] private string runProgressFormat = "CUR: {current}. BEST: {best}";

        private long _bestRun;
        private long _displayedCycles = -1;
        private long _displayedBest = -1;

        internal void Initialize() =>
            _bestRun = long.TryParse(PlayerPrefs.GetString(BestRunKey), NumberStyles.None, CultureInfo.InvariantCulture,
                out var savedBest) ? savedBest : Math.Max(0, PlayerPrefs.GetInt(PreviousBestRunKey));

        internal void Render(long clearedCycles)
        {
            if (clearedCycles > _bestRun)
            {
                _bestRun = clearedCycles;
                PlayerPrefs.SetString(BestRunKey, _bestRun.ToString(CultureInfo.InvariantCulture));
                PlayerPrefs.Save();
            }

            if (_displayedCycles == clearedCycles && _displayedBest == _bestRun)
                return;
            _displayedCycles = clearedCycles;
            _displayedBest = _bestRun;
            runProgressLabel.text = runProgressFormat.Replace("{current}", clearedCycles.ToString()).Replace("{best}", _bestRun.ToString());
        }
    }
}
