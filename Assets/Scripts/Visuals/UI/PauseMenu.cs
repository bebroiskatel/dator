using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Visuals.UI
{
    [DisallowMultipleComponent]
    public sealed class PauseMenu : MonoBehaviour
    {
        private const string MusicVolumeKey = "Dator.MusicVolume";
        private const string EffectsVolumeKey = "Dator.SoundEffectsVolume";
        private const string LegacyEffectsMutedKey = "Dator.SoundEffectsMuted";

        [SerializeField] private GameObject panel;
        [SerializeField] private GameObject mainMenu;
        [SerializeField] private GameObject soundsMenu;
        [SerializeField] private BattleHud hud;

        [SerializeField] private GameAudio audioOutput;
        [SerializeField] private Slider musicSlider;
        [SerializeField] private Slider effectsSlider;

        private InputAction _escape;
        private bool _isOpen;
        private bool _isLeaving;
        private bool _volumeSettingsDirty;

        private void Awake()
        {
            _escape = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            _escape.performed += OnEscape;
            audioOutput.SetMusicVolume(PlayerPrefs.GetFloat(MusicVolumeKey, audioOutput.MusicGain));
            var defaultEffectsVolume = PlayerPrefs.GetInt(LegacyEffectsMutedKey) != 0 ? 0f : audioOutput.EffectsGain;
            audioOutput.SetEffectsVolume(PlayerPrefs.GetFloat(EffectsVolumeKey, defaultEffectsVolume));
            musicSlider.SetValueWithoutNotify(audioOutput.MusicGain);
            effectsSlider.SetValueWithoutNotify(audioOutput.EffectsGain);
            musicSlider.onValueChanged.AddListener(SetMusicVolume);
            effectsSlider.onValueChanged.AddListener(SetEffectsVolume);
            panel.SetActive(false);
        }

        private void OnEnable() => _escape.Enable();

        private void OnDisable()
        {
            _escape.Disable();
            if (_isOpen)
                Close();
        }

        private void OnDestroy()
        {
            musicSlider.onValueChanged.RemoveListener(SetMusicVolume);
            effectsSlider.onValueChanged.RemoveListener(SetEffectsVolume);
            _escape.Dispose();
        }

        private void OnEscape(InputAction.CallbackContext context) => TogglePause();

        public void TogglePause()
        {
            if (_isLeaving)
                return;
            if (_isOpen)
            {
                if (soundsMenu.activeSelf)
                    BackToMainMenu();
                else
                    Close();
                return;
            }

            BattleTime.Pause();
            _isOpen = true;
            EventSystem.current.SetSelectedGameObject(null);
            hud.HidePauseTooltips();
            mainMenu.SetActive(true);
            soundsMenu.SetActive(false);
            panel.SetActive(true);
            audioOutput.SetEffectsMuted(true);
        }

        public void Resume()
        {
            if (_isOpen && !_isLeaving)
                Close();
        }

        private void Close()
        {
            panel.SetActive(false);
            _isOpen = false;
            BattleTime.Resume();
            audioOutput.SetEffectsMuted(false);
            SaveVolumeSettings();
        }

        public void OpenSounds()
        {
            if (!_isOpen || _isLeaving)
                return;

            EventSystem.current.SetSelectedGameObject(null);
            mainMenu.SetActive(false);
            soundsMenu.SetActive(true);
        }

        public void BackToMainMenu()
        {
            if (!_isOpen || _isLeaving)
                return;

            EventSystem.current.SetSelectedGameObject(null);
            soundsMenu.SetActive(false);
            mainMenu.SetActive(true);
            SaveVolumeSettings();
        }

        private void SetMusicVolume(float volume)
        {
            audioOutput.SetMusicVolume(volume);
            PlayerPrefs.SetFloat(MusicVolumeKey, audioOutput.MusicGain);
            _volumeSettingsDirty = true;
        }

        private void SetEffectsVolume(float volume)
        {
            audioOutput.SetEffectsVolume(volume);
            PlayerPrefs.SetFloat(EffectsVolumeKey, audioOutput.EffectsGain);
            _volumeSettingsDirty = true;
        }

        private void SaveVolumeSettings()
        {
            if (!_volumeSettingsDirty)
                return;

            PlayerPrefs.Save();
            _volumeSettingsDirty = false;
        }

        public void Restart()
        {
            if (!_isOpen || _isLeaving)
                return;

            _isLeaving = true;
            SceneManager.LoadSceneAsync(gameObject.scene.buildIndex, LoadSceneMode.Single);
        }

        public void Quit()
        {
            if (!_isOpen || _isLeaving)
                return;

            _isLeaving = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}