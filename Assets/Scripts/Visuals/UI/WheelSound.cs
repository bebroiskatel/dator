using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Audio;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class WheelSound
    {
        [SerializeField] private AudioMixerGroup output;
        [SerializeField, Min(0f)] private float volume = 0.32f;
        [SerializeField, Min(0.001f)] private float attackTime = 0.06f;
        [SerializeField, Min(0.001f)] private float fadeTime = 0.38f;
        [SerializeField, Min(0.01f)] private float fullVolumeSpeed = 360f;

        [SerializeField, Min(0.01f)] private float lowPitch = 0.6f;
        [SerializeField, Min(0.01f)] private float highPitch = 2.2f;
        [SerializeField, Min(0.01f)] private float fullPitchSpeed = 1150f;
        [SerializeField, Min(0.001f)] private float pitchTime = 0.12f;
        [SerializeField] private AnimationCurve pitchToSize = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [SerializeField, Min(1)] private int motorHz = 92;
        [SerializeField, Min(1)] private int ticksPerSecond = 16;
        [SerializeField, Min(0f)] private float motor = 0.44f;
        [SerializeField, Min(0f)] private float rattle = 0.35f;
        [SerializeField, Min(0f)] private float friction = 0.22f;

        private GameAudio _audioOutput;
        private AudioSource _voice;
        private AudioClip _loop;
        [NonSerialized] private Tween _release;
        private float _releaseVolume;
        private float _currentVolume;
        private float _pitchAmount;
        private bool _running;

        internal void Initialize(GameAudio audioOutput)
        {
            // при перезагрузке скрипта в игре awake может не вызваться повторно
            if (_voice && _release != null && _release.IsActive())
                return;

            _release?.Kill();
            this._audioOutput = audioOutput;
            _voice = audioOutput.GetContinuousEffectSource();
            _voice.outputAudioMixerGroup = output;
            SetVolume(0f);
            _voice.pitch = lowPitch;
            if (!_loop)
                _loop = Synthesize();
            _voice.clip = _loop;
            _release = DOTween.To(Zero, Fade, 1f, 1f).SetEase(Ease.Linear).SetUpdate(true)
                .SetAutoKill(false).OnComplete(StopVoice).Pause();
            _release.ForceInit();
        }

        // берем целое число периодов чтобы звук не щелкал на стыке лупа
        private AudioClip Synthesize()
        {
            const int rate = 44100;
            const float tau = 2f * Mathf.PI;
            float[] samples = new float[rate];
            var noise = new System.Random(27183);
            var low = 0f;
            var high = 0f;
            var gain = 0.86f / Mathf.Max(1f, motor + rattle + friction);
            for (var index = 0; index < rate; index++)
            {
                var time = (float)index / rate;
                var phase = tau * motorHz * time;
                var hum = 0.65f * Mathf.Sin(phase) + 0.24f * Mathf.Sin(phase * 2f) +
                            0.11f * Mathf.Sin(phase * 3f);
                var tick = Mathf.Repeat(time * ticksPerSecond, 1f);
                var click = Mathf.Exp(-tick * 14f) * Mathf.Sin(tau * 46f * tick);
                var white = (float)noise.NextDouble() * 2f - 1f;
                low += 0.055f * (white - low);
                high += 0.38f * (white - high);
                var edge = Mathf.Clamp01(Mathf.Min(index, rate - 1 - index) / 160f);
                var rustle = (high - low) * edge * (0.65f + 0.35f * Mathf.Cos(tau * tick));
                samples[index] = gain * (hum * motor + click * rattle + rustle * friction);
            }
            var clip = AudioClip.Create("Wheel bearing", rate, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        internal float Step(float speed, float delta)
        {
            var target = Mathf.Clamp01(speed / fullPitchSpeed);
            // колесо не должно оставаться увеличенным когда звук уже стих
            var response = speed > 1f ? pitchTime : Mathf.Min(pitchTime, fadeTime * 0.25f);
            _pitchAmount = Mathf.Lerp(_pitchAmount, target, 1f - Mathf.Exp(-delta / response));
            if (_pitchAmount < 0.0001f && target == 0f)
                _pitchAmount = 0f;
            _voice.pitch = Mathf.Lerp(lowPitch, Mathf.Max(lowPitch, highPitch), _pitchAmount);

            if (speed > 1f)
            {
                if (!_running)
                {
                    _release.Pause();
                    _running = true;
                }
                if (_voice.enabled && !_voice.isPlaying)
                    _voice.Play();
                var level = volume * Mathf.Sqrt(Mathf.Clamp01(speed / fullVolumeSpeed));
                SetVolume(Mathf.Lerp(_currentVolume, level, 1f - Mathf.Exp(-delta / attackTime)));
            }
            else
                FadeOut();

            return _pitchAmount == 0f ? 0f : Mathf.Clamp01(pitchToSize.Evaluate(_pitchAmount));
        }

        internal void FadeOut()
        {
            if (!_running || !_voice)
                return;
            _running = false;
            _releaseVolume = _currentVolume;
            _release.timeScale = 1f / fadeTime;
            _release.Restart();
        }

        private static float Zero() => 0f;

        private void Fade(float progress) =>
            SetVolume(_releaseVolume * (1f - Mathf.SmoothStep(0f, 1f, progress)));

        private void SetVolume(float volume)
        {
            _currentVolume = volume;
            if (_voice)
                _voice.volume = Mathf.Clamp01(volume * _audioOutput.EffectsGain);
        }

        internal void Silence()
        {
            _release?.Pause();
            _running = false;
            _pitchAmount = 0f;
            StopVoice();
        }

        private void StopVoice()
        {
            // при выгрузке сцены источник звука может исчезнуть раньше анимации
            if (!_voice)
                return;
            SetVolume(0f);
            _voice.Stop();
        }

        internal void Dispose()
        {
            _release?.Kill();
            UnityEngine.Object.Destroy(_loop);
        }
    }
}
