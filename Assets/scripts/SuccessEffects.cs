using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Plays confetti / sparkle particle effects over the game UI when the player makes a good choice.
///
/// The game UI is a Screen Space - Overlay canvas, which Unity always draws on top of anything a camera
/// renders, so particle systems placed in the scene were hidden behind it. Instead, the particles are
/// rendered by their own camera into a transparent RenderTexture, which is shown by a full-screen,
/// non-interactive RawImage at the top of the game canvas. The particle materials use the
/// "MoralQuandry/Particle To Texture" shader so the texture's alpha is correct, and the RawImage uses
/// "MoralQuandry/UI Premultiplied" to composite it.
/// </summary>
public class SuccessEffects : MonoBehaviour
{
    [System.Serializable]
    public class Effect
    {
        public GameObject prefab;
        [Tooltip("Size multiplier for this effect.")]
        public float scale = 1f;
        [Tooltip("If set, plays on every success. Otherwise one of the non-'always' effects is picked at random.")]
        public bool always;
    }

    [SerializeField] private Effect[] effects;
    [SerializeField] private Canvas targetCanvas;
    [SerializeField] private Material compositeMaterial;
    [Tooltip("Where on screen effects appear (0-1 viewport coordinates).")]
    [SerializeField] private Vector2 viewportPosition = new Vector2(0.5f, 0.55f);
    [Tooltip("Vertical size of the effects view in world units; larger makes effects look smaller.")]
    [SerializeField] private float viewHeight = 10f;
    [Tooltip("Uniform scale applied to each spawned effect.")]
    [SerializeField] private float effectScale = 1f;

    public float EffectScale { get => effectScale; set => effectScale = value; }

    // Far away from anything else in the scene so no other camera sees the particles.
    private static readonly Vector3 StageOrigin = new Vector3(0f, -10000f, 0f);
    private const float EffectDistance = 10f;

    private Camera effectsCamera;
    private RenderTexture renderTexture;
    private RawImage overlay;
    // Unparented, unscaled root for the camera and particles, so a scaled parent (e.g. a canvas) can't resize them.
    private Transform stage;
    private int activeEffects;

    private void Start()
    {
        // Objects like GameOverUI persist across scenes; keep the stage alive with them.
        if (gameObject.scene.buildIndex == -1 && stage != null)
        {
            DontDestroyOnLoad(stage.gameObject);
        }
    }

    private void Awake()
    {
        stage = new GameObject("SuccessEffectsStage").transform;
        stage.position = StageOrigin;

        var camGo = new GameObject("SuccessEffectsCamera");
        camGo.transform.SetParent(stage, false);
        effectsCamera = camGo.AddComponent<Camera>();
        effectsCamera.orthographic = true;
        effectsCamera.orthographicSize = viewHeight / 2f;
        effectsCamera.clearFlags = CameraClearFlags.SolidColor;
        effectsCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        effectsCamera.nearClipPlane = 0.1f;
        effectsCamera.farClipPlane = EffectDistance * 3f;
        effectsCamera.depth = -100;
        effectsCamera.enabled = false;

        var overlayGo = new GameObject("SuccessEffectsOverlay", typeof(RectTransform));
        overlayGo.transform.SetParent(targetCanvas.transform, false);
        var rt = (RectTransform) overlayGo.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        overlay = overlayGo.AddComponent<RawImage>();
        overlay.material = compositeMaterial;
        overlay.raycastTarget = false;
        overlay.enabled = false;
    }

    private void EnsureRenderTexture()
    {
        int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        if (renderTexture != null && renderTexture.width == w && renderTexture.height == h)
        {
            return;
        }

        if (renderTexture != null)
        {
            effectsCamera.targetTexture = null;
            renderTexture.Release();
            Destroy(renderTexture);
        }

        renderTexture = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32);
        effectsCamera.targetTexture = renderTexture;
        overlay.texture = renderTexture;
    }

    /// <summary>Plays every "always" effect plus one randomly chosen other effect.</summary>
    public void Play()
    {
        if (effects == null || effects.Length == 0)
        {
            return;
        }

        var randomPool = new System.Collections.Generic.List<int>();
        for (int i = 0; i < effects.Length; i++)
        {
            if (effects[i].always) Play(i);
            else randomPool.Add(i);
        }

        if (randomPool.Count > 0)
        {
            Play(randomPool[Random.Range(0, randomPool.Count)]);
        }
    }

    public int EffectCount => effects == null ? 0 : effects.Length;

    public void Play(int index)
    {
        if (effects == null || index < 0 || index >= effects.Length || effects[index].prefab == null ||
            effectsCamera == null || overlay == null)
        {
            return;
        }

        EnsureRenderTexture();
        overlay.transform.SetAsLastSibling();

        var prefab = effects[index].prefab;
        var position = effectsCamera.ViewportToWorldPoint(new Vector3(viewportPosition.x, viewportPosition.y, EffectDistance));
        var fx = Instantiate(prefab, position, Quaternion.identity, stage);
        fx.transform.localScale = prefab.transform.localScale * effects[index].scale * effectScale;

        float lifetime = 0f;
        foreach (var ps in fx.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.loop = false;
            lifetime = Mathf.Max(lifetime, main.duration + main.startDelay.constantMax + main.startLifetime.constantMax);
            ps.Play(false);
        }

        Destroy(fx, lifetime + 0.5f);
        activeEffects++;
        overlay.enabled = true;
        effectsCamera.enabled = true;
        Invoke(nameof(EffectFinished), lifetime + 0.5f);
    }

    private void EffectFinished()
    {
        activeEffects--;
        if (activeEffects <= 0)
        {
            activeEffects = 0;
            overlay.enabled = false;
            effectsCamera.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (stage != null)
        {
            Destroy(stage.gameObject);
        }

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
        }
    }
}
