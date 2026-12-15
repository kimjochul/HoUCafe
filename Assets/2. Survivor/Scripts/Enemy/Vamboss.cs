using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보스. Enemy(체력, 쫓기)를 물려받고, 페이즈 문턱과 체력바, 잡히는 연출을 맡는다.
/// 잡몹(Mob)과 달리 젬을 떨어뜨리지 않고, 풀로 돌아가지 않는다. 보스 프리팹에는 이걸 붙인다.
///
/// 페이즈
///   - 문턱은 여기 한 곳에만 적는다. 보스 스크립트는 Phase만 읽는다.
///   - Phase = 남은 체력이 지나온 문턱 수. 처음엔 0, 문턱 하나를 넘을 때마다 1씩 오른다.
///   - 문턱을 넘으면 phaseBreak 동안 쉬는 시간이다. 그동안 보스는 무적이고(콜라이더를 끈다)
///     체력바 글자가 숨는다. 보스 스크립트는 InBreak를 보고 패턴을 멈췄다가 끝나면 다음 패턴을 시작한다.
///   - 처음 나타날 때는 쉬지 않고 바로 싸운다.
///
/// 체력바
///   - 채우기 이미지는 전체 체력 비율만큼 찬다.
///   - 페이즈 문턱마다 칸막이를 세운다. 위치는 체력바 폭의 (문턱 ÷ 최대 체력) 지점이다.
///     체력바 폭이 화면에 따라 늘었다 줄어도 칸막이가 같은 비율 자리에 따라간다.
///     체력이 그 칸막이까지 깎이면 칸막이가 사라진다.
///   - 글자는 지금 페이즈 한 칸 안에서 남은 양을 보여 준다. 1000에 문턱이 750, 500, 250이면
///     250/250 → 125/250 → (다음 페이즈) 250/250 ...
///   - 글자는 지금 깎이고 있는 칸의 가운데에 선다. 페이즈가 넘어가면 다음 칸 가운데로 옮겨 간다.
///     I-----I-----I-----I--250/250--I  →  I-----I-----I--250/250--I-----I
///
/// 죽음
///   - 체력이 0이 되면 바로 사라지지 않는다. 잡히는 이펙트(BossCatchEffect)를 켜고 그 자리에 남는다.
///   - 보스를 잡은 뒤 대사가 끝나면 GameManager가 Vanish를 돌린다.
///     이펙트의 마무리가 끝나기를 기다렸다가 보스를 치운다. 애니메이션은 BossCatchEffect가 맡는다.
///
/// 체력바 이미지는 보스 프리팹 안에 둔다. 프리팹은 씬에 있는 오브젝트를 참조할 수 없어서,
/// 씬 캔버스의 이미지는 이 칸에 끌어다 넣어도 저장되지 않는다.
/// 프리팹 자식으로 Canvas(Render Mode: Screen Space - Overlay)를 하나 만들고 그 안에 바를 두면,
/// 보스가 어디에 있든 화면에 그대로 붙어 보이고 보스가 사라질 때 같이 사라진다.
/// </summary>
// 보스 스크립트가 Awake/OnEnable에서 Phase를 읽어도 체력이 이미 채워져 있도록 먼저 돈다
[DefaultExecutionOrder(-50)]
public class VamBoss : Enemy
{
    [Header("페이즈")]
    [Tooltip("남은 체력이 이 값 이하로 떨어지면 다음 페이즈. 큰 값부터 적는다. " +
             "칸막이도 이 자리에 선다. 비워 두면 페이즈 없는 보스.")]
    [SerializeField] private float[] phaseThresholds = new float[0];

    [Tooltip("문턱을 넘었을 때 쉬는 시간(초). 이 동안 보스는 무적이고, 패턴을 쏘지 않고, 체력바 글자가 숨는다.")]
    [SerializeField] private float phaseBreak = 3f;

    [Header("체력바")]
    [Tooltip("Image Type이 Filled, Fill Method가 Horizontal(왼쪽에서 시작)인 이미지. " +
             "남은 체력만큼 채워진다. 보스 프리팹 안에 있는 것을 넣는다.")]
    [SerializeField] private Image healthFill;

    [Tooltip("지금 페이즈에서 남은 체력을 보여 줄 글자. 비워 두면 안 쓴다. " +
             "시작할 때 채우기 이미지 아래로 옮겨져 지금 깎이는 칸 가운데에 선다.")]
    [SerializeField] private TMP_Text healthText;

    [Header("등장")]
    [Tooltip("보스가 나타나기 전에 그 자리에서 먼저 틀 이펙트(Sunny Spawn 등). 비워 두면 바로 나타난다.")]
    [SerializeField] private GameObject spawnEffect;

    [Tooltip("등장 이펙트 전체 길이(초). 스스로 꺼지지 않는 이펙트는 이 시간이 지나면 거둔다.")]
    [Min(0f)]
    [SerializeField] private float spawnEffectSeconds = 1.5f;

    [Tooltip("이펙트를 튼 뒤 이만큼(초) 지나 보스가 나타난다. 이펙트가 번쩍하는 순간에 맞춘다. " +
             "이펙트는 보스가 나타난 뒤에도 끝까지 돈다.")]
    [Min(0f)]
    [SerializeField] private float spawnAppearDelay = 1f;

    /// <summary>등장 이펙트 프리팹. GameManager가 보스를 만들기 전에 프리팹에서 읽는다.</summary>
    public GameObject SpawnEffect => spawnEffect;
    public float SpawnEffectSeconds => spawnEffectSeconds;

    /// <summary>이펙트 시작부터 보스가 나타나기까지. 이펙트 길이를 넘지 않는다.</summary>
    public float SpawnAppearDelay => Mathf.Min(spawnAppearDelay, spawnEffectSeconds);

    [Header("탄 지우기")]
    [Tooltip("페이즈를 넘기거나 죽는 순간 날아다니는 적 탄을 전부 지운다. 그때 탄 자리마다 틀 부서지는 이펙트. " +
             "비워 두면 이펙트 없이 지운다. 풀에서 꺼내니 AnimationEndDespawn을 붙여 둔다.")]
    [SerializeField] private GameObject bulletBreakEffect;

    [Header("죽음")]
    [Tooltip("잡히는 이펙트. BossCatchEffect가 붙은, 보스 프리팹 안의 꺼 둔 자식을 넣는다. 비워 두면 바로 사라진다.")]
    [SerializeField] private BossCatchEffect catchEffect;

    [Tooltip("잡히는 이펙트가 끝나고 보스가 사라지는 자리에서 틀 이펙트(Boss Down). 비워 두면 그냥 사라진다.")]
    [SerializeField] private GameObject vanishEffect;

    [Tooltip("사라지는 이펙트 길이(초). 이게 끝나야 다음 스테이지로 넘어간다. 끝나면 이펙트도 거둔다.")]
    [Min(0f)]
    [SerializeField] private float vanishEffectSeconds = 1.5f;

    [Header("칸막이")]
    [Tooltip("페이즈 문턱마다 세울 칸막이 스프라이트. 개수는 Phase Thresholds 개수를 따른다. " +
             "비워 두면 칸막이를 만들지 않는다.")]
    [SerializeField] private Sprite dividerSprite;

    [SerializeField] private Color dividerColor = Color.white;

    // 칸막이 하나의 크기(가로, 세로). 프리팹에 남은 옛 값이 덮어쓰지 않도록 인스펙터에 꺼내지 않는다.
    private static readonly Vector2 DividerSize = new Vector2(7f, 30f);

    private Health _bossHealth;

    // 쉬는 동안 끌 콜라이더. 자식 것까지 다 끈다. 맞지도 닿지도 않는다.
    private ColliderSwitch _hurtboxes;

    private int _phase;
    private bool _inBreak;
    private Coroutine _break;

    // phaseThresholds와 같은 순서로 하나씩
    private GameObject[] _dividers = new GameObject[0];

    protected override void Awake()
    {
        base.Awake();

        _bossHealth = GetComponent<Health>();
        _hurtboxes = new ColliderSwitch(gameObject);

        // 맞을 때와 죽을 때만 체력이 바뀐다. 매 프레임 볼 필요가 없다.
        _bossHealth.OnDamaged += _ => HandleDamaged();

        BuildDividers();
        AttachText();
    }

    /// <summary>지금 페이즈. 남은 체력이 지나온 문턱 수다. 문턱을 넘는 순간 쉬는 시간과 함께 오른다.</summary>
    public int Phase => _phase;

    /// <summary>페이즈 사이에 쉬는 중인지. 이 동안 보스는 무적이다. 보스 스크립트는 이때 아무것도 쏘지 않는다.</summary>
    public bool InBreak => _inBreak;

    private int PhaseAt(float health)
    {
        int phase = 0;
        foreach (float threshold in phaseThresholds)
            if (health <= threshold) phase++;
        return phase;
    }

    // 나타날 때, 대사가 끝나 풀려날 때 한 번 채운다. 맞기 전까지는 알림이 안 오니까.
    // 지금 체력의 페이즈에서 쉬지 않고 바로 시작한다.
    private void OnEnable()
    {
        StopBreak();
        _phase = PhaseAt(_bossHealth.Current);

        RefreshHealthBar();
    }

    // ───────────────────────── 쉬는 시간 ─────────────────────────

    private void HandleDamaged()
    {
        RefreshHealthBar();

        if (_bossHealth.IsDead) return;

        // 한 방에 문턱을 둘 넘어도 쉬는 건 한 번이다
        int now = PhaseAt(_bossHealth.Current);
        if (now <= _phase) return;

        _phase = now;

        // 다음 패턴으로 넘어간다. 앞 패턴 탄이 남지 않게 지운다
        Bullet.ClearEnemyBullets(bulletBreakEffect);

        if (phaseBreak <= 0f) return;

        if (_break != null) StopCoroutine(_break);
        _break = StartCoroutine(PhaseBreak());
    }

    /// <summary>잡히는 이펙트가 붙잡는 동작(Catch Start)을 마칠 때까지 기다린다. 이펙트가 없으면 바로 끝난다.</summary>
    public IEnumerator WaitCaught()
    {
        if (catchEffect != null) yield return catchEffect.WaitForCaught();
    }

    // 체력이 0이 되는 순간. 사라지지 않고 잡힌 채로 대사를 기다린다. 사라지는 건 Vanish가 한다.
    protected override void OnDeath()
    {
        // 죽는 순간 날아다니던 탄도 같이 부서진다
        Bullet.ClearEnemyBullets(bulletBreakEffect);

        // 잡히는 이펙트부터 켠다. 뒤에서 무슨 일이 생겨도 이건 보이게.
        if (catchEffect != null) catchEffect.Play();
        else Debug.LogWarning($"[VamBoss] {name}: Catch Effect 칸이 비어 있어 잡히는 이펙트가 안 나온다.", this);

        // 쉬는 시계만 멈춘다. 콜라이더는 되살리지 않는다. 시체에 닿아 피가 까이면 안 되니까.
        if (_break != null)
        {
            StopCoroutine(_break);
            _break = null;
        }

        _inBreak = false;
        _phase = PhaseAt(_bossHealth.Current);

        RefreshHealthBar();
    }

    /// <summary>
    /// 보스를 잡은 뒤 대사가 끝나면 부른다. 부른 쪽이 yield return으로 돌린다.
    ///   잡히는 이펙트의 마무리(Catch End) → 보스가 사라지며 그 자리에 사라지는 이펙트 → 이펙트가 끝날 때까지 기다림
    /// 보스를 치운 뒤에도 기다림은 부른 쪽 코루틴에서 이어진다. 보스 스크립트가 꺼져 있어도 상관없다.
    /// </summary>
    public IEnumerator Vanish()
    {
        if (catchEffect != null) yield return catchEffect.Finish();

        float wait = vanishEffect != null ? vanishEffectSeconds : 0f;
        DespawnTimer.Play(vanishEffect, transform.position, vanishEffectSeconds);

        Destroy(gameObject);

        if (wait > 0f) yield return new WaitForSeconds(wait);
    }

    private IEnumerator PhaseBreak()
    {
        SetBreak(true);
        yield return new WaitForSeconds(phaseBreak);
        SetBreak(false);

        _break = null;
    }

    private void StopBreak()
    {
        if (_break != null)
        {
            StopCoroutine(_break);
            _break = null;
        }

        SetBreak(false);
    }

    /// <summary>무적과 글자를 같이 켜고 끈다. 쉬는 동안은 맞지 않으니 숫자도 감춘다.</summary>
    private void SetBreak(bool on)
    {
        _inBreak = on;
        _hurtboxes.Set(!on);

        if (healthText != null) healthText.gameObject.SetActive(!on);
    }

    // ───────────────────────── 칸막이 ─────────────────────────

    /// <summary>
    /// 문턱마다 칸막이를 하나씩 만들어 채우기 이미지 위에 세운다. 한 번만 만든다.
    ///
    /// 칸막이의 기준점(앵커)을 체력바의 문턱 비율 지점에 꽂는다. 왼쪽 끝이 0, 오른쪽 끝이 1.
    /// 픽셀 위치를 계산해 넣지 않으니 체력바 폭이 바뀌어도 유니티가 알아서 따라 옮긴다.
    /// 채우기 이미지의 자식으로 두면 채우기보다 나중에 그려져 항상 위에 보인다.
    /// </summary>
    private void BuildDividers()
    {
        if (healthFill == null || dividerSprite == null || MaxHealth <= 0f) return;

        _dividers = new GameObject[phaseThresholds.Length];

        for (int i = 0; i < phaseThresholds.Length; i++)
        {
            float ratio = Mathf.Clamp01(phaseThresholds[i] / MaxHealth);

            GameObject divider = new GameObject($"Divider {i}", typeof(RectTransform), typeof(Image));
            divider.transform.SetParent(healthFill.transform, false);

            RectTransform rect = (RectTransform)divider.transform;
            // 가로는 문턱 비율 지점, 세로는 바 가운데. 위치는 그 자리 그대로(0, 0, 0). 크기는 고정이라 바 높이와 상관없다.
            rect.anchorMin = new Vector2(ratio, 0.5f);
            rect.anchorMax = new Vector2(ratio, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = DividerSize;
            rect.anchoredPosition3D = Vector3.zero;

            Image image = divider.GetComponent<Image>();
            image.sprite = dividerSprite;
            image.color = dividerColor;
            image.raycastTarget = false;

            _dividers[i] = divider;
        }
    }

    // ───────────────────────── 글자 ─────────────────────────

    /// <summary>
    /// 글자를 채우기 이미지 아래로 옮긴다. 칸막이와 같은 부모라 같은 비율 자리 계산이 그대로 통한다.
    /// 칸막이보다 나중 자식으로 둬서 겹쳐도 글자가 위에 보인다.
    /// 글자 상자 크기와 폰트 크기는 인스펙터에서 잡은 그대로 쓴다. 자리는 바 세로 가운데, 가로는 지금 칸 가운데다.
    /// </summary>
    private void AttachText()
    {
        if (healthText == null || healthFill == null) return;

        RectTransform rect = healthText.rectTransform;
        rect.SetParent(healthFill.transform, false);
        rect.SetAsLastSibling();

        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;

        healthText.alignment = TextAlignmentOptions.Center;
    }

    /// <summary>글자를 지금 칸(bottom ~ top)의 가운데로 옮긴다.</summary>
    private void PlaceText(float top, float bottom)
    {
        if (healthFill == null || MaxHealth <= 0f) return;

        float middle = Mathf.Clamp01((top + bottom) * 0.5f / MaxHealth);

        RectTransform rect = healthText.rectTransform;
        rect.anchorMin = new Vector2(middle, 0.5f);
        rect.anchorMax = new Vector2(middle, 0.5f);
    }

    // ───────────────────────── 갱신 ─────────────────────────

    private void RefreshHealthBar()
    {
        float health = _bossHealth.Current;

        if (healthFill != null)
            healthFill.fillAmount = MaxHealth > 0f ? Mathf.Clamp01(health / MaxHealth) : 0f;

        // 깎여서 지나온 문턱의 칸막이는 사라진다
        for (int i = 0; i < _dividers.Length; i++)
            if (_dividers[i] != null) _dividers[i].SetActive(health > phaseThresholds[i]);

        if (healthText == null) return;

        // 지금 칸의 위(top)와 아래(bottom). 보스 스크립트가 읽는 Phase와 같은 계산이라
        // 문턱에 딱 닿는 순간 다음 칸으로 넘어가 다시 꽉 찬 값부터 보인다.
        int phase = PhaseAt(health);
        float top = phase == 0 ? MaxHealth : phaseThresholds[phase - 1];
        float bottom = phase < phaseThresholds.Length ? phaseThresholds[phase] : 0f;

        int remaining = Mathf.Max(0, Mathf.CeilToInt(health - bottom));
        int size = Mathf.Max(0, Mathf.RoundToInt(top - bottom));

        healthText.text = $"{remaining}/{size}";
        PlaceText(top, bottom);
    }
}