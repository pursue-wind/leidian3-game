using Leidian.Battle;
using UnityEngine;
using UnityEngine.EventSystems;
namespace Leidian.UI
{
    public sealed class RailLockPad:MonoBehaviour,IPointerDownHandler,IPointerUpHandler
    {
        public RailMission mission;
        private int? finger;
        public void OnPointerDown(PointerEventData e){if(!finger.HasValue){finger=e.pointerId;mission.HoldLock();}}
        public void OnPointerUp(PointerEventData e){if(finger==e.pointerId){finger=null;mission.ReleaseLock();}}
        private void OnDisable(){if(finger.HasValue && mission)mission.CancelLock();finger=null;}
    }
}
