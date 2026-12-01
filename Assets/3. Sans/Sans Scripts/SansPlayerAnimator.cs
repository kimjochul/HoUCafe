using UnityEngine;

/// <summary>
/// SansPlayer의 상태를 읽어 Animator 파라미터로 전달한다.
/// 애니메이션 전환은 전부 Animator의 트랜지션이 담당한다.
///
/// 무중력에서는 IsGrounded를 항상 true로 넘겨 Jump 상태로 넘어가지 않게 한다.
/// (무중력에는 점프가 없고 Idle / Walk만 있다)
/// </summary>
[RequireComponent(typeof(SansPlayer))]
[RequireComponent(typeof(SansPlayerStatus))]
public class SansPlayerAnimator : MonoBehaviour
{
    [Tooltip("체크하면 좌우 입력에 따라 스프라이트를 뒤집습니다.")]
    public bool flipByDirection = true;
    
    private static readonly int IsMovingID = Animator.StringToHash("IsMoving");
    private static readonly int IsGroundedID = Animator.StringToHash("IsGrounded");
    private static readonly int DeadID = Animator.StringToHash("Dead");
    private static readonly int IsFreeMoveID = Animator.StringToHash("IsFreeMove");

    private SpriteRenderer spriteRenderer;
    private Animator animator;

    private SansPlayer player;
    private SansPlayerStatus status;

    private void Awake()
    {
        player = GetComponent<SansPlayer>();
        status = GetComponent<SansPlayerStatus>();

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    private void OnEnable()
    {
        if (status != null) status.OnDied += HandleDied;
    }

    private void OnDisable()
    {
        if (status != null) status.OnDied -= HandleDied;
    }

    private void HandleDied()
    {
        if (animator != null) animator.SetBool(DeadID, true);
    }

    private void Update()
    {
        if (animator == null || player == null) return;
        
        // 죽었으면 다른 파라미터는 건드리지 않는다
        if (status != null && status.isDead) return;
        Debug.Log($"grounded={player.IsGrounded} freeMove={player.IsFreeMove}");
        
        bool moving = player.IsMoving;

        animator.SetBool(IsMovingID, moving);
        // 무중력이면 공중이어도 땅에 있는 것처럼 처리 -> Jump 상태로 안 넘어간다
        animator.SetBool(IsGroundedID, player.IsGrounded || player.IsFreeMove);
        animator.SetBool(IsFreeMoveID, player.IsFreeMove);

        // 좌우 반전. 위아래만 누를 때는 마지막 방향을 유지한다.
        if (flipByDirection && spriteRenderer != null && Mathf.Abs(player.MoveInput) > 0.01f)
            spriteRenderer.flipX = player.MoveInput < 0f;
    }
}