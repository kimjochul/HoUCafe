using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D), typeof(PlayerBuffs), typeof(PlayerSkill))]
[RequireComponent(typeof(PlayerLife))]
public class VamPlayer : MonoBehaviour
{
    private static readonly int IsWalk = Animator.StringToHash("isWalk");
    private static readonly int HitTrigger = Animator.StringToHash("Hit");
    private static readonly int DeadTrigger = Animator.StringToHash("Dead");

    [Tooltip("초당 이동 거리(월드 단위).")]
    [SerializeField] private float moveSpeed = 5f;

    private Rigidbody2D _rigidbody2D;
    private PlayerBuffs _buffs;
    private PlayerSkill _skill;
    private PlayerLife _life;
    private bool _dead;
    private SpriteRenderer _spriteRenderer;
    private Animator _animator;
    private CinemachineCamera _cinemachineCamera;
    private CinemachineConfiner2D _confiner;

    private Keyboard _keyboard;
    private Mouse _mouse;

    private Vector2 _inputVec;

    // 휠이 정한 목표 시야. 렌즈는 이걸 따라간다. 바로 대입하면 한 칸씩 튄다.
    private float _zoomTarget;

    // 휠 확대·축소가 잠겨 있을 때의 시야. 시작할 때 렌즈 크기.
    private float _defaultZoom;

    // 장판이 이번 물리 스텝에만 걸어 두는 감속. 매 스텝 1로 되돌아간다.
    private float _speedMultiplier = 1f;

    private void Awake()
    {
        _rigidbody2D = GetComponent<Rigidbody2D>();
        _buffs = GetComponent<PlayerBuffs>();
        _skill = GetComponent<PlayerSkill>();
        _life = GetComponent<PlayerLife>();
        _spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        _animator = GetComponentInChildren<Animator>();
        _cinemachineCamera = GetComponentInChildren<CinemachineCamera>();
        _confiner = _cinemachineCamera.GetComponent<CinemachineConfiner2D>();
        _zoomTarget = Mathf.Clamp(_cinemachineCamera.Lens.OrthographicSize, 5f, 9.5f);
        _defaultZoom = _zoomTarget;

        _keyboard = Keyboard.current;
        _mouse = Mouse.current;
    }

    private void OnEnable()
    {
        _life.OnHit += PlayHit;
        _life.OnDied += PlayDead;
    }

    private void OnDisable()
    {
        _life.OnHit -= PlayHit;
        _life.OnDied -= PlayDead;
    }

    private void PlayHit() => _animator.SetTrigger(HitTrigger);

    // 죽으면 게임 오버로 시간이 0이 된다. 애니메이터가 시간을 따르면 죽는 모션이 첫 프레임에서 멈추니
    // 실제 시간으로 돌게 바꾼다. 다시하기는 씬을 새로 여니 되돌릴 필요가 없다.
    private void PlayDead()
    {
        _dead = true;
        _inputVec = Vector2.zero;

        _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        _animator.speed = 1f;
        _animator.SetBool(IsWalk, false);
        _animator.SetTrigger(DeadTrigger);
    }

    /// <summary>
    /// 이번 한 스텝만 느려진다. 밟고 있는 동안 장판이 매 스텝 불러 준다.
    /// 아무도 안 불러 주면 저절로 원래 속도가 되므로 해제할 자리가 없다.
    /// </summary>
    public void ApplySlow(float multiplier)
    {
        if (multiplier < _speedMultiplier) _speedMultiplier = multiplier;
    }

    private void Update()
    {
        // 죽은 뒤에는 움직이지도, 걷기 애니메이션을 켜지도 않는다
        if (_dead) return;

        // 룰렛 벌칙으로 묶여 있으면 움직이지 못한다
        if (_buffs.IsFrozen)
        {
            _inputVec = Vector2.zero;
        }
        else
        {
            _inputVec.x = (_keyboard.dKey.isPressed ? 1f : 0f) - (_keyboard.aKey.isPressed ? 1f : 0f);
            _inputVec.y = (_keyboard.wKey.isPressed ? 1f : 0f) - (_keyboard.sKey.isPressed ? 1f : 0f);
        }

        _animator.SetBool(IsWalk, _inputVec.sqrMagnitude > 0f);

        // 시간 느리게 중에도 플레이어 애니메이션은 원래 속도
        _animator.speed = GameTime.PlayerScale;

        // 휠 확대·축소는 스킬을 얻은 뒤에만 된다(PlayerSkill).
        // 휠 값은 윈도우 120, 트랙패드 연속값이라 크기를 못 믿는다. 부호만 쓴다.
        // 최대 9.5. 16:9에서 9.56을 넘기면 화면 가로가 맵 가로(34)보다 넓어져
        // Confiner가 가둘 수가 없다. 맵을 넓히면 이 값도 같이 올릴 수 있다.
        float scroll = _mouse.scroll.ReadValue().y;
        if (scroll != 0f && _skill.ZoomUnlocked)
            _zoomTarget = Mathf.Clamp(_zoomTarget - Mathf.Sign(scroll) * 0.5f, 5f, 9.5f);

        // 카메라 확대 벌칙이 걸려 있으면 그 크기가 이긴다. 풀리면 원래 시야로 돌아간다.
        float forced = _buffs.ForcedLensSize;
        float target = forced > 0f ? forced : (_skill.ZoomUnlocked ? _zoomTarget : _defaultZoom);

        float size = _cinemachineCamera.Lens.OrthographicSize;
        if (Mathf.Approximately(size, target)) return;

        // 초당 4씩 목표를 따라간다. 한 칸(0.5)에 0.125초.
        // unscaledDeltaTime이라 증강창이 열려 timeScale이 0이어도 움직인다.
        _cinemachineCamera.Lens.OrthographicSize =
            Mathf.MoveTowards(size, target, 4f * Time.unscaledDeltaTime);

        // Confiner는 렌즈 크기로 가둘 영역을 미리 구워 둔다.
        // 크기가 바뀌면 알려줘야 다시 굽는다. 안 하면 넓어진 화면이 그냥 벽을 뚫는다.
        _confiner.InvalidateLensCache();
    }

    private void FixedUpdate()
    {
        // 보스전 경계는 벽 콜라이더가 막는다. 여기서 좌표를 자르지 않는다.
        // 플레이어 시간으로 움직인다. 시간 느리게가 걸려도 플레이어는 원래 속도다.
        // 룰렛 벌칙(이동 속도 증가)은 장판 감속과 곱해진다.
        float speed = moveSpeed * _speedMultiplier * _buffs.SpeedMultiplier;
        Vector2 nextVec = _inputVec.normalized * (speed * GameTime.PlayerFixedDelta);
        _rigidbody2D.MovePosition(_rigidbody2D.position + nextVec);

        // 트리거 콜백은 물리 연산 뒤에 돈다. 여기서 비워 두면
        // 아직 밟고 있는 장판이 곧바로 다시 채워 넣는다.
        _speedMultiplier = 1f;
    }

    private void LateUpdate()
    {
        if (!_dead && _inputVec.x != 0f)
            _spriteRenderer.flipX = _inputVec.x < 0f;
    }
}