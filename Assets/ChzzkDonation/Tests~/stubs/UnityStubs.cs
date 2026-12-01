// Compile-only stand-ins for the Unity APIs the Chzzk scripts touch. Not Unity.
using System;
using System.Collections;
namespace UnityEngine
{
    public class Object { public string name = ""; }
    public class Component : Object { public GameObject gameObject = new GameObject(); }
    public class Behaviour : Component { public bool enabled = true; }
    // Unity의 '파괴된 오브젝트 == null' 비교는 흉내 내지 않는다. 여기서는 늘 살아 있다.
    public class Coroutine { }
    public class MonoBehaviour : Behaviour
    {
        public Coroutine StartCoroutine(IEnumerator routine) { while (routine.MoveNext()) { if (routine.Current is IEnumerator inner) while (inner.MoveNext()) { } } return new Coroutine(); }
        public void StopCoroutine(Coroutine routine) { }
        public void StopAllCoroutines() { }
    }
    public class GameObject : Object { public bool activeSelf { get; private set; } public void SetActive(bool v) { activeSelf = v; Console.WriteLine($"  [stub] {name} SetActive({v})"); } }
    public static class Debug
    {
        public static bool isDebugBuild => true;
        public static void Log(object m, Object c = null) => Console.WriteLine("  [Log] " + m);
        public static void LogWarning(object m, Object c = null) => Console.WriteLine("  [Warn] " + m);
        public static void LogError(object m, Object c = null) => Console.WriteLine("  [Err] " + m);
        public static void LogException(Exception e, Object c = null) => Console.WriteLine("  [Exc] " + e);
    }
    public enum RuntimePlatform { WindowsPlayer, WebGLPlayer }
    public static class Application
    {
        public static RuntimePlatform platform => RuntimePlatform.WindowsPlayer;
        public static bool isEditor => true;
        public static Action<string> OpenUrlHook;
        public static void OpenURL(string url) => OpenUrlHook?.Invoke(url);
    }
    public class WaitForSecondsRealtime { public WaitForSecondsRealtime(float s) { } }
    public static class Mathf { public static float Max(float a, float b) => Math.Max(a, b); public static float Lerp(float a, float b, float t) => a + (b - a) * Math.Clamp(t, 0, 1); }
    public static class Random { static readonly System.Random R = new System.Random(1); public static int Range(int a, int b) => R.Next(a, b); }
    [AttributeUsage(AttributeTargets.Field)] public class SerializeField : Attribute { }
    [AttributeUsage(AttributeTargets.Field)] public class HeaderAttribute : Attribute { public HeaderAttribute(string h) { } }
    [AttributeUsage(AttributeTargets.Field)] public class TooltipAttribute : Attribute { public TooltipAttribute(string t) { } }
    [AttributeUsage(AttributeTargets.Class)] public class DisallowMultipleComponent : Attribute { }
    [AttributeUsage(AttributeTargets.Method)] public class ContextMenu : Attribute { public ContextMenu(string n) { } }
}
namespace UnityEngine.Events
{
    public delegate void UnityAction();
    public class UnityEvent { public event Action Fired; public void Invoke() { Fired?.Invoke(); } public void AddListener(UnityAction a) => Fired += () => a(); }
    public class UnityEvent<T> { public event Action<T> Fired; public void Invoke(T v) { Fired?.Invoke(v); } }
}
namespace UnityEngine.UI
{
    public class Button : UnityEngine.Behaviour { public bool interactable; public UnityEngine.Events.UnityEvent onClick = new UnityEngine.Events.UnityEvent(); }
}
namespace TMPro
{
    public class TMP_Text : UnityEngine.Behaviour { public string text = ""; public bool richText = true; }
    public class TMP_InputField : UnityEngine.Behaviour
    {
        public enum ContentType { Standard, Password }
        public ContentType contentType; public string text = ""; public bool interactable = true;
        public void ForceLabelUpdate() { }
    }
}
namespace UnityEngine.InputSystem
{
    public class KeyControl { public bool wasPressedThisFrame; }
    public class Keyboard
    {
        public static Keyboard current;
        public KeyControl f1Key = new KeyControl(), f2Key = new KeyControl(), f3Key = new KeyControl(), f4Key = new KeyControl();
    }
}
