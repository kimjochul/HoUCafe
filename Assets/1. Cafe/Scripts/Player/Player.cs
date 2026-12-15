using System;
using System.Collections;
using UnityEngine;

public class Player : MonoBehaviour
{
    private Rigidbody2D _rigidbody2D;
    private PlayerController _playerController;
    private Animator _animator;
    
    [Header("능력치")]
    [Header("이동속도")]
    public float speed;

    [Header("모에모에 큥 하는 중")] 
    public bool isCheering;

    /// <summary>응원을 시작하면 true, 끝나면 false. 응원하는 동안 E/Q를 숨기는 데 쓴다.</summary>
    public event Action<bool> CheeringChanged;

    private int _locks;

    /// <summary>대화 등으로 묶여 있어 못 움직이는지(E/Q도 안 된다).</summary>
    public bool IsLocked => _locks > 0;

    /// <summary>묶이면 true, 풀리면 false.</summary>
    public event Action<bool> LockChanged;

    /// <summary>못 움직이게 묶는다. 부른 만큼 Unlock을 불러야 풀린다.</summary>
    public void Lock()
    {
        _locks++;
        if (_locks == 1) LockChanged?.Invoke(true);
    }

    public void Unlock()
    {
        if (_locks == 0) return;
        _locks--;
        if (_locks == 0) LockChanged?.Invoke(false);
    }

    // 애니메이터 파라미터는 문자열 대신 미리 구한 해시로 넘긴다. FixedUpdate마다 문자열을 해시로 바꾸지 않게
    private static readonly int IsWalkHash = Animator.StringToHash("isWalk");
    private static readonly int IsUpHash = Animator.StringToHash("isUp");
    private static readonly int CheerHash = Animator.StringToHash("Cheer");
    private static readonly int CheerEndHash = Animator.StringToHash("CheerEnd");

    void Awake()
    {
        _rigidbody2D = GetComponent<Rigidbody2D>();
        _playerController = GetComponent<PlayerController>();
        _animator = GetComponent<Animator>();
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        Move();
    }

    void Move()
    {
        if (isCheering || IsLocked)
        {
            _rigidbody2D.linearVelocity = Vector2.zero;
            _animator.SetBool(IsWalkHash, false);
            return;
        }

        if (_playerController.movement != Vector2.zero)
        {
            _animator.SetBool(IsWalkHash, true);
            _animator.SetBool(IsUpHash, _playerController.movement.y > 0);

            if (_playerController.movement.x != 0)
                transform.localScale = new Vector3(_playerController.movement.x > 0 ? 1 : -1, 1, 1);

        }
        else
        {
            _animator.SetBool(IsWalkHash, false);
            _animator.SetBool(IsUpHash, false);

        }
        
        _rigidbody2D.linearVelocity = _playerController.movement * speed;
    }

    public IEnumerator CheerRoutine(float duration)
    {
        if (isCheering)
            yield break;
        
        isCheering = true;
        CheeringChanged?.Invoke(true);
        GameStats.RecordCheer();   // 엔딩 기록
        _animator.SetTrigger(CheerHash); // Any State와 연결된 Trigger 실행

        yield return new WaitForSeconds(duration); // 애니메이션 길이만큼 대기
        _animator.SetTrigger(CheerEndHash);
        isCheering = false; // 다시 이동 가능
        CheeringChanged?.Invoke(false);
    }

    
}