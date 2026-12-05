using System.Collections.Generic;

namespace Topiaire.Core
{
    // Raison d'un refus de forage côté géométrie. Un refus est un cas normal (pas d'exception) : l'ancien contour est
    // conservé.
    public enum DrillRefusal
    {
        None,
        // Le rayon ne ressort pas du contour.
        NoExit,
        // Galerie plus courte que 2 x w.
        TooShort,
        // Cas complexe que ni la solution maison ni le repli ne savent traiter.
        ComplexCase,
        // Partie commune des cordes <= ε et aucun morceau éjectable (réservé ; J3 éjecte le plus petit).
        PiecesDisconnected,
        // Chevauchement après translation, sans repli booléen disponible.
        Overlap,
        // Un invariant de §5.1 échoue sur le résultat : forage annulé, entrées journalisées.
        InvalidResult,
        // Aire(fusion) ≠ aire(A) + aire(B) avant arrondi : défaut de l'algorithme, à corriger.
        AreaNotConserved,
        // Le noyau serait dans un morceau éjecté.
        CoreEjected,
        // La galerie détruirait toute la planète.
        NothingLeft,
        // La galerie passe à moins de la marge de sécurité du noyau (objectif Cœur).
        CoreTooClose,
        // L'entrée ou la sortie de la galerie tombe dans une zone mortelle Active.
        ActiveHazardZone,
        // L'entrée ou la sortie de la galerie tombe dans une zone blindée.
        ArmoredZone,
    }

    // Forme du résultat d'une coupe réussie.
    public enum CutKind
    {
        // Deux morceaux, de part et d'autre de la galerie, à rassembler.
        Split,
        // Un seul morceau reste (la galerie est une entaille, ou l'autre côté n'est qu'un éclat éjecté) : aucun
        // rassemblement, le morceau ne bouge pas.
        Notch,
    }

    // Résultat typé de Cut. Toutes les formes sont dans le repère de forage.
    // - Split, une corde par morceau.
    // - Split avec NeedsUnion : morceaux fermés quelconques (plusieurs cordes, ou un morceau qui passe de l'autre
    // côté).
    // - Notch : Remaining est le seul morceau conservé.
    public sealed class CutResult
    {
        private static readonly IReadOnlyList<Polygon> NoDebris = new Polygon[0];

        public DrillRefusal Refusal { get; private set; }
        public bool IsSuccess => Refusal == DrillRefusal.None;
        public CutKind Kind { get; private set; }

        public DrillFrame Frame { get; private set; }
        public double Width { get; private set; }
        public DrillSettings Settings { get; private set; }

        // Longueur de la galerie, de E à la sortie X.
        public double SExit { get; private set; }

        public Polygon ArcA { get; private set; }
        public Polygon ArcB { get; private set; }
        public Polygon PieceA { get; private set; }
        public Polygon PieceB { get; private set; }
        public Polygon Remaining { get; private set; }
        public IReadOnlyList<Polygon> Debris { get; private set; } = NoDebris;

        // Vrai si les morceaux ne se rassemblent pas par simple translation.
        public bool NeedsUnion { get; private set; }

        // Vrai si le résultat vient de GeneralCut (cas complexe traité par le code maison).
        public bool FromGeneralCut { get; internal set; }

        // Vrai si le repli booléen a été utilisé pour la coupe.
        public bool UsedFallback { get; internal set; }

        public double AreaBefore { get; private set; }

        // Split : aire de A. Notch : aire du morceau conservé.
        public double AreaA { get; private set; }

        // Split : aire de B. Notch : 0.
        public double AreaB { get; private set; }

        // Matière détruite : aire(P) - aire des morceaux conservés (galerie + débris).
        public double DestroyedArea => AreaBefore - AreaA - AreaB;

        // Translation de A pendant le rassemblement : +w/2 selon t (repère du contour).
        public Vector2d ShiftA => Frame.T * (Width * 0.5);

        // Translation de B : -w/2 selon t.
        public Vector2d ShiftB => Frame.T * (-Width * 0.5);

        // Point de sortie X dans le repère du contour.
        public Vector2d Exit => Frame.ToWorld(new Vector2d(SExit, 0));

        private CutResult() { }

        public static CutResult Refused(DrillRefusal reason, DrillFrame frame, double width, double sExit = 0) =>
            new CutResult { Refusal = reason, Frame = frame, Width = width, SExit = sExit, Settings = DrillSettings.Default };

        // Split dont chaque morceau touche la galerie par une seule corde (rassemblement maison).
        public static CutResult Success(DrillFrame frame, double width, double sExit, Polygon arcA, Polygon arcB,
                                        double areaBefore, double areaA, double areaB) =>
            new CutResult
            {
                Kind = CutKind.Split, Frame = frame, Width = width, SExit = sExit, Settings = DrillSettings.Default,
                ArcA = arcA, ArcB = arcB, PieceA = arcA, PieceB = arcB,
                AreaBefore = areaBefore, AreaA = areaA, AreaB = areaB,
            };

        // Split dont les morceaux exigent une union (chevauchement, plusieurs cordes).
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

        // Morceau A dans le repère du contour, avant translation (affichage pendant Splitting).
        public Polygon PieceAWorld() => ToWorld(PieceA);

        public Polygon PieceBWorld() => ToWorld(PieceB);

        public Polygon RemainingWorld() => ToWorld(Remaining);

        // Convertit une forme du repère de forage vers le repère du contour.
        public Polygon ToWorld(Polygon local)
        {
            if (local == null) return null;
            var list = new List<Vector2d>(local.Count);
            Frame.ToWorld(local, list);
            return new Polygon(list);
        }
    }

    // Résultat typé de Merge.
    public sealed class MergeResult
    {
        private static readonly IReadOnlyList<Polygon> NoPieces = new Polygon[0];

        public DrillRefusal Refusal { get; }
        public bool IsSuccess => Refusal == DrillRefusal.None;

        // Contour final, dans le repère du contour, arrondi et nettoyé. Null si refus.
        public Polygon Polygon { get; }

        // Aire attendue : aire(A) + aire(B), ou aire du seul morceau conservé.
        public double ExpectedArea { get; }

        // Aire du contour avant arrondi et nettoyage.
        public double RawArea { get; }

        // Aire du contour final (après Snap et Clean) ; 0 si refus.
        public double FinalArea { get; }

        // |RawArea - ExpectedArea| / ExpectedArea : critère (< 0,01 %).
        public double RawRelativeAreaError =>
            ExpectedArea > 0 ? System.Math.Abs(RawArea - ExpectedArea) / ExpectedArea : 0;

        // Morceaux éjectés au rassemblement (repère du contour) : plus petit morceau déconnecté, etc.
        public IReadOnlyList<Polygon> Ejected { get; }

        // Vrai si les morceaux ont été rassemblés (translation) ; faux pour une entaille ou une éjection.
        public bool Rejoined { get; }

        // Vrai si ResolveOverlap a utilisé le repli booléen.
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
