using System;
using System.Collections.Generic;
using AngryKoala.Services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace AngryKoala.Input
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EventSystem))]
    public sealed class UGUIPointerFilter : MonoBehaviour, IPointerFilter
    {
        private readonly List<RaycastResult> _hits = new();
        private EventSystem _eventSystem;
        private PointerEventData _pointer;
        private IInputService _registeredService;

        private void Awake()
        {
            _eventSystem = GetComponent<EventSystem>();
            _pointer = new PointerEventData(_eventSystem);
        }

        private void OnEnable()
        {
            ServiceLocator.OnServiceRegistered += HandleServiceRegistered;
            ServiceLocator.OnServiceDeregistered += HandleServiceDeregistered;

            if (ServiceLocator.TryGet<IInputService>(out var service))
            {
                Attach(service);
            }
        }

        private void OnDisable()
        {
            ServiceLocator.OnServiceRegistered -= HandleServiceRegistered;
            ServiceLocator.OnServiceDeregistered -= HandleServiceDeregistered;

            Detach();
        }

        private void Attach(IInputService service)
        {
            if (ReferenceEquals(_registeredService, service))
            {
                return;
            }

            Detach();
            _registeredService = service;
            service.AddPointerFilter(this);
        }

        private void Detach()
        {
            var service = _registeredService;
            _registeredService = null;

            if (service == null || (service is Object unityObject && unityObject == null))
            {
                return;
            }

            service.RemovePointerFilter(this);
        }

        public bool TakesPointer(Vector2 screenPosition)
        {
            if (!isActiveAndEnabled || !_eventSystem || !_eventSystem.isActiveAndEnabled)
            {
                return false;
            }

            _pointer.Reset();
            _pointer.position = screenPosition;
            _eventSystem.RaycastAll(_pointer, _hits);

            foreach (var hit in _hits)
            {
                if (hit.module is GraphicRaycaster)
                {
                    return true;
                }
            }

            return false;
        }

        private void HandleServiceRegistered(Type type, IService service)
        {
            if (type == typeof(IInputService) && service is IInputService inputService)
            {
                Attach(inputService);
            }
        }

        private void HandleServiceDeregistered(Type type, IService service)
        {
            if (type == typeof(IInputService) && ReferenceEquals(_registeredService, service))
            {
                Detach();
            }
        }
    }
}
