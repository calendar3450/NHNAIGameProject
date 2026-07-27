using System;
using Game.Weapons;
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

            [Tooltip("총구 위치 (GunPivot 로컬) — 발사점·총구 화염이 여기에 붙는다")]
            public Vector2 MuzzleOffset;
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
        [SerializeField] private Sprite[] _dashFront;
        [SerializeField] private Sprite[] _dashBack;
        [SerializeField] private Sprite[] _dashSide;
        [SerializeField] private Sprite[] _dashFrontDiag;
        [SerializeField] private Sprite[] _dashBackDiag;
        [SerializeField] private WeaponVisual[] _weapons;
        [SerializeField] private int _bodySortingOrder = 10;

        [Tooltip("총구 화염 렌더러 — GunPivot 아래 Muzzle 자식에 붙는다. 발사점(_firePoint)도 같은 Transform을 쓴다")]
        [SerializeField] private SpriteRenderer _muzzleFlashRenderer;
        [SerializeField] private Sprite[] _muzzleFlashFrames;

        [Min(0.01f)]
        [SerializeField] private float _muzzleFlashFrameSeconds = 0.04f;

        private Camera _camera;
        private PlayerActionController _player;
        private int _weaponIndex;
        private int _gunSortingOrder;
        private float _flashElapsed = float.MaxValue;   // MaxValue = 비활성

        private void Awake()
        {
            _camera = Camera.main;   // Update에서 Find 계열 호출 금지 (TECH 22.1) — 여기서 1회 캐싱
            _player = GetComponentInParent<PlayerActionController>();
            _bodyRenderer.sortingOrder = _bodySortingOrder;
            if (_muzzleFlashRenderer != null)
            {
                _muzzleFlashRenderer.enabled = false;
            }

            ApplyWeapon(0);
        }

        private void OnEnable()
        {
            if (_player != null)
            {
                _player.ProjectileFired += OnProjectileFired;
            }
        }

        private void OnDisable()
        {
            if (_player != null)
            {
                _player.ProjectileFired -= OnProjectileFired;
            }
        }

        private void Update()
        {
            float angle = ReadAimAngleDegrees();
            if (!TryUpdateDashBody())
            {
                UpdateBody(angle);
            }

            UpdateGun(angle);
            UpdateMuzzleFlash();
        }

        private void OnProjectileFired()
        {
            _flashElapsed = 0f;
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
            Sprite[] sheet = PickSheet(angle, _front, _back, _side, _frontDiag, _backDiag, out bool flip);
            if (sheet == null || sheet.Length == 0)
            {
                return;
            }

            int frame = Mathf.FloorToInt(Time.time * FramesPerSecond) % sheet.Length;
            _bodyRenderer.sprite = sheet[frame];
            _bodyRenderer.flipX = flip;
        }

        /// <summary>대시 중이면 대시 '이동 방향' 기준으로 대시 시트를 진행률에 맞춰 재생한다. 처리했으면 true.</summary>
        private bool TryUpdateDashBody()
        {
            if (_player == null || !_player.Dash.IsDashing)
            {
                return false;
            }

            Vector2 direction = _player.Dash.DashDirection;
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            Sprite[] sheet = PickSheet(angle, _dashFront, _dashBack, _dashSide, _dashFrontDiag, _dashBackDiag, out bool flip);
            if (sheet == null || sheet.Length == 0)
            {
                return false;   // 대시 시트 미장착 리그에서는 idle 표시로 폴백
            }

            int frame = Mathf.Min(Mathf.FloorToInt(_player.Dash.DashProgress * sheet.Length), sheet.Length - 1);
            _bodyRenderer.sprite = sheet[frame];
            _bodyRenderer.flipX = flip;
            return true;
        }

        /// <summary>각도를 45° 8구간으로 나눠 5방향 시트에 매핑한다. 왼쪽 절반은 flipX로 커버.</summary>
        private static Sprite[] PickSheet(
            float angle,
            Sprite[] front, Sprite[] back, Sprite[] side, Sprite[] frontDiag, Sprite[] backDiag,
            out bool flip)
        {
            float abs = Mathf.Abs(angle);
            bool up = angle > 0f;

            if (abs <= 22.5f)
            {
                flip = false;
                return side;
            }

            if (abs >= 157.5f)
            {
                flip = true;
                return side;
            }

            if (abs <= 67.5f)
            {
                flip = false;
                return up ? backDiag : frontDiag;
            }

            if (abs < 112.5f)
            {
                flip = false;
                return up ? back : front;
            }

            flip = true;
            return up ? backDiag : frontDiag;
        }

        private void UpdateGun(float angle)
        {
            _gunPivot.localRotation = Quaternion.Euler(0f, 0f, angle);

            // 왼쪽 조준 시 총이 뒤집히지 않게 총열 축 기준으로 미러링.
            // 렌더러 flipY 대신 피벗 스케일을 뒤집어 그립 오프셋까지 함께 미러링한다.
            bool mirrored = Mathf.Abs(angle) > 90f;
            _gunPivot.localScale = new Vector3(1f, mirrored ? -1f : 1f, 1f);

            // 위쪽 조준이면 총이 어깨 뒤로 들어간다. (-2로 내려 화염(+1)도 몸 뒤에 머물게 한다)
            bool gunBehindBody = angle > 30f && angle < 150f;
            _gunSortingOrder = _bodySortingOrder + (gunBehindBody ? -2 : 1);
            _gunRenderer.sortingOrder = _gunSortingOrder;
        }

        private void UpdateMuzzleFlash()
        {
            if (_muzzleFlashRenderer == null || _muzzleFlashFrames == null || _muzzleFlashFrames.Length == 0)
            {
                return;
            }

            // 독립 데모 리그(PlayerActionController 없음)에서는 좌클릭으로 화염을 확인한다.
            if (_player == null)
            {
                Mouse mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    _flashElapsed = 0f;
                }
            }

            if (_flashElapsed >= _muzzleFlashFrames.Length * _muzzleFlashFrameSeconds)
            {
                _muzzleFlashRenderer.enabled = false;
                return;
            }

            int frame = Mathf.FloorToInt(_flashElapsed / _muzzleFlashFrameSeconds);
            _muzzleFlashRenderer.sprite = _muzzleFlashFrames[frame];
            _muzzleFlashRenderer.sortingOrder = _gunSortingOrder + 1;
            _muzzleFlashRenderer.enabled = true;
            _flashElapsed += Time.deltaTime;
        }

        /// <summary>
        /// Synchronizes the temporary debug Sprite with the authoritative weapon ID.
        /// Keyboard input remains owned by ActionBattleController.
        /// </summary>
        public bool TryApplyDebugWeapon(string weaponId)
        {
            int index;
            if (string.Equals(weaponId, StandardWeaponIds.Pistol, StringComparison.Ordinal))
            {
                index = 0;
            }
            else if (string.Equals(weaponId, StandardWeaponIds.Rifle, StringComparison.Ordinal))
            {
                index = 1;
            }
            else if (string.Equals(
                         weaponId,
                         StandardWeaponIds.Flamethrower,
                         StringComparison.Ordinal))
            {
                index = 2;
            }
            else
            {
                return false;
            }

            if (_weapons == null || index >= _weapons.Length)
            {
                return false;
            }

            ApplyWeapon(index);
            return true;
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
            if (_muzzleFlashRenderer != null)
            {
                _muzzleFlashRenderer.transform.localPosition = weapon.MuzzleOffset;
            }
        }
    }
}
