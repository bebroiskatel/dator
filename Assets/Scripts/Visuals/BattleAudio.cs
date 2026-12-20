using System;
using Logic;
using Logic.Model;
using UnityEngine;

namespace Visuals
{
    [Serializable]
    internal sealed class BattleAudio
    {
        [Serializable]
        private sealed class Cue
        {
            [SerializeField] private AudioClip clip;
            [SerializeField, Min(0f)] private float volume;

            internal Cue(float volume) => this.volume = volume;

            internal void Play(GameAudio output, float gain) => output.PlayEffect(clip, volume * gain);
        }

        [SerializeField] private GameAudio output;

        [SerializeField] private Cue card = new(0.42f);
        [SerializeField] private Cue batchCardSeat = new(0.13f);
        [SerializeField] private Cue cardFlick = new(0.23f);
        [SerializeField, Min(0f)] private float hoverVolumeScale = 0.55f;
        [SerializeField, Min(0f)] private float hoverOverlapDelaySeconds;
        [SerializeField] private Cue button = new(0.32f);

        [SerializeField] private Cue toss = new(0.52f);
        [SerializeField] private Cue land = new(0.55f);
        [SerializeField] private Cue ability = new(0.34f);
        [SerializeField] private Cue mana = new(0.13f);

        [SerializeField] private Cue hit = new(0.53f);
        [SerializeField] private Cue win = new(0.54f);
        [SerializeField] private Cue loss = new(0.54f);
        [SerializeField] private Cue cycle = new(0.62f);

        private double _lastHoverSoundTime = double.NegativeInfinity;

        private void Play(Cue sound, float gain = 1f) => sound.Play(output, gain);

        internal void Point()
        {
            double now = Time.unscaledTimeAsDouble;
            if (now - _lastHoverSoundTime < hoverOverlapDelaySeconds)
                return;

            _lastHoverSoundTime = now;
            Play(card, hoverVolumeScale);
        }

        internal void SeatBatchCard() => Play(batchCardSeat);
        internal void Slide() => Play(card);
        internal void Click() => Play(button);
        internal void FlickCard() => Play(cardFlick);
        internal void LaunchCoin() => Play(toss);
        internal void LandCoin() => Play(land);
        internal void RestoreMana() => Play(mana);

        internal void PlaceCard(bool usedItem)
        {
            Play(card);
            if (usedItem)
                Play(ability);
        }

        internal void Resolve(RoundResult result, ClockSector sector)
        {
            bool won = result.Winner == BattleSide.Player;
            Play(hit);
            if (result.EndsBattle)
                Play(!won ? loss : sector == ClockSector.Red ? cycle : win);
        }
    }
}