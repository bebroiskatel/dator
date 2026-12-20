using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Visuals.UI
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ResourceBarDividers : MaskableGraphic
    {
        private enum SegmentMode { ResourceCapacity, CustomCount, Continuous }

        [SerializeField] private Sprite whiteArtwork;
        [SerializeField] private SegmentMode mode;
        [SerializeField, Min(1)] private int segmentCount = 1;
        [SerializeField, Min(0f)] private float dividerWidth = 1.5f;
        [SerializeField, Min(0f)] private float minimumSegmentSize = 3f;
        [SerializeField, Min(0f)] private float edgeInset;
        private int _capacity;
        private Slider _resourceBar;
        public override Texture mainTexture => whiteArtwork.texture;

        internal void Bind(Slider bar) => _resourceBar = bar;

        public void SetSegmentCount(int count)
        {
            _capacity = Mathf.Max(1, count);
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (mode == SegmentMode.Continuous || dividerWidth <= 0f)
                return;

            var track = GetPixelAdjustedRect();
            var isVertical = _resourceBar && _resourceBar.direction is Slider.Direction.BottomToTop or Slider.Direction.TopToBottom;
            if (isVertical)
                track = new Rect(track.y, track.x, track.height, track.width);

            var segments = mode == SegmentMode.ResourceCapacity && _capacity > 0 ? _capacity : segmentCount;
            var segmentWidth = track.width / segments;
            var bottom = track.yMin + edgeInset;
            var top = track.yMax - edgeInset;
            // когда деления хп слишком узкие полоса читается лучше сплошной
            if (segmentWidth < minimumSegmentSize || segmentWidth <= 0f || top <= bottom || segments > 16000)
                return;
            var halfWidth = Mathf.Min(dividerWidth * 0.5f, segmentWidth * 0.25f);
            Color32 dividerColor = color;
            var region = DataUtility.GetOuterUV(whiteArtwork);
            Vector2 uv = new((region.x + region.z) * 0.5f, (region.y + region.w) * 0.5f);

            for (var segment = 1; segment < segments; segment++)
            {
                var boundary = track.xMin + segment * segmentWidth;
                var left = boundary - halfWidth;
                var right = boundary + halfWidth;
                var firstVertex = mesh.currentVertCount;
                mesh.AddVert(Point(left, bottom, isVertical), dividerColor, uv);
                mesh.AddVert(Point(left, top, isVertical), dividerColor, uv);
                mesh.AddVert(Point(right, top, isVertical), dividerColor, uv);
                mesh.AddVert(Point(right, bottom, isVertical), dividerColor, uv);
                mesh.AddTriangle(firstVertex, firstVertex + 1, firstVertex + 2);
                mesh.AddTriangle(firstVertex + 2, firstVertex + 3, firstVertex);
            }
        }

        private static Vector2 Point(float along, float across, bool vertical) =>
            vertical ? new Vector2(across, along) : new Vector2(along, across);
    }
}
