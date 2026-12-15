using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 씬을 넘어갈 때 화면을 검게 덮었다가 걷는다. 처음 쓸 때 스스로 만들고, 씬이 바뀌어도 남는다.
///   SceneFader.Out(할 일) : 화면을 검게 덮고, 다 덮이면 할 일을 한다(씬 열기 등)
///   SceneFader.In()      : 검은 화면을 걷는다
/// 덮여 있는 동안은 클릭이 막힌다. Time.timeScale이 0이어도 돈다.
/// 덮여 있는 동안은 검게 지우는 카메라도 켠다. 카페를 끄고 보스 씬을 여는 사이 카메라가 하나도 없는 순간이 생기기 때문이다.
/// </summary>
public class SceneFader : MonoBehaviour
{
    private const float FadeSeconds = 0.6f;   // 덮는 데, 걷는 데 각각 걸리는 시간
    private const float HoldSeconds = 0.2f;   // 다 덮인 뒤 할 일 전까지 잠깐 검은 채로

    private static SceneFader _instance;

    private CanvasGroup _group;
    private Camera _camera;
    private Coroutine _routine;

    /// <summary>화면을 검게 덮고, 다 덮이면 onCovered.</summary>
    public static void Out(Action onCovered) => Get().Fade(1f, HoldSeconds, onCovered);

    /// <summary>검은 화면을 걷는다. 덮여 있지 않으면 아무 일도 없다.</summary>
    public static void In()
    {
        if (_instance != null) _instance.Fade(0f, 0f, null);
    }

    // 맨 위에 그려지는 검은 화면을 만든다
    private static SceneFader Get()
    {
        if (_instance != null) return _instance;

        var go = new GameObject("[Canvas] Scene Fader", typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(Image));
        DontDestroyOnLoad(go);

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        go.GetComponent<Image>().color = Color.black;

        _instance = go.AddComponent<SceneFader>();
        _instance._group = go.GetComponent<CanvasGroup>();
        _instance._group.alpha = 0f;
        _instance._group.blocksRaycasts = false;

        // 아무것도 안 찍고 검게만 지운다. 다른 카메라보다 먼저 그려서 방해하지 않는다
        _instance._camera = go.AddComponent<Camera>();
        _instance._camera.clearFlags = CameraClearFlags.SolidColor;
        _instance._camera.backgroundColor = Color.black;
        _instance._camera.cullingMask = 0;
        _instance._camera.depth = -100;
        _instance._camera.enabled = false;
        return _instance;
    }

    private void Fade(float target, float hold, Action done)
    {
        if (_routine != null) StopCoroutine(_routine);
        _routine = StartCoroutine(FadeRoutine(target, hold, done));
    }

    private IEnumerator FadeRoutine(float target, float hold, Action done)
    {
        _group.blocksRaycasts = true;
        _camera.enabled = true;

        float from = _group.alpha;
        for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
        {
            _group.alpha = Mathf.Lerp(from, target, t / FadeSeconds);
            yield return null;
        }

        _group.alpha = target;
        _group.blocksRaycasts = target > 0f;
        _camera.enabled = target > 0f;
        if (hold > 0f) yield return new WaitForSecondsRealtime(hold);

        _routine = null;
        done?.Invoke();
    }
}
