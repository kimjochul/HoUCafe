using UnityEngine;

/// <summary>
/// x축을 따라 일정 속도로 이동하다가 목표 x좌표를 지나면 스스로 비활성화됩니다.
/// LineSpawner가 생성할 때 자동으로 붙이고 값을 채워주므로 직접 붙일 필요는 없습니다.
/// </summary>
public class LineMover : MonoBehaviour
{
    [Tooltip("이동 속도 (유닛/초). 항상 양수로 두세요. 방향은 Despawn X가 결정합니다.")]
    public float moveSpeed = 5f;

    [Tooltip("이 x좌표를 지나면 비활성화됩니다.\n부모가 있으면 부모 기준(로컬) x좌표입니다.")]
    public float despawnX = -10f;

    // +1이면 오른쪽으로, -1이면 왼쪽으로
    private float dirSign = -1f;

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    /// <summary>
    /// 스포너가 재사용할 때마다 호출합니다.
    /// 시작 위치까지 여기서 함께 세팅해야 풀에서 꺼낸 오브젝트가 이전 자리에 남지 않습니다.
    /// </summary>
    public void Setup(float speed, float targetX, Vector3 localStartPos)
    {
        moveSpeed = speed;
        despawnX = targetX;

        if (rb == null) rb = GetComponent<Rigidbody2D>();

        // 1) 트랜스폼 위치
        transform.localPosition = localStartPos;

        // 2) 리지드바디 위치도 같이 맞춘다.
        //    이걸 빼먹으면 물리 쪽이 이전(비활성화된) 위치를 기억하고 있다가 그 자리로 되돌린다.
        if (rb != null)
        {
            rb.position = LocalToWorld(localStartPos);
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }

        // 부모 기준(로컬) x로 방향을 정한다. 부모가 없으면 로컬 = 월드라 결과는 같다.
        dirSign = Mathf.Sign(despawnX - localStartPos.x);
    }

    private void FixedUpdate()
    {
        float step = moveSpeed * dirSign * Time.fixedDeltaTime;

        Vector3 local = transform.localPosition;
        local.x += step;

        if (rb != null)
            rb.MovePosition(LocalToWorld(local));
        else
            transform.localPosition = local;

        // 목표 지점을 지났는지 (방향에 상관없이 동작)
        float remaining = (despawnX - local.x) * dirSign;
        if (remaining <= 0f)
            gameObject.SetActive(false);
    }

    /// <summary>
    /// 부모 기준 좌표를 월드 좌표로 바꾼다. 부모가 없으면 그대로 반환.
    /// </summary>
    private Vector2 LocalToWorld(Vector3 localPos)
    {
        Transform parent = transform.parent;
        return parent != null ? (Vector2)parent.TransformPoint(localPos) : (Vector2)localPos;
    }
}