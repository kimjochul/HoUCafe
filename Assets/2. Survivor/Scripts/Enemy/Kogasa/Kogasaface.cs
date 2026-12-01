using System.Collections;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 Face들(SunnyFace, LunaFace, StarFace)의 공통 부모.
///
/// 셋이 다른 건 이동 방식과 패턴뿐이다. 나머지는 전부 여기 있다.
///   - 어떤 패턴을 쏠지: 코가사의 페이즈(VamKogasa.Stage) 번호와 같은 번호를 쏜다.
///     다음 페이즈로 넘어가기 전까지 같은 패턴을 쉬지 않고 쏜다.
///   - 언제 쏘지 않을지: 코가사가 쉬는 중이거나 꺼져 있거나 죽었으면(FacesMayFire가 false) 멈춘다.
///     이동은 계속한다. 다시 쏠 수 있게 되면 startDelay 뒤에 새 페이즈의 패턴으로 시작한다.
///   - 기절: 체력이 다 까이면 stunTime 동안 그 자리에 쓰러져 있다. 사라지지 않는다.
///     움직이지도 쏘지도 않고, 닿아도 피가 안 까인다(DamageOnTouch를 끈다).
///     stunSprite를 넣어 두면 쓰러진 동안 그 스프라이트로 바뀐다.
///     콜라이더는 그대로 둔다. 플레이어의 자동 유도탄이 쓰러진 Face를 노리고 날아와
///     맞아 주는 미끼 노릇을 한다. 체력이 0이라 맞아도 더 깎이지는 않는다.
///     시간이 지나면 체력을 다 채우고 일어난다.
///
/// 자식이 채울 것
///   Move              : 매 프레임 이동
///   Pattern(index)    : index번 패턴. 끝없이 도는 루프를 돌려준다
///   ReleaseHeldBullets: 사격을 멈출 때 세워 둔 탄을 치운다. 세워 두는 탄이 없으면 안 채워도 된다
///
/// 잡몹처럼 Mob을 옆에 붙여 쓴다. 상속이 아니라 컴포넌트다.
/// 체력(Max Health)은 Mob이 넣는다. Mob 설정은 이렇게 둔다.
///   Move Speed 0         : 이동은 여기 Move가 한다. Enemy가 같이 끌고 가면 안 된다
///   Exp Gem Prefab 비움  : 기절할 때마다 젬이 떨어지면 안 된다
/// Despawn On Death는 Awake에서 코드로 끈다. 인스펙터에서 깜빡해도 사라지지 않는다.
///
/// 닿았을 때 피가 까이게 하려면 DamageOnTouch를 같이 붙인다.
/// </summary>
[RequireComponent(typeof(Mob))]
public abstract class KogasaFace : MonoBehaviour
{
    /// <summary>Face마다 패턴 수. 코가사 페이즈 수와 맞춘다.</summary>
    protected const int PatternCount = 5;

    [Header("기절")]
    [Tooltip("체력이 다 까이면 이만큼(초) 기절해 있다가 체력을 다 채우고 일어난다.")]
    [SerializeField] private float stunTime = 60f;

    [Tooltip("쓰러진 동안 보여 줄 스프라이트. 일어나면 원래 스프라이트로 돌아간다. 비우면 바꾸지 않는다.")]
    [SerializeField] private Sprite stunSprite;

    [Header("패턴")]
    [Tooltip("쏘기 시작할 때마다(처음, 페이즈가 바뀐 뒤, 기절에서 깬 뒤) 이만큼 기다렸다 쏜다. " +
             "바로 쏘면 피할 틈이 없다.")]
    [SerializeField] private float startDelay = 1.5f;

    [Header("테스트")]
    [Tooltip("켜면 코가사와 상관없이 아래 Test Pattern을 쏜다. 코가사 없이 혼자 놓고 시험할 때 쓴다.")]
    [SerializeField] private bool ignoreKogasa;

    [Tooltip("Ignore Kogasa를 켰을 때 쏠 패턴 번호.")]
    [Range(0, PatternCount - 1)]
    [SerializeField] private int testPattern;

    private Mob _enemy;
    private Health _health;
    private DamageOnTouch[] _touchDamage;

    private SpriteRenderer _body;       // 스프라이트를 바꿔 낄 몸통. Enemy가 좌우를 뒤집는 것과 같은 것이다
    private Animator _animator;         // 있으면 쓰러진 동안 멈춘다. 안 그러면 매 프레임 스프라이트를 되돌려 놓는다
    private Sprite _normalSprite;       // 쓰러지기 직전 스프라이트. 일어날 때 되돌린다

    private int _firingPattern = -1;    // 지금 쏘고 있는 패턴 번호. -1이면 안 쏘는 중
    private bool _stunned;
    private float _stunEnd;

    /// <summary>플레이어 자리. 없으면 자기 자리.</summary>
    protected Vector2 PlayerPosition => BossAim.PlayerPosition(transform.position);

    // ───────────────────────── 자식이 채울 것 ─────────────────────────

    protected abstract void Move();

    protected abstract IEnumerator Pattern(int index);

    protected virtual void ReleaseHeldBullets() { }

    // ───────────────────────── 수명 ─────────────────────────

    protected virtual void Awake()
    {
        // 체력은 Enemy.Awake가 넣는다. 여기서는 읽기만 한다.
        // Awake 순서가 정해져 있지 않아도 괜찮다. 체력을 처음 보는 건 Update라 그때는 다 끝나 있다.
        _enemy = GetComponent<Mob>();
        _health = GetComponent<Health>();

        // 체력이 0이 되면 Mob이 오브젝트를 치워 버린다. 기절해서 남아 있어야 하니 여기서 끈다.
        // Mob이 사라질지 정하는 건 죽는 순간이라, Awake 순서와 상관없이 늦지 않다.
        _enemy.DespawnOnDeath = false;

        _touchDamage = GetComponentsInChildren<DamageOnTouch>(true);

        _body = GetComponentInChildren<SpriteRenderer>();
        _animator = GetComponentInChildren<Animator>();
    }

    protected virtual void OnEnable() => _firingPattern = -1;

    // 스크립트만 꺼서는 코루틴이 멈추지 않는다
    protected virtual void OnDisable() => StopFiring();

    /// <summary>
    /// 기절 → 쏠 패턴 → 이동 순으로 본다.
    /// 쏘는 건 코루틴이지만 켜고 끄는 판단은 여기서 한다.
    /// 기절 시계를 코루틴으로 두면 사격을 멈출 때 StopAllCoroutines에 같이 죽는다.
    ///
    /// 자식은 Update를 따로 만들지 않는다. 만들면 이게 가려져 기절도 사격 제어도 멈춘다.
    /// 이동은 Move를 채우면 여기서 불러 준다.
    /// </summary>
    protected void Update()
    {
        if (_stunned)
        {
            if (Time.time < _stunEnd) return;

            WakeUp();
        }
        else if (_health.IsDead)
        {
            Stun();
            return;
        }

        // 쏴야 할 패턴이 바뀌면(쉬기 시작, 쉬기 끝, 페이즈 넘어감) 하던 걸 끊고 새로 시작한다
        int wanted = WantedPattern();

        if (wanted != _firingPattern)
        {
            StopFiring();
            if (wanted >= 0) StartFiring(wanted);
        }

        Move();
    }

    // ───────────────────────── 기절 ─────────────────────────

    private void Stun()
    {
        _stunned = true;
        _stunEnd = Time.time + stunTime;

        StopFiring();

        // 콜라이더는 켜 둔다. 유도탄이 노리고 와서 맞아야 한다.
        // 대신 닿아도 피가 안 까이게 접촉 대미지만 끈다.
        SetTouchDamage(false);
        SetStunLook(true);
    }

    private void WakeUp()
    {
        _stunned = false;

        // Enemy의 Max Health로 다시 채운다. 죽은 상태도 같이 풀린다.
        _enemy.Revive();

        SetTouchDamage(true);
        SetStunLook(false);
    }

    /// <summary>
    /// 쓰러진 모습으로 바꾸거나 되돌린다. stunSprite를 비워 두면 아무것도 안 한다.
    ///
    /// 원래 스프라이트는 프리팹에서 읽지 않고 쓰러지는 순간의 것을 기억한다.
    /// 애니메이션이 돌고 있었다면 그 순간의 프레임으로 돌아가고, 곧 애니메이터가 이어받는다.
    /// </summary>
    private void SetStunLook(bool stunned)
    {
        if (stunSprite == null || _body == null) return;

        if (stunned)
        {
            _normalSprite = _body.sprite;
            _body.sprite = stunSprite;
        }
        else
        {
            _body.sprite = _normalSprite;
        }

        if (_animator != null) _animator.enabled = !stunned;
    }

    private void SetTouchDamage(bool on)
    {
        foreach (DamageOnTouch touch in _touchDamage) touch.enabled = on;
    }

    // ───────────────────────── 사격 ─────────────────────────

    /// <summary>
    /// 지금 쏴야 할 패턴 번호. 쏘면 안 되면 -1.
    /// 페이즈가 패턴 수보다 많아지면 마지막 패턴을 계속 쏜다.
    /// </summary>
    private int WantedPattern()
    {
        if (ignoreKogasa) return Mathf.Clamp(testPattern, 0, PatternCount - 1);
        if (!VamKogasa.FacesMayFire) return -1;

        return Mathf.Clamp(VamKogasa.Stage, 0, PatternCount - 1);
    }

    private void StartFiring(int pattern)
    {
        _firingPattern = pattern;
        StartCoroutine(Fire(pattern));
    }

    /// <summary>
    /// 사격을 멈춘다. 세워 둔 탄은 수명이 멈춰 있어 명령을 못 받으면
    /// 그 자리에 영원히 남으니 자식에게 치우게 한다.
    /// </summary>
    private void StopFiring()
    {
        _firingPattern = -1;
        StopAllCoroutines();
        ReleaseHeldBullets();
    }

    /// <summary>startDelay를 기다렸다가 그 패턴을 끝없이 쏜다. 끝내는 건 Update다.</summary>
    private IEnumerator Fire(int pattern)
    {
        yield return new WaitForSeconds(startDelay);
        yield return Pattern(pattern);
    }
}