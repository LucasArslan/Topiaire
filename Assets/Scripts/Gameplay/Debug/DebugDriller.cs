using Topiaire.Core;
using Topiaire.Rendering;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Topiaire.Gameplay.DebugTools
{
    /// <summary>
    /// Outil de test du forage (J2) : clic gauche sur la planète en jeu = forage au point du contour le plus proche.
    /// Aperçu de la galerie en Gizmos sous la souris (vert si le forage est accepté, rouge sinon, avec la raison).
    /// Menu contextuel « Forer au hasard » pour tester en mode édition. À retirer de la scène de jeu en J4.
    /// </summary>
    [ExecuteAlways]
    public sealed class DebugDriller : MonoBehaviour
    {
        [SerializeField] private Planet planet;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private int randomSeed = 1;

        private Vector2 _pointer;
        private bool _hasPointer;
        private CutResult _preview;
        private System.Random _rng;

        /// <summary>Raison du dernier refus, ou None ; visible dans l'inspecteur via le Debug mode.</summary>
        public DrillRefusal LastResult { get; private set; }

        public int SuccessfulDrills { get; private set; }

        private void Reset() => planet = GetComponent<Planet>();

        private void Update()
        {
            if (!Application.isPlaying || planet == null) return;
            Mouse mouse = Mouse.current;
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (mouse == null || cam == null) return;

            Vector3 screen = mouse.position.ReadValue();
            screen.z = -cam.transform.position.z;
            _pointer = cam.ScreenToWorldPoint(screen);
            _hasPointer = true;
            _preview = planet.PreviewCut(_pointer);

            if (mouse.leftButton.wasPressedThisFrame) Drill(_pointer);
        }

        /// <summary>Fore depuis un point du monde et journalise le résultat.</summary>
        public DrillRefusal Drill(Vector2 worldPoint)
        {
            LastResult = planet.TryDrill(worldPoint);
            if (LastResult == DrillRefusal.None)
            {
                SuccessfulDrills++;
                UnityEngine.Debug.Log("[DebugDriller] Forage réussi : " + planet.Shape.Contour.Count + " sommets, aire " +
                                      Predicates.SignedArea(planet.Shape.Contour).ToString("F3"), this);
            }
            else
            {
                UnityEngine.Debug.Log("[DebugDriller] Forage refusé : " + LastResult, this);
            }
            return LastResult;
        }

        [ContextMenu("Forer au hasard")]
        public void DrillAtRandom()
        {
            if (planet == null || planet.Shape == null) return;
            _rng ??= new System.Random(randomSeed);
            Polygon contour = planet.Shape.Contour;
            int edge = _rng.Next(contour.Count);
            Vector2d a = contour[edge], b = contour.At(edge + 1);
            Vector2d local = a + (b - a) * (0.2 + 0.6 * _rng.NextDouble());
            Vector3 world = planet.transform.TransformPoint(PlanetMeshBuilder.ToVector2(local));
            Drill(world);
        }

        [ContextMenu("Recharger la forme du niveau")]
        public void ReloadLevel()
        {
            if (planet != null) planet.LoadFromLevel();
            SuccessfulDrills = 0;
        }

        private void OnDrawGizmos()
        {
            if (!_hasPointer || _preview == null || planet == null) return;
            Gizmos.color = _preview.IsSuccess ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.25f, 0.2f);
            DrawGallery(_preview);
        }

        /// <summary>Rectangle de la galerie, de E à la sortie X, de largeur w (repère de la planète).</summary>
        private void DrawGallery(CutResult c)
        {
            double length = c.SExit > 0 ? c.SExit : 2 * c.Width;
            double half = c.Width * 0.5;
            Vector2d e = c.Frame.Origin, x = c.Frame.Origin + c.Frame.S * length, t = c.Frame.T * half;
            Vector3 p0 = W(e - t), p1 = W(x - t), p2 = W(x + t), p3 = W(e + t);
            Gizmos.DrawLine(p0, p1);
            Gizmos.DrawLine(p1, p2);
            Gizmos.DrawLine(p2, p3);
            Gizmos.DrawLine(p3, p0);
        }

        private Vector3 W(Vector2d local) => planet.transform.TransformPoint(PlanetMeshBuilder.ToVector2(local));
    }
}
