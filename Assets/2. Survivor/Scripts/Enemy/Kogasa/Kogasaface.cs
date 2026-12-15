using System.Collections;
using UnityEngine;

/// <summary>
/// 코가사전에 같이 나오는 Face들(SunnyFace, LunaFace, StarFace)의 공통 부모.
///
/// Face마다 패턴은 딱 하나다. 셋이 다른 건 이동 방식과 그 패턴뿐이고, 나머지는 전부 여기 있다.
///   - 언제 쏠지: 코가사가 싸우는 중(VamKogasa.FacesMayFire)이면 startDelay 뒤에 패턴을 시작해 끝없이 쏜다.
///     코가사가 쉬는 중이거나 꺼져 있거나 죽었으면 멈춘다. 이동은 계속한다.
///   - 쓰러짐: 체력이 다 까이면 제가 쏜 탄이 전부 부서지고, stunTime 동안 그 자리에 쓰러져 있다.
///     움직이지도 쏘지도 않고, 닿아도 피가 안 까인다(DamageOnTouch를 끈다).
///     stunSprite를 넣어 두면 쓰러진 동안 그 스프라이트로 바뀐다.
///     콜라이더는 그대로 둔다. 플레이어의 자동 유도탄이 쓰러진 Face를 노리고 날아와
///     맞아 주는 미끼 노릇을 한다. 체력이 0이라 맞아도 더 깎이지는 않는다.
///     쓰러지는 순간 보스가 잡힐 때와 같은 이펙트(catchEffect)가 덮인다.
///     시간이 지나면 그 이펙트를 거꾸로 돌려 풀려나는 모습을 보여 준 뒤,
///     체력을 다 채우고 일어나 패턴을 처음부터 다시 쓴다.
///   - 멈출 때(쓰러짐, 코가사가 쉼, 치워짐) 제가 쏜 탄을 치운다. 다른 Face의 탄은 건드리지 않는다.
///   - 등장: 불려 나오면 그 자리에서 spawnEffect가 먼저 돌고, appearDelay 뒤(번쩍하는 순간)에 몸이 보인다.
///     그 전까지는 투명하고 콜라이더가 꺼져 있어 맞지도 닿지도 않고, 움직이지도 쏘지도 않는다.
///   - 퇴장: 코가사가 페이즈를 넘기거나 죽어 Vanish를 부르면 그 자리에 vanishEffect를 틀고 사라진다.
///
/// 자식이 채울 것
///   Move    : 매 프레임 이동
///   Pattern : 패턴. 끝없이 도는 루프를 돌려준다
/// 자식은 탄을 꺼낼 때마다 Own으로 제 탄이라고 표시한다. 그래야 멈출 때 같이 치워진다.
///
/// 잡몹처럼 Mob을 옆에 붙여 쓴다. 상속이 아니라 컴포넌트다.
/// 체력(Max Health)은 Mob이 넣는다. Mob 설정은 이렇게 둔다.
///   Move Speed 0         : 이동은 여기 Move가 한다. Enemy가 같이 끌고 가면 안 된다
///   Exp Gem Prefab 비움  : 쓰러질 때마다 젬이 떨어지면 안 된다
/// Despawn On Death는 Awake에서 코드로 끈다. 인스펙터에서 깜빡해도 사라지지 않는다.
///
/// 닿았을 때 피가 까이게 하려면 DamageOnTouch를 같이 붙인다.
/// </summary>
[RequireComponent(typeof(Mob))]
public abstract class KogasaFace : MonoBehaviour
{
    [Header("등장")]
    [Tooltip("불려 나올 때 그 자리에서 먼저 틀 이펙트. 보스 등장 이펙트와 같은 것을 넣는다. 비우면 바로 나타난다.")]
    [SerializeField] private GameObject spawnEffect;

    [Tooltip("등장 이펙트 전체 길이(초). 스스로 꺼지지 않는 이펙트는 이 시간이 지나면 거둔다.")]
    [Min(0f)]
    [SerializeField] private float spawnEffectSeconds = 1.5f;

    [Tooltip("이펙트를 튼 뒤 이만큼(초) 지나 몸이 나타난다. 이펙트가 번쩍하는 순간에 맞춘다.")]
    [Min(0f)]
    [SerializeField] private float appearDelay = 1f;

    [Header("쓰러짐")]
    [Tooltip("체력이 다 까이면 이만큼(초) 쓰러져 있다가 체력을 다 채우고 일어난다.")]
    [SerializeField] private float stunTime = 10f;

    [Tooltip("쓰러진 동안 보여 줄 스프라이트. 일어나면 원래 스프라이트로 돌아간다. 비우면 바꾸지 않는다.")]
    [SerializeField] private Sprite stunSprite;

    [Tooltip("쓰러질 때 덮을 잡히는 이펙트. BossCatchEffect가 붙은, 프리팹 안의 꺼 둔 자식을 넣는다. " +
             "일어날 때 거꾸로 돈다. 비우면 이펙트 없이 쓰러지고 일어난다.")]
    [SerializeField] private BossCatchEffect catchEffect;

    [Tooltip("멈출 때 제 탄이 사라지는 자리마다 틀 이펙트. 비우면 그냥 사라진다.")]
    [SerializeField] private GameObject bulletBreakEffect;

    [Header("퇴장")]
    [Tooltip("코가사가 이 Face를 거둘 때(페이즈를 넘기거나 죽을 때) 그 자리에 틀 이펙트(Boss Down). 비우면 그냥 사라진다.")]
    [SerializeField] private GameObject vanishEffect;

    [Tooltip("퇴장 이펙트 길이(초). 끝나면 이펙트를 거둔다.")]
    [Min(0f)]
    [SerializeField] private float vanishEffectSeconds = 1.5f;

    [Header("패턴")]
    [Tooltip("쏘기 시작할 때마다(처음, 코가사가 쉬고 난 뒤, 일어난 뒤) 이만큼 기다렸다 쏜다. " +
             "바로 쏘면 피할 틈이 없다.")]
    [SerializeField] private float startDelay = 1.5f;

    [Header("테스트")]
    [Tooltip("켜면 코가사와 상관없이 쏜다. 코가사 없이 혼자 놓고 시험할 때 쓴다.")]
    [SerializeField] private bool ignoreKogasa;

    private Mob _enemy;
    private Health _health;
    private DamageOnTouch[] _touchDamage;

    private SpriteRenderer _body;       // 스프라이트를 바꿔 낄 몸통. Enemy가 좌우를 뒤집는 것과 같은 것이다
    private Animator _animator;         // 있으면 쓰러진 동안 멈춘다. 안 그러면 매 프레임 스프라이트를 되돌려 놓는다
    private Sprite _normalSprite;       // 쓰러지기 직전 스프라이트. 일어날 때 되돌린다

    private bool _firing;
    private bool _stunned;
    private float _stunEnd;

    // 등장. 나타나기 전엔 투명하고 콜라이더가 꺼져 있다
    private SpriteFader _fader;
    private ColliderSwitch _colliders;
    private bool _appeared;
    private float _appearAt;
    private GameObject _effect;         // 돌고 있는 등장 이펙트. 스스로 안 꺼지면 _effectEnd에 거둔다
    private float _effectEnd;

    /// <summary>플레이어 자리. 없으면 자기 자리.</summary>
    protected Vector2 PlayerPosition => BossAim.PlayerPosition(transform.position);

    // ───────────────────────── 자식이 채울 것 ─────────────────────────

    protected abstract void Move();

    protected abstract IEnumerator Pattern();

    /// <summary>꺼낸 탄을 제 탄으로 표시한다. 멈출 때 이 표시가 있는 탄만 치운다.</summary>
    protected void Own(Bullet shot) => shot.Owner = this;

    /// <summary>
    /// 그 탄이 아직 내 탄인지. 플레이어에 맞아 풀로 돌아가면 Owner가 비고,
    /// 다른 데서 다시 꺼내면 Owner가 바뀌므로, 들고 있던 탄에 명령하기 전에 확인한다.
    /// </summary>
    protected bool IsMine(Bullet shot) => shot != null && shot.isActiveAndEnabled && shot.Owner == this;

    // ───────────────────────── 수명 ─────────────────────────

    protected virtual void Awake()
    {
        // 체력은 Enemy.Awake가 넣는다. 여기서는 읽기만 한다.
        // Awake 순서가 정해져 있지 않아도 괜찮다. 체력을 처음 보는 건 Update라 그때는 다 끝나 있다.
        _enemy = GetComponent<Mob>();
        _health = GetComponent<Health>();

        // 체력이 0이 되면 Mob이 오브젝트를 치워 버린다. 쓰러져서 남아 있어야 하니 여기서 끈다.
        // Mob이 사라질지 정하는 건 죽는 순간이라, Awake 순서와 상관없이 늦지 않다.
        _enemy.DespawnOnDeath = false;

        _touchDamage = GetComponentsInChildren<DamageOnTouch>(true);

        _body = GetComponentInChildren<SpriteRenderer>();
        _animator = GetComponentInChildren<Animator>();

        _fader = new SpriteFader(gameObject);
        _colliders = new ColliderSwitch(gameObject);
    }

    protected virtual void OnEnable()
    {
        _firing = false;
        BeginAppear();
    }

    // 스크립트만 꺼서는 코루틴이 멈추지 않는다. 코가사가 치울 때(Destroy)도 여기를 지나 제 탄이 같이 치워진다.
    // 등장 이펙트가 도는 중에 치워지면 이펙트도 같이 거둔다
    protected virtual void OnDisable()
    {
        StopFiring();

        // 씬을 닫는 중이면 풀이 먼저 사라졌을 수 있다. ?.는 파괴된 유니티 오브젝트를 못 거르니 직접 본다
        VamPoolManager pool = VamPoolManager.Instance;
        if (_effect != null && _effect.activeSelf && pool != null) pool.Despawn(_effect);
        _effect = null;
    }

    /// <summary>
    /// 쓰러짐 → 쏠지 말지 → 이동 순으로 본다.
    /// 쏘는 건 코루틴이지만 켜고 끄는 판단은 여기서 한다.
    /// 쓰러짐 시계를 코루틴으로 두면 사격을 멈출 때 StopAllCoroutines에 같이 죽는다.
    ///
    /// 자식은 Update를 따로 만들지 않는다. 만들면 이게 가려져 쓰러짐도 사격 제어도 멈춘다.
    /// 이동은 Move를 채우면 여기서 불러 준다.
    /// </summary>
    protected void Update()
    {
        TidyEffect();

        if (!_appeared)
        {
            if (Time.time < _appearAt) return;

            Show();
        }

        if (_stunned)
        {
            if (Time.time < _stunEnd) return;

            // 잡히는 이펙트를 거꾸로 돌리고, 다 돌아 꺼지면 일어난다
            if (catchEffect != null && catchEffect.gameObject.activeSelf)
            {
                catchEffect.Release();
                return;
            }

            WakeUp();
        }
        else if (_health.IsDead)
        {
            Stun();
            return;
        }

        bool wanted = ignoreKogasa || VamKogasa.FacesMayFire;

        if (wanted != _firing)
        {
            if (wanted) StartFiring();
            else StopFiring();
        }

        Move();
    }

    // ───────────────────────── 퇴장 ─────────────────────────

    /// <summary>그 자리에 퇴장 이펙트를 틀고 사라진다. 제가 쏜 탄은 꺼지면서 치운다(OnDisable).</summary>
    public void Vanish()
    {
        DespawnTimer.Play(vanishEffect, transform.position, vanishEffectSeconds);
        Destroy(gameObject);
    }

    // ───────────────────────── 등장 ─────────────────────────

    /// <summary>등장 이펙트를 틀고 몸을 숨긴다. 이펙트가 없으면 바로 나타난다.</summary>
    private void BeginAppear()
    {
        _effect = spawnEffect != null
            ? VamPoolManager.Instance?.Spawn(spawnEffect, transform.position, Quaternion.identity)
            : null;

        if (_effect == null)
        {
            Show();
            return;
        }

        _appeared = false;
        _appearAt = Time.time + Mathf.Min(appearDelay, spawnEffectSeconds);
        _effectEnd = Time.time + spawnEffectSeconds;

        _fader.Set(0f);
        _colliders.Set(false);
    }

    private void Show()
    {
        _appeared = true;
        _fader.Set(1f);
        _colliders.Set(true);
    }

    /// <summary>스스로 꺼지지 않는 이펙트(AnimationEndDespawn이 없는 것)를 다 돈 뒤에 거둔다.</summary>
    private void TidyEffect()
    {
        if (_effect == null || Time.time < _effectEnd) return;

        if (_effect.activeSelf) VamPoolManager.Instance?.Despawn(_effect);
        _effect = null;
    }

    // ───────────────────────── 쓰러짐 ─────────────────────────

    private void Stun()
    {
        _stunned = true;
        _stunEnd = Time.time + stunTime;

        StopFiring();

        // 콜라이더는 켜 둔다. 유도탄이 노리고 와서 맞아야 한다.
        // 대신 닿아도 피가 안 까이게 접촉 대미지만 끈다.
        SetTouchDamage(false);
        SetStunLook(true);

        if (catchEffect != null) catchEffect.Play();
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

    private void StartFiring()
    {
        _firing = true;
        StartCoroutine(Fire());
    }

    /// <summary>
    /// 사격을 멈추고 제가 쏜 탄을 치운다. 세워 두거나 궤도를 도는 탄은 수명이 멈춰 있어
    /// 명령을 못 받으면 그 자리에 영원히 남는다. 다른 Face의 탄은 Owner가 달라 남는다.
    /// </summary>
    private void StopFiring()
    {
        _firing = false;
        StopAllCoroutines();
        Bullet.ClearEnemyBullets(bulletBreakEffect, this);
    }

    /// <summary>startDelay를 기다렸다가 패턴을 끝없이 쏜다. 끝내는 건 Update다.</summary>
    private IEnumerator Fire()
    {
        yield return new WaitForSeconds(startDelay);
        yield return Pattern();
    }
}
