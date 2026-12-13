using System;
using System.Linq;
using NUnit.Framework;
using Shion.CityGML.Core;

namespace Shion.CityGML.Tests
{
    public sealed class CoreAssemblyIsolationTests
    {
        [Test]
        public void CoreAssemblyDoesNotReferenceUnityEngine()
        {
            var references = typeof(CoreAssemblyMarker).Assembly.GetReferencedAssemblies();

            Assert.That(
                references.Any(reference => reference.Name?.StartsWith("UnityEngine", StringComparison.Ordinal) == true),
                Is.False);
        }
    }
}
