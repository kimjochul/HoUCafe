using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SansPlayerStatus))]
public class SansPlayer : MonoBehaviour
{
    public static SansPlayer instance;

    [Header("Move")]
    [Tooltip("좌우 이동 속도 (유닛/초). 5면 1초에 타일 5칸을 지나갑니다.")]
    public float moveSpeed = 2f;

    [Tooltip("무중력(GravityDir.Zero) 상태에서의 8방향 이동 속도 (유닛/초).\n중력이 없어 계속 움직이는 상태라 보통 일반 이동 속도보다 낮게 잡습니다.")]
    public float freeMoveSpeed = 5f;

    [Header("Jump (단위: 유니티 유닛 = 타일 개수)")]
    [Tooltip("스페이스바를 톡 눌렀다 바로 뗐을 때 올라가는 높이. 어떤 경우에도 이 높이는 보장됩니다.")]
    public float minJumpHeight = 0.1f;

    [Tooltip("스페이스바를 끝까지 누르고 있었을 때 도달하는 최고 높이.\n최소 높이보다 작게 넣으면 자동으로 최소 높이로 맞춰집니다.")]
    public float maxJumpHeight = 1.8f;

    [Tooltip("스페이스바를 눌러서 상승이 유지되는 최대 시간(초).\n0.2면 0.2초까지만 반영되고, 그 뒤로는 계속 눌러도 더 올라가지 않습니다.\n짧게 잡을수록 같은 최고 높이에 더 빠르게 도달합니다.")]
    [Min(0f)] public float maxHoldTime = 0.2f;

    [Tooltip("점프 전체가 얼마나 빠르게 진행될지. 도달 높이는 그대로 두고 속도만 바뀝니다.\n1 = 기본, 2 = 최고점까지 걸리는 시간이 절반, 0.5 = 두 배로 느긋하게.\n내부적으로 상승 중 중력을 이 값의 제곱만큼 강하게 걸고 점프 속도도 함께 올립니다.")]
    [Min(0.01f)] public float jumpPower = 1.1f;

    [Tooltip("떨어질 때 중력을 몇 배로 강하게 할지.\n1 = 올라갈 때와 동일, 2~2.5 = 묵직하게 떨어짐. 상승 높이에는 영향을 주지 않습니다.")]
    public float fallMultiplier = 2.5f;

    [Header("이스터에그: 박스 밖으로 떨어짐")]
    [Tooltip("이 높이(y)보다 아래로 떨어지면 플레이어를 끈다.\n발판이 벽에 붙을 때 끼어들면 박스 밖으로 밀려나는데, 일부러 남겨 둔 이스터에그다.")]
    public float fallOutY = -10f;

    [Tooltip("처음 떨어졌다 돌아올 때 한 번만, 요우무에게 주는 피해가 이만큼 곱해진다(행동 배율과 같이 쌓인다).")]
    [Min(1f)] public float fallOutAttackBonus = 2f;

    // 보너스는 전투당 한 번만
    private bool fallOutBonusGiven;

    /// <summary>이번 패턴에서 박스 밖으로 떨어졌는지. 다음 플레이어 턴에 BattleManager가 확인하고 되돌린다.</summary>
    public bool FellOut { get; private set; }

    [Header("보조 (조작감)")]
    [Tooltip("발판에서 떨어진 직후에도 점프를 허용하는 유예 시간(초).\n낭떠러지 끝에서 점프가 씹히는 현상을 막아줍니다. 보통 0.1 전후.")]
    public float coyoteTime = 0.1f;

    [Tooltip("착지하기 직전에 미리 누른 점프를 기억해두는 시간(초).\n착지하자마자 자동으로 점프가 나갑니다. 보통 0.1 전후.")]
    public float jumpBufferTime = 0.1f;

    [Header("Ground Check")]
    [Tooltip("바닥 감지 기준점. 플레이어 자식으로 빈 오브젝트를 만들어 발바닥 위치에 두고 여기에 넣으세요.")]
    public Transform groundCheck;

    [Tooltip("바닥 감지 원의 반지름. 캐릭터 폭보다 약간 작게 잡는 것이 좋습니다.\n씬 뷰에서 초록색 원으로 표시됩니다.")]
    public float groundCheckRadius = 0.05f;

    [Tooltip("바닥으로 인정할 레이어. 발판 오브젝트들의 레이어를 Wall로 바꾼 뒤 여기서 체크하세요.\n비워두면 점프가 아예 되지 않습니다.")]
    public LayerMask groundLayer;

    // 최대 점프 높이로부터 역산된 초기 상승 속도(유닛/초).
    private float jumpVelocity;

    // 손을 뗐을 때 남기는 상승 속도(유닛/초). 최소 점프 높이로부터 역산됩니다.
    private float cutVelocity;

    // 입력 관련
    private SansPlayerStatus status;
    private Rigidbody2D rb;
    private float moveInput;
    private bool isGrounded;
    private bool jumpHeld;
    private bool freeMove;
    private float savedGravityScale = 1f;
    private float moveInputVertical;
    private float coyoteCounter;
    private float jumpBufferCounter;
    private bool isBoosting;      // 홀드로 계속 상승 중인가
    private float holdTimer;
    
    // 턴제 관련
    private bool controlEnabled = true;

    // ─────────────────────────────────────────────
    //  애니메이터가 읽는 상태
    // ─────────────────────────────────────────────

    /// <summary>입력이 들어와 실제로 움직이는 중인지. 무중력에서는 상하 입력도 포함한다.</summary>
    public bool IsMoving =>
        Mathf.Abs(moveInput) > 0.01f ||
        (freeMove && Mathf.Abs(moveInputVertical) > 0.01f);

    /// <summary>바닥에 닿아 있는지.</summary>
    public bool IsGrounded => isGrounded;

    /// <summary>무중력 자유 이동 모드인지.</summary>
    public bool IsFreeMove => freeMove;

    /// <summary>현재 좌우 입력값. -1 / 0 / +1</summary>
    public float MoveInput => moveInput;

    private void Awake()
    {
        if (instance == null)
            instance = this;
        else
            Destroy(gameObject);

        rb = GetComponent<Rigidbody2D>();
        rb.freezeRotation = true;

        status = GetComponent<SansPlayerStatus>();
        status.OnDied += OnPlayerDied;

        CalculateJump();
    }

    private void OnDestroy()
    {
        if (status != null) status.OnDied -= OnPlayerDied;
    }

    private void OnValidate()
    {
        if (maxHoldTime < 0f) maxHoldTime = 0f;
        if (maxJumpHeight < minJumpHeight) maxJumpHeight = minJumpHeight;

        CalculateJump();
    }

    /// <summary>
    /// 점프는 항상 최대 높이에 해당하는 속도로 시작하고,
    /// 스페이스바를 떼는 순간(또는 홀드 시간이 끝나면) 상승 속도를 잘라서 높이를 줄인다.
    ///
    /// 초기 속도 : v = sqrt(2 * g * 최대높이)   -> 끝까지 누르면 최대 높이
    /// 컷 속도   : vc = sqrt(2 * g * 최소높이)  -> 즉시 떼면 딱 최소 높이만 남음
    /// </summary>
    public void CalculateJump()
    {
        Rigidbody2D body = rb != null ? rb : GetComponent<Rigidbody2D>();
        if (body == null) return;

        // 중력의 Y축 전용이 아닌, 현재 전체 중력 벡터의 크기를 사용
        float g = Physics2D.gravity.magnitude * body.gravityScale;
        if (g <= 0f) return;

        // 상승 구간에서 실제로 걸리는 중력. jumpPower의 제곱에 비례한다.
        // (높이 H가 고정일 때 도달 시간 t = sqrt(2H / g) 이므로, g를 4배로 하면 시간이 절반)
        float gRise = g * jumpPower * jumpPower;

        jumpVelocity = Mathf.Sqrt(2f * gRise * maxJumpHeight);
        cutVelocity = Mathf.Sqrt(2f * gRise * minJumpHeight);
    }

    // ─────────────────────────────────────────────
    //  행동
    // ─────────────────────────────────────────────
    
    /// <summary>플레이어 턴 동안 조작을 막는다. BattleManager가 호출한다.</summary>
    public void SetControlEnabled(bool on)
    {
        controlEnabled = on;

        if (!on)
        {
            moveInput = 0f;
            moveInputVertical = 0f;
            jumpHeld = false;
            isBoosting = false;
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }
    }

    /// <summary>게이지·배율과 상관없이 정해진 피해를 준다(즉살 루트).</summary>
    public int AttackFixed(int damage)
    {
        if (YoumuStatus.instance != null) YoumuStatus.instance.TakeDamage(damage);
        return damage;
    }

    /// <summary>
    /// 보스를 공격한다. meterDamage는 공격 게이지에서 나온 피해, 여기에 행동 배율을 곱한다.
    /// 반환값은 실제로 들어간 피해량.
    /// </summary>
    public int Attack(int meterDamage)
    {
        int damage = status.ScaleAttack(meterDamage);

        YoumuStatus boss = YoumuStatus.instance;
        if (boss != null) boss.TakeDamage(damage);

        return damage;
    }

    /// <summary>사망하면 입력과 이동을 멈춘다. status.OnDied가 호출한다.</summary>
    private void OnPlayerDied()
    {
        moveInput = 0f;
        moveInputVertical = 0f;
        jumpHeld = false;
        isBoosting = false;
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
    }

    // ─────────────────────────────────────────────
    //  입력 / 이동
    // ─────────────────────────────────────────────

    private void Update()
    {
        // 죽었으면 입력을 아예 받지 않는다
        if (status.isDead) return;
        if (!controlEnabled) return;

        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        // ---- 좌우 입력 ----
        moveInput = 0f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput += 1f;

        // ---- 무중력 모드: 상하 입력만 받고 점프/회전 없음 ----
        if (freeMove)
        {
            moveInputVertical = 0f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInputVertical -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInputVertical += 1f;
            return;
        }

        // 1. 중력 방향에 맞춰 플레이어 회전 맞추기
        UpdateRotationByGravity();

        jumpHeld = kb.spaceKey.isPressed;
        isGrounded = CheckGrounded();

        // ---- 코요테 타임 / 점프 버퍼 ----
        if (isGrounded) coyoteCounter = coyoteTime;
        else coyoteCounter -= Time.deltaTime;

        if (kb.spaceKey.wasPressedThisFrame) jumpBufferCounter = jumpBufferTime;
        else jumpBufferCounter -= Time.deltaTime;

        if (jumpBufferCounter > 0f && coyoteCounter > 0f)
        {
            StartJump();
            jumpBufferCounter = 0f;
            coyoteCounter = 0f;
        }
    }

    private void FixedUpdate()
    {
        // 죽었으면 물리 이동도 전부 정지
        if (status.isDead)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // 이스터에그: 박스 밖으로 떨어졌으면 그대로 끈다 (패턴이 끝나면 어차피 꺼지고, 보스 턴에 다시 켜진다)
        if (transform.position.y < fallOutY)
        {
            FellOut = true;
            gameObject.SetActive(false);
            return;
        }

        if (freeMove)
        {
            Vector2 dir = new Vector2(moveInput, moveInputVertical);
            if (dir.sqrMagnitude > 1f) dir.Normalize();
            rb.linearVelocity = dir * freeMoveSpeed;
            return;
        }

        // 플레이어 기준 로컬 상승 속도(transform.up 방향의 속도)
        float currentUpVelocity = Vector2.Dot(rb.linearVelocity, transform.up);

        // ---- 로컬 기준 좌우 이동 ----
        rb.linearVelocity = (Vector2)transform.right * (moveInput * moveSpeed) + (Vector2)transform.up * currentUpVelocity;

        // ---- 손을 떼면 상승 속도를 잘라낸다 ----
        if (isBoosting)
        {
            holdTimer += Time.fixedDeltaTime;

            float upVel = Vector2.Dot(rb.linearVelocity, transform.up);
            // 천장에 부딪혀 이미 상승이 멈췄으면 종료
            bool blocked = upVel <= 0f && holdTimer > Time.fixedDeltaTime;

            if (!jumpHeld || holdTimer >= maxHoldTime || blocked)
            {
                isBoosting = false;

                // 남은 상승 속도를 최소 높이에 해당하는 값으로 깎는다
                if (upVel > cutVelocity)
                {
                    float currentRightVel = Vector2.Dot(rb.linearVelocity, transform.right);
                    rb.linearVelocity = (Vector2)transform.right * currentRightVel + (Vector2)transform.up * cutVelocity;
                }
            }
        }

        // ---- 상승 / 낙하 중력 보정 ----
        float verticalVelocity = Vector2.Dot(rb.linearVelocity, transform.up);

        // 상승 구간은 jumpPower의 제곱만큼 중력을 키운다 (높이는 유지, 시간만 단축)
        float gravityMultiplier = jumpPower * jumpPower;

        // 낙하 구간은 거기에 fallMultiplier를 한 번 더 곱한다
        if (verticalVelocity < 0f)
            gravityMultiplier *= fallMultiplier;

        if (gravityMultiplier > 1f)
        {
            // 중력 벡터 방향으로 가속도 추가 적용
            rb.linearVelocity += Physics2D.gravity * rb.gravityScale * (gravityMultiplier - 1f) * Time.fixedDeltaTime;
        }
    }

    /// <summary>
    /// 현재 물리 중력(Physics2D.gravity) 방향에 따라 플레이어의 위쪽 방향(transform.up)을 맞춥니다.
    /// </summary>
    /// <summary>
    /// 떨어졌던 플레이어를 박스 가운데(원점)로 되돌리고, 처음 한 번만 보상으로 공격 배율을 Fall Out Attack Bonus배 한다.
    /// 꺼진 상태에서 부르고, 다음에 켜질 때 그 자리에서 시작한다.
    /// </summary>
    public void ReturnFromFall()
    {
        FellOut = false;
        transform.position = Vector3.zero;
        if (fallOutBonusGiven) return;
        fallOutBonusGiven = true;
        status.MultiplyAttack(fallOutAttackBonus);
    }

    private void UpdateRotationByGravity()
    {
        Vector2 gravityDir = Physics2D.gravity.normalized;
        if (gravityDir != Vector2.zero)
        {
            // 중력의 반대 방향을 플레이어의 위쪽(Up)으로 설정
            transform.up = -gravityDir;
        }
    }

    private void StartJump()
    {
        float currentRightVel = Vector2.Dot(rb.linearVelocity, transform.right);
        rb.linearVelocity = (Vector2)transform.right * currentRightVel + (Vector2)transform.up * jumpVelocity;
        isBoosting = true;
        holdTimer = 0f;
    }

    private bool CheckGrounded()
    {
        if (groundCheck == null)
            return false;

        return Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundLayer);
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);

        // 로컬 방향에 맞춘 최소 / 최대 점프 높이 미리보기
        Vector3 basePos = groundCheck.position;
        Vector3 rightVec = transform.right;
        Vector3 upVec = transform.up;

        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(basePos - rightVec * 0.5f + upVec * minJumpHeight,
                        basePos + rightVec * 0.5f + upVec * minJumpHeight);
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(basePos - rightVec * 0.5f + upVec * maxJumpHeight,
                        basePos + rightVec * 0.5f + upVec * maxJumpHeight);
    }

    /// <summary>
    /// 외부 스크립트나 이벤트에서 중력 방향을 회전시키고자 할 때 호출하는 헬퍼 함수
    /// 예: SetGravityAngle(0) -> 아래, SetGravityAngle(90) -> 오른쪽, SetGravityAngle(180) -> 위
    /// </summary>
    public void SetGravityAngle(float angle)
    {
        // 0도가 아래쪽(기본 중력)이 되도록 회전 계산
        float rad = (angle - 90f) * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));

        Physics2D.gravity = dir * 9.81f;
        CalculateJump();
    }

    /// <summary>
    /// 무중력 자유 이동 모드를 켜고 끕니다. 켜면 방향키로 8방향 이동, 점프 없음.
    /// </summary>
    public void SetFreeMove(bool on)
    {
        if (freeMove == on) return;
        freeMove = on;

        if (on)
        {
            savedGravityScale = rb.gravityScale;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            transform.up = Vector2.up;   // 무중력이니 똑바로 세운다
            isBoosting = false;
        }
        else
        {
            rb.gravityScale = savedGravityScale;
            CalculateJump();
        }
    }
}