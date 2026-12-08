using System.Reflection;
using MarbleCraft.Core;
using MarbleCraft.Sim;
using NUnit.Framework;

namespace MarbleCraft.Tests.EditMode
{
    /// <summary>Verifies M0 assembly boundaries, pure Sim engine isolation, and canonical constants.</summary>
    public sealed class AssemblyBoundaryTests
    {
        [Test]
        public void SimAssembly_HasZeroUnityEngineReferences()
        {
            Assembly simAssembly = typeof(GridCoord).Assembly;
            AssemblyName[] references = simAssembly.GetReferencedAssemblies();

            for (int i = 0; i < references.Length; i++)
            {
                string name = references[i].Name ?? string.Empty;
                Assert.That(name, Does.Not.StartWith("UnityEngine"), $"MarbleCraft.Sim must not reference {name}.");
                Assert.That(name, Does.Not.StartWith("UnityEditor"), $"MarbleCraft.Sim must not reference {name}.");
                Assert.That(name, Does.Not.StartWith("Unity."), $"MarbleCraft.Sim must not reference {name}.");
            }
        }

        [Test]
        public void SimConstants_MatchCanonicalTableDimensions()
        {
            Assert.AreEqual(16, SimConstants.GridX);
            Assert.AreEqual(8, SimConstants.GridY);
            Assert.AreEqual(10, SimConstants.GridZ);
            Assert.AreEqual(0.80f, SimConstants.DefaultTableWidthMeters, 0.0001f);
            Assert.AreEqual(0.50f, SimConstants.DefaultTableDepthMeters, 0.0001f);
        }

        [Test]
        public void GridCoord_InBoundsChecksCanonicalVolume()
        {
            Assert.IsTrue(new GridCoord(0, 0, 0).IsInBounds());
            Assert.IsTrue(new GridCoord(15, 7, 9).IsInBounds());
            Assert.IsFalse(new GridCoord(-1, 0, 0).IsInBounds());
            Assert.IsFalse(new GridCoord(16, 0, 0).IsInBounds());
            Assert.IsFalse(new GridCoord(0, 8, 0).IsInBounds());
            Assert.IsFalse(new GridCoord(0, 0, 10).IsInBounds());
        }

        [Test]
        public void EventBus_And_ServiceRegistry_DispatchWithoutSingletons()
        {
            var registry = new ServiceRegistry();
            var bus = new EventBus();
            registry.Register<IEventBus>(bus);

            int received = 0;
            using var sub = registry.Resolve<IEventBus>().Subscribe<TestSignal>(e => received += e.Delta);
            bus.Publish(new TestSignal(7));

            Assert.AreEqual(7, received);
        }

        private readonly struct TestSignal
        {
            public readonly int Delta;
            public TestSignal(int delta) => Delta = delta;
        }
    }
}
