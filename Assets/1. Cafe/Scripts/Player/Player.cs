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
        if (isCheering)
        {
            _rigidbody2D.linearVelocity = Vector2.zero;
            _animator.SetBool("isWalk", false);
            return;
        }
        
        if (_playerController.movement != Vector2.zero)
        {
            _animator.SetBool("isWalk", true);
            _animator.SetBool("isUp", _playerController.movement.y > 0);
            
            if (_playerController.movement.x != 0)
                transform.localScale = new Vector3(_playerController.movement.x > 0 ? 1 : -1, 1, 1);
                
        }
        else
        {
            _animator.SetBool("isWalk", false);
            _animator.SetBool("isUp", false);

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
        _animator.SetTrigger("Cheer"); // Any State와 연결된 Trigger 실행
        
        yield return new WaitForSeconds(duration); // 애니메이션 길이만큼 대기
        _animator.SetTrigger("CheerEnd");
        isCheering = false; // 다시 이동 가능
        CheeringChanged?.Invoke(false);
    }

    
}