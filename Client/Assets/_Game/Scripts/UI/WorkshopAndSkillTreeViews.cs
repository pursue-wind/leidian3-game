using Leidian.Meta;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Leidian.UI
{
    /// <summary>
    /// Zoomable & pannable Skill Tree viewport controller (F6.6) with clamped zoom bounds.
    /// </summary>
    public sealed class SkillTreeViewportController : MonoBehaviour, IDragHandler, IScrollHandler
    {
        [SerializeField] private RectTransform contentRect;
        [SerializeField] private float minZoom = 0.6f;
        [SerializeField] private float maxZoom = 1.6f;
        [SerializeField] private float zoomStep = 0.1f;

        private float _currentZoom = 1.0f;

        public void OnDrag(PointerEventData eventData)
        {
            if (contentRect == null) return;
            contentRect.anchoredPosition += eventData.delta;
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (contentRect == null) return;
            _currentZoom = Mathf.Clamp(_currentZoom + eventData.scrollDelta.y * zoomStep, minZoom, maxZoom);
            contentRect.localScale = Vector3.one * _currentZoom;
        }

        public void ResetView()
        {
            if (contentRect == null) return;
            _currentZoom = 1.0f;
            contentRect.localScale = Vector3.one;
            contentRect.anchoredPosition = Vector2.zero;
        }
    }
}
