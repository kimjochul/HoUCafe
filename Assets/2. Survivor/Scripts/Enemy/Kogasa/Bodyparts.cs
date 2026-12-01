using UnityEngine;

/// <summary>
/// 자식까지 포함한 스프라이트 전부의 투명도를 한꺼번에 조절한다.
///
/// 알파를 그대로 덮어쓰지 않고, 처음 있던 알파에 배율을 곱한다.
/// 그림자처럼 원래 반투명한 스프라이트를 1로 되돌리면 시커멓게 박힌다.
/// 색(RGB)은 건드리지 않는다. 피격 깜빡임 같은 게 색을 쓰고 있어도 망가지지 않게.
/// </summary>
public sealed class SpriteFader
{
    private readonly SpriteRenderer[] _renderers;
    private readonly float[] _baseAlpha;

    public SpriteFader(GameObject root)
    {
        _renderers = root.GetComponentsInChildren<SpriteRenderer>(true);
        _baseAlpha = new float[_renderers.Length];

        for (int i = 0; i < _renderers.Length; i++)
            _baseAlpha[i] = _renderers[i].color.a;
    }

    /// <param name="factor">1이면 원래 모습, 0이면 완전히 투명.</param>
    public void Set(float factor)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            Color c = _renderers[i].color;
            c.a = _baseAlpha[i] * factor;
            _renderers[i].color = c;
        }
    }
}

/// <summary>
/// 자식까지 포함한 콜라이더를 한꺼번에 켜고 끈다. 끄면 맞지도 닿지도 않는 무적이 된다.
///
/// 켤 때는 처음에 켜져 있던 것만 켠다. 일부러 꺼 둔 콜라이더까지 켜면 안 되니까.
/// </summary>
public sealed class ColliderSwitch
{
    private readonly Collider2D[] _colliders;
    private readonly bool[] _baseEnabled;

    public ColliderSwitch(GameObject root)
    {
        _colliders = root.GetComponentsInChildren<Collider2D>(true);
        _baseEnabled = new bool[_colliders.Length];

        for (int i = 0; i < _colliders.Length; i++)
            _baseEnabled[i] = _colliders[i].enabled;
    }

    public void Set(bool on)
    {
        for (int i = 0; i < _colliders.Length; i++)
            _colliders[i].enabled = on && _baseEnabled[i];
    }
}