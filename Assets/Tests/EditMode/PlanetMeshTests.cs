using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Topiaire.Core;
using Topiaire.Gameplay;
using Topiaire.Gameplay.Config;
using Topiaire.Rendering;
using UnityEngine;
using UnityEngine.TestTools;

namespace Topiaire.Tests.EditMode
{
    /// <summary>CdC §5.4 : face (sous-mesh 0), parois extrudées (sous-mesh 1), collider copié du contour.</summary>
    public class PlanetMeshTests
    {
        private Mesh _mesh;
        private readonly PlanetMeshBuilder _builder = new PlanetMeshBuilder();

        [SetUp] public void SetUp() => _mesh = PlanetMeshBuilder.CreateDynamicMesh("test");
        [TearDown] public void TearDown() => Object.DestroyImmediate(_mesh);

        private void Build(List<Vector2d> contour, float depth = 1f, float uvScale = 1f, Vector2 uvOffset = default)
        {
            Assert.That(_builder.Build(_mesh, contour, uvOffset, uvScale, depth), Is.True);
        }

        [Test]
        public void HasTwoSubMeshesWithTheExpectedCounts()
        {
            var l = TestShapes.LShape(); // n = 6
            Build(l);
            Assert.That(_mesh.subMeshCount, Is.EqualTo(2));
            Assert.That(_mesh.vertexCount, Is.EqualTo(6 + 4 * 6), "n sommets de face + 4 par arête de paroi");
            Assert.That(_mesh.GetTriangles(0).Length, Is.EqualTo(3 * (6 - 2)), "face : n − 2 triangles");
            Assert.That(_mesh.GetTriangles(1).Length, Is.EqualTo(6 * 6), "parois : 2 triangles par arête");
        }

        [Test]
        public void FaceTrianglesAreClockwiseForUnityAndFaceTheCamera()
        {
            Build(TestShapes.LShape());
            var v = _mesh.vertices;
            var t = _mesh.GetTriangles(0);
            var n = _mesh.normals;
            for (int k = 0; k < t.Length; k += 3)
            {
                Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                float cross = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                Assert.That(cross, Is.LessThan(0f), "triangle de face horaire dans le plan xy (face avant Unity)");
                Assert.That(a.z, Is.EqualTo(0f));
            }
            for (int i = 0; i < 6; i++)
                Assert.That(Vector3.Dot(n[i], Vector3.back), Is.GreaterThan(0.999f), "normale de face vers la caméra (−z)");
        }

        [Test]
        public void WallsPointOutwardAndSpanTheDepth()
        {
            var sq = TestShapes.Square(2);
            Build(sq, depth: 0.75f);
            var v = _mesh.vertices;
            var n = _mesh.normals;
            var t = _mesh.GetTriangles(1);
            var center = new Vector3(1, 1, 0);
            foreach (int i in t)
            {
                var outward = new Vector3(v[i].x - center.x, v[i].y - center.y, 0);
                Assert.That(Vector3.Dot(n[i], outward), Is.GreaterThan(0f), "normale de paroi vers l'extérieur");
                Assert.That(Mathf.Abs(n[i].z), Is.LessThan(1e-5f), "paroi verticale");
            }
            Assert.That(_mesh.bounds.min.z, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(_mesh.bounds.max.z, Is.EqualTo(0.75f).Within(1e-6f));
        }

        [Test]
        public void FaceUvFollowPositionPlusOffsetTimesScale()
        {
            Build(TestShapes.Square(2), uvScale: 0.5f, uvOffset: new Vector2(1, -1));
            var v = _mesh.vertices;
            var uv = new List<Vector2>();
            _mesh.GetUVs(0, uv);
            for (int i = 0; i < 4; i++)
            {
                var expected = (new Vector2(v[i].x, v[i].y) + new Vector2(1, -1)) * 0.5f;
                Assert.That(Vector2.Distance(uv[i], expected), Is.LessThan(1e-6f));
            }
        }

        [Test]
        public void WallUvAreArcLengthAndDepth()
        {
            Build(TestShapes.Square(2), depth: 1f, uvScale: 1f);
            var uv = new List<Vector2>();
            _mesh.GetUVs(0, uv);
            // 2e arête (de (2,0) à (2,2)) : abscisse curviligne de 2 à 4.
            int baseIndex = 4 + 4 * 1;
            Assert.That(uv[baseIndex].x, Is.EqualTo(2f).Within(1e-6f));
            Assert.That(uv[baseIndex + 1].x, Is.EqualTo(4f).Within(1e-6f));
            Assert.That(uv[baseIndex + 2].y, Is.EqualTo(1f).Within(1e-6f));
        }

        [Test]
        public void ReusesTheSameMeshObject()
        {
            Build(TestShapes.Star(12));
            Build(TestShapes.Square());
            Assert.That(_mesh.vertexCount, Is.EqualTo(4 + 16), "le mesh est vidé avant reconstruction");
        }

        // ---- Planet (MonoBehaviour) ----

        private static GameConfig Config()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            return c;
        }

        private static LevelData Level(List<Vector2d> contour)
        {
            var l = ScriptableObject.CreateInstance<LevelData>();
            foreach (var p in contour) l.initialContour.Add(new Vector2((float)p.X, (float)p.Y));
            return l;
        }

        [Test]
        public void Planet_BuildsMeshAndColliderFromTheLevelContour()
        {
            var go = new GameObject("planet");
            var cfg = Config();
            var level = Level(TestShapes.Star(10));
            try
            {
                var planet = go.AddComponent<Planet>();
                Assert.That(planet.Configure(cfg, level), Is.True);

                var col = go.GetComponent<PolygonCollider2D>();
                Assert.That(col.pathCount, Is.EqualTo(1));
                Assert.That(col.GetPath(0).Length, Is.EqualTo(20), "le collider copie le contour (CdC §5.1)");
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.GetTriangles(0).Length, Is.EqualTo(3 * 18));
                Assert.That(planet.Shape.Contour.Count, Is.EqualTo(20));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(level);
            }
        }

        [Test]
        public void Planet_RefusesAnInvalidContourAndKeepsTheOldOne()
        {
            var go = new GameObject("planet");
            var cfg = Config();
            var level = Level(TestShapes.Square(2));
            try
            {
                var planet = go.AddComponent<Planet>();
                planet.Configure(cfg, level);

                LogAssert.Expect(LogType.Error, new Regex("Contour invalide.*NotCounterClockwise"));
                bool ok = planet.TrySetContour(new Polygon(TestShapes.Reversed(TestShapes.LShape())));

                Assert.That(ok, Is.False);
                Assert.That(planet.Shape.Contour.Count, Is.EqualTo(4), "l'ancien contour est conservé");
                Assert.That(go.GetComponent<PolygonCollider2D>().GetPath(0).Length, Is.EqualTo(4));
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(level);
            }
        }
    }
}
