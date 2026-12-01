using System;
using UnityEngine;

public class Move : MonoBehaviour
{
    public static Move Instance;
    
    private PlayerInputScript _playerInputScript;
    private Rigidbody2D _rigidbody2D;
    private Animator _animator;
    

    public float speed;
    void Awake()
    {
        if (Instance == null)
            Instance = this;
        
        _playerInputScript = GetComponent<PlayerInputScript>();
        _rigidbody2D = GetComponent<Rigidbody2D>();
        _animator = GetComponentInChildren <Animator>();
    }

    private void FixedUpdate()
    {
        Moving();
    }

    void Moving()
    {
        _animator.SetFloat("MoveY", _playerInputScript.move.y);

        if (_playerInputScript.move == Vector2.zero)
        {
            _animator.SetBool("Move", false);

        }
        else if (_playerInputScript.move != Vector2.zero)
        {
            _animator.SetBool("Move", true);
        }
        
        _rigidbody2D.linearVelocity = _playerInputScript.move * speed * Time.deltaTime;

        if (_playerInputScript.move.x > 0f)
        {
            _animator.gameObject.transform.localScale = new Vector3(3f, 3f, 3f);
        }
        else if (_playerInputScript.move.x < 0f)
        {
            _animator.gameObject.transform.localScale = new Vector3(-3f, 3f, 3f);
        }
        
    }
}
