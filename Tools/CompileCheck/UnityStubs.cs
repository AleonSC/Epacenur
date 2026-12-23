// Just enough of the Unity API (signatures only) to compile the game without Unity: Tools/CompileCheck/check.sh.
// When the game starts using a Unity member that is missing here, add it.
#pragma warning disable
using System;
using System.Collections.Generic;
namespace UnityEngine
{
    public class Object { public string name; public static void Destroy(Object o) { } public static void DontDestroyOnLoad(Object o) { }
        public static T FindFirstObjectByType<T>() where T : Object => null; public static T Instantiate<T>(T o) where T : Object => o; public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object => null;
        public static implicit operator bool(Object o) => o != null; }
    public enum FindObjectsSortMode { None, InstanceID }
    public class Component : Object { public GameObject gameObject; public Transform transform; public string tag;
        public T GetComponent<T>() => default(T); public T GetComponentInParent<T>() => default(T); public T[] GetComponentsInChildren<T>() => null; public T[] GetComponentsInChildren<T>(bool inactive) => null; }
    public class Behaviour : Component { public bool enabled; }
    public class MonoBehaviour : Behaviour { public void Invoke(string m, float t) { } }
    public sealed class GameObject : Object { public T[] GetComponentsInChildren<T>() => null; public GameObject() { } public GameObject(string n) { } public Transform transform; public int layer; public string tag;
        public static GameObject CreatePrimitive(PrimitiveType t) => null; public T AddComponent<T>() where T : Component => null; public T GetComponent<T>() => default(T); public void SetActive(bool v) { } public bool activeSelf; }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public class Transform : Component { public Matrix4x4 worldToLocalMatrix, localToWorldMatrix; public Vector3 position, localPosition, localScale, forward, right, up; public Transform parent; public Quaternion rotation, localRotation;
        public void SetParent(Transform p, bool w) { } public void SetPositionAndRotation(Vector3 p, Quaternion r) { }
        public int childCount => 0; public Transform GetChild(int i) => null; }
    public struct Vector2 { public static Vector2 zero, one; public static Vector2 Lerp(Vector2 a, Vector2 b, float t) => a; public static Vector2 operator *(Vector2 a, float f) => a; public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 operator /(Vector2 a, float b) => a; public static Vector2 operator -(Vector2 a, Vector2 b) => a; public static Vector2 operator +(Vector2 a, Vector2 b) => a; public float magnitude => 0f; }
    public struct Vector3 { public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public static Vector3 Cross(Vector3 a, Vector3 b) => a;
        public static Vector3 zero, up, down, forward, back, left, right, one; public float magnitude => 0f; public float sqrMagnitude => 0f; public Vector3 normalized => this; public static float Dot(Vector3 a, Vector3 b) => 0f; public static Vector3 Scale(Vector3 a, Vector3 b) => a;
        public static Vector3 operator +(Vector3 a, Vector3 b) => a; public static Vector3 operator -(Vector3 a, Vector3 b) => a;
        public static Vector3 operator *(Vector3 a, float b) => a; public static Vector3 operator *(float b, Vector3 a) => a;
        public static bool operator ==(Vector3 a, Vector3 b) => true; public static bool operator !=(Vector3 a, Vector3 b) => true;
        public override bool Equals(object o) => true; public override int GetHashCode() => 0;
        public static Vector3 operator -(Vector3 a) => a; public static Vector3 ClampMagnitude(Vector3 v, float m) => v; public static Vector3 Lerp(Vector3 a, Vector3 b, float t) => a;
        public static Vector3 Min(Vector3 a, Vector3 b) => a; public static Vector3 Max(Vector3 a, Vector3 b) => a; public static Vector3 operator /(Vector3 a, float b) => a; }
    public struct Quaternion { public static Quaternion identity; public static Quaternion Euler(float x, float y, float z) => identity; public static Quaternion Euler(Vector3 e) => identity;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) => a; public static Quaternion LookRotation(Vector3 f) => identity; public static Quaternion LookRotation(Vector3 f, Vector3 up) => identity;
        public static Vector3 operator *(Quaternion q, Vector3 v) => v; }
    public struct Color { public Color linear => this; public Color gamma => this; public static Color Lerp(Color a, Color b, float t) => a; public static Color operator +(Color a, Color b) => a; public static Color operator -(Color a, Color b) => a; public float r, g, b, a; public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white, black; public static Color operator *(Color c, float f) => c; }
    public struct Matrix4x4 { public static Matrix4x4 Scale(Vector3 v) => default(Matrix4x4); public static Matrix4x4 identity; public static Matrix4x4 TRS(Vector3 p, Quaternion q, Vector3 s) => default(Matrix4x4); public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) => a; public Matrix4x4 inverse => this; public Matrix4x4 transpose => this; public Vector3 MultiplyPoint3x4(Vector3 v) => v; public Vector3 MultiplyVector(Vector3 v) => v; }
    public struct CombineInstance { public Mesh mesh; public int subMeshIndex; public Matrix4x4 transform; }
    public struct Rect { public float x, y, width, height; public float xMax => 0f; public float yMax => 0f; public Vector2 center => default(Vector2); public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } public bool Contains(Vector2 p) => true; }
    public struct Vector2Int { public int x, y; public Vector2Int(int x, int y) { this.x = x; this.y = y; } }
    public struct RectInt { public Vector2 center => default(Vector2);  public bool Contains(Vector2Int p) => true; public int x, y, width, height; public int xMax => 0; public int yMax => 0; public RectInt(int x, int y, int w, int h) { this.x = x; this.y = y; width = w; height = h; } }
    public struct Ray { public Ray(Vector3 o, Vector3 d) { } }
    public struct RaycastHit { public Collider collider; public Vector3 point; public float distance; }
    public static class Physics { public static RaycastHit[] RaycastAll(Ray r, float d) => null; public static bool Raycast(Ray r, out RaycastHit h, float d) { h = default(RaycastHit); return false; }
        public static bool Raycast(Vector3 o, Vector3 dir, out RaycastHit h, float d) { h = default(RaycastHit); return false; } }
    public static class Mathf { public const float Rad2Deg = 57.29578f; public static float Floor(float f) => f; public static float Round(float f) => f; public static float Repeat(float f, float l) => f; public static float Pow(float f, float p) => f; public static float Atan(float f) => 0f; public static float Atan2(float y, float x) => 0f; public static int FloorToInt(float f) => 0; public static int Clamp(int v, int a, int b) => v; public static int Abs(int i) => i; public static float MoveTowards(float a, float b, float d) => a; public const float Deg2Rad = 0f, PI = 3.14159f; public static float Sin(float f) => f; public static float Cos(float f) => f; public static float Exp(float f) => f; public static float Log(float f) => f;
        public static float Max(float a, float b) => a; public static int Max(int a, int b) => a; public static float Min(float a, float b) => a; public static int Min(int a, int b) => a;
        public static float Clamp(float v, float a, float b) => v; public static float Clamp01(float v) => v; public static float Lerp(float a, float b, float t) => a;
        public static float InverseLerp(float a, float b, float v) => a; public static int RoundToInt(float f) => 0; public static int CeilToInt(float f) => 0; public static float Ceil(float f) => f; public static float Tan(float f) => f; public static float Abs(float f) => f; public static float Sqrt(float f) => f; }
    public static class Random { public static float value; public static float Range(float a, float b) => a; public static int Range(int a, int b) => a; }
    public static class Time { public static float time, deltaTime; public static int frameCount; }
    public static class Screen { public static int width, height; }
    public static class Application { public static int targetFrameRate; }
    public static class Debug { public static void Log(object o) { } public static void LogWarning(object o) { } public static void LogError(object o) { } }
    public static class PlayerPrefs { public static void SetString(string k, string v) { } public static string GetString(string k) => null; public static bool HasKey(string k) => false; public static void DeleteKey(string k) { } public static void Save() { } }
    public static class JsonUtility { public static string ToJson(object o) => null; public static T FromJson<T>(string s) => default(T); }
    public enum KeyCode { LeftShift, RightShift, Alpha1, Alpha2, Alpha3, Alpha4, Alpha5, Alpha6, Alpha7, Alpha8, Alpha9, W, A, S, D, V, H, F1, Escape, LeftArrow, RightArrow, UpArrow, DownArrow, Return, Space, KeypadEnter, M, B, C, G, R, J }
    public static class Input { public static bool GetKey(KeyCode k) => false; public static bool GetKeyDown(KeyCode k) => false; public static bool GetMouseButtonDown(int b) => false;
        public static bool GetMouseButton(int b) => false; public static Vector3 mousePosition; public static Vector2 mouseScrollDelta; public static float GetAxisRaw(string a) => 0f; }
    public enum CursorLockMode { None, Locked, Confined }
    public static class Cursor { public static CursorLockMode lockState; public static bool visible; }
    public enum CameraClearFlags { Skybox, SolidColor }
    public enum DepthTextureMode { None = 0, Depth = 1, DepthNormals = 2, MotionVectors = 4 }
    public sealed class Camera : Behaviour { public DepthTextureMode depthTextureMode; public float[] layerCullDistances; public bool layerCullSpherical, allowHDR, allowMSAA; public static Camera main; public Ray ScreenPointToRay(Vector3 p) => default(Ray); public Vector3 WorldToScreenPoint(Vector3 p) => p;
        public float fieldOfView, nearClipPlane, farClipPlane, aspect; public CameraClearFlags clearFlags; public Color backgroundColor; }
    public sealed class AudioListener : Behaviour { }
    public enum AudioRolloffMode { Logarithmic, Linear, Custom }
    public sealed class AudioClip : Object { public static AudioClip Create(string n, int samples, int channels, int rate, bool stream) => null; public bool SetData(float[] d, int offset) => true; }
    public sealed class AudioSource : Behaviour { public AudioClip clip; public bool loop, isPlaying; public float volume, pitch, spatialBlend, minDistance, maxDistance, dopplerLevel; public bool playOnAwake;
        public AudioRolloffMode rolloffMode; public void Play() { } public void Stop() { } }
    public enum LightType { Spot, Directional, Point }
    public enum LightShadows { None, Hard, Soft }
    public sealed class Light : Behaviour { public LightType type; public float intensity, range, shadowStrength, shadowBias, shadowNormalBias; public Color color; public LightShadows shadows; }
    public enum ColorSpace { Uninitialized = -1, Gamma = 0, Linear = 1 }
    public static class QualitySettings { public static ColorSpace activeColorSpace; public static float shadowDistance; public static int shadowCascades, antiAliasing; public static ShadowResolution shadowResolution; }
    public enum ShadowResolution { Low, Medium, High, VeryHigh }
    public enum RenderTextureFormat { ARGB32, DefaultHDR }
    public static class SystemInfo { public static int processorCount; public static bool SupportsRenderTextureFormat(RenderTextureFormat f) => true; }
    public sealed class RenderTexture : Texture { public static RenderTexture GetTemporary(int w, int h, int depth, RenderTextureFormat f) => null; public static void ReleaseTemporary(RenderTexture t) { } }
    public static class Graphics { public static void Blit(Texture a, RenderTexture b) { } public static void Blit(Texture a, RenderTexture b, Material m, int pass) { } }
    public enum FogMode { Linear = 1, Exponential = 2 }
    public static class RenderSettings { public static Rendering.AmbientMode ambientMode; public static Color ambientLight, ambientSkyColor, ambientEquatorColor, ambientGroundColor, fogColor; public static Material skybox; public static bool fog; public static FogMode fogMode; public static float fogStartDistance, fogEndDistance, fogDensity; }
    public class Renderer : Component { public bool enabled, receiveShadows; public Material sharedMaterial; public Material[] sharedMaterials; public Rendering.ShadowCastingMode shadowCastingMode; }
    public class Texture : Object { public TextureWrapMode wrapMode; public FilterMode filterMode; public int anisoLevel, width, height; }
    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public sealed class Texture2D : Texture { public Texture2D(int w, int h, TextureFormat f, bool mip) { } public Texture2D(int w, int h, TextureFormat f, bool mip, bool linear) { } public int mipmapCount; public void SetPixels32(Color32[] c, int level) { } public void Apply(bool mips) { } public static Texture2D whiteTexture; public void SetPixels(Color[] c) { } public void SetPixels32(Color32[] c) { } public Color32[] GetPixels32() => null; public void Apply() { } }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static implicit operator Color32(Color c) => default(Color32); public static implicit operator Color(Color32 c) => default(Color); }
    public struct Vector4 { public float x, y, z, w; public Vector4(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } public static Vector4 zero => default(Vector4); }
    public struct Bounds { public Bounds(Vector3 c, Vector3 size) { } public void Expand(Vector3 by) { } }
    public class Shader : Object { public bool isSupported; public static void SetGlobalVector(string n, Vector4 v) { } public static void SetGlobalFloat(string n, float v) { } public static void SetGlobalTexture(string n, Texture t) { } }
    public static class Resources { public static T Load<T>(string path) where T : Object => null; }
    public class Material : Object { public Material(Material m) { } public Material(Shader s) { } public Color color; public bool enableInstancing; public Texture mainTexture; public Vector2 mainTextureScale; public bool HasProperty(string p) => false; public void SetFloat(string p, float v) { } public void EnableKeyword(string k) { } public void SetColor(string p, Color c) { } public void SetVector(string p, Vector4 v) { } public void SetTexture(string p, Texture t) { } public void SetOverrideTag(string t, string v) { } public int renderQueue; public void SetTextureScale(string p, Vector2 s) { } }
    public class Collider : Component { public bool isTrigger, enabled; }
    public sealed class Mesh : Object { public void SetVertices(List<Vector3> l) { } public void SetNormals(List<Vector3> l) { } public void SetColors(List<Color> l) { } public void SetUVs(int channel, List<Vector2> l) { } public void UploadMeshData(bool noLongerReadable) { } public Rendering.IndexFormat indexFormat; public void CombineMeshes(CombineInstance[] c, bool merge, bool useMatrices) { } public Vector3[] vertices; public Vector3[] normals; public Vector2[] uv, uv2, uv3; public Color[] colors; public Bounds bounds; public void MarkDynamic() { } public int[] triangles; public int subMeshCount; public void SetTriangles(System.Collections.Generic.List<int> t, int submesh) { } public void RecalculateNormals() { } public void RecalculateBounds() { } }
    public sealed class MeshFilter : Component { public Mesh sharedMesh; }
    public sealed class MeshRenderer : Renderer { }
    public sealed class MeshCollider : Collider { public Mesh sharedMesh; }
    public sealed class BoxCollider : Collider { public Vector3 center, size; }
    public sealed class CapsuleCollider : Collider { public float radius, height; public Vector3 center; }
    public sealed class CharacterController : Collider { public float height, radius, stepOffset, skinWidth, slopeLimit; public Vector3 center; public bool isGrounded; public void Move(Vector3 m) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, SubsystemRegistration }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t) { } }
    public enum FullScreenMode { Windowed }
    public enum FontStyle { Normal, Bold }
    public enum TextAnchor { UpperLeft, UpperRight, MiddleLeft, MiddleCenter }
    public class GUIStyleState { public Color textColor; public Texture2D background; }
    public class RectOffset { public RectOffset(int l, int r, int t, int b) { } }
    public class GUIContent { public GUIContent(string s) { } }
    public class GUIStyle { public GUIStyle(GUIStyle o) { } public RectOffset padding, border, margin; public GUIStyleState hover, active, focused, onNormal, onHover, onActive, onFocused; public float fixedWidth, fixedHeight; public Vector2 CalcSize(GUIContent c) => default(Vector2); public float CalcHeight(GUIContent c, float w) => 0f; public int fontSize; public bool richText, wordWrap; public FontStyle fontStyle; public TextAnchor alignment; public GUIStyleState normal; }
    public class ScriptableObject : Object { }
    public class GUISkin : ScriptableObject { public GUIStyle label, button, toggle, textField, window, box, verticalScrollbar, verticalScrollbarThumb, horizontalScrollbar, horizontalScrollbarThumb; }
    public delegate void WindowFunction(int id);
    public static class GUI { public static void BeginGroup(Rect r) { } public static void EndGroup() { } public static Matrix4x4 matrix; public static bool enabled; public static string TextField(Rect r, string t, int max) => t; public static Color color; public static GUISkin skin; public static void DrawTexture(Rect r, Texture t) { }
        public static void Label(Rect r, string s, GUIStyle st) { } public static bool Toggle(Rect r, bool v, string s, GUIStyle st) => v; public static void DragWindow() { } public static void SetNextControlName(string n) { } public static void FocusControl(string n) { }
        public static bool Button(Rect r, string s) => false; public static bool Button(Rect r, string s, GUIStyle st) => false; public static Vector2 BeginScrollView(Rect p, Vector2 s, Rect v) => s; public static void EndScrollView() { } }
    public class GUILayoutOption { }
    public static class GUIUtility { public static int keyboardControl; public static void RotateAroundPivot(float a, Vector2 p) { } }
    public static class GUILayout { public static bool Toggle(bool v, string s, params GUILayoutOption[] o) => v; public static Rect Window(int id, Rect r, WindowFunction f, string t, params GUILayoutOption[] o) => r; public static void Label(string s, GUIStyle st, params GUILayoutOption[] o) { }
        public static bool Button(string s, params GUILayoutOption[] o) => false; public static GUILayoutOption Width(float w) => null; public static void BeginHorizontal(params GUILayoutOption[] o) { } public static void EndHorizontal() { } public static void Space(float f) { } }
    public enum EventType { MouseDown, MouseMove, Repaint, MouseDrag, MouseUp, KeyDown, ScrollWheel }
    public class Event { public static Event current; public EventType type; public Vector2 mousePosition; public int button; public bool shift; public KeyCode keyCode; public Vector2 delta; public void Use() { } }
}
namespace UnityEngine.Rendering
{
    public enum AmbientMode { Skybox, Trilight, Flat }
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum IndexFormat { UInt16, UInt32 }
}
namespace UnityEditor
{
    public sealed class InitializeOnLoadAttribute : Attribute { }
    public sealed class MenuItem : Attribute { public MenuItem(string s) { } }
    public static class EditorApplication { public static Action delayCall; public static bool isPlayingOrWillChangePlaymode; }
    public sealed class EditorBuildSettingsScene { public EditorBuildSettingsScene(string p, bool e) { } }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes; }
    public static class PlayerSettings { public static string productName; public static UnityEngine.FullScreenMode fullScreenMode; public static int defaultScreenWidth, defaultScreenHeight; public static bool resizableWindow; }
    public enum BuildTarget { StandaloneWindows64 }
    public enum BuildOptions { None }
    public struct BuildPlayerOptions { public string[] scenes; public string locationPathName; public BuildTarget target; public BuildOptions options; }
    public static class BuildPipeline { public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions o) => null; }
    public static class EditorUtility { public static void RevealInFinder(string p) { } }
}
namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Succeeded, Failed }
    public struct BuildSummary { public BuildResult result; }
    public class BuildReport { public BuildSummary summary; }
}
namespace UnityEditor.SceneManagement
{
    public struct Scene { }
    public enum NewSceneSetup { EmptyScene }
    public enum NewSceneMode { Single }
    public static class EditorSceneManager { public static Scene NewScene(NewSceneSetup s, NewSceneMode m) => default(Scene); public static bool SaveScene(Scene s, string p) => true; public static Scene OpenScene(string p) => default(Scene); }
}
