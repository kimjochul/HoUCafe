using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 잡몹. 상자에서 나와 플레이어를 향해 직진한다. 풀에서 꺼내 돌려쓴다.
/// 죽으면 젬을 떨어뜨리고, 죽는 이펙트를 보여 준 뒤 풀로 돌아간다.
///
/// 특수 능력이 있는 잡몹은 이걸 상속해서 만든다. 덮어쓸 수 있는 건 아래 셋이다.
///   StepMove : 이번 물리 스텝에 움직일 양. 추적을 벗어나는 이동은 여기서
///   OnSpawn  : 풀에서 다시 꺼내 쓸 때 상태를 되돌리는 자리
///   OnDie    : 죽는 순간. 분열이나 장판은 여기서
///
/// 기절했다 일어나는 Face도 이걸 쓴다. Despawn On Death를 꺼서 쓰러진 뒤를 직접 처리한다.
/// </summary>
public class Mob : Enemy
{
    [Header("경험치 젬")]
    [Tooltip("죽을 때 떨어뜨릴 젬 프리팹. 비워 두면 아무것도 안 떨어뜨린다. " +
             "젬 하나의 경험치는 젬 프리팹의 Amount가 정한다.")]
    [SerializeField] private ExpGem expGemPrefab;

    [Tooltip("젬을 몇 개 떨어뜨릴지.")]
    [SerializeField] private int dropExpCount = 1;

    [Tooltip("여러 개를 떨어뜨릴 때 흩어지는 반경. 0이면 한 점에 겹쳐 쌓인다.")]
    [SerializeField] private float dropScatter = 0.4f;

    [Header("죽음")]
    [Tooltip("끄면 체력이 0이 돼도 사라지지 않는다. 기절했다 Revive로 일어나는 Face처럼 " +
             "쓰러진 뒤를 직접 처리하는 쪽이 끈다. 잡몹은 켜 둔다.")]
    [SerializeField] private bool despawnOnDeath = true;

    [Tooltip("죽을 때 켤 이펙트. 프리팹 안에 꺼 둔 자식으로 만들어 두고 넣는다. 비워 두면 바로 사라진다. " +
             "기절하는 Face는 비워 둔다.")]
    [SerializeField] private GameObject deathEffect;

    [Tooltip("죽는 이펙트를 보여 주는 시간(초). 이 동안 몸은 숨고 이펙트만 보이다가, 지나면 풀로 돌아간다.")]
    [SerializeField] private float deathEffectLifetime = 1f;

    // 젬이 주워지면 풀로 돌아간다. 발생할 때마다 람다를 새로 만들지 않도록 한 번만 만든다.
    private static readonly Action<ExpGem> ReleaseGem =
        gem => { if (gem != null) VamPoolManager.Instance?.Despawn(gem.gameObject); };

    // 살아서 돌아다니는 잡몹 전부. 스테이지가 끝날 때 한 번에 치우려고 들고 있다.
    // 씬을 다시 시작하면 파괴된 참조가 남으므로 초기화한다.
    private static readonly HashSet<Mob> Live = new HashSet<Mob>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLive() => Live.Clear();

    private Action<Mob> _onRelease;

    // 죽는 이펙트를 보여 주는 동안 숨길 몸(이펙트 아래 것은 뺀다)과 끌 콜라이더
    private SpriteRenderer[] _body;
    private ColliderSwitch _colliders;
    private bool _bodyHidden;

    // ───────────────────────── 수명 ─────────────────────────

    protected override void Awake()
    {
        base.Awake();

        if (deathEffect != null)
        {
            deathEffect.SetActive(false);

            _body = Array.FindAll(GetComponentsInChildren<SpriteRenderer>(true),
                                  r => !r.transform.IsChildOf(deathEffect.transform));
            _colliders = new ColliderSwitch(gameObject);
        }
    }

    /// <summary>
    /// 새로 만들어졌을 때도, 풀에서 다시 꺼냈을 때도 여기를 지난다.
    /// 자식은 OnSpawn을 덮어써서 자기 상태를 되돌린다.
    /// </summary>
    protected virtual void OnEnable()
    {
        Live.Add(this);

        // 죽는 이펙트를 보여 주다 풀로 돌아갔으면 몸을 되돌린다
        if (_bodyHidden) ShowBody(true);

        OnSpawn();
    }

    protected virtual void OnDisable() => Live.Remove(this);

    /// <summary>풀에서 꺼낼 때마다 불린다. 이전 생에서 남은 상태를 여기서 지운다.</summary>
    protected virtual void OnSpawn() { }

    /// <summary>스포너에서 스폰될 때 호출된다. 씬 배치 적은 이걸 거치지 않는다.</summary>
    public void Init(Vector2 position, Transform target, Action<Mob> onRelease)
    {
        transform.position = position;
        Target = target;
        _onRelease = onRelease;

        // 풀에서 재사용될 때 체력을 되돌린다
        Revive();
    }

    // ───────────────────────── 죽음 ─────────────────────────

    /// <summary>
    /// 죽는 순간. 젬을 떨어뜨리고 치우기 직전이다.
    /// 분열체나 장판은 여기서 만든다. 이 오브젝트는 곧 사라지니 자식으로 달지 말 것.
    /// </summary>
    protected virtual void OnDie() { }

    protected sealed override void OnDeath()
    {
        OnDie();
        DropExpGems();
        SurvivorSfx.Kill();

        if (!despawnOnDeath) return;

        if (deathEffect == null)
        {
            Despawn();
            return;
        }

        // 돌진이나 부풀기처럼 제 코루틴을 도는 잡몹이 죽은 채로 계속 움직이지 않게 끊는다.
        // 다시 꺼낼 때 OnSpawn이 새로 시작한다.
        StopAllCoroutines();
        StartCoroutine(PlayDeath());
    }

    /// <summary>
    /// 몸을 숨기고 콜라이더를 끈 채 이펙트만 보여 주다가 풀로 돌아간다.
    /// 콜라이더를 꺼야 시체에 닿아 피가 까이지 않고, 유도탄도 시체를 노리지 않는다.
    /// </summary>
    private IEnumerator PlayDeath()
    {
        ShowBody(false);

        yield return new WaitForSeconds(deathEffectLifetime);

        Despawn();
    }

    /// <summary>몸과 콜라이더를 켜고 이펙트를 끈다. false면 반대.</summary>
    private void ShowBody(bool show)
    {
        _bodyHidden = !show;

        foreach (SpriteRenderer part in _body)
            if (part != null) part.enabled = show;

        _colliders.Set(show);
        deathEffect.SetActive(!show);
    }

    /// <summary>
    /// 체력이 0이 되면 사라질지. 쓰러진 뒤를 직접 처리하는 쪽(기절하는 Face)이
    /// 인스펙터 설정에 기대지 않고 코드에서 확실히 끌 수 있게 열어 둔다.
    /// </summary>
    public bool DespawnOnDeath
    {
        get => despawnOnDeath;
        set => despawnOnDeath = value;
    }

    /// <summary>
    /// 살아서 돌아다니는 잡몹을 전부 치운다. 스테이지가 끝날 때 GameManager가 부른다.
    ///
    /// 죽이는 게 아니라 거두는 것이다. OnDie를 거치지 않으므로
    /// 분열체가 쪼개지지도, 장판이 깔리지도, 젬이 떨어지지도 않는다.
    /// 보스는 Mob이 아니라 여기 들어 있지 않다.
    /// </summary>
    public static void ClearAll()
    {
        // 치우는 도중에 OnDisable이 Live를 건드리므로 복사본을 돌린다
        Mob[] alive = new Mob[Live.Count];
        Live.CopyTo(alive);

        foreach (Mob mob in alive)
            if (mob != null) mob.Despawn();
    }

    // 스포너에서 왔으면 반납하고, 씬에 직접 놓인 거면 그냥 파괴한다.
    // 이래야 테스트용으로 씬에 놓은 적도, 분열로 생긴 조각도 정상 동작한다.
    private void Despawn()
    {
        if (_onRelease != null)
        {
            Action<Mob> release = _onRelease;
            _onRelease = null;
            release(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    /// <summary>젬 프리팹이 있으면 dropExpCount만큼 떨어뜨린다. 없으면 아무것도 안 한다.</summary>
    private void DropExpGems()
    {
        if (expGemPrefab == null || dropExpCount <= 0) return;

        Vector2 center = transform.position;

        for (int i = 0; i < dropExpCount; i++)
        {
            Vector2 position = center + Random.insideUnitCircle * dropScatter;

            GameObject spawned = VamPoolManager.Instance?.Spawn(
                expGemPrefab.gameObject, position, Quaternion.identity);

            if (spawned == null) return;   // 플레이가 끝나는 중

            spawned.GetComponent<ExpGem>().Init(position, ReleaseGem);
        }
    }
}