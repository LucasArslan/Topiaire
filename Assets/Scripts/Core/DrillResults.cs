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
        /// <summary>Cas complexe que ni la solution maison ni le repli ne savent traiter.</summary>
        ComplexCase,
        /// <summary>Partie commune des cordes ≤ ε et aucun morceau éjectable (réservé ; J3 éjecte le plus petit).</summary>
        PiecesDisconnected,
        /// <summary>Chevauchement après translation, sans repli booléen disponible.</summary>
        Overlap,
        /// <summary>Un invariant de §5.1 échoue sur le résultat : forage annulé, entrées journalisées.</summary>
        InvalidResult,
        /// <summary>aire(fusion) ≠ aire(A) + aire(B) avant arrondi : défaut de l'algorithme, à corriger.</summary>
        AreaNotConserved,
        /// <summary>Le noyau serait dans un morceau éjecté (CdC §5.5).</summary>
        CoreEjected,
        /// <summary>La galerie détruirait toute la planète.</summary>
        NothingLeft,
        /// <summary>La galerie passe à moins de la marge de sécurité du noyau (objectif Cœur, CdC §3.2).</summary>
        CoreTooClose,
        /// <summary>L'entrée ou la sortie de la galerie tombe dans une zone mortelle Active (CdC §4.2).</summary>
        ActiveHazardZone,
        /// <summary>L'entrée ou la sortie de la galerie tombe dans une zone blindée (CdC §4.3).</summary>
        ArmoredZone,
    }

    /// <summary>Forme du résultat d'une coupe réussie.</summary>
    public enum CutKind
    {
        /// <summary>Deux morceaux, de part et d'autre de la galerie, à rassembler (CdC §5.3).</summary>
        Split,
        /// <summary>
        /// Un seul morceau reste (la galerie est une entaille, ou l'autre côté n'est qu'un éclat éjecté) :
        /// aucun rassemblement, le morceau ne bouge pas (CdC §5.5).
        /// </summary>
        Notch,
    }

    /// <summary>
    /// Résultat typé de <see cref="PlanetCutter.Cut"/> (CdC §1.4). Toutes les formes sont dans le repère de forage.
    /// <list type="bullet">
    /// <item>Split, une corde par morceau : ArcA de a0 à a1 (côté t &lt; 0, fermé par la corde a1 → a0 sur t = −w/2) ;
    /// ArcB de b1 à b0 (côté t &gt; 0, fermé par la corde b0 → b1 sur t = +w/2). PieceA/PieceB sont les mêmes contours.</item>
    /// <item>Split avec <see cref="NeedsUnion"/> : morceaux fermés quelconques (plusieurs cordes, ou un morceau qui
    /// passe de l'autre côté) ; ArcA/ArcB sont null, le rassemblement passe par ResolveOverlap.</item>
    /// <item>Notch : <see cref="Remaining"/> est le seul morceau conservé.</item>
    /// </list>
    /// <see cref="Debris"/> liste les morceaux éjectés et détruits (éclats, 3e morceau et suivants).
    /// </summary>
    public sealed class CutResult
    {
        private static readonly IReadOnlyList<Polygon> NoDebris = new Polygon[0];

        public DrillRefusal Refusal { get; private set; }
        public bool IsSuccess => Refusal == DrillRefusal.None;
        public CutKind Kind { get; private set; }

        public DrillFrame Frame { get; private set; }
        public double Width { get; private set; }
        public DrillSettings Settings { get; private set; }

        /// <summary>Longueur de la galerie, de E à la sortie X.</summary>
        public double SExit { get; private set; }

        public Polygon ArcA { get; private set; }
        public Polygon ArcB { get; private set; }
        public Polygon PieceA { get; private set; }
        public Polygon PieceB { get; private set; }
        public Polygon Remaining { get; private set; }
        public IReadOnlyList<Polygon> Debris { get; private set; } = NoDebris;

        /// <summary>Vrai si les morceaux ne se rassemblent pas par simple translation (CdC §5.5, chevauchement).</summary>
        public bool NeedsUnion { get; private set; }

        /// <summary>Vrai si le résultat vient de GeneralCut (cas complexe traité par le code maison).</summary>
        public bool FromGeneralCut { get; internal set; }

        /// <summary>Vrai si le repli booléen a été utilisé pour la coupe.</summary>
        public bool UsedFallback { get; internal set; }

        public double AreaBefore { get; private set; }

        /// <summary>Split : aire de A. Notch : aire du morceau conservé.</summary>
        public double AreaA { get; private set; }

        /// <summary>Split : aire de B. Notch : 0.</summary>
        public double AreaB { get; private set; }

        /// <summary>Matière détruite : aire(P) − aire des morceaux conservés (galerie + débris) (CdC §5.2, étape 6).</summary>
        public double DestroyedArea => AreaBefore - AreaA - AreaB;

        /// <summary>Translation de A pendant le rassemblement : +w/2 selon t (repère du contour).</summary>
        public Vector2d ShiftA => Frame.T * (Width * 0.5);

        /// <summary>Translation de B : −w/2 selon t.</summary>
        public Vector2d ShiftB => Frame.T * (-Width * 0.5);

        /// <summary>Point de sortie X dans le repère du contour.</summary>
        public Vector2d Exit => Frame.ToWorld(new Vector2d(SExit, 0));

        private CutResult() { }

        public static CutResult Refused(DrillRefusal reason, DrillFrame frame, double width, double sExit = 0) =>
            new CutResult { Refusal = reason, Frame = frame, Width = width, SExit = sExit, Settings = DrillSettings.Default };

        /// <summary>Split dont chaque morceau touche la galerie par une seule corde (rassemblement maison).</summary>
        public static CutResult Success(DrillFrame frame, double width, double sExit, Polygon arcA, Polygon arcB,
                                        double areaBefore, double areaA, double areaB) =>
            new CutResult
            {
                Kind = CutKind.Split, Frame = frame, Width = width, SExit = sExit, Settings = DrillSettings.Default,
                ArcA = arcA, ArcB = arcB, PieceA = arcA, PieceB = arcB,
                AreaBefore = areaBefore, AreaA = areaA, AreaB = areaB,
            };

        /// <summary>Split dont les morceaux exigent une union (chevauchement, plusieurs cordes).</summary>
        public static CutResult SplitNeedingUnion(DrillFrame frame, double width, double sExit, Polygon pieceA, Polygon pieceB,
                                                  double areaBefore, double areaA, double areaB) =>
            new CutResult
            {
                Kind = CutKind.Split, NeedsUnion = true, Frame = frame, Width = width, SExit = sExit,
                Settings = DrillSettings.Default, PieceA = pieceA, PieceB = pieceB,
                AreaBefore = areaBefore, AreaA = areaA, AreaB = areaB,
            };

        public static CutResult Notch(DrillFrame frame, double width, double sExit, Polygon remaining,
                                      double areaBefore, double remainingArea) =>
            new CutResult
            {
                Kind = CutKind.Notch, Frame = frame, Width = width, SExit = sExit, Settings = DrillSettings.Default,
                Remaining = remaining, AreaBefore = areaBefore, AreaA = remainingArea, AreaB = 0,
            };

        internal CutResult With(DrillSettings settings, IReadOnlyList<Polygon> debris)
        {
            Settings = settings ?? DrillSettings.Default;
            Debris = debris ?? NoDebris;
            return this;
        }

        /// <summary>Morceau A dans le repère du contour, avant translation (affichage pendant Splitting).</summary>
        public Polygon PieceAWorld() => ToWorld(PieceA);

        public Polygon PieceBWorld() => ToWorld(PieceB);

        public Polygon RemainingWorld() => ToWorld(Remaining);

        /// <summary>Convertit une forme du repère de forage vers le repère du contour.</summary>
        public Polygon ToWorld(Polygon local)
        {
            if (local == null) return null;
            var list = new List<Vector2d>(local.Count);
            Frame.ToWorld(local, list);
            return new Polygon(list);
        }
    }

    /// <summary>Résultat typé de <see cref="PlanetMerger.Merge"/>.</summary>
    public sealed class MergeResult
    {
        private static readonly IReadOnlyList<Polygon> NoPieces = new Polygon[0];

        public DrillRefusal Refusal { get; }
        public bool IsSuccess => Refusal == DrillRefusal.None;

        /// <summary>Contour final, dans le repère du contour, arrondi et nettoyé. Null si refus.</summary>
        public Polygon Polygon { get; }

        /// <summary>Aire attendue : aire(A) + aire(B), ou aire du seul morceau conservé.</summary>
        public double ExpectedArea { get; }

        /// <summary>Aire du contour avant arrondi et nettoyage.</summary>
        public double RawArea { get; }

        /// <summary>Aire du contour final (après Snap et Clean) ; 0 si refus.</summary>
        public double FinalArea { get; }

        /// <summary>|RawArea − ExpectedArea| / ExpectedArea : critère CdC §10 (&lt; 0,01 %).</summary>
        public double RawRelativeAreaError =>
            ExpectedArea > 0 ? System.Math.Abs(RawArea - ExpectedArea) / ExpectedArea : 0;

        /// <summary>Morceaux éjectés au rassemblement (repère du contour) : plus petit morceau déconnecté, etc.</summary>
        public IReadOnlyList<Polygon> Ejected { get; }

        /// <summary>Vrai si les morceaux ont été rassemblés (translation) ; faux pour une entaille ou une éjection.</summary>
        public bool Rejoined { get; }

        /// <summary>Vrai si ResolveOverlap a utilisé le repli booléen.</summary>
        public bool UsedFallback { get; }

        public MergeResult(DrillRefusal refusal, Polygon polygon, double expectedArea, double rawArea, double finalArea,
                           IReadOnlyList<Polygon> ejected = null, bool rejoined = false, bool usedFallback = false)
        {
            Refusal = refusal;
            Polygon = polygon;
            ExpectedArea = expectedArea;
            RawArea = rawArea;
            FinalArea = finalArea;
            Ejected = ejected ?? NoPieces;
            Rejoined = rejoined;
            UsedFallback = usedFallback;
        }
    }
}
