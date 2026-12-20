using UnityEngine;

namespace Visuals
{
    [DisallowMultipleComponent]
    public sealed class GameAudio : MonoBehaviour
    {
        [SerializeField] private AudioClip startupMusic;
        [SerializeField, Min(0f)] private float musicVolume = 0.25f;

        [SerializeField, Min(0f)] private float effectsVolume = 0.7f;

        private AudioSource _musicSource;
        private AudioSource _effectsSource;
        private AudioSource _continuousEffectSource;
        private bool _effectsMuted;

        public float MusicGain => Mathf.Clamp01(musicVolume);
        public float EffectsGain => Mathf.Clamp01(effectsVolume);

        private void OnEnable()
        {
            if (_continuousEffectSource)
                _continuousEffectSource.enabled = true;
            if (startupMusic)
                PlayMusic(startupMusic);
        }

        private void OnDisable()
        {
            StopMusic();
            if (_effectsSource)
                _effectsSource.Stop();
            if (_continuousEffectSource)
            {
                _continuousEffectSource.Stop();
                _continuousEffectSource.enabled = false;
            }
        }

        private void OnDestroy()
        {
            Destroy(_musicSource);
            Destroy(_effectsSource);
            Destroy(_continuousEffectSource);
        }

        private void PlayMusic(AudioClip clip)
        {
            if (!isActiveAndEnabled)
                return;

            if (!_musicSource)
                _musicSource = CreateSource(true, 0);

            if (_musicSource.clip == clip && _musicSource.isPlaying)
                return;

            _musicSource.clip = clip;
            _musicSource.volume = MusicGain;
            _musicSource.Play();
        }

        private void StopMusic()
        {
            if (_musicSource)
                _musicSource.Stop();
        }

        public void PlayEffect(AudioClip clip, float volume = 1f)
        {
            if (!isActiveAndEnabled || _effectsMuted || volume <= 0f || EffectsGain <= 0f)
                return;

            if (!_effectsSource)
                _effectsSource = CreateSource(false, 128);

            _effectsSource.volume = EffectsGain;
            _effectsSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        public void SetMusicVolume(float volume)
        {
            musicVolume = Mathf.Clamp01(volume);
            if (_musicSource)
                _musicSource.volume = musicVolume;
        }

        public void SetEffectsVolume(float volume)
        {
            effectsVolume = Mathf.Clamp01(volume);
            if (_effectsSource)
                _effectsSource.volume = effectsVolume;
        }

        public AudioSource GetContinuousEffectSource()
        {
            if (!_continuousEffectSource)
            {
                _continuousEffectSource = CreateSource(true, 128);
                _continuousEffectSource.enabled = isActiveAndEnabled;
                _continuousEffectSource.mute = _effectsMuted;
            }

            return _continuousEffectSource;
        }

        public void SetEffectsMuted(bool muted)
        {
            _effectsMuted = muted;
            if (_effectsSource)
                _effectsSource.mute = muted;
            if (_continuousEffectSource)
                _continuousEffectSource.mute = muted;
        }

        private AudioSource CreateSource(bool loop, int priority)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.priority = priority;
            return source;
        }
    }
}