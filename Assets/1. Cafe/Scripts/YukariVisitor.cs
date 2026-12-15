using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 대화하러 오는 유카리. Yukari 프리팹에 붙인다. 걷기는 DayEventManager가 시킨다.
///   입구 → 출발점(손님과 같은 길) → 호유를 향해 곧장 → 호유와 거리가 Talk Distance가 되면 멈춘다
///   대화가 끝나면 출발점 → 입구로 걸어 나가서 사라진다
/// 좌표는 손님처럼 FanManager의 fanSpawner 기준 로컬. 걷는 속도는 월드 기준이라 부모 크기와 상관없이 늘 같다. 애니메이션 파라미터는 손님과 같다(isWalk, isUp, isDown).
/// 프리팹 그림은 오른쪽을 보고 있다고 본다.
/// 코루틴으로만 움직인다(Update 없음).
/// </summary>
public class YukariVisitor : MonoBehaviour
{
    // 초당 걷는 거리(월드 기준). 들어올 때, 다가갈 때, 나갈 때 모두 같다
    private const float MoveSpeed = 10f;

    private Animator _anim;
    private bool _hasWalk, _hasUp, _hasDown;

    private void Awake()
    {
        _anim = GetComponentInChildren<Animator>();

        // 없는 파라미터를 건드리면 매번 경고가 뜬다. 있는 것만 쓴다
        if (_anim != null)
            foreach (AnimatorControllerParameter p in _anim.parameters)
            {
                if (p.name == "isWalk") _hasWalk = true;
                if (p.name == "isUp") _hasUp = true;
                if (p.name == "isDown") _hasDown = true;
            }
    }

    /// <summary>로컬 좌표 지점들을 차례로 걷는다.</summary>
    public IEnumerator WalkLocal(params Vector3[] points)
    {
        foreach (Vector3 point in points)
        {
            // 로컬로 움직이면 부모(fanSpawner) 크기만큼 속도가 바뀐다. 월드 좌표로 바꿔서 걷는다
            Vector3 target = transform.parent != null ? transform.parent.TransformPoint(point) : point;

            while ((transform.position - target).sqrMagnitude > 0.0001f)
            {
                Vector3 before = transform.position;
                transform.position = Vector3.MoveTowards(before, target, MoveSpeed * Time.deltaTime);
                Face(transform.position - before);
                yield return null;
            }
        }
        Face(Vector3.zero);
    }

    /// <summary>target을 향해 곧장 걷다가 거리가 distance 이하가 되면 멈춘다.</summary>
    public IEnumerator Approach(Transform target, float distance)
    {
        while (target != null && Vector2.Distance(transform.position, target.position) > distance)
        {
            Vector3 before = transform.position;
            transform.position = Vector3.MoveTowards(before, target.position, MoveSpeed * Time.deltaTime);
            Face(transform.position - before);

            // 위아래로 더 많이 움직여도(대각선) 얼굴은 늘 호유 쪽
            FaceToward(target.position.x - transform.position.x);
            yield return null;
        }
        Face(Vector3.zero);

        // 멈추면 호유 쪽을 본다
        if (target != null) FaceToward(target.position.x - transform.position.x);
    }

    /// <summary>로컬 좌표 지점들을 따라 걸어 나가서 사라진다.</summary>
    public void Leave(params Vector3[] points) => Leave(null, points);

    /// <summary>걸어 나가서 사라진 뒤 onGone을 부른다.</summary>
    public void Leave(Action onGone, params Vector3[] points) => StartCoroutine(LeaveRoutine(points, onGone));

    private IEnumerator LeaveRoutine(Vector3[] points, Action onGone)
    {
        yield return WalkLocal(points);
        onGone?.Invoke();
        Destroy(gameObject);
    }

    // 손님과 같은 규칙: 위아래면 isUp/isDown, 옆이면 isWalk. 유카리 그림은 오른쪽을 보고 있어서 왼쪽으로 갈 때 x 스케일을 뒤집는다
    private void Face(Vector3 direction)
    {
        bool moving = direction.sqrMagnitude > 0f;
        bool vertical = Mathf.Abs(direction.y) > Mathf.Abs(direction.x);

        if (_anim != null)
        {
            if (_hasUp) _anim.SetBool("isUp", moving && vertical && direction.y > 0f);
            if (_hasDown) _anim.SetBool("isDown", moving && vertical && direction.y < 0f);
            if (_hasWalk) _anim.SetBool("isWalk", moving && !vertical);
        }

        if (moving && !vertical) FaceToward(direction.x);
    }

    private void FaceToward(float x)
    {
        if (Mathf.Approximately(x, 0f)) return;

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x) * (x > 0f ? 1f : -1f);
        transform.localScale = scale;
    }
}
