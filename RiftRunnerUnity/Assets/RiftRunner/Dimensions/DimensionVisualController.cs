// ============================================================================
// RiftRunner — Dimensions / DimensionVisualController.cs
// Drives the GLOBAL "instant flip" atmosphere when the rift changes dimension:
// camera background, skybox tint, fog, ambient light, and an optional key light.
// It does NOT ghost individual obstacles (that's the World module's job).
//
// Place this MonoBehaviour once in the scene; it self-subscribes to the bus.
// On a DimensionChangedEvent it captures the destination palette and lerps the
// live render settings toward it over `transitionSeconds`, and fires a UnityEvent
// hook so VFX (flash / chromatic burst) can react.
// ============================================================================
using System.Collections;
using RiftRunner.Core;
using UnityEngine;
using UnityEngine.Events;

namespace RiftRunner.Dimensions
{
    public sealed class DimensionVisualController : MonoBehaviour
    {
        /// <summary>One full palette for a dimension. Any field may be left at its
        /// default; the controller skips applying targets to unassigned engine refs.</summary>
        [System.Serializable]
        public struct DimensionPalette
        {
            [Tooltip("Camera clear color / skybox tint base.")]
            public Color backgroundColor;
            public Color fogColor;
            [Tooltip("RenderSettings.fogDensity (exponential fog).")]
            public float fogDensity;
            public Color ambientColor;
            [Tooltip("Directional light color (applied only if a Light is assigned).")]
            public Color lightColor;
            [Tooltip("Directional light intensity (applied only if a Light is assigned).")]
            public float lightIntensity;
        }

        [Header("Palettes")]
        [Tooltip("Bright home dimension — warm gold / cyan, high light.")]
        [SerializeField] private DimensionPalette lumen = new DimensionPalette
        {
            backgroundColor = new Color(0.95f, 0.85f, 0.55f),   // warm gold
            fogColor        = new Color(0.80f, 0.92f, 1.00f),   // bright cyan haze
            fogDensity      = 0.015f,
            ambientColor    = new Color(0.85f, 0.82f, 0.70f),
            lightColor      = new Color(1.00f, 0.95f, 0.80f),   // warm key
            lightIntensity  = 1.25f,
        };

        [Tooltip("Shadow dimension — neon magenta / cyan, dark, low light.")]
        [SerializeField] private DimensionPalette umbra = new DimensionPalette
        {
            backgroundColor = new Color(0.06f, 0.02f, 0.10f),   // near-black violet
            fogColor        = new Color(0.45f, 0.05f, 0.55f),   // neon magenta haze
            fogDensity      = 0.045f,
            ambientColor    = new Color(0.25f, 0.05f, 0.35f),
            lightColor      = new Color(0.55f, 0.95f, 1.00f),   // cold cyan key
            lightIntensity  = 0.55f,
        };

        [Header("Scene refs (optional — null-safe)")]
        [Tooltip("Key directional light. If null, light fields are ignored.")]
        [SerializeField] private Light keyLight;

        [Header("Tuning")]
        [Tooltip("Seconds to blend from the current look to the new dimension's look.")]
        [SerializeField] private float transitionSeconds = 0.25f;

        [Header("VFX hooks (flash, chromatic burst, sfx)")]
        [Tooltip("Fired on every flip, with the destination dimension.")]
        public UnityEvent<Dimension> OnFlip = new UnityEvent<Dimension>();
        [Tooltip("Fired when flipping into Umbra (Shadow).")]
        public UnityEvent OnEnterUmbra = new UnityEvent();
        [Tooltip("Fired when flipping into Lumen (home).")]
        public UnityEvent OnEnterLumen = new UnityEvent();

        private Camera _cam;
        private Coroutine _transition;

        // ---- lifecycle ---------------------------------------------------------

        private void Awake()
        {
            _cam = Camera.main;
            // Establish the starting look immediately (no blend) so the first frame
            // matches the rift's default Lumen state.
            ApplyImmediate(lumen);
        }

        private void OnEnable()
        {
            Game.Bus?.Subscribe<DimensionChangedEvent>(OnDimensionChanged);
        }

        private void OnDisable()
        {
            Game.Bus?.Unsubscribe<DimensionChangedEvent>(OnDimensionChanged);
            if (_transition != null) { StopCoroutine(_transition); _transition = null; }
        }

        // ---- event handling ----------------------------------------------------

        private void OnDimensionChanged(DimensionChangedEvent e)
        {
            DimensionPalette target = e.To == Dimension.Umbra ? umbra : lumen;

            // Fire VFX hooks (flash / chromatic burst / sfx wire up to these).
            OnFlip?.Invoke(e.To);
            if (e.To == Dimension.Umbra) OnEnterUmbra?.Invoke();
            else OnEnterLumen?.Invoke();

            // Re-cache the camera defensively (scene reloads can swap main camera).
            if (_cam == null) _cam = Camera.main;

            if (_transition != null) StopCoroutine(_transition);
            if (transitionSeconds <= 0f || !isActiveAndEnabled)
                ApplyImmediate(target);
            else
                _transition = StartCoroutine(Blend(target));
        }

        // ---- blending ----------------------------------------------------------

        private IEnumerator Blend(DimensionPalette target)
        {
            // Snapshot the current live values as the blend's starting point.
            DimensionPalette from = CaptureCurrent();
            float t = 0f;
            float inv = 1f / Mathf.Max(0.0001f, transitionSeconds);

            while (t < 1f)
            {
                t += Time.deltaTime * inv;
                float k = Mathf.Clamp01(t);
                ApplyLerp(from, target, k);
                yield return null;
            }

            ApplyImmediate(target);
            _transition = null;
        }

        private DimensionPalette CaptureCurrent()
        {
            return new DimensionPalette
            {
                backgroundColor = _cam != null ? _cam.backgroundColor : lumen.backgroundColor,
                fogColor        = RenderSettings.fogColor,
                fogDensity      = RenderSettings.fogDensity,
                ambientColor    = RenderSettings.ambientLight,
                lightColor      = keyLight != null ? keyLight.color : lumen.lightColor,
                lightIntensity  = keyLight != null ? keyLight.intensity : lumen.lightIntensity,
            };
        }

        private void ApplyLerp(in DimensionPalette a, in DimensionPalette b, float k)
        {
            if (_cam != null)
                _cam.backgroundColor = Color.Lerp(a.backgroundColor, b.backgroundColor, k);

            RenderSettings.fog        = true;
            RenderSettings.fogColor   = Color.Lerp(a.fogColor, b.fogColor, k);
            RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, k);
            RenderSettings.ambientLight = Color.Lerp(a.ambientColor, b.ambientColor, k);

            if (keyLight != null)
            {
                keyLight.color     = Color.Lerp(a.lightColor, b.lightColor, k);
                keyLight.intensity = Mathf.Lerp(a.lightIntensity, b.lightIntensity, k);
            }
        }

        private void ApplyImmediate(in DimensionPalette p)
        {
            if (_cam != null) _cam.backgroundColor = p.backgroundColor;

            RenderSettings.fog        = true;
            RenderSettings.fogColor   = p.fogColor;
            RenderSettings.fogDensity = p.fogDensity;
            RenderSettings.ambientLight = p.ambientColor;

            if (keyLight != null)
            {
                keyLight.color     = p.lightColor;
                keyLight.intensity = p.lightIntensity;
            }
        }
    }
}
