using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 중력 방향 선택지. 인스펙터에서 드롭다운으로 보입니다.
/// None = 중력을 바꾸지 않고 이전 상태 유지
/// Random = 아래/오른쪽/위/왼쪽 중 하나를 무작위로 선택
/// </summary>
public enum GravityDir
{
    None,
    Down,
    Right,
    Up,
    Left,
    Random,
    Zero
}

/// <summary>
/// 패턴 한 단계. 인스펙터에서 오브젝트 + 중력 + 시간을 한 세트로 편집합니다.
/// </summary>
[System.Serializable]
public class PatternStep
{
    [Tooltip("이 단계에서 켤 패턴 오브젝트")]
    public GameObject obj;

    [Tooltip("이 오브젝트가 켜져 있는 시간(초).\n이 시간이 지나면 스스로 꺼집니다.")]
    public float lifeTime = 1f;

    [Tooltip("다음 단계가 등장하기까지의 시간(초).\n0이면 이 오브젝트가 꺼진 뒤(= Life Time 후) 다음이 나옵니다.\nLife Time보다 짧게 주면 이전 오브젝트가 켜져 있는 채로 다음이 나와서 겹칩니다.\n예: Life Time 0.583 + Next Step Delay 0.1 → 0.1초 간격으로 줄줄이 등장, 각자 0.583초 뒤 소멸")]
    public float nextStepDelay = 0f;

    [Tooltip("이 단계가 시작될 때 적용할 중력 방향.\nNone으로 두면 직전 중력을 그대로 유지합니다.\nRandom이면 4방향 중 하나가 무작위로 뽑힙니다.")]
    public GravityDir gravity = GravityDir.None;

    [Tooltip("중력을 먼저 바꾸고 패턴이 나오기까지 기다릴 시간(초).\n0이면 중력 변경과 패턴 등장이 동시에 일어납니다.")]
    public float gravityLeadTime = 0f;
}

/// <summary>
/// 패턴 시작 시 한 번만 보여주는 전조. 반복(repeat)해도 다시 나오지 않습니다.
/// </summary>
[System.Serializable]
public class PatternOmen
{
    [Tooltip("전조로 켤 오브젝트. 비워두면 전조 없이 바로 시작합니다.")]
    public GameObject omen;

    [Tooltip("전조가 켜져 있는 시간(초). 이 시간이 지나면 꺼지고 곧바로 패턴이 시작됩니다.")]
    [Min(0f)] public float omenTime = 1f;
}

/// <summary>
/// 패턴 하나. 배열 인덱스가 곧 패턴 번호입니다. (Element 3 = 패턴 3)
/// </summary>
[System.Serializable]
public class Pattern
{
    [Tooltip("콘솔 기록에 쓰는 이름. 비워두면 Inverse Pattern Parent(없으면 첫 단계 오브젝트)의 이름을 쓴다.")]
    public string name;

    [Header("전조 (패턴 시작 시 한 번만)")]
    [Tooltip("반복해도 다시 나오지 않습니다. Omen을 비워두면 전조 없이 바로 시작합니다.")]
    public PatternOmen omen;

    [Header("본 패턴")]
    [Tooltip("위에서부터 순서대로 재생할 단계들.")]
    public PatternStep[] steps;

    [Tooltip("이 패턴 전체를 몇 번 반복할지. 1이면 한 번만 재생.")]
    [Min(1)] public int repeat = 1;

    [Tooltip("이 패턴이 재생되는 동안 켜둘 발판. 비워두면 무시합니다.\n여러 개면 빈 오브젝트의 자식으로 묶고 그 부모를 넣으세요.")]
    public GameObject platform;

    [Tooltip("이 패턴의 오브젝트들을 담고 있는 부모.\n반복할 때마다 이 부모의 X 스케일이 1 또는 -1로 무작위 결정되어 패턴 전체가 좌우 반전됩니다.\n비워두면 반전하지 않습니다.")]
    public GameObject inversePatternParent;

    [Tooltip("체크하면 이 패턴에서 Big Box를 씁니다. 해제하면 Small Box입니다.")]
    public bool useBigBox = false;
}

public class YoumuPattern : MonoBehaviour
{
    // ───────── [TEST] 완성되면 이 블록과 아래 [TEST] 표시된 곳을 지우세요 ─────────
    [Header("[TEST] 테스트 모드")]
    [Tooltip("켜면 게임 시작 시 패턴이 자동으로 나오지 않고 턴제도 돌지 않습니다.\n숫자 키로 원하는 패턴만 직접 재생해서 확인할 때 쓰세요.")]
    public bool isTest;
    // ───────── [TEST] 끝 ─────────

    [Header("패턴 목록 (인덱스 = 패턴 번호)")]
    [Tooltip("Element 0이 패턴 0입니다. 패턴을 추가하려면 Size를 늘리세요.")]
    public Pattern[] patterns;

    [Header("중력")]
    [Tooltip("중력 가속도 세기. 기본값은 9.81입니다.")]
    public float gravityPower = 9.81f;

    [Tooltip("연결하면 중력 변경 시 점프 높이 계산을 즉시 업데이트합니다. 비워두면 자동으로 찾습니다.")]
    public SansPlayer player;

    [Tooltip("체크하면 Random이 지금과 같은 방향을 뽑지 않습니다.\n연속으로 같은 방향이 나와서 중력이 안 바뀐 것처럼 보이는 걸 막아줍니다.")]
    public bool randomAvoidsSameDirection = true;

    [Tooltip("패턴이 전부 끝난 뒤 되돌릴 중력 방향.")]
    public GravityDir gravityOnFinish = GravityDir.Down;

    [Header("에디터 편의")]
    [Tooltip("체크하면 Q~P 키로 해당 패턴을 재생하고, 넘패드 1~4로 중력 방향을 바꿉니다.\n(넘패드 1=아래 2=오른쪽 3=위 4=왼쪽)")]
    public bool debugKeys = true;

    [Tooltip("체크하면 플레이 종료 시 중력을 아래 방향으로 되돌립니다.\nPhysics2D.gravity는 전역값이라 끄지 않으면 마지막 상태가 남습니다.")]
    public bool resetGravityOnQuit = true;

    /// <summary>패턴 개수. BattleManager 등에서 참고할 수 있습니다.</summary>
    public int PatternCount => patterns != null ? patterns.Length : 0;

    // 지금 재생 중인 패턴 번호 (콘솔 기록용)
    private int playingIndex = -1;

    // 마지막으로 적용된 방향 (Random 중복 방지용)
    private GravityDir currentDir = GravityDir.Down;

    // [TEST] 테스트 모드에서 박스를 직접 바꾸기 위한 참조
    private BoxManager boxes;

    private void Start()
    {
        if (player == null)
            player = FindFirstObjectByType<SansPlayer>();

        // [TEST] 테스트 모드면 턴 매니저를 꺼서 전투가 자동으로 시작되지 않게 한다
        if (isTest && BattleManager.instance != null)
            BattleManager.instance.gameObject.SetActive(false);
    }

    /// <summary>번호로 패턴을 가져옵니다. 범위를 벗어나면 null.</summary>
    public Pattern GetPattern(int index)
    {
        if (patterns == null) return null;
        if (index < 0 || index >= patterns.Length) return null;

        return patterns[index];
    }

    /// <summary>해당 패턴이 Big Box를 쓰는지. BattleManager가 참고합니다.</summary>
    public bool UsesBigBox(int index)
    {
        Pattern p = GetPattern(index);
        return p != null && p.useBigBox;
    }

    /// <summary>
    /// 버튼이나 다른 스크립트에서 패턴 번호로 재생을 시작합니다.
    /// </summary>
    public void PlayPatternButton(int index)
    {
        Pattern p = GetPattern(index);

        if (p == null)
        {
            Debug.LogWarning($"[YoumuPattern] 패턴 {index}이(가) 없습니다.", this);
            return;
        }

        playingIndex = index;
        StartCoroutine(PlayPattern(p));
    }

    /// <summary>콘솔 기록용 이름. "패턴 1 (Pattern 1)"</summary>
    private string PatternLabel(Pattern p)
    {
        string name = !string.IsNullOrEmpty(p.name) ? p.name
            : p.inversePatternParent != null ? p.inversePatternParent.name
            : p.steps.Length > 0 && p.steps[0] != null && p.steps[0].obj != null ? p.steps[0].obj.name
            : "이름 없음";

        return $"패턴 {playingIndex} ({name})";
    }

    /// <summary>
    /// 패턴을 순서대로 재생합니다. repeat 횟수만큼 처음부터 다시 반복합니다.
    /// 전조는 맨 처음 한 번만 나오고, 본 단계들만 반복됩니다.
    /// 각 오브젝트는 자기 Life Time이 지나면 스스로 꺼지므로,
    /// Next Step Delay를 짧게 주면 겹쳐서 등장합니다.
    /// 발판은 패턴이 시작될 때 켜지고 전부 끝난 뒤에 꺼집니다.
    /// </summary>
    public IEnumerator PlayPattern(Pattern pattern)
    {
        if (pattern == null || pattern.steps == null || pattern.steps.Length == 0)
            yield break;

        PatternStep[] steps = pattern.steps;
        int repeat = Mathf.Max(1, pattern.repeat);

        // [TEST] 이 패턴에서 받은 피해를 세기 시작한다
        if (SansPlayerStatus.instance != null) SansPlayerStatus.instance.BeginPatternDamage();

        // [TEST] 테스트 모드에서는 BattleManager가 꺼져 있어 박스를 바꿔줄 쪽이 없으므로 직접 맞춘다
        if (isTest)
            ApplyBox(pattern.useBigBox);

        // 시작 전 전부 끄기
        for (int i = 0; i < steps.Length; i++)
        {
            if (steps[i] != null && steps[i].obj != null)
                steps[i].obj.SetActive(false);
        }

        // 전조도 꺼둔다 (씬에 켜진 채로 저장됐거나 이전 재생이 중간에 끊긴 경우)
        if (pattern.omen != null && pattern.omen.omen != null)
            pattern.omen.omen.SetActive(false);

        // ---- 발판 켜기 ----
        if (pattern.platform != null)
        {
            // 이미 켜져 있으면 껐다 켜서 위치를 초기화한다 (MovingPlatform의 OnEnable 재실행)
            if (pattern.platform.activeSelf)
                pattern.platform.SetActive(false);
            pattern.platform.SetActive(true);
        }

        // ---- 전조 (패턴 시작 시 한 번만) ----
        if (pattern.omen != null && pattern.omen.omen != null)
        {
            pattern.omen.omen.SetActive(true);
            yield return new WaitForSeconds(pattern.omen.omenTime);
            pattern.omen.omen.SetActive(false);
        }

        // 마지막 오브젝트가 꺼지는 시각 (겹치는 패턴에서 뒷정리용)
        float latestOffTime = Time.time;

        for (int r = 0; r < repeat; r++)
        {
            // 매 반복마다 좌우 반전 여부를 무작위로 정한다
            SetInverse(pattern.inversePatternParent, Random.value < 0.5f);

            for (int i = 0; i < steps.Length; i++)
            {
                PatternStep step = steps[i];
                if (step == null || step.obj == null)
                    continue;

                SetDirection(step.gravity);

                if (step.gravityLeadTime > 0f)
                    yield return new WaitForSeconds(step.gravityLeadTime);

                // 켜고, 끄는 건 별도 코루틴에 맡긴다 (그래야 겹칠 수 있다)
                step.obj.SetActive(true);
                StartCoroutine(DeactivateAfter(step.obj, step.lifeTime));
                latestOffTime = Mathf.Max(latestOffTime, Time.time + step.lifeTime);

                // Next Step Delay가 0이면 이 단계가 끝날 때까지 기다린다
                float wait = step.nextStepDelay > 0f ? step.nextStepDelay : step.lifeTime;
                yield return new WaitForSeconds(wait);
            }
        }

        // 아직 남아서 켜져 있는 오브젝트가 다 사라질 때까지 대기
        float tail = latestOffTime - Time.time;
        if (tail > 0f)
            yield return new WaitForSeconds(tail);

        // ---- 발판 끄기 ----
        if (pattern.platform != null)
            pattern.platform.SetActive(false);

        // 패턴이 완전히 끝났으니 X 스케일을 원래대로
        SetInverse(pattern.inversePatternParent, false);

        SetDirection(gravityOnFinish);

        // [TEST] 이 패턴에서 받은 피해 합계 (테스트 무적일 때만 적힌다)
        if (SansPlayerStatus.instance != null) SansPlayerStatus.instance.ReportPatternDamage(PatternLabel(pattern));

        // [TEST] 테스트 모드면 턴을 넘기지 않는다
        if (isTest) yield break;

        if (BattleManager.instance != null)
            BattleManager.instance.OnPatternFinished();
    }

    /// <summary>
    /// [TEST] 박스를 이 패턴에 맞는 크기로 즉시 바꿉니다.
    /// 평소에는 BattleManager가 담당하지만, 테스트 모드에서는 그쪽이 꺼져 있어 여기서 처리합니다.
    /// </summary>
    private void ApplyBox(bool bigBox)
    {
        if (boxes == null)
            boxes = FindFirstObjectByType<BoxManager>();

        if (boxes != null)
            boxes.SetImmediate(bigBox);
    }

    /// <summary>
    /// patternParent의 X 스케일을 뒤집어 패턴 전체를 좌우 반전합니다.
    /// inverse가 true면 -1, false면 1이 됩니다.
    /// </summary>
    private void SetInverse(GameObject patternParent, bool inverse)
    {
        if (patternParent == null) return;

        Vector3 scale = patternParent.transform.localScale;
        scale.x = Mathf.Abs(scale.x) * (inverse ? -1f : 1f);
        patternParent.transform.localScale = scale;
    }

    /// <summary>
    /// 지정한 시간이 지난 뒤 오브젝트를 끕니다.
    /// </summary>
    private IEnumerator DeactivateAfter(GameObject obj, float lifetime)
    {
        if (lifetime > 0f)
            yield return new WaitForSeconds(lifetime);

        if (obj != null)
            obj.SetActive(false);
    }

    private void OnDestroy()
    {
        if (resetGravityOnQuit)
            Physics2D.gravity = new Vector2(0f, -gravityPower);
    }

    private void Update()
    {
        if (!debugKeys) return;
        if (!isTest) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // ---- Q~P: 해당 번호의 패턴 재생 (Q=0, W=1, ...) ----
        Key[] digits =
        {
            Key.Z, Key.X, Key.C, Key.V, Key.B,
            Key.N, Key.M, Key.L, Key.K, Key.J
        };

        for (int i = 0; i < digits.Length; i++)
        {
            if (kb[digits[i]].wasPressedThisFrame)
            {
                PlayPatternButton(i);
                return;
            }
        }

        // ---- 넘패드 1~4: 중력 방향 직접 변경 ----
        if (kb.numpad1Key.wasPressedThisFrame) SetDirection(GravityDir.Down);
        else if (kb.numpad2Key.wasPressedThisFrame) SetDirection(GravityDir.Right);
        else if (kb.numpad3Key.wasPressedThisFrame) SetDirection(GravityDir.Up);
        else if (kb.numpad4Key.wasPressedThisFrame) SetDirection(GravityDir.Left);
    }

    /// <summary>
    /// 중력 방향을 바꾸고 플레이어의 점프 역산값을 재계산합니다.
    /// None이면 아무것도 하지 않고, Random이면 4방향 중 하나를 뽑습니다.
    /// </summary>
    public void SetDirection(GravityDir dir)
    {
        if (dir == GravityDir.None) return;

        if (dir == GravityDir.Random)
            dir = PickRandomDirection();

        // ---- 무중력: 플레이어를 자유 이동 모드로 ----
        if (dir == GravityDir.Zero)
        {
            Physics2D.gravity = Vector2.zero;
            if (player != null) player.SetFreeMove(true);
            return;
        }

        // 다른 방향이 들어오면 자유 이동 해제
        if (player != null) player.SetFreeMove(false);

        switch (dir)
        {
            case GravityDir.Down:  Physics2D.gravity = new Vector2(0f, -gravityPower); break;
            case GravityDir.Right: Physics2D.gravity = new Vector2(gravityPower, 0f);  break;
            case GravityDir.Up:    Physics2D.gravity = new Vector2(0f, gravityPower);  break;
            case GravityDir.Left:  Physics2D.gravity = new Vector2(-gravityPower, 0f); break;
        }

        currentDir = dir;

        if (player != null)
            player.CalculateJump();
    }

    /// <summary>
    /// Down / Right / Up / Left 중 하나를 무작위로 반환합니다.
    /// </summary>
    private GravityDir PickRandomDirection()
    {
        // Down(1) ~ Left(4) 범위. Range(int)는 max 미포함이라 +1
        int min = (int)GravityDir.Down;
        int max = (int)GravityDir.Left + 1;

        if (!randomAvoidsSameDirection)
            return (GravityDir)Random.Range(min, max);

        // 현재 방향을 후보에서 빼고 3개 중 하나를 고른다
        int pick = Random.Range(min, max - 1);
        if (pick >= (int)currentDir)
            pick++;

        return (GravityDir)pick;
    }
}