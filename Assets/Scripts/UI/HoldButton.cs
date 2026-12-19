using UnityEngine;
using UnityEngine.EventSystems;

namespace Takkyuu
{
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private bool held;

        public bool IsHeld => held;

        public void OnPointerDown(PointerEventData eventData) => held = true;
        public void OnPointerUp(PointerEventData eventData) => held = false;
        private void OnDisable() => held = false;
    }
}
