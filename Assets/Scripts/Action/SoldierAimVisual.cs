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

            [Tooltip("위쪽 조준 시에도 항상 몸 앞에 그린다 — 권총처럼 짧아서 어깨 뒤 연출에 통째로 가려지는 무기용")]
            public bool AlwaysInFront;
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

        [Header("장전 모션")]
        [Tooltip("장전 진행률(0~1) → 총 회전(바퀴 수). 기본 곡선: 살짝 젖힘 → 한 바퀴 휙 → 정지(장전감) → 오버슛 후 조준각 복귀. 진행률 기반이라 끝나는 순간 스냅 없이 원래 각도로 돌아온다")]
        [SerializeField] private AnimationCurve _reloadSpinTurnsByProgress = DefaultReloadSpinCurve();

        [Tooltip("장전 중 총이 몸 쪽으로 당겨지는 최대 거리 (유닛)")]
        [Min(0f)]
        [SerializeField] private float _reloadPullDistance = 0.08f;

        [Tooltip("빈 탄창 조각이 배출되는 장전 진행률 시점")]
        [Range(0f, 1f)]
        [SerializeField] private float _magazineEjectProgress = 0.15f;

        [Tooltip("장전 진행 바의 머리 위 로컬 오프셋")]
        [SerializeField] private Vector2 _reloadBarOffset = new Vector2(0f, 0.95f);

        [Tooltip("장전 진행 바 크기 (유닛) — 테두리 0.02씩 포함")]
        [SerializeField] private Vector2 _reloadBarSize = new Vector2(0.7f, 0.1f);

        private const float MagazineDebrisLifetime = 0.7f;
        private const float MagazineDebrisGravity = 9f;

        /// <summary>발사 반동으로 총이 그립 쪽으로 밀리는 거리 (GunPivot 로컬 유닛).</summary>
        private const float RecoilKickDistanceUnits = 0.07f;

        /// <summary>반동 복귀 절반 수명 초 — 연사 시에도 총이 덜덜 떨리는 정도로만 유지된다.</summary>
        private const float RecoilHalfLifeSeconds = 0.04f;

        /// <summary>
        /// 발사 시 카메라가 조준 반대쪽으로 밀리는 거리 (월드 유닛).
        /// PPU 20 기준 1픽셀 — 픽셀 퍼펙트 스냅에 잘리지 않는 최소 체감 크기.
        /// </summary>
        private const float CameraKickDistanceUnits = 0.05f;

        private const float ReloadBarBorder = 0.04f;   // 배경 대비 채움 바의 상하좌우 여백 합

        private static Sprite _magazineDebrisSprite;   // 2x3px 런타임 생성 스프라이트 — 전 인스턴스 공유
        private static Sprite _whitePixelSprite;       // 진행 바용 1x1 흰색 스프라이트 — 전 인스턴스 공유

        private Camera _camera;
        private PlayerActionController _player;
        private int _weaponIndex;
        private int _gunSortingOrder;
        private float _flashElapsed = float.MaxValue;   // MaxValue = 비활성
        private Vector2 _gripOffset;                    // 현재 무기의 기본 그립 위치 (당김 모션의 기준)
        private bool _gunAlwaysInFront;                 // 현재 무기의 어깨 뒤 연출 제외 여부
        private float _recoilDistance;                  // 현재 반동 밀림 거리 — 0으로 지수 감쇠
        private bool _magazineEjectedThisReload;
        private SpriteRenderer _magazineDebris;
        private Vector2 _magazineDebrisVelocity;
        private float _magazineDebrisElapsed = float.MaxValue;
        private Transform _reloadBarRoot;
        private SpriteRenderer _reloadBarFill;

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

        private void OnDestroy()
        {
            if (_magazineDebris != null)
            {
                Destroy(_magazineDebris.gameObject);
            }
        }

        private void Update()
        {
            float angle = ReadAimAngleDegrees();
            if (!TryUpdateDashBody())
            {
                UpdateBody(angle);
            }

            float reloadProgress = ReadReloadProgress();
            UpdateGun(angle, reloadProgress);
            UpdateMagazineDebris(reloadProgress);
            UpdateReloadBar(reloadProgress);
            UpdateMuzzleFlash();
        }

        /// <summary>몸통 렌더러 — 피격 리액션(플래시) 같은 표현 레이어가 읽는다.</summary>
        public SpriteRenderer BodyRenderer => _bodyRenderer;

        private void OnProjectileFired()
        {
            _flashElapsed = 0f;

            // 발사 반동: 총은 그립 쪽으로 밀리고, 카메라는 조준 반대쪽으로 살짝 밀린다.
            // gunPivot의 right가 총열 방향이다 (Y 미러링은 right에 영향 없음).
            _recoilDistance = RecoilKickDistanceUnits;
            CameraShake.AddKick(-(Vector2)_gunPivot.right * CameraKickDistanceUnits);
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

        private void UpdateGun(float angle, float reloadProgress)
        {
            float spin = 0f;
            Vector2 pull = Vector2.zero;
            if (reloadProgress >= 0f)
            {
                spin = _reloadSpinTurnsByProgress.Evaluate(reloadProgress) * 360f;

                // 플립이 진행되는 앞 45% 동안 총을 몸 쪽으로 당겼다가 되돌린다
                pull = new Vector2(
                    -_reloadPullDistance
                    * Mathf.Sin(Mathf.PI * Mathf.Clamp01(reloadProgress / 0.45f)),
                    0f);
            }

            // 반동 밀림은 프레임마다 0으로 지수 감쇠한다 (프레임레이트 무관 곡선)
            _recoilDistance = CameraShakeMath.DecayKick(
                new Vector2(_recoilDistance, 0f), Time.deltaTime, RecoilHalfLifeSeconds).x;

            // 무기 배열이 없는 데모 리그에서는 수동 배치된 렌더러 위치를 건드리지 않는다
            if (_weapons != null && _weapons.Length > 0)
            {
                _gunRenderer.transform.localPosition =
                    _gripOffset + pull + new Vector2(-_recoilDistance, 0f);
            }

            _gunPivot.localRotation = Quaternion.Euler(0f, 0f, angle - spin);

            // 왼쪽 조준 시 총이 뒤집히지 않게 총열 축 기준으로 미러링.
            // 렌더러 flipY 대신 피벗 스케일을 뒤집어 그립 오프셋까지 함께 미러링한다.
            bool mirrored = Mathf.Abs(angle) > 90f;
            _gunPivot.localScale = new Vector3(1f, mirrored ? -1f : 1f, 1f);

            // 위쪽 조준이면 총이 어깨 뒤로 들어간다. (-2로 내려 화염(+1)도 몸 뒤에 머물게 한다)
            // 단 권총처럼 짧은 무기(AlwaysInFront)는 몸에 통째로 가려지므로 연출에서 제외한다.
            bool gunBehindBody =
                !_gunAlwaysInFront && angle > 30f && angle < 150f;
            _gunSortingOrder = _bodySortingOrder + (gunBehindBody ? -2 : 1);
            _gunRenderer.sortingOrder = _gunSortingOrder;
        }

        /// <summary>재장전 중이면 진행률(0~1), 아니면 -1. 새 재장전 시작 시 탄창 배출 상태를 초기화한다.</summary>
        private float ReadReloadProgress()
        {
            WeaponRuntime weapon = _player != null ? _player.Weapon : null;
            if (weapon == null || !weapon.IsReloading || weapon.Stats.ReloadTime <= 0f)
            {
                _magazineEjectedThisReload = false;
                return -1f;
            }

            return Mathf.Clamp01(weapon.ReloadElapsedTime / weapon.Stats.ReloadTime);
        }

        /// <summary>
        /// 기본 곡선: 0.08까지 살짝 뒤로 젖힘(예비 동작) → 0.38까지 빠르게 휙 돌리되
        /// 조준각보다 14° 모자란 '기울인 대기 자세'(0.96턴)에 멈춘다 — 총이 제자리가
        /// 아니므로 아직 장전 중임이 읽힌다. 0.85부터 스냅 복귀(오버슛 포함)해
        /// 1.0에서 정확히 1바퀴(=조준각)로 끝난다: 복귀 순간 = 발사 가능 순간.
        /// </summary>
        private static AnimationCurve DefaultReloadSpinCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.08f, -0.08f),
                new Keyframe(0.38f, 0.96f),
                new Keyframe(0.85f, 0.96f),
                new Keyframe(0.93f, 1.04f),
                new Keyframe(1f, 1f));
        }

        /// <summary>배출 시점을 지나면 빈 탄창 조각을 총 위치에서 떨어뜨린다 (표현 전용, 에셋 불필요).</summary>
        private void UpdateMagazineDebris(float reloadProgress)
        {
            if (reloadProgress >= _magazineEjectProgress && !_magazineEjectedThisReload)
            {
                _magazineEjectedThisReload = true;
                EjectMagazineDebris();
            }

            if (_magazineDebris == null || _magazineDebrisElapsed >= MagazineDebrisLifetime)
            {
                return;
            }

            _magazineDebrisElapsed += Time.deltaTime;
            if (_magazineDebrisElapsed >= MagazineDebrisLifetime)
            {
                _magazineDebris.enabled = false;
                return;
            }

            _magazineDebrisVelocity += Vector2.down * (MagazineDebrisGravity * Time.deltaTime);
            _magazineDebris.transform.position += (Vector3)(_magazineDebrisVelocity * Time.deltaTime);
            _magazineDebris.transform.Rotate(0f, 0f, 540f * Time.deltaTime);

            // 마지막 30% 구간에서 알파 페이드
            float life = _magazineDebrisElapsed / MagazineDebrisLifetime;
            Color color = _magazineDebris.color;
            color.a = life > 0.7f ? 1f - (life - 0.7f) / 0.3f : 1f;
            _magazineDebris.color = color;
        }

        private void EjectMagazineDebris()
        {
            if (_magazineDebris == null)
            {
                var debrisObject = new GameObject("ReloadMagazineDebris");
                debrisObject.transform.SetParent(null);
                _magazineDebris = debrisObject.AddComponent<SpriteRenderer>();
                _magazineDebris.sprite = GetMagazineDebrisSprite();
            }

            _magazineDebris.transform.position = _gunRenderer.transform.position;
            _magazineDebris.transform.rotation = Quaternion.identity;
            _magazineDebris.sortingOrder = _gunSortingOrder;
            _magazineDebris.color = Color.white;
            _magazineDebris.enabled = true;
            _magazineDebrisElapsed = 0f;

            // 아래로 떨어뜨리되 조준 반대쪽으로 살짝 튕겨서 배출감을 준다
            float aimZ = _gunPivot.eulerAngles.z;
            bool aimingLeft = aimZ > 90f && aimZ < 270f;
            _magazineDebrisVelocity = new Vector2(aimingLeft ? 0.6f : -0.6f, 1.6f);
        }

        /// <summary>재장전 중에만 머리 위에 진행 바를 표시한다 (건전식). 완료·중단 시 즉시 숨긴다.</summary>
        private void UpdateReloadBar(float reloadProgress)
        {
            if (reloadProgress < 0f)
            {
                if (_reloadBarRoot != null && _reloadBarRoot.gameObject.activeSelf)
                {
                    _reloadBarRoot.gameObject.SetActive(false);
                }

                return;
            }

            if (_reloadBarRoot == null)
            {
                CreateReloadBar();
            }

            _reloadBarRoot.gameObject.SetActive(true);
            _reloadBarRoot.localPosition = _reloadBarOffset;
            _reloadBarRoot.localScale = new Vector3(_reloadBarSize.x, _reloadBarSize.y, 1f);

            // 채움 바는 왼쪽 고정 기준으로 진행률만큼 늘어난다 (테두리 유지)
            float fillMaxWidth = Mathf.Max(0f, _reloadBarSize.x - ReloadBarBorder);
            float fillWidth = fillMaxWidth * reloadProgress;
            _reloadBarFill.transform.localPosition = new Vector3(
                (-fillMaxWidth + fillWidth) * 0.5f / _reloadBarSize.x, 0f, 0f);
            _reloadBarFill.transform.localScale = new Vector3(
                fillWidth / _reloadBarSize.x,
                Mathf.Max(0f, _reloadBarSize.y - ReloadBarBorder) / _reloadBarSize.y,
                1f);
        }

        private void CreateReloadBar()
        {
            var rootObject = new GameObject("ReloadProgressBar");
            _reloadBarRoot = rootObject.transform;
            _reloadBarRoot.SetParent(transform, worldPositionStays: false);

            var background = rootObject.AddComponent<SpriteRenderer>();
            background.sprite = GetWhitePixelSprite();
            background.color = new Color32(26, 28, 44, 220);
            background.sortingOrder = _bodySortingOrder + 3;

            var fillObject = new GameObject("Fill");
            fillObject.transform.SetParent(_reloadBarRoot, worldPositionStays: false);
            _reloadBarFill = fillObject.AddComponent<SpriteRenderer>();
            _reloadBarFill.sprite = GetWhitePixelSprite();
            _reloadBarFill.color = Color.white;
            _reloadBarFill.sortingOrder = _bodySortingOrder + 4;
        }

        private static Sprite GetWhitePixelSprite()
        {
            if (_whitePixelSprite != null)
            {
                return _whitePixelSprite;
            }

            var texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            texture.SetPixels32(new[] { new Color32(255, 255, 255, 255) });
            texture.Apply();

            // PPU 1 → 스프라이트 기본 크기 1x1 유닛, 부모 스케일로 바 크기를 만든다
            _whitePixelSprite = Sprite.Create(
                texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 1f);
            return _whitePixelSprite;
        }

        private static Sprite GetMagazineDebrisSprite()
        {
            if (_magazineDebrisSprite != null)
            {
                return _magazineDebrisSprite;
            }

            var texture = new Texture2D(2, 3, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point
            };
            var gunmetal = new Color32(52, 58, 68, 255);
            texture.SetPixels32(new[] { gunmetal, gunmetal, gunmetal, gunmetal, gunmetal, gunmetal });
            texture.Apply();
            _magazineDebrisSprite = Sprite.Create(
                texture, new Rect(0f, 0f, 2f, 3f), new Vector2(0.5f, 0.5f), 20f);
            return _magazineDebrisSprite;
        }

        private const float MuzzleLightPeakIntensity = 1.5f;
        private const float MuzzleLightOuterRadius = 2.6f;
        private static readonly Color MuzzleLightColor = new Color(1f, 0.77f, 0.42f);   // 따뜻한 화염색

        private UnityEngine.Rendering.Universal.Light2D _muzzleLight;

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

            float flashDuration = _muzzleFlashFrames.Length * _muzzleFlashFrameSeconds;
            if (_flashElapsed >= flashDuration)
            {
                _muzzleFlashRenderer.enabled = false;
                if (_muzzleLight != null)
                {
                    _muzzleLight.intensity = 0f;
                }

                return;
            }

            int frame = Mathf.FloorToInt(_flashElapsed / _muzzleFlashFrameSeconds);
            _muzzleFlashRenderer.sprite = _muzzleFlashFrames[frame];
            _muzzleFlashRenderer.sortingOrder = _gunSortingOrder + 1;
            _muzzleFlashRenderer.enabled = true;

            // 총구 발광: 화염 렌더러 위치에 붙어 화염과 함께 감쇠한다 (라이팅 패스)
            if (_muzzleLight == null)
            {
                _muzzleLight = DynamicLight2D.CreatePoint(
                    _muzzleFlashRenderer.transform, "MuzzleLight",
                    MuzzleLightColor, MuzzleLightOuterRadius);
            }

            _muzzleLight.intensity =
                MuzzleLightPeakIntensity * (1f - _flashElapsed / flashDuration);

            _flashElapsed += Time.deltaTime;
        }

        /// <summary>
        /// Synchronizes the temporary debug Sprite with the authoritative weapon ID.
        /// Keyboard input remains owned by ActionBattleController.
        /// </summary>
        public bool TryApplyDebugWeapon(string weaponId)
        {
            int index;
            if (string.Equals(weaponId, StandardWeaponIds.Sniper, StringComparison.Ordinal))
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
            else if (string.Equals(weaponId, StandardWeaponIds.Shotgun, StringComparison.Ordinal))
            {
                index = 3;
            }
            else if (string.Equals(
                         weaponId,
                         StandardWeaponIds.GrenadeLauncher,
                         StringComparison.Ordinal))
            {
                index = 4;
            }
            else if (string.Equals(weaponId, StandardWeaponIds.Handgun, StringComparison.Ordinal))
            {
                index = 5;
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
            _gunAlwaysInFront = weapon.AlwaysInFront;
            _gripOffset = weapon.GripOffset;
            _gunRenderer.transform.localPosition = weapon.GripOffset;
            if (_muzzleFlashRenderer != null)
            {
                _muzzleFlashRenderer.transform.localPosition = weapon.MuzzleOffset;
            }
        }
    }
}
