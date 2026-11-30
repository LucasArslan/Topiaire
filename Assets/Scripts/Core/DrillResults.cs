using System.Collections.Generic;

namespace Topiaire.Core
{
    /// <summary>
    /// Raison d'un refus de forage côté géométrie. Un refus est un cas normal (pas d'exception) :
    /// l'ancien contour est conservé (CdC §1.4, §5.5). Les refus de gameplay (zone blindée, marge du cœur,
    /// zone mortelle) s'ajouteront en J4.
    /// </summary>
    public enum DrillRefusal
    {
        None,
        /// <summary>Le rayon ne ressort pas du contour.</summary>
        NoExit,
        /// <summary>Galerie plus courte que 2 × w (CdC §2).</summary>
        TooShort,
        /// <summary>Plus de 2 intersections sur une droite, ou droite rasante : GeneralCut (J3).</summary>
        ComplexCase,
        /// <summary>Partie commune des cordes ≤ ε : les morceaux ne se touchent plus (J3 : éjecter le plus petit).</summary>
        PiecesDisconnected,
        /// <summary>Chevauchement après translation : ResolveOverlap (J3).</summary>
        Overlap,
        /// <summary>Un invariant de §5.1 échoue sur le résultat.</summary>
        InvalidResult,
        /// <summary>aire(fusion) ≠ aire(A) + aire(B) avant arrondi : défaut de l'algorithme, à corriger.</summary>
        AreaNotConserved,
    }

    /// <summary>
    /// Résultat typé de <see cref="PlanetCutter.Cut"/> (CdC §1.4). En cas de succès, contient les deux
    /// morceaux sous forme d'arcs dans le repère de forage :
    /// ArcA de a0 à a1 (côté t &lt; 0, fermé par la corde a1 → a0 sur t = −w/2) ;
    /// ArcB de b1 à b0 (côté t &gt; 0, fermé par la corde b0 → b1 sur t = +w/2).
    /// L'indice 0 désigne le côté entrée, 1 le côté sortie.
    /// </summary>
    public sealed class CutResult
    {
        public DrillRefusal Refusal { get; }
        public bool IsSuccess => Refusal == DrillRefusal.None;

        public DrillFrame Frame { get; }
        public double Width { get; }

        /// <summary>Longueur de la galerie, de E à la sortie X.</summary>
        public double SExit { get; }

        public Polygon ArcA { get; }
        public Polygon ArcB { get; }

        public double AreaBefore { get; }
        public double AreaA { get; }
        public double AreaB { get; }

        /// <summary>Matière détruite : aire(P) − aire(A) − aire(B) (CdC §5.2, étape 6).</summary>
        public double DestroyedArea => AreaBefore - AreaA - AreaB;

        /// <summary>Translation de A pendant le rassemblement : +w/2 selon t (repère du contour).</summary>
        public Vector2d ShiftA => Frame.T * (Width * 0.5);

        /// <summary>Translation de B : −w/2 selon t.</summary>
        public Vector2d ShiftB => Frame.T * (-Width * 0.5);

        /// <summary>Point de sortie X dans le repère du contour.</summary>
        public Vector2d Exit => Frame.ToWorld(new Vector2d(SExit, 0));

        private CutResult(DrillRefusal refusal, DrillFrame frame, double width, double sExit,
                          Polygon arcA, Polygon arcB, double areaBefore, double areaA, double areaB)
        {
            Refusal = refusal;
            Frame = frame;
            Width = width;
            SExit = sExit;
            ArcA = arcA;
            ArcB = arcB;
            AreaBefore = areaBefore;
            AreaA = areaA;
            AreaB = areaB;
        }

        public static CutResult Refused(DrillRefusal reason, DrillFrame frame, double width, double sExit = 0) =>
            new CutResult(reason, frame, width, sExit, null, null, 0, 0, 0);

        public static CutResult Success(DrillFrame frame, double width, double sExit, Polygon arcA, Polygon arcB,
                                        double areaBefore, double areaA, double areaB) =>
            new CutResult(DrillRefusal.None, frame, width, sExit, arcA, arcB, areaBefore, areaA, areaB);

        /// <summary>Morceau A dans le repère du contour, avant translation (affichage pendant Splitting).</summary>
        public Polygon PieceAWorld() => ToWorld(ArcA);

        public Polygon PieceBWorld() => ToWorld(ArcB);

        private Polygon ToWorld(Polygon arc)
        {
            if (arc == null) return null;
            var list = new List<Vector2d>(arc.Count);
            Frame.ToWorld(arc, list);
            return new Polygon(list);
        }
    }

    /// <summary>Résultat typé de <see cref="PlanetMerger.Merge"/>.</summary>
    public sealed class MergeResult
    {
        public DrillRefusal Refusal { get; }
        public bool IsSuccess => Refusal == DrillRefusal.None;

        /// <summary>Contour fusionné, dans le repère du contour, arrondi et nettoyé. Null si refus.</summary>
        public Polygon Polygon { get; }

        /// <summary>aire(A) + aire(B).</summary>
        public double ExpectedArea { get; }

        /// <summary>Aire du contour fusionné avant arrondi et nettoyage.</summary>
        public double RawArea { get; }

        /// <summary>Aire du contour final (après Snap et Clean) ; 0 si refus.</summary>
        public double FinalArea { get; }

        /// <summary>|RawArea − ExpectedArea| / ExpectedArea : critère CdC §10 (&lt; 0,01 %).</summary>
        public double RawRelativeAreaError =>
            ExpectedArea > 0 ? System.Math.Abs(RawArea - ExpectedArea) / ExpectedArea : 0;

        public MergeResult(DrillRefusal refusal, Polygon polygon, double expectedArea, double rawArea, double finalArea)
        {
            Refusal = refusal;
            Polygon = polygon;
            ExpectedArea = expectedArea;
            RawArea = rawArea;
            FinalArea = finalArea;
        }
    }
}
