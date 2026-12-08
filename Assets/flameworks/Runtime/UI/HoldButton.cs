using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace Flameworks.Runtime.UI
{
    public class HoldButton : MonoBehaviour
    {
        [SerializeField] private UnityEvent onHold;

        private EventTrigger _eventTrigger;
        private bool _isHolding = false;

        private void Awake()
        {
            // Auto get the EventTrigger, if not found, add one
            _eventTrigger = GetComponent<EventTrigger>();
            if (_eventTrigger == null)
            {
                _eventTrigger = gameObject.AddComponent<EventTrigger>();
            }

            SetupEventTrigger();
        }

        private void SetupEventTrigger()
        {
            // Clear existing entries to avoid duplicates
            _eventTrigger.triggers.Clear();

            // Add Pointer Down event
            EventTrigger.Entry pointerDownEntry = new EventTrigger.Entry();
            pointerDownEntry.eventID = EventTriggerType.PointerDown;
            pointerDownEntry.callback.AddListener(OnPointerDown);
            _eventTrigger.triggers.Add(pointerDownEntry);

            // Add Pointer Up event
            EventTrigger.Entry pointerUpEntry = new EventTrigger.Entry();
            pointerUpEntry.eventID = EventTriggerType.PointerUp;
            pointerUpEntry.callback.AddListener(OnPointerUp);
            _eventTrigger.triggers.Add(pointerUpEntry);

            // Add Pointer Exit event (in case pointer leaves while holding)
            EventTrigger.Entry pointerExitEntry = new EventTrigger.Entry();
            pointerExitEntry.eventID = EventTriggerType.PointerExit;
            pointerExitEntry.callback.AddListener(OnPointerExit);
            _eventTrigger.triggers.Add(pointerExitEntry);
        }

        private void Update()
        {
            // Call onHold every frame while holding
            if (_isHolding)
            {
                onHold?.Invoke();
            }
        }

        private void OnDisable()
        {
            _isHolding = false;
        }

        private void OnPointerDown(BaseEventData eventData)
        {
            _isHolding = true;
        }

        private void OnPointerUp(BaseEventData eventData)
        {
            _isHolding = false;
        }

        private void OnPointerExit(BaseEventData eventData)
        {
            _isHolding = false;
        }

        // Public method to manually set the hold action
        public void SetOnHoldAction(UnityAction action)
        {
            onHold.RemoveAllListeners();
            onHold.AddListener(action);
        }

        // Public method to add additional hold actions
        public void AddOnHoldAction(UnityAction action)
        {
            onHold.AddListener(action);
        }

        // Public property to check if currently holding
        public bool IsHolding => _isHolding;
    }
}