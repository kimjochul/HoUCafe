using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 플레이어 스킬. 보스를 잡을 때마다 하나씩 얻는다(UnlockNext). 한 번 얻으면 영구다. 플레이어 오브젝트에 붙인다.
/// 순서는 시간 느리게 → 휠 확대·축소 → 별. 다 얻은 뒤에 또 잡으면 아무 일 없다.
///
///   시간 느리게 : 스페이스바. slowSeconds 동안 적·보스·적 탄이 slowWorldScale배로 느려진다.
///                느린 시간이 끝난 뒤 slowCooldown이 지나야 다시 쓸 수 있다.
///                플레이어와 플레이어 탄은 GameTime으로 움직여 느려지지 않는다.
///   휠 확대·축소 : 얻으면 쿨타임 없이 계속 마우스 휠로 시야를 넓히고 좁힐 수 있다. 실제 렌즈는 VamPlayer가 움직인다.
///   별         : E. 플레이어 자식 Star Effect를 starEffectSeconds 동안 켜 두었다가 끄고, 그 자리에 Star Circle을 만든다.
///                원은 커지면서 닿는 적 탄을 경험치 젬으로 바꾼다(StarCircle). 원이 생긴 뒤 starCooldown이 지나야 다시 쓸 수 있다.
///
/// UI
///   시간 느리게와 별에 UI가 있다. 얻기 전에는 칸(Root)이 꺼져 있다가 얻는 순간 켜진다. 휠 확대·축소는 UI가 없다.
///   칸마다 글자 하나와 쿨타임 이미지 하나를 쓴다.
///     쓰는 중   : 시간 느리게는 글자가 남은 지속시간을 금색으로 센다. 별은 글자 비움. 이미지는 그대로(1)
///     쿨타임 중 : 글자가 남은 쿨타임을 흰색으로 센다. 이미지가 0에서 1로 차오른다
///     준비됨    : 글자 비움, 이미지 1
///   이미지는 Image Type을 Filled로 둔다. 비워 둔 칸은 안 쓴다.
///
/// 시간은 실제 시간으로 잰다. 강화창이나 게임 오버로 게임이 멈춰 있는 동안은 흐르지 않는다.
/// </summary>
public class PlayerSkill : MonoBehaviour
{
    [Serializable]
    public class SkillSlot
    {
        [Tooltip("스킬 칸 전체. 얻기 전에는 꺼 둔다. 얻으면 켜진다.")]
        public GameObject root;

        [Tooltip("쿨타임 이미지(Filled). 쿨타임이 시작되면 0이 되어 1까지 차오른다. 준비됨·쓰는 중에는 1. 비워 두면 안 쓴다.")]
        public Image cooldownFill;

        [Tooltip("남은 시간(초). 쓰는 중엔 지속시간, 그다음엔 쿨타임을 센다. 준비되면 비운다. 비워 두면 안 쓴다.")]
        public TMP_Text timeText;

        [Tooltip("쓰는 중 글자 색.")]
        public Color activeColor = new Color(1f, 0.84f, 0f);   // 금색

        [Tooltip("쿨타임 중 글자 색.")]
        public Color cooldownColor = Color.white;
    }

    [Header("시간 느리게 (스페이스바)")]
    [Tooltip("처음부터 갖고 있는지. 테스트할 때 켠다.")]
    [SerializeField] private bool slowUnlocked = false;

    [Tooltip("한 번 쓰면 느려지는 시간(초).")]
    [Min(0.1f)]
    [SerializeField] private float slowSeconds = 5f;

    [Tooltip("느린 시간이 끝난 뒤 다시 쓸 수 있을 때까지(초).")]
    [Min(0f)]
    [SerializeField] private float slowCooldown = 20f;

    [Tooltip("느린 동안 적·보스·적 탄의 속도. 0.3이면 30%. 플레이어와 플레이어 탄은 그대로다.")]
    [Range(0.05f, 1f)]
    [SerializeField] private float slowWorldScale = 0.3f;

    [SerializeField] private SkillSlot slowUI = new SkillSlot();

    [Header("휠 확대·축소")]
    [Tooltip("처음부터 갖고 있는지. 테스트할 때 켠다.")]
    [SerializeField] private bool zoomUnlocked = false;

    [Header("별 (E)")]
    [Tooltip("처음부터 갖고 있는지. 테스트할 때 켠다.")]
    [SerializeField] private bool starUnlocked = false;

    [Tooltip("플레이어 자식의 Star Effect. 꺼 둔다. 쓰면 켜져서 애니메이션이 돌고, Star Effect Seconds 뒤에 다시 꺼진다.")]
    [SerializeField] private GameObject starEffect;

    [Tooltip("Star Effect가 끝나면 플레이어 자리에 만들 원. StarCircle이 붙은 프리팹.")]
    [SerializeField] private StarCircle starCirclePrefab;

    [Tooltip("원이 생긴 뒤 다시 쓸 수 있을 때까지(초).")]
    [Min(0f)]
    [SerializeField] private float starCooldown = 15f;

    [Tooltip("Star Effect 애니메이션 길이(초). 이 시간이 지나면 이펙트를 끄고 원을 만든다.")]
    [Min(0f)]
    [SerializeField] private float starEffectSeconds = 2f;

    [SerializeField] private SkillSlot starUI = new SkillSlot();


    private float _slowLeft;
    private float _cooldownLeft;
    private bool _starCasting;          // Star Effect가 도는 중
    private float _starCooldownLeft;
    private float _baseFixedDeltaTime;

    public bool SlowUnlocked => slowUnlocked;
    public bool ZoomUnlocked => zoomUnlocked;
    public bool StarUnlocked => starUnlocked;
    public bool IsSlowing => _slowLeft > 0f;

    /// <summary>다시 쓸 수 있을 때까지 남은 시간(초). 0이면 쓸 수 있다.</summary>
    public float SlowCooldownLeft => _cooldownLeft;

    // ───────────────────────── 수명 ─────────────────────────

    private void Awake()
    {
        _baseFixedDeltaTime = Time.fixedDeltaTime;

        if (starEffect != null) starEffect.SetActive(false);
    }

    private void Start() => RefreshUI();

    // 느려진 채로 꺼지면 다음 씬까지 세상이 느리다
    private void OnDisable()
    {
        EndSlow();

        // 별 애니메이션 도중에 꺼지면 코루틴이 죽는다. 이펙트가 켜진 채로 남지 않게
        _starCasting = false;
        if (starEffect != null) starEffect.SetActive(false);
    }

    private void Update()
    {
        // 강화창이나 게임 오버로 멈춰 있으면 시간도 흐르지 않는다
        if (Time.timeScale > 0f)
        {
            float dt = Time.unscaledDeltaTime;

            // 쿨타임은 느린 시간이 끝난 뒤부터 흐른다
            if (!IsSlowing) _cooldownLeft = Mathf.Max(0f, _cooldownLeft - dt);
            _starCooldownLeft = Mathf.Max(0f, _starCooldownLeft - dt);

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) UseSlow();
            if (kb != null && kb.eKey.wasPressedThisFrame) UseStar();

            UpdateSlow(dt);
        }

        RefreshUI();
    }

    // ───────────────────────── 얻기 ─────────────────────────

    /// <summary>
    /// 아직 없는 스킬 중 다음 것을 하나 얻는다. 보스를 잡을 때 부른다.
    /// 얻었으면 true, 이미 다 있으면 false.
    /// </summary>
    public bool UnlockNext()
    {
        if (!slowUnlocked) { UnlockSlow(); return true; }
        if (!zoomUnlocked) { UnlockZoom(); return true; }
        if (!starUnlocked) { UnlockStar(); return true; }
        return false;
    }

    /// <summary>시간 느리게를 얻는다. 이미 있으면 아무 일 없다.</summary>
    public void UnlockSlow()
    {
        slowUnlocked = true;
        RefreshUI();
    }

    /// <summary>휠 확대·축소를 얻는다. 이미 있으면 아무 일 없다.</summary>
    public void UnlockZoom()
    {
        zoomUnlocked = true;
        RefreshUI();
    }

    /// <summary>별을 얻는다. 이미 있으면 아무 일 없다.</summary>
    public void UnlockStar()
    {
        starUnlocked = true;
        RefreshUI();
    }

    // ───────────────────────── 별 ─────────────────────────

    /// <summary>스킬이 있고 쿨타임이 끝났고 지금 쓰는 중이 아니면 쓴다. E가 부른다.</summary>
    public void UseStar()
    {
        if (!starUnlocked || _starCasting || _starCooldownLeft > 0f) return;

        StartCoroutine(CastStar());
    }

    private IEnumerator CastStar()
    {
        _starCasting = true;

        if (starEffect != null)
        {
            starEffect.SetActive(true);
            yield return new WaitForSeconds(starEffectSeconds);
            starEffect.SetActive(false);
        }

        // 애니메이션이 끝난 순간의 플레이어 자리에 생긴다. 플레이어를 따라다니지 않는다.
        if (starCirclePrefab != null)
            Instantiate(starCirclePrefab, transform.position, Quaternion.identity);
        else
            Debug.LogWarning("[PlayerSkill] Star Circle Prefab이 비어 있다.", this);

        _starCasting = false;
        _starCooldownLeft = starCooldown;
    }

    // ───────────────────────── 시간 느리게 ─────────────────────────

    /// <summary>스킬이 있고 쿨타임이 끝났으면 쓴다. 스페이스바가 부른다. 버튼에 연결해도 된다.</summary>
    public void UseSlow()
    {
        if (!slowUnlocked || IsSlowing || _cooldownLeft > 0f) return;

        _slowLeft = slowSeconds;

        GameTime.Slowing = true;
        ApplyWorldScale();
    }

    private void UpdateSlow(float dt)
    {
        if (!IsSlowing) return;

        _slowLeft -= dt;
        if (_slowLeft <= 0f)
        {
            EndSlow();
            return;
        }

        // 강화창이 닫히면서 timeScale을 1로 되돌릴 수 있다. 느린 동안은 매 프레임 다시 건다.
        if (!Mathf.Approximately(Time.timeScale, slowWorldScale)) ApplyWorldScale();
    }

    // 물리 간격도 같이 줄인다. 안 그러면 세상이 느린 만큼 물리 계산이 띄엄띄엄해져 플레이어 이동이 끊겨 보인다.
    private void ApplyWorldScale()
    {
        Time.timeScale = slowWorldScale;
        Time.fixedDeltaTime = _baseFixedDeltaTime * slowWorldScale;
    }

    private void EndSlow()
    {
        bool wasSlowing = GameTime.Slowing;

        // 쓰던 중에 끝났으면 여기서부터 쿨타임
        if (wasSlowing) _cooldownLeft = slowCooldown;

        _slowLeft = 0f;
        GameTime.Slowing = false;
        Time.fixedDeltaTime = _baseFixedDeltaTime;

        // 우리가 건 값일 때만 되돌린다. 게임 오버나 강화창이 건 0은 건드리지 않는다.
        if (wasSlowing && Time.timeScale > 0f) Time.timeScale = 1f;
    }

    // ───────────────────────── UI ─────────────────────────

    private void RefreshUI()
    {
        RefreshSlot(slowUI, slowUnlocked, IsSlowing ? _slowLeft : 0f, _cooldownLeft, slowCooldown);
        RefreshSlot(starUI, starUnlocked, 0f, _starCooldownLeft, starCooldown);
    }

    /// <summary>
    /// 스킬 칸 하나. activeLeft가 0보다 크면 쓰는 중(금색 글자), 아니면 cooldownLeft로 쿨타임(흰 글자).
    /// 이미지는 쿨타임 동안만 0에서 1로 차오르고, 나머지 때는 1.
    /// </summary>
    private static void RefreshSlot(SkillSlot slot, bool unlocked, float activeLeft, float cooldownLeft, float cooldownTotal)
    {
        SetActive(slot.root, unlocked);
        if (!unlocked) return;

        float charged = cooldownLeft > 0f && cooldownTotal > 0f ? 1f - cooldownLeft / cooldownTotal : 1f;
        SetFill(slot.cooldownFill, charged);

        TMP_Text text = slot.timeText;
        if (text == null) return;

        if (activeLeft > 0f)
        {
            text.color = slot.activeColor;
            SetSeconds(text, activeLeft);
        }
        else
        {
            text.color = slot.cooldownColor;
            SetSeconds(text, cooldownLeft);
        }
    }

    private static void SetActive(GameObject target, bool active)
    {
        if (target != null && target.activeSelf != active) target.SetActive(active);
    }

    private static void SetFill(Image image, float amount)
    {
        if (image != null) image.fillAmount = Mathf.Clamp01(amount);
    }

    // 1초 넘게 남으면 정수(올림), 1초 아래는 소수 한 자리. 0이면 비운다.
    private static void SetSeconds(TMP_Text text, float seconds)
    {
        if (text == null) return;

        if (seconds <= 0f) text.text = "";
        else if (seconds >= 1f) text.text = Mathf.CeilToInt(seconds - 0.001f).ToString();   // 4.0000001초가 5로 보이지 않게
        else text.text = seconds.ToString("0.0");
    }
}