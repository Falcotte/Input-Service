using System.Collections;
using AngryKoala.Services;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace AngryKoala.Input.Tests
{
    public sealed class UGUIPointerFilterTests
    {
        private GameObject _root;
        private UGUIPointerFilter _filter;
        private EventSystem _eventSystem;
        private Image _graphic;
        private ScriptedTouch _touch;
        private InputArea _area;

        private static Vector2 OverGraphic => new(Screen.width * 0.25f, Screen.height * 0.5f);
        private static Vector2 BesideGraphic => new(Screen.width * 0.75f, Screen.height * 0.5f);

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _root = new GameObject("Pointer Filter Test");
            _eventSystem = CreateChild("Event System").AddComponent<EventSystem>();
            _filter = _eventSystem.gameObject.AddComponent<UGUIPointerFilter>();

            var canvas = CreateChild("Canvas").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.gameObject.AddComponent<GraphicRaycaster>();

            _graphic = new GameObject("Left Half", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rectangle = _graphic.rectTransform;
            rectangle.SetParent(canvas.transform, false);
            rectangle.anchorMin = Vector2.zero;
            rectangle.anchorMax = new Vector2(0.5f, 1f);
            rectangle.offsetMin = Vector2.zero;
            rectangle.offsetMax = Vector2.zero;

            _touch = ScriptedTouch.Create();
            yield return null;
            Canvas.ForceUpdateCanvases();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            _touch?.Dispose();
            Object.Destroy(_root);
            if (_area != null)
            {
                Object.Destroy(_area);
                _area = null;
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator Press_OnlyRaycastTargetsKeepTouchesOffTheScreen()
        {
            var service = CreateChild("Input").AddComponent<InputService>();
            int presses = 0;
            service.Screen.OnTouchBegan += _ => presses++;
            yield return null;

            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.Zero);

            yield return _touch.Tap(BesideGraphic);
            Assert.That(presses, Is.EqualTo(1));

            _graphic.raycastTarget = false;
            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Registration_DisableAndReenableFollowTheCurrentService()
        {
            _filter.enabled = false;
            var service = CreateChild("Input").AddComponent<InputService>();
            int presses = 0;
            service.Screen.OnTouchBegan += _ => presses++;
            yield return null;

            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.EqualTo(1));

            _filter.enabled = true;
            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.EqualTo(1));

            _eventSystem.enabled = false;
            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.EqualTo(2));

            _eventSystem.enabled = true;
            _filter.enabled = false;
            yield return _touch.Tap(OverGraphic);
            Assert.That(presses, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator Registration_LeavesTheOldServiceAndFiltersItsReplacement()
        {
            var original = CreateChild("Original").AddComponent<InputService>();
            int originalPresses = 0;
            original.Screen.OnTouchBegan += _ => originalPresses++;
            yield return null;

            yield return _touch.Tap(OverGraphic);
            Assert.That(originalPresses, Is.Zero);

            original.Deregister();
            var replacement = CreateChild("Replacement").AddComponent<InputService>();
            int replacementPresses = 0;
            replacement.Screen.OnTouchBegan += _ => replacementPresses++;
            yield return null;

            yield return _touch.Tap(OverGraphic);
            Assert.That(originalPresses, Is.EqualTo(1));
            Assert.That(replacementPresses, Is.Zero);

            yield return _touch.Tap(BesideGraphic);
            Assert.That(replacementPresses, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Registration_FollowsReplacementMadeByAnEarlierListener()
        {
            var original = CreateChild("Original").AddComponent<InputService>();
            original.Deregister();
            InputService replacement = null;
            void ReplaceService(System.Type type, IService service)
            {
                if (ReferenceEquals(service, original))
                {
                    original.Deregister();
                    replacement = CreateChild("Replacement").AddComponent<InputService>();
                }
            }

            _filter.enabled = false;
            ServiceLocator.OnServiceRegistered += ReplaceService;
            try
            {
                _filter.enabled = true;
                original.Register();
            }
            finally
            {
                ServiceLocator.OnServiceRegistered -= ReplaceService;
            }

            Assert.That(replacement, Is.Not.Null);
            int originalPresses = 0;
            int replacementPresses = 0;
            original.Screen.OnTouchBegan += _ => originalPresses++;
            replacement.Screen.OnTouchBegan += _ => replacementPresses++;
            yield return null;

            yield return _touch.Tap(OverGraphic);
            Assert.That(originalPresses, Is.EqualTo(1));
            Assert.That(replacementPresses, Is.Zero);
            yield return _touch.Tap(BesideGraphic);
            Assert.That(replacementPresses, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TwoFingers_OnlyTheGameplayFingerDrivesTheJoystickEvenWhenCrossingTheGraphic()
        {
            var service = CreateChild("Input").AddComponent<InputService>();
            _area = ScriptableObject.CreateInstance<InputArea>();
            var surface = service.GetArea(_area);
            surface.JoystickMode = JoystickMode.Floating;
            yield return null;

            _touch.Begin(1, OverGraphic);
            _touch.Begin(2, BesideGraphic);
            yield return null;
            Assert.That(surface.TouchCount, Is.EqualTo(1));
            Assert.That(surface.Joystick.IsActive, Is.True);
            Assert.That(surface.PrimaryTouch.StartPosition.x, Is.EqualTo(BesideGraphic.x).Within(1f));

            _touch.Move(1, BesideGraphic);
            _touch.Move(2, OverGraphic);
            yield return null;
            Assert.That(surface.TouchCount, Is.EqualTo(1));
            Assert.That(surface.Joystick.Direction.x, Is.LessThan(0f));

            _touch.End(2);
            yield return null;
            Assert.That(surface.IsTouching, Is.False);
            _touch.End(1);
            yield return null;
        }

        private GameObject CreateChild(string name)
        {
            var child = new GameObject(name);
            child.transform.SetParent(_root.transform, false);
            return child;
        }
    }
}
