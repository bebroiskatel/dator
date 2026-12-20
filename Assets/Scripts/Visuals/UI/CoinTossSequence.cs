using System;
using System.Collections;
using UnityEngine;

namespace Visuals.UI
{
    [Serializable]
    internal sealed class CoinTossSequence
    {
        internal enum PresentationState { ClockMode, TransitionToCoin, IdleShake, Tossing }

        [SerializeField] private BattleCoinButton tossCoin;
        [SerializeField, Min(0.01f)] private float slideDuration = 0.28f;
        [SerializeField, Min(0.01f)] private float kickDuration = 0.36f;
        [SerializeField, Min(0.01f)] private float revealDuration = 1.25f;
        [SerializeField] private AnimationCurve kickCurve = new AnimationCurve(
            new Keyframe(0f, 0f, 0f, 4f), new Keyframe(0.72f, 1.075f),
            new Keyframe(0.9f, 0.985f), new Keyframe(1f, 1f));
        [SerializeField] private CoinTossAnimation animation = new();

        private readonly BattleWait _resultWait = new();
        private MonoBehaviour _owner;
        private Func<bool?> _rollBattleToss;
        private Func<bool> _canPresentBattleCoin;
        private Func<bool> _canOfferBattleToss;
        private Func<bool> _rollStandalone;
        private Action _interruptWheel;
        private Action _ready;
        private RectTransform _coinFace;
        private RectTransform _clockFace;
        private RectTransform _frame;
        private RectTransform _canvasBounds;
        private AnimationCurve _slideCurve;
        private Vector2 _clockHome;
        private Vector2 _coinHome;
        private Coroutine _motion;
        private bool _playerFirst;
        private bool _resultRevealed;
        private bool _coinHasExited;

        internal event Action<bool> TossFinished;
        internal event Action Exited;
        internal event Action ClockRestored;

        internal PresentationState State { get; private set; }
        internal bool IsActive => _owner && _owner.isActiveAndEnabled;
        internal float EntranceDuration => slideDuration + kickDuration;
        internal float TossDuration => animation.FlightDuration + RecoveryDuration;
        internal float RecoveryDuration => revealDuration + 2f * slideDuration;

        internal void Initialize(MonoBehaviour owner, RectTransform frame, RectTransform canvasBounds,
            RectTransform clockFace, AnimationCurve slideCurve, Action interruptWheel, Func<bool> rollStandalone)
        {
            _owner = owner;
            _frame = frame;
            _canvasBounds = canvasBounds;
            _clockFace = clockFace;
            _slideCurve = slideCurve;
            _interruptWheel = interruptWheel;
            _rollStandalone = rollStandalone;
            _ready = SetReady;
            _coinFace = (RectTransform)tossCoin.transform;
            _clockHome = clockFace.anchoredPosition;
            _coinHome = _coinFace.anchoredPosition;
            tossCoin.onClick.AddListener(HandleCoinClick);
            RestoreClockFace();
        }

        internal void BindBattle(Func<bool> canPresentCoin, Func<bool> canOfferToss, Func<bool?> rollToss)
        {
            _canPresentBattleCoin = canPresentCoin;
            _canOfferBattleToss = canOfferToss;
            _rollBattleToss = rollToss;
        }

        internal void Resume()
        {
            switch (State)
            {
                case PresentationState.Tossing:
                    RecoverToss();
                    break;
                case PresentationState.TransitionToCoin or PresentationState.IdleShake:
                    RestoreClockFace();
                    Start();
                    break;
                default:
                {
                    if (_canPresentBattleCoin?.Invoke() == true)
                        Start();
                    break;
                }
            }
        }

        internal void Suspend()
        {
            StopMotion();
            tossCoin.SetTossInput(false);
        }

        internal void Dispose() => tossCoin.onClick.RemoveListener(HandleCoinClick);

        private void SetReady()
        {
            State = PresentationState.IdleShake;
            RefreshInput();
        }

        private IEnumerator IdleCoin() => animation.Idle(_coinFace, _coinHome, _ready);

        internal void Start()
        {
            if (!Application.isPlaying || !IsActive || State != PresentationState.ClockMode ||
                _canPresentBattleCoin?.Invoke() == false)
                return;

            _interruptWheel();
            State = PresentationState.TransitionToCoin;
            _motion = _owner.StartCoroutine(EnterCoin());
        }

        private IEnumerator EnterCoin()
        {
            var exit = OffscreenOffset();
            yield return Slide(_clockFace, _clockHome, _clockHome + exit, slideDuration, _slideCurve);
            _clockFace.gameObject.SetActive(false);
            ShowCoin(_coinHome + exit);
            yield return Slide(_coinFace, _coinHome + exit, _coinHome, kickDuration, kickCurve);
            yield return IdleCoin();
        }

        internal void CompleteEntrance()
        {
            if (State != PresentationState.TransitionToCoin || !IsActive)
                return;

            StopMotion();
            _clockFace.gameObject.SetActive(false);
            ShowCoin(_coinHome);
            _motion = _owner.StartCoroutine(IdleCoin());
        }

        private void HandleCoinClick() => TryToss();

        internal void RefreshInput() =>
            tossCoin.SetTossInput(IsActive && State == PresentationState.IdleShake && _canOfferBattleToss?.Invoke() != false);

        internal bool TryToss()
        {
            if (!IsActive || BattleTime.IsPaused || State != PresentationState.IdleShake)
                return false;

            var openingResult = _rollBattleToss == null ?
                _rollStandalone() : _rollBattleToss();
            if (!openingResult.HasValue)
                return false;

            _playerFirst = openingResult.Value;
            _resultRevealed = false;
            _coinHasExited = false;
            State = PresentationState.Tossing;
            StopMotion();
            ShowCoin(_coinHome);
            _motion = _owner.StartCoroutine(PlayToss(playFlight: true));
            return true;
        }

        internal void RecoverToss()
        {
            if (State != PresentationState.Tossing || !IsActive)
                return;

            StopMotion();
            if (_coinHasExited)
            {
                _motion = _owner.StartCoroutine(ReturnClock());
                return;
            }
            _clockFace.gameObject.SetActive(false);
            ShowCoin(_coinHome);
            _motion = _owner.StartCoroutine(PlayToss(playFlight: false));
        }

        internal void CompleteTossImmediately()
        {
            if (State != PresentationState.Tossing)
                return;

            StopMotion();
            RevealResult();
            HideTossedCoin();
            RestoreClockFace();
            ClockRestored?.Invoke();
        }

        private IEnumerator PlayToss(bool playFlight)
        {
            if (playFlight)
                yield return animation.Fly(tossCoin, _playerFirst);
            RevealResult();
            var elapsed = 0f;
            var duration = Mathf.Min(animation.WobbleDuration, revealDuration);
            while (playFlight && elapsed < duration)
            {
                animation.Wobble(_coinFace, elapsed / duration);
                yield return null;
                elapsed += BattleTime.DeltaTime;
            }
            _coinFace.localRotation = Quaternion.identity;
            if (elapsed < revealDuration)
            {
                _resultWait.Duration = revealDuration - elapsed;
                yield return _resultWait;
            }
            var exit = OffscreenOffset();
            yield return Slide(_coinFace, _coinHome, _coinHome + exit, slideDuration, _slideCurve);
            HideTossedCoin();
            yield return ReturnClock();
        }

        private void HideTossedCoin()
        {
            if (_coinHasExited)
                return;

            _coinHasExited = true;
            tossCoin.gameObject.SetActive(false);
            Exited?.Invoke();
        }

        private IEnumerator ReturnClock()
        {
            if (!_clockFace.gameObject.activeSelf)
            {
                _clockFace.anchoredPosition = _clockHome + OffscreenOffset();
                _clockFace.gameObject.SetActive(true);
            }
            yield return Slide(_clockFace, _clockFace.anchoredPosition, _clockHome, slideDuration, _slideCurve);
            _motion = null;
            RestoreClockFace();
            ClockRestored?.Invoke();
        }

        private void RevealResult()
        {
            _coinFace.localRotation = Quaternion.identity;
            tossCoin.SetFace(_playerFirst ? 0f : Mathf.PI, 1f, 0f);
            if (_resultRevealed)
                return;

            _resultRevealed = true;
            TossFinished?.Invoke(_playerFirst);
        }

        private void ShowCoin(Vector2 position)
        {
            _coinFace.anchoredPosition = position;
            _coinFace.localRotation = Quaternion.identity;
            _coinFace.localScale = Vector3.one;
            tossCoin.SetFace(0f, 1f, 0f);
            tossCoin.SetTossInput(false);
            tossCoin.gameObject.SetActive(true);
        }

        private void RestoreClockFace()
        {
            State = PresentationState.ClockMode;
            tossCoin.SetTossInput(false);
            tossCoin.gameObject.SetActive(false);
            _clockFace.anchoredPosition = _clockHome;
            _clockFace.gameObject.SetActive(true);
        }

        private void StopMotion()
        {
            if (_motion != null)
                _owner.StopCoroutine(_motion);
            _motion = null;
            _resultWait.Reset();
        }

        private Vector2 OffscreenOffset()
        {
            var canvasEdge = _canvasBounds.TransformPoint(new Vector3(_canvasBounds.rect.xMax, 0f, 0f));
            var right = _frame.InverseTransformPoint(canvasEdge).x;
            var width = Mathf.Max(_clockFace.rect.width, _coinFace.rect.width);
            return Vector2.right * (Mathf.Max(0f, right) + width + 24f);
        }

        private static IEnumerator Slide(RectTransform face, Vector2 start, Vector2 end, float duration, AnimationCurve curve)
        {
            var elapsed = 0f;
            while (elapsed < duration)
            {
                face.anchoredPosition = Vector2.LerpUnclamped(start, end, curve.Evaluate(elapsed / duration));
                yield return null;
                elapsed += BattleTime.DeltaTime;
            }
            face.anchoredPosition = end;
        }
    }
}
