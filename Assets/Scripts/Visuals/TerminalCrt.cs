using UnityEngine;
using UnityEngine.InputSystem;
using Visuals.UI;

namespace Visuals
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class TerminalCrt : MonoBehaviour
    {
        [SerializeField] private Shader tubeShader;
        [SerializeField, Min(0f)] private float curvature = 0.085f;
        [SerializeField, Min(1f)] private float overscan = 1.03f;
        [SerializeField] private bool extendEdges = true;
        [SerializeField, Min(0f)] private float cornerRadius = 0.105f;
        [SerializeField, Min(0.1f)] private float edgeSoftnessPixels = 3f;
        [SerializeField, Min(0f)] private float fringePixels = 1.35f;

        [SerializeField, Min(0f)] private float vignetteStrength = 0.36f;
        [SerializeField, Min(0f)] private float vignetteStart = 0.52f;
        [SerializeField, Min(0.01f)] private float vignetteSoftness = 0.74f;
        [SerializeField, Min(0f)] private float brightness = 1.23f;

        [SerializeField, Min(2f)] private float scanlinePitch = 3f;
        [SerializeField, Min(0f)] private float scanlineStrength = 0.23f;
        [SerializeField, Min(0f)] private float phosphorGlow = 0.16f;
        [SerializeField, Min(0f)] private float glowRadiusPixels = 2.5f;
        [SerializeField, Min(0f)] private float glowThreshold = 0.32f;

        [SerializeField, Min(2f)] private float cellWidthPixels = 4.5f;
        [SerializeField, Min(2f)] private float cellHeightPixels = 3.6f;
        [SerializeField, Min(0f)] private float cellGap = 0.19f;
        [SerializeField, Min(0f)] private float cellContrast = 0.52f;
        [SerializeField, Min(0f)] private float maskStrength = 0.28f;

        [SerializeField, Min(0f)] private float iridescence = 0.30f;
        [SerializeField, Min(0f)] private float waveFrequency = 2.2f;
        [SerializeField] private float waveSpeed = 0.22f;
        [SerializeField, Min(0f)] private float matrixSpreadPixels = 2.8f;

        [SerializeField] private bool reactToMouse = true;
        [SerializeField, Min(0.01f)] private float mouseRadius = 0.23f;
        [SerializeField, Min(0f)] private float mouseSpreadPixels = 12f;
        [SerializeField, Min(1f)] private float mouseStretch = 1.65f;
        [SerializeField] private float mouseAngle = 28f;
        [SerializeField, Min(0f)] private float mouseDiffusion = 0.55f;
        [SerializeField, Min(0f)] private float mouseTint = 0.24f;
        [SerializeField, Min(0.01f)] private float mouseResponse = 11f;

        [SerializeField] private BattleTableMotion tableMotion;

        private static readonly int TubeProperty = Shader.PropertyToID("_Tube");
        private static readonly int BeamProperty = Shader.PropertyToID("_Beam");
        private static readonly int OpticsProperty = Shader.PropertyToID("_Optics");
        private static readonly int VignetteProperty = Shader.PropertyToID("_Vignette");
        private static readonly int CellsProperty = Shader.PropertyToID("_Cells");
        private static readonly int WavesProperty = Shader.PropertyToID("_Waves");
        private static readonly int MouseProperty = Shader.PropertyToID("_Mouse");
        private static readonly int MouseEffectProperty = Shader.PropertyToID("_MouseEffect");
        private static readonly int MouseShapeProperty = Shader.PropertyToID("_MouseShape");
        private static readonly int FrameShiftProperty = Shader.PropertyToID("_FrameShift");
        private static TerminalCrt _activeDisplay;
        private Camera _tableCamera;
        private Material _screenMaterial;
        private Vector2 _mouseCenter;
        private float _mousePresence;
        private double _lastFrameTime;
        private Vector2 _renderedFrameShift;
        private Vector2 _renderedRotation;
        private bool _displaySettingsDirty;

        private void OnEnable()
        {
            _tableCamera = GetComponent<Camera>();
            _screenMaterial = new Material(tubeShader) { hideFlags = HideFlags.HideAndDontSave };
            ApplyDisplaySettings();
            _activeDisplay = this;
            _mousePresence = 0f;
            _renderedFrameShift = Vector2.zero;
            _renderedRotation = Vector2.right;
            _lastFrameTime = BattleTime.Now;
        }

        private void OnDisable()
        {
            if (_activeDisplay == this)
                _activeDisplay = null;
            Destroy(_screenMaterial);
        }

        private void OnValidate() => _displaySettingsDirty = true;

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if (_displaySettingsDirty)
                ApplyDisplaySettings();

            var viewport = _tableCamera.pixelRect;
            var now = BattleTime.Now;
            var pose = tableMotion ? tableMotion.GetScreenPose(now) : Vector3.zero;
            _renderedFrameShift = (Vector2)pose * (viewport.height / 1080f);
            var radians = pose.z * Mathf.Deg2Rad;
            _renderedRotation = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
            _screenMaterial.SetVector(FrameShiftProperty, new Vector4(
                _renderedFrameShift.x / viewport.width, _renderedFrameShift.y / viewport.height, _renderedRotation.x,
                _renderedRotation.y));
            UpdateMouse(viewport, (float)(now - _lastFrameTime));
            _lastFrameTime = now;
            _screenMaterial.SetVector(WavesProperty, new Vector4(Mathf.Clamp01(iridescence), waveFrequency,
                (float)((now * waveSpeed) % (2d * System.Math.PI)), matrixSpreadPixels));
            _screenMaterial.SetVector(MouseProperty,
                new Vector4(_mouseCenter.x, _mouseCenter.y, _mousePresence, mouseRadius));
            Graphics.Blit(source, destination, _screenMaterial);
        }

        private void ApplyDisplaySettings()
        {
            _displaySettingsDirty = false;
            _screenMaterial.SetVector(TubeProperty, new Vector4(curvature, overscan, cornerRadius, fringePixels));
            _screenMaterial.SetVector(BeamProperty, new Vector4(scanlinePitch, Mathf.Clamp01(scanlineStrength),
                glowThreshold, phosphorGlow));
            _screenMaterial.SetVector(OpticsProperty, new Vector4(edgeSoftnessPixels, glowRadiusPixels, brightness,
                extendEdges ? 1f : 0f));
            _screenMaterial.SetVector(VignetteProperty, new Vector4(Mathf.Clamp01(vignetteStrength),
                vignetteStart, vignetteSoftness, 0f));
            _screenMaterial.SetVector(CellsProperty, new Vector4(cellWidthPixels, cellHeightPixels,
                Mathf.Clamp01(cellGap), Mathf.Clamp01(cellContrast)));
            _screenMaterial.SetVector(MouseEffectProperty, new Vector4(mouseSpreadPixels, Mathf.Clamp01(mouseTint),
                Mathf.Clamp01(maskStrength), 0f));
            var angle = mouseAngle * Mathf.Deg2Rad;
            _screenMaterial.SetVector(MouseShapeProperty, new Vector4(Mathf.Cos(angle), Mathf.Sin(angle),
                mouseStretch, Mathf.Clamp01(mouseDiffusion)));
        }

        private void UpdateMouse(Rect viewport, float delta)
        {
            var overGlass = false;
            Mouse mouseDevice = Mouse.current;
            var blend = 1f - Mathf.Exp(-mouseResponse * delta);
            if (reactToMouse && mouseDevice != null && Application.isFocused)
            {
                var point = mouseDevice.position.ReadValue();
                overGlass = extendEdges ? viewport.Contains(point) : MapPoint(viewport, point, out _);
                if (overGlass)
                {
                    var target = Rect.PointToNormalized(viewport, point);
                    _mouseCenter = _mousePresence < 0.001f ? target : Vector2.Lerp(_mouseCenter, target, blend);
                }
            }

            _mousePresence = Mathf.Lerp(_mousePresence, overGlass ? 1f : 0f, blend);
        }

        internal static Vector2 ScreenToScenePoint(Vector2 screenPoint)
        {
            TryScreenToScenePoint(screenPoint, out Vector2 scenePoint);
            return scenePoint;
        }

        internal static bool TryScreenToScenePoint(Vector2 screenPoint, out Vector2 scenePoint)
        {
            if (!_activeDisplay)
            {
                scenePoint = screenPoint;
                return true;
            }

            return _activeDisplay.MapPoint(_activeDisplay._tableCamera.pixelRect, screenPoint, out scenePoint);
        }

        private bool MapPoint(Rect viewport, Vector2 screenPoint, out Vector2 scenePoint)
        {
            // за краем экрана сброс тоже должен понимать что карта ушла из зоны
            var local = screenPoint - viewport.center - _renderedFrameShift;
            local = new Vector2(Vector2.Dot(local, _renderedRotation),
                local.y * _renderedRotation.x - local.x * _renderedRotation.y);
            var glass = new Vector2(local.x * 2f / viewport.width, local.y * 2f / viewport.height);
            var frame = new Vector2(
                glass.x * (1f + curvature * glass.y * glass.y),
                glass.y * (1f + curvature * glass.x * glass.x)) * overscan;
            scenePoint = viewport.center + Vector2.Scale(frame, viewport.size) * 0.5f;

            // зеркальный край нужен для картинки а координаты перетаскивания должны идти дальше
            if (extendEdges)
                return viewport.Contains(screenPoint) && viewport.Contains(scenePoint);

            var radius = cornerRadius;
            var cornerX = Mathf.Max(Mathf.Abs(glass.x) - (1f - radius), 0f);
            var cornerY = Mathf.Max(Mathf.Abs(glass.y) - (1f - radius), 0f);
            return Mathf.Abs(frame.x) < 1f && Mathf.Abs(frame.y) < 1f && viewport.Contains(scenePoint) &&
                   cornerX * cornerX + cornerY * cornerY <= radius * radius;
        }
    }
}