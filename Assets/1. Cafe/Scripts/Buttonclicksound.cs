using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 버튼을 누르면 AudioManager의 효과음을 낸다. 버튼마다 하나씩 붙는다(Tools → Sound → 모든 버튼에 클릭 소리 넣기).
/// OnClick 칸에 직접 넣지 않는 이유: AudioManager는 씬을 넘어 다니는 오브젝트라 다른 씬의 버튼 OnClick에서 가리킬 수 없다.
/// 카페를 거치지 않고 보스 씬을 바로 켜면 AudioManager가 없다. 그때는 그 씬이 Fallback에 건 소리를 낸다.
/// </summary>
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class ButtonClickSound : MonoBehaviour
{
    /// <summary>AudioManager가 없을 때 대신 낼 소리. 씬 쪽이 걸고 치운다.</summary>
    public static Action Fallback;

    private void Awake() => GetComponent<Button>().onClick.AddListener(Play);

    public static void Play()
    {
        if (AudioManager.instance != null) AudioManager.instance.Play();
        else Fallback?.Invoke();
    }
}