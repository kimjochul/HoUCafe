using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 버튼을 누르면 AudioManager의 효과음을 낸다. 버튼마다 하나씩 붙는다(Tools → Sound → 모든 버튼에 클릭 소리 넣기).
/// OnClick 칸에 직접 넣지 않는 이유: AudioManager는 씬을 넘어 다니는 오브젝트라 다른 씬의 버튼 OnClick에서 가리킬 수 없다.
/// </summary>
[RequireComponent(typeof(Button))]
[DisallowMultipleComponent]
public class ButtonClickSound : MonoBehaviour
{
    private void Awake() => GetComponent<Button>().onClick.AddListener(PlayClick);

    private static void PlayClick()
    {
        if (AudioManager.instance != null) AudioManager.instance.Play();
    }
}