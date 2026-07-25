using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.ActionMode
{
    /// <summary>
    /// 건전(Gungeon) 방식 캐릭터 표현: 몸통은 5방향 idle 시트(+flipX)로 8구간 스위칭하고,
    /// 총은 조준각 그대로 자유 회전한다. 게임플레이에 관여하지 않는 표현 전용 컴포넌트 —
    /// 마우스 위치만 읽으므로 전투 초기화 여부와 무관하게 동작한다.
    /// 숫자키 1/2/3으로 무기 스프라이트를 교체한다 (시연용).
    /// </summary>
    public sealed class SoldierAimVisual : MonoBehaviour
    {
        [System.Serializable]
        public struct WeaponVisual
        {
            public string Name;
            public Sprite Sprite;

            [Tooltip("Gun 렌더러 로컬 위치 — 스프라이트의 그립이 GunPivot 원점에 오도록 하는 보정값")]
            public Vector2 GripOffset;
        }

        private const float FramesPerSecond = 6f;

        [SerializeField] private SpriteRenderer _bodyRenderer;
        [SerializeField] private Transform _gunPivot;
        [SerializeField] private SpriteRenderer _gunRenderer;
        [SerializeField] private Sprite[] _front;
        [SerializeField] private Sprite[] _back;
        [SerializeField] private Sprite[] _side;
        [SerializeField] private Sprite[] _frontDiag;
        [SerializeField] private Sprite[] _backDiag;
        [SerializeField] private WeaponVisual[] _weapons;
        [SerializeField] private int _bodySortingOrder = 10;

        private Camera _camera;
        private int _weaponIndex;

        private void Awake()
        {
            _camera = Camera.main;   // Update에서 Find 계열 호출 금지 (TECH 22.1) — 여기서 1회 캐싱
            _bodyRenderer.sortingOrder = _bodySortingOrder;
            ApplyWeapon(0);
        }

        private void Update()
        {
            float angle = ReadAimAngleDegrees();
            UpdateBody(angle);
            UpdateGun(angle);
            HandleWeaponSwitchInput();
        }

        private float ReadAimAngleDegrees()
        {
            Mouse mouse = Mouse.current;
            if (_camera == null || mouse == null)
            {
                return 0f;
            }

            Vector2 mouseWorld = _camera.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector2 aim = mouseWorld - (Vector2)_gunPivot.position;
            return aim.sqrMagnitude < 1e-6f ? 0f : Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
        }

        private void UpdateBody(float angle)
        {
            Sprite[] sheet = PickSheet(angle, out bool flip);
            if (sheet == null || sheet.Length == 0)
            {
                return;
            }

            int frame = Mathf.FloorToInt(Time.time * FramesPerSecond) % sheet.Length;
            _bodyRenderer.sprite = sheet[frame];
            _bodyRenderer.flipX = flip;
        }

        /// <summary>조준각을 45° 8구간으로 나눠 5방향 시트에 매핑한다. 왼쪽 절반은 flipX로 커버.</summary>
        private Sprite[] PickSheet(float angle, out bool flip)
        {
            float abs = Mathf.Abs(angle);
            bool up = angle > 0f;

            if (abs <= 22.5f)
            {
                flip = false;
                return _side;
            }

            if (abs >= 157.5f)
            {
                flip = true;
                return _side;
            }

            if (abs <= 67.5f)
            {
                flip = false;
                return up ? _backDiag : _frontDiag;
            }

            if (abs < 112.5f)
            {
                flip = false;
                return up ? _back : _front;
            }

            flip = true;
            return up ? _backDiag : _frontDiag;
        }

        private void UpdateGun(float angle)
        {
            _gunPivot.localRotation = Quaternion.Euler(0f, 0f, angle);

            // 왼쪽 조준 시 총이 뒤집히지 않게 총열 축 기준으로 미러링.
            // 렌더러 flipY 대신 피벗 스케일을 뒤집어 그립 오프셋까지 함께 미러링한다.
            bool mirrored = Mathf.Abs(angle) > 90f;
            _gunPivot.localScale = new Vector3(1f, mirrored ? -1f : 1f, 1f);

            // 위쪽 조준이면 총이 어깨 뒤로 들어간다.
            bool gunBehindBody = angle > 30f && angle < 150f;
            _gunRenderer.sortingOrder = _bodySortingOrder + (gunBehindBody ? -1 : 1);
        }

        private void HandleWeaponSwitchInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.digit1Key.wasPressedThisFrame)
            {
                ApplyWeapon(0);
            }
            else if (keyboard.digit2Key.wasPressedThisFrame)
            {
                ApplyWeapon(1);
            }
            else if (keyboard.digit3Key.wasPressedThisFrame)
            {
                ApplyWeapon(2);
            }
        }

        private void ApplyWeapon(int index)
        {
            if (_weapons == null || _weapons.Length == 0 || index < 0 || index >= _weapons.Length)
            {
                return;
            }

            _weaponIndex = index;
            WeaponVisual weapon = _weapons[_weaponIndex];
            _gunRenderer.sprite = weapon.Sprite;
            _gunRenderer.transform.localPosition = weapon.GripOffset;
        }
    }
}
