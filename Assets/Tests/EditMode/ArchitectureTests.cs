using System;
using System.Linq;
using NUnit.Framework;
using Topiaire.Core;

namespace Topiaire.Tests.EditMode
{
    /// <summary>
    /// Vérifie que l'assembly de géométrie respecte les interdits du CdC
    /// (§0.2 : C# pur sans UnityEngine ; §1.2 : aucune bibliothèque externe pour le cas simple).
    /// Les asmdef l'imposent déjà à la compilation ; ces tests documentent et verrouillent la règle.
    /// </summary>
    public class ArchitectureTests
    {
        private static readonly string[] AllowedPrefixes = { "mscorlib", "netstandard", "System" };

        [Test]
        public void Core_ReferencesOnlyTheDotNetBaseLibrary()
        {
            var core = typeof(GeometryConstants).Assembly;
            var forbidden = core.GetReferencedAssemblies()
                .Select(a => a.Name)
                .Where(n => !AllowedPrefixes.Any(p => n.StartsWith(p, StringComparison.Ordinal)))
                .ToArray();

            Assert.That(forbidden, Is.Empty,
                "Topiaire.Core ne doit référencer que la bibliothèque .NET de base. Références interdites : "
                + string.Join(", ", forbidden));
        }

        [Test]
        public void Core_DoesNotReferenceUnityEngineOrClipper()
        {
            var names = typeof(GeometryConstants).Assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();

            Assert.That(names.Any(n => n.StartsWith("UnityEngine", StringComparison.Ordinal)), Is.False, "UnityEngine");
            Assert.That(names.Any(n => n.IndexOf("Clipper", StringComparison.OrdinalIgnoreCase) >= 0), Is.False, "Clipper2");
        }

        [Test]
        public void GeometryConstants_MatchTheSpecification()
        {
            // Valeurs imposées par le CdC §1.4.
            Assert.That(GeometryConstants.Epsilon, Is.EqualTo(0.002));
            Assert.That(GeometryConstants.SnapGrid, Is.EqualTo(0.001));
            Assert.That(GeometryConstants.AreaTolerance, Is.EqualTo(1e-4));
            Assert.That(GeometryConstants.SnapGrid, Is.LessThan(GeometryConstants.Epsilon),
                "La grille d'arrondi doit être plus fine que ε, sinon Snap peut créer des arêtes < ε.");
        }
    }
}
