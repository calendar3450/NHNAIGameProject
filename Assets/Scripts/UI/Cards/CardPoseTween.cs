using UnityEngine;

namespace Game.UI.Cards
{
    /// <summary>
    /// RectTransform 포즈(앵커 위치·Z 회전·균일 스케일) 트윈 러너 (표현 전용).
    /// 카드 모드는 timeScale 0에서 돌므로 반드시 unscaled 시간으로 진행한다.
    /// 진행 중 재타깃하면 현재 화면 포즈에서 새 목표로 이어 움직여 스냅이 없다.
    /// </summary>
    public sealed class CardPoseTween : MonoBehaviour
    {
        /// <summary>트윈이 다루는 최소 포즈 단위.</summary>
        public readonly struct RectPose
        {
            public RectPose(Vector2 anchoredPosition, float rotationDegrees, float scale)
            {
                AnchoredPosition = anchoredPosition;
                RotationDegrees = rotationDegrees;
                Scale = scale;
            }

            public Vector2 AnchoredPosition { get; }
            public float RotationDegrees { get; }
            public float Scale { get; }
        }

        private RectTransform _rect;
        private RectPose _from;
        private RectPose _to;
        private float _duration;
        private float _delayRemaining;
        private float _elapsed;
        private UiEase _ease;
        private bool _isAnimating;

        /// <summary>렉트와 같은 오브젝트에 트윈을 부착한다 (이미 있으면 재사용).</summary>
        public static CardPoseTween Attach(RectTransform rect)
        {
            if (!rect.TryGetComponent(out CardPoseTween tween))
            {
                tween = rect.gameObject.AddComponent<CardPoseTween>();
            }

            tween._rect = rect;
            return tween;
        }

        /// <summary>진행 중 트윈만 중단한다 — 포즈는 호출자가 직접 적용하는 경우.</summary>
        public void Cancel()
        {
            _isAnimating = false;
        }

        /// <summary>진행 중 트윈을 버리고 즉시 포즈를 적용한다 (풀 재사용·비활성 경로 안전).</summary>
        public void Snap(in RectPose pose)
        {
            _isAnimating = false;
            Apply(pose);
        }

        /// <summary>현재 화면 포즈에서 목표 포즈로 이동을 시작한다. delay 동안은 현재 포즈를 유지한다.</summary>
        public void AnimateTo(
            in RectPose target, float durationSeconds, float delaySeconds, UiEase ease)
        {
            if (_rect == null)
            {
                return;
            }

            // 에디터 씬 빌더 경로(비플레이)에서는 Update가 돌지 않으므로 즉시 적용한다
            if (durationSeconds <= 0f || !gameObject.activeInHierarchy || !Application.isPlaying)
            {
                Snap(target);
                return;
            }

            _from = ReadCurrentPose();
            _to = target;
            _duration = durationSeconds;
            _delayRemaining = Mathf.Max(0f, delaySeconds);
            _elapsed = 0f;
            _ease = ease;
            _isAnimating = true;
        }

        private void Update()
        {
            if (!_isAnimating)
            {
                return;
            }

            float deltaSeconds = Time.unscaledDeltaTime;
            if (_delayRemaining > 0f)
            {
                _delayRemaining -= deltaSeconds;
                return;
            }

            _elapsed += deltaSeconds;
            float progress = Mathf.Clamp01(_elapsed / _duration);
            float eased = UiEasing.Evaluate(_ease, progress);

            Apply(new RectPose(
                Vector2.LerpUnclamped(_from.AnchoredPosition, _to.AnchoredPosition, eased),
                Mathf.LerpUnclamped(_from.RotationDegrees, _to.RotationDegrees, eased),
                Mathf.LerpUnclamped(_from.Scale, _to.Scale, eased)));

            if (progress >= 1f)
            {
                _isAnimating = false;
                Apply(_to);
            }
        }

        private RectPose ReadCurrentPose()
        {
            return new RectPose(
                _rect.anchoredPosition,
                _rect.localEulerAngles.z > 180f
                    ? _rect.localEulerAngles.z - 360f
                    : _rect.localEulerAngles.z,
                _rect.localScale.x);
        }

        private void Apply(in RectPose pose)
        {
            if (_rect == null)
            {
                return;
            }

            _rect.anchoredPosition = pose.AnchoredPosition;
            _rect.localRotation = Quaternion.Euler(0f, 0f, pose.RotationDegrees);
            _rect.localScale = new Vector3(pose.Scale, pose.Scale, 1f);
        }
    }
}
