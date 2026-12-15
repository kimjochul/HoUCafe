using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 언더테일식 공격 게이지. 막대가 좌우 끝을 오가다 Z를 누르면 멈추고,
/// 멈춘 자리가 가운데에 가까울수록 큰 피해를 준다.
///   초록(가운데) 안: 10 / 초록~노랑: 8~7 / 노랑~빨강: 6~3 / 빨강 바깥: 2~0
/// 구간은 가운데 0, 양 끝 1로 잰 거리다. 각 구간 안에서는 가운데 쪽일수록 큰 값.
/// SansUIManager.Fight가 Play로 띄우고, 멈추면 피해량(행동 배율 곱하기 전)을 넘겨준다.
/// </summary>
public class AttackMeter : MonoBehaviour
{
    [Header("UI")]
    [Tooltip("좌우로 움직이는 막대")]
    public RectTransform bar;

    [Header("움직임")]
    [Tooltip("막대가 한쪽 끝에서 반대쪽 끝까지 가는 시간(초). 작을수록 빠르다.")]
    [Min(0.05f)] public float crossTime = 0.9f;

    [Tooltip("멈춘 뒤 막대가 깜빡이며 머무는 시간(초)")]
    [Min(0f)] public float stopHoldTime = 0.5f;

    [Header("구간 경계 (가운데 0, 양 끝 1)")]
    [Range(0f, 1f)] public float greenEdge = 0.087f;
    [Range(0f, 1f)] public float yellowEdge = 0.351f;
    [Range(0f, 1f)] public float redEdge = 0.748f;

    [Header("구간별 피해 (가운데 쪽 x, 바깥쪽 y)")]
    public int greenDamage = 10;
    public Vector2Int greenToYellow = new Vector2Int(8, 7);
    public Vector2Int yellowToRed = new Vector2Int(6, 3);
    public Vector2Int outsideRed = new Vector2Int(2, 0);

    private RectTransform area;

    private void Awake()
    {
        area = (RectTransform)transform;
    }

    /// <summary>게이지를 띄운다. Z로 멈추면 onStopped에 피해량을 넘기고 스스로 꺼진다.</summary>
    public void Play(Action<int> onStopped)
    {
        gameObject.SetActive(true);
        StartCoroutine(Run(onStopped));
    }

    private IEnumerator Run(Action<int> onStopped)
    {
        float half = area.rect.width * 0.5f;
        float pos = -1f;   // -1 왼쪽 끝 ~ 1 오른쪽 끝
        float dir = 1f;

        MoveBar(pos, half);
        bar.gameObject.SetActive(true);

        // 공격 버튼을 누른 그 Z로 바로 멈추지 않게 한 프레임 넘긴다
        yield return null;

        while (Keyboard.current == null || !Keyboard.current.zKey.wasPressedThisFrame)
        {
            pos += dir * (2f / crossTime) * Time.deltaTime;

            // 끝에 닿으면 방향을 바꾼다
            if (pos >= 1f) { pos = 1f; dir = -1f; }
            else if (pos <= -1f) { pos = -1f; dir = 1f; }

            MoveBar(pos, half);
            yield return null;
        }

        int damage = DamageAt(Mathf.Abs(pos));

        // 멈춘 자리를 깜빡여서 보여 준다
        for (float t = 0f; t < stopHoldTime; t += 0.1f)
        {
            bar.gameObject.SetActive(!bar.gameObject.activeSelf);
            yield return new WaitForSeconds(0.1f);
        }

        gameObject.SetActive(false);
        onStopped?.Invoke(damage);
    }

    private void MoveBar(float pos, float half)
    {
        bar.anchoredPosition = new Vector2(pos * half, bar.anchoredPosition.y);
    }

    /// <summary>가운데로부터의 거리(0~1)에 따른 피해. 구간 안에서는 가운데 쪽일수록 크다.</summary>
    public int DamageAt(float distance)
    {
        if (distance <= greenEdge) return greenDamage;
        if (distance <= yellowEdge) return Lerp(greenToYellow, greenEdge, yellowEdge, distance);
        if (distance <= redEdge) return Lerp(yellowToRed, yellowEdge, redEdge, distance);
        return Lerp(outsideRed, redEdge, 1f, distance);
    }

    private static int Lerp(Vector2Int range, float from, float to, float distance)
    {
        float t = Mathf.InverseLerp(from, to, distance);
        return Mathf.RoundToInt(Mathf.Lerp(range.x, range.y, t));
    }
}
