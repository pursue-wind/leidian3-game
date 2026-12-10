using Leidian.Battle;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Leidian.UI
{
    /// <summary>
    /// Dual-purpose flight touch surface:
    /// - Left-side drag steers the aircraft and animates the visible sci-fi Virtual Joystick.
    /// - Clicking/tapping or swiping across enemies triggers / picks targets for the 4-target Chain Lightning skill!
    /// </summary>
    public sealed class FlightStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public FighterController fighter;
        public RailMission mission;
        public RectTransform stickBase;
        public RectTransform stickKnob;
        public float visualRadius = 56f;

        private int? _steerPointer;
        private int? _lightningPointer;
        private Vector2 _origin;
        private Vector2 _homeAnchoredPos;
        private bool _homeSaved;

        private void Awake()
        {
            if (stickBase)
            {
                _homeAnchoredPos = stickBase.anchoredPosition;
                _homeSaved = true;
            }
        }

        private void Update()
        {
            if (!stickKnob || !fighter) return;
            // Keep knob visually synced with both touch drag AND keyboard WASD/Arrow steering!
            Vector2 input = fighter.MoveInput;
            Vector2 targetKnob = Vector2.ClampMagnitude(input, 1f) * visualRadius;
            stickKnob.anchoredPosition = Vector2.Lerp(stickKnob.anchoredPosition, targetKnob, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }

        public void OnPointerDown(PointerEventData evt)
        {
            // 1. If Chain Lightning targeting is active, tapping ANYWHERE picks an enemy (1 -> 2 -> 3 -> 4)!
            if (mission && mission.LightningSelecting)
            {
                _lightningPointer = evt.pointerId;
                mission.TryPickLightningAtScreenPoint(evt.position, false);
                return;
            }

            // 2. Quick-tap an enemy in the center/right playfield when Lightning is ready -> starts Chain Lightning immediately!
            if (mission && mission.LightningReady && evt.position.x > Screen.width * 0.28f)
            {
                if (mission.TryPickLightningAtScreenPoint(evt.position, true))
                {
                    _lightningPointer = evt.pointerId;
                    return;
                }
            }

            // 3. Otherwise claim as virtual joystick steering pointer
            if (_steerPointer.HasValue) return;
            _steerPointer = evt.pointerId;
            _origin = evt.position;

            if (stickBase && evt.position.x < Screen.width * 0.42f && evt.position.y < Screen.height * 0.55f)
            {
                if (!_homeSaved) { _homeAnchoredPos = stickBase.anchoredPosition; _homeSaved = true; }
                RectTransform parentRect = stickBase.parent as RectTransform;
                if (parentRect && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, evt.position, evt.pressEventCamera, out Vector2 local))
                {
                    Vector2 clamped = new Vector2(
                        Mathf.Clamp(local.x - parentRect.rect.xMin, 92f, 260f),
                        Mathf.Clamp(local.y - parentRect.rect.yMin, 92f, 220f));
                    stickBase.anchoredPosition = clamped;
                }
            }
        }

        public void OnDrag(PointerEventData evt)
        {
            if (_lightningPointer == evt.pointerId && mission && mission.LightningSelecting)
            {
                // Swipe smoothly across 4 enemies on mobile or mouse drag to chain-select them!
                mission.TryPickLightningAtScreenPoint(evt.position, false);
                return;
            }

            if (_steerPointer == evt.pointerId && fighter)
            {
                float maxDist = Mathf.Max(32f, Mathf.Min(Screen.width, Screen.height) * 0.10f);
                fighter.SetMoveInput(Vector2.ClampMagnitude((evt.position - _origin) / maxDist, 1f));
            }
        }

        public void OnPointerUp(PointerEventData evt)
        {
            if (_lightningPointer == evt.pointerId) _lightningPointer = null;
            if (_steerPointer == evt.pointerId) Release();
        }

        private void OnDisable() { Release(); _lightningPointer = null; }

        private void Release()
        {
            if (_steerPointer.HasValue && fighter) fighter.SetMoveInput(Vector2.zero);
            _steerPointer = null;
            if (stickBase && _homeSaved) stickBase.anchoredPosition = _homeAnchoredPos;
            if (stickKnob) stickKnob.anchoredPosition = Vector2.zero;
        }
    }
}
