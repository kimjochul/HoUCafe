using UnityEngine;

/// <summary>
/// 씬 3 효과음. 언더테일처럼 Z로 대사를 넘기거나 메뉴 버튼을 누를 때 "띵" 소리를 낸다.
/// 부르는 쪽은 SansSfx.Select()만 알면 된다. 씬에 없으면 아무 소리도 안 난다.
/// </summary>
public class SansSfx : MonoBehaviour
{
    private static SansSfx instance;

    [Tooltip("대사 넘기기·메뉴 버튼 소리")]
    public AudioClip selectClip;

    [Range(0f, 1f)] public float volume = 0.7f;

    private AudioSource source;

    private void Awake()
    {
        instance = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    public static void Select()
    {
        if (instance == null || instance.selectClip == null) return;
        instance.source.PlayOneShot(instance.selectClip, instance.volume * SoundVolume.Ui);   // 톱니 설정의 버튼음
    }
}
