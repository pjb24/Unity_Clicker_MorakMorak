using System;
using System.Collections.Generic;
using System.Reflection;
using MorakMorak.Bootstrap;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerSafeAreaTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private sealed class HostFrame : IDisposable
        {
            private readonly GameObject _object;
            private readonly PlayerGameplayHost _host;
            private readonly MethodInfo _update;
            internal HostFrame(PlayerGameplayControllerTests.InputPanel panel)
            {
                _object = new GameObject("test-safe-area-host");
                _host = _object.AddComponent<PlayerGameplayHost>();
                _update = typeof(PlayerGameplayHost).GetMethod("UpdateSafeArea", PrivateInstance);
                Assert.That(_update, Is.Not.Null);
                Field("_view").SetValue(_host, panel.View);
                Field("_controller").SetValue(_host, panel.Controller);
            }
            private static FieldInfo Field(string name)
            {
                var field = typeof(PlayerGameplayHost).GetField(name, PrivateInstance);
                Assert.That(field, Is.Not.Null, name);
                return field;
            }
            internal void Update(VisualElement parent, Rect safe, Vector2Int screen, Func<IPanel, Vector2, Vector2> project)
            { _update.Invoke(_host, new object[] { parent, safe, screen, project }); }
            public void Dispose()
            {
                // The existing InputPanel owns these borrowed test bindings, not the temporary Host.
                Field("_view").SetValue(_host, null); Field("_controller").SetValue(_host, null);
                UnityEngine.Object.DestroyImmediate(_object);
            }
        }

        [Test]
        public void FirstZeroArea_OverridesAuthoredFullSizeAndBlocksInput()
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
            Assert.That(asset, Is.Not.Null);
            using (var run = new ProductDomainTestData())
            using (var view = new PlayerGameplayView(asset.CloneTree(), run.Product.Definition.Policy))
            {
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads;
                view.UpdateSafeArea(Rect.zero);
                Assert.That(view.Root.style.width.value.value, Is.Zero);
                Assert.That(view.Root.style.width.value.unit, Is.EqualTo(LengthUnit.Pixel));
                Assert.That(view.Root.style.height.value.value, Is.Zero);
                Assert.That(view.InputBlocked, Is.True);
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void UnsupportedArea_ImmediatelyCancelsAndBlocksUntilValidGeometry(int kind)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                Rect invalid = kind == 0 ? Rect.zero : kind == 1 ? new Rect(0, 0, 279, 640)
                    : kind == 2 ? new Rect(float.NaN, 0, 360, 640)
                    : kind == 3 ? new Rect(0, 0, float.PositiveInfinity, 640) : new Rect(0, 0, -1, 640);
                panel.Controller.Down(71, 0, 0, "tap");
                Assert.That(panel.Controller.IsPressed, Is.True);
                var before = run.Current; int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                panel.View.UpdateSafeArea(invalid);
                // No layout flush yet: invalid native geometry must close admission immediately.
                Assert.That(panel.View.InputBlocked, Is.True);
                Assert.That(panel.Controller.IsPressed, Is.False);
                Assert.That(panel.Controller.Up(71, 0, 0, "tap"), Is.Null);
                panel.Controller.Down(72, 0, 0, "tap");
                Assert.That(panel.Controller.Up(72, 0, 0, "tap"), Is.Null);
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
                if (kind >= 2)
                {
                    Assert.That(panel.View.Root.style.width.value.value, Is.Zero);
                    Assert.That(panel.View.Root.style.left.value.value, Is.Zero);
                }
                panel.View.UpdateSafeArea(new Rect(0, 0, 360, 640)); Validate(panel.Host);
                Assert.That(panel.View.InputBlocked, Is.False);
                panel.Controller.Down(73, 0, 0, "tap");
                GameSessionTestData.Success(panel.Controller.Up(73, 0, 0, "tap"));
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("1/1"));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SafeAreaChange_CancelsOldGestureWhileIdenticalAreaPreservesIt(bool changed)
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                panel.Controller.Down(71, 0, 0, "tap");
                panel.View.UpdateSafeArea(changed ? new Rect(12, 18, 330, 600) : new Rect(0, 0, 360, 640));
                var result = panel.Controller.Up(71, 0, 0, "tap");
                if (changed)
                {
                    Assert.That(result, Is.Null);
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("0/1"));
                    AssertRect(panel.View, new Rect(12, 18, 330, 600));
                }
                else
                {
                    GameSessionTestData.Success(result);
                    Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("1/1"));
                }
            }
        }

        [Test]
        public void HostFrame_FlipsPhysicalYThenProjectsOnceAndAppliesParentCoordinates()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            using (var host = new HostFrame(panel))
            {
                panel.Host.style.translate = new Translate(new Length(10, LengthUnit.Pixel), new Length(20, LengthUnit.Pixel));
                panel.Host.style.scale = new Scale(new Vector2(2, 2));
                panel.Host.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(0), 0);
                Validate(panel.Host);
                var points = new List<Vector2>();
                Func<IPanel, Vector2, Vector2> projection = (actualPanel, point) =>
                {
                    Assert.That(actualPanel, Is.SameAs(panel.Host.panel));
                    points.Add(point); return point * 0.5f; // Fixed native projection substitute, independent of Host math.
                };
                var before = run.Current;
                int reads = run.Inputs.Clock.Reads, utcReads = run.Inputs.Clock.UtcReads;
                // Unequal top/bottom insets distinguish missing physical-Y conversion.
                host.Update(panel.Host, new Rect(40, 120, 1280, 2100), new Vector2Int(1440, 2400), projection);
                Assert.That(points.Count, Is.EqualTo(2));
                Assert.That(points[0], Is.EqualTo(new Vector2(40, 180)));
                Assert.That(points[1], Is.EqualTo(new Vector2(1320, 2280)));
                AssertRect(panel.View, new Rect(5, 35, 320, 525));
                Assert.That(run.Current, Is.SameAs(before));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads));
                Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utcReads));
            }
        }

        [Test]
        public void HostFrame_ResizedScreenCancelsEvenWhenProjectedLogicalAreaStaysTheSame()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            using (var host = new HostFrame(panel))
            {
                host.Update(panel.Host, new Rect(0, 0, 360, 640), new Vector2Int(360, 640), (p, v) => v);
                Validate(panel.Host);
                panel.Controller.Down(71, 0, 0, "tap");
                host.Update(panel.Host, new Rect(0, 0, 720, 1280), new Vector2Int(720, 1280), (p, v) => v * 0.5f);
                AssertRect(panel.View, new Rect(0, 0, 360, 640));
                Assert.That(panel.Controller.Up(71, 0, 0, "tap"), Is.Null);
                Assert.That(run.Current.Gameplay.State.Balance.ToString(), Is.EqualTo("0/1"));
            }
        }

        private static void AssertRect(PlayerGameplayView view, Rect expected)
        {
            Assert.That(view.Root.style.left.value.value, Is.EqualTo(expected.x).Within(0.001f));
            Assert.That(view.Root.style.top.value.value, Is.EqualTo(expected.y).Within(0.001f));
            Assert.That(view.Root.style.width.value.value, Is.EqualTo(expected.width).Within(0.001f));
            Assert.That(view.Root.style.height.value.value, Is.EqualTo(expected.height).Within(0.001f));
        }
        private static void Validate(VisualElement host)
        {
            var method = host.panel.GetType().GetMethod("ValidateLayout", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(host.panel, null);
        }
    }
}
