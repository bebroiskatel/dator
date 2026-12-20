using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Visuals.UI
{
    public sealed class BattleCoinGraphic : MaskableGraphic
    {
        private const int Segments = 48;
        private static readonly Vector2[] Circle = CreateCircle();
        private static readonly Color32 Brass = new Color32(100, 54, 60, 255);
        private static readonly Color32 Gold = new Color32(203, 121, 77, 255);
        private static readonly Color32 Steel = new Color32(46, 57, 84, 255);
        private static readonly Color32 Teal = new Color32(85, 159, 158, 255);

        [SerializeField] private Sprite faces;

        private float _visualScale = 1f;
        private float _elevation;
        private float _width = 1f;
        private float _rimDepth;

        private float Radius => Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * 0.46f;
        private Vector2 FlightOffset => new Vector2(-0.15f, 2.25f) * (Radius * _elevation);
        private Vector2 RimOffset => Vector2.right * (Radius * _visualScale * _rimDepth);
        public Vector2 CaptionOffset => FlightOffset + RimOffset;
        public Vector2 CaptionScale => new Vector2(_visualScale * _width, _visualScale);
        public bool ShowsPlayer { get; private set; } = true;
        public override Texture mainTexture => faces.texture;

        internal void SetPose(float angle, float scale, float lift)
        {
            var facing = Mathf.Cos(angle);
            ShowsPlayer = facing >= 0f;
            _width = Mathf.Max(0.001f, Mathf.Abs(facing));
            _rimDepth = Mathf.Sin(angle) * (ShowsPlayer ? 0.12f : -0.12f);
            _visualScale = scale;
            _elevation = lift;
            SetVerticesDirty();
        }

        public override bool Raycast(Vector2 screenPoint, Camera eventCamera)
        {
            return base.Raycast(screenPoint, eventCamera) &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPoint, eventCamera, out Vector2 localPoint) &&
                (localPoint - rectTransform.rect.center).sqrMagnitude <= Radius * Radius;
        }

        protected override void OnPopulateMesh(VertexHelper vertices)
        {
            vertices.Clear();
            var size = Radius * _visualScale;
            var center = rectTransform.rect.center;
            var faceCenter = center + CaptionOffset;
            var faceRadii = new Vector2(size * _width, size);
            var edge = color * (ShowsPlayer ? Gold : Teal);
            var rim = color * (ShowsPlayer ? Brass : Steel);
            var region = DataUtility.GetOuterUV(faces);
            var solidUv = AtlasUv(region, 0.98f, 0.5f);

            DrawDisk(vertices, center + new Vector2(0f, -Radius * (0.12f + _elevation * 0.22f)),
                new Vector2(1.09f, 0.94f) * (Radius * (1f + _elevation * 0.28f)),
                new Color(0.025f, 0.018f, 0.014f, 0.5f - _elevation * 0.23f), Color.clear, solidUv);

            var glow = new Color(edge.r, edge.g, edge.b, _elevation * 0.38f);
            if (_elevation > 0f)
            {
                DrawDisk(vertices, center + FlightOffset, Vector2.one * (size * 1.24f), glow,
                    new Color(glow.r, glow.g, glow.b, 0f), solidUv);
            }

            // толщина монеты должна быть видна даже когда она повернута ребром
            var backCenter = faceCenter - 2f * RimOffset;
            DrawDisk(vertices, backCenter, faceRadii, rim, rim, solidUv);
            DrawRim(vertices, backCenter, faceRadii, 2f * RimOffset, rim, edge, solidUv);
            DrawFace(vertices, faceCenter, faceRadii, region, ShowsPlayer ? 0f : 0.48f, color);
        }

        private static Vector2 AtlasUv(Vector4 region, float x, float y) =>
            new(Mathf.LerpUnclamped(region.x, region.z, x), Mathf.LerpUnclamped(region.y, region.w, y));

        private static void DrawFace(VertexHelper vertices, Vector2 center, Vector2 radii, Vector4 region, float left, Color32 tint)
        {
            const float halfTexelX = 0.005f;
            const float halfTexelY = 0.5f / 48f;
            var right = left + 0.48f - halfTexelX;
            left += halfTexelX;
            var first = vertices.currentVertCount;
            vertices.AddVert(center - radii, tint, AtlasUv(region, left, halfTexelY));
            vertices.AddVert(center + new Vector2(-radii.x, radii.y), tint, AtlasUv(region, left, 1f - halfTexelY));
            vertices.AddVert(center + radii, tint, AtlasUv(region, right, 1f - halfTexelY));
            vertices.AddVert(center + new Vector2(radii.x, -radii.y), tint, AtlasUv(region, right, halfTexelY));
            vertices.AddTriangle(first, first + 1, first + 2);
            vertices.AddTriangle(first, first + 2, first + 3);
        }

        private static void DrawDisk(VertexHelper vertices, Vector2 center, Vector2 radii, Color32 inner, Color32 outer, Vector2 solidUv)
        {
            var start = vertices.currentVertCount;
            vertices.AddVert(center, inner, solidUv);
            for (var index = 0; index < Segments; index++)
            {
                vertices.AddVert(center + Vector2.Scale(Circle[index], radii), outer, solidUv);
                vertices.AddTriangle(start, start + 1 + (index + 1) % Segments, start + 1 + index);
            }
        }

        private static void DrawRim(VertexHelper vertices, Vector2 center, Vector2 radii, Vector2 offset, Color rim, Color edge,
            Vector2 solidUv)
        {
            if (offset.x == 0f)
                return;

            for (var index = 0; index < Segments; index++)
            {
                var startNormal = Circle[index];
                var endNormal = Circle[(index + 1) % Segments];
                if ((startNormal.x + endNormal.x) * offset.x >= 0f)
                    continue;

                var start = vertices.currentVertCount;
                var a = center + Vector2.Scale(startNormal, radii);
                var b = center + Vector2.Scale(endNormal, radii);
                Color32 shade = Color.Lerp(rim, edge, (startNormal.y + endNormal.y + 2f) * 0.2f);
                vertices.AddVert(a, shade, solidUv);
                vertices.AddVert(b, shade, solidUv);
                vertices.AddVert(b + offset, shade, solidUv);
                vertices.AddVert(a + offset, shade, solidUv);
                vertices.AddTriangle(start, start + 1, start + 2);
                vertices.AddTriangle(start, start + 2, start + 3);
            }
        }

        private static Vector2[] CreateCircle()
        {
            var points = new Vector2[Segments];
            for (var index = 0; index < points.Length; index++)
            {
                var angle = index * (2f * Mathf.PI / Segments);
                points[index] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return points;
        }
    }
}
