using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.GameFlow
{
    public sealed class FloorTransitionPresenter : MonoBehaviour
    {
        [SerializeField] private CanvasGroup _travelGroup;
        [SerializeField] private TMP_Text _travelText;
        [SerializeField] private Image _walkingImage;
        [SerializeField] private Sprite[] _walkingFrames;
        [SerializeField] private CanvasGroup _floorTitleGroup;
        [SerializeField] private TMP_Text _floorTitleText;
        [SerializeField, Min(0.01f)] private float _walkFramesPerSecond = 6f;
        [SerializeField, Min(0f)] private float _travelFadeSeconds = 0.6f;
        [SerializeField, Min(0f)] private float _minimumTravelSeconds = 2.1f;
        [SerializeField, Min(0f)] private float _floorTitleFadeInSeconds = 0.2f;
        [SerializeField, Min(0f)] private float _floorTitleHoldSeconds = 1f;
        [SerializeField, Min(0f)] private float _floorTitleFadeOutSeconds = 0.6f;

        private Coroutine _entryRoutine;
        private bool _waitingForFloorReady;
        private bool _travelCycleActive;
        private float _travelStartedAtUnscaledTime;

        public static FloorTransitionPresenter Instance { get; private set; }
        public bool IsTravelVisible => _travelGroup != null
            && _travelGroup.gameObject.activeSelf
            && _travelGroup.alpha > 0f;
        public int DisplayedFloor { get; private set; }
        public bool IsTravelTransitionActive => _travelCycleActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetGroupVisible(_travelGroup, false);
            SetGroupVisible(_floorTitleGroup, false);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsTravelVisible || _walkingImage == null || _walkingFrames == null || _walkingFrames.Length == 0)
            {
                return;
            }

            int frame = Mathf.FloorToInt(Time.unscaledTime * _walkFramesPerSecond) % _walkingFrames.Length;
            _walkingImage.sprite = _walkingFrames[frame];
        }

        public bool TryBeginPortalTransition(Action reloadScene)
        {
            if (reloadScene == null)
            {
                throw new ArgumentNullException(nameof(reloadScene));
            }

            if (_waitingForFloorReady)
            {
                return false;
            }

            _waitingForFloorReady = true;
            _travelCycleActive = true;
            _travelStartedAtUnscaledTime = Time.unscaledTime;
            StartCoroutine(PlayPortalExit(reloadScene));
            return true;
        }

        public void NotifyFloorReady(int floor)
        {
            if (floor <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(floor));
            }

            DisplayedFloor = floor;
            _waitingForFloorReady = false;
            if (_entryRoutine != null)
            {
                StopCoroutine(_entryRoutine);
            }

            _entryRoutine = StartCoroutine(PlayFloorEntry(floor));
        }

        public void CancelForGenerationError()
        {
            _waitingForFloorReady = false;
            _travelCycleActive = false;
            if (_entryRoutine != null)
            {
                StopCoroutine(_entryRoutine);
                _entryRoutine = null;
            }

            SetGroupVisible(_travelGroup, false);
            SetGroupVisible(_floorTitleGroup, false);
        }

        private IEnumerator PlayPortalExit(Action reloadScene)
        {
            if (_travelText != null)
            {
                _travelText.text = "다음 층으로...";
            }

            SetGroupVisible(_floorTitleGroup, false);
            if (_travelGroup != null)
            {
                _travelGroup.gameObject.SetActive(true);
                yield return Fade(_travelGroup, _travelGroup.alpha, 1f, _travelFadeSeconds);
            }

            reloadScene();
        }

        private IEnumerator PlayFloorEntry(int floor)
        {
            if (_travelCycleActive && _minimumTravelSeconds > 0f)
            {
                float elapsed = Time.unscaledTime - _travelStartedAtUnscaledTime;
                float remaining = _minimumTravelSeconds - elapsed;
                if (remaining > 0f)
                {
                    yield return new WaitForSecondsRealtime(remaining);
                }
            }

            if (_travelGroup != null && _travelGroup.gameObject.activeSelf)
            {
                yield return Fade(_travelGroup, _travelGroup.alpha, 0f, _travelFadeSeconds);
                _travelGroup.gameObject.SetActive(false);
            }

            _travelCycleActive = false;

            if (_floorTitleText != null)
            {
                _floorTitleText.text = $"{floor}층";
            }

            if (_floorTitleGroup == null)
            {
                _entryRoutine = null;
                yield break;
            }

            _floorTitleGroup.gameObject.SetActive(true);
            yield return Fade(_floorTitleGroup, 0f, 1f, _floorTitleFadeInSeconds);
            if (_floorTitleHoldSeconds > 0f)
            {
                yield return new WaitForSecondsRealtime(_floorTitleHoldSeconds);
            }

            yield return Fade(_floorTitleGroup, 1f, 0f, _floorTitleFadeOutSeconds);
            _floorTitleGroup.gameObject.SetActive(false);
            _entryRoutine = null;
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            group.alpha = from;
            if (duration <= 0f)
            {
                group.alpha = to;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            group.alpha = to;
        }

        private static void SetGroupVisible(CanvasGroup group, bool visible)
        {
            if (group == null)
            {
                return;
            }

            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
            group.gameObject.SetActive(visible);
        }
    }
}
