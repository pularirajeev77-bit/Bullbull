// =====================================================================================================
//  EdgeLeaders   v0.0.1
//  Measures from centre marks to panel edges, lays the measurements onto the panel surface, cuts the
//  edges into pieces, and labels every length with clear, non-overlapping leaders.
//
//  Replaces: Join > Hole to Edge Lines > Project Lines > End Points > Curve Closest Point > Shatter >
//            Curve Length Leaders (+ Group / Merge)
// -----------------------------------------------------------------------------------------------------
//  INPUTS
//    CentreMarks       (list)  centre marks - points, cross lines or plugs, as geometry or Rhino ids (Guid / text)
//    Panels            (list)  the panels - Breps / surfaces / extrusions, as geometry or Rhino ids
//    Edges             (list)  the edges to measure to - curves, as geometry or Rhino ids
//    BakeLeaders       (item)  button - bakes straight lines, measured curves and their leaders; REPLACES the ones
//                              on Annotation::Lines, ::Curves, ::LineLeader and ::CurveLeader unless KeepLeaders is on
//    BakePieceLeaders  (item)  button - replaces the edge pieces and their leaders (Annotation::Pieces / ::PieceLeader):
//                              KeepLeaders off - all of them; KeepLeaders on - only those on the edges given now,
//                              so the pieces of other edges stay
//    UseLineLength     (item)  toggle - curve leaders show the LINE length (on) or CURVE length (off, default)
//    KeepLeaders       (item)  toggle - on: BakeLeaders keeps the earlier lines, curves and leaders and adds the new ones,
//                              pieces are cut at the ends of ALL curves on Annotation::Curves (kept + new), and
//                              BakePieceLeaders only replaces the pieces of the edges given now. Nothing baked before
//                              is deleted (only exact copies of this run's lines, curves and leaders are replaced),
//                              even when its mark is no longer in CentreMarks;
//                              off (default): both buttons replace everything they baked before.
//    LeaderLength      (item)  number - how far each leader's text sits from the edge (model units). Empty = 14.4 x text height.
//                              A leader that would clash is only ever made LONGER than this, never shorter.
//  OUTPUTS
//    Lines, LineLengths        straight lines mark -> edge (+50 past it) and their 3D lengths
//    Curves, CurveLengths      measured curves on the surface and their lengths
//    Leaders                   leaders of the measured curves
//    FilledPanels              the panels with their holes filled (what the lines are laid onto)
//    Pieces, PieceLengths      the edge cut at every measurement, corner and joint, and their lengths
//    PieceLeaders              leaders of the pieces
//  BAKED LAYERS (made when missing)
//    BakeLeaders:      Annotation::Lines  Annotation::Curves  Annotation::LineLeader  Annotation::CurveLeader  Annotation::Mark
//                      (Mark: one point at every centre mark; KeepLeaders on keeps all earlier points, off replaces them)
//    BakePieceLeaders: Annotation::Pieces  Annotation::PieceLeader
//    Leaders of both buttons are placed together, so press BOTH after changing the marks
//    (with KeepLeaders on: BakeLeaders first, then BakePieceLeaders).
// -----------------------------------------------------------------------------------------------------
//  RULES
//    - From each mark, one line square (in plan) to each side it can SEE square-on; a line is kept only when
//      the first edge it meets is the side it was aimed at. Marks off the panels are skipped; duplicates dropped.
//    - Each measured curve ends exactly at the edge point in 3D, even where the panel folds at the edge.
//    - Pieces never run round a corner or across a joint between two curves.
//    - All leaders use the document's CURRENT dimension style (linked, no overrides); leader size and spacing
//      scale with its drawn text height. Labels on one side form one row OFF the panels (away from the marks
//      only where both sides are panel); no leader or text is placed over a panel in plan; each leader is
//      checked against all leaders before it and all measured curves and moved (length / slide / other side)
//      until clear. Text is level or reads bottom-to-top, never upside down.
//    - With KeepLeaders on, the kept curves, curve leaders and piece leaders of other edges already in the model
//      are obstacles for the new leaders.
//    - A baked line / curve belongs to the mark at its start; its leader is the one whose arrow is at its edge end.
//    - BakePieceLeaders bakes the pieces BEFORE their leaders, so each piece leader shows a live CurveLength field.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Geometry;
using Rhino.DocObjects;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;

public class Script_Instance : GH_ScriptInstance
{
    #region Component info
    const string CompName    = "EdgeLeaders";
    const string CompNick    = "EdgeLeaders";
    const string CompVersion = "0.0.1";
    const string CompDesc    = "Measures from centre marks square to panel edges, lays the lines onto the panel, " +
                               "cuts the edges into pieces and labels every length with clear leaders in the current " +
                               "dimension style. Two bake buttons: BakeLeaders / BakePieceLeaders. KeepLeaders keeps earlier " +
                               "leaders, mark points and the pieces of other edges and cuts the pieces at all kept curves.";

    static readonly Dictionary<string, string> ParamInfo = new Dictionary<string, string>
    {
        { "CentreMarks",      "Centre marks: points, cross lines or plugs - as geometry or Rhino object ids (Guid or text). List access." },
        { "Panels",           "Panels: Breps, surfaces or extrusions - as geometry or Rhino object ids. Holes are filled before projecting. List access." },
        { "Edges",            "Edges to measure to: curves - as geometry or Rhino object ids. Joined, then split at corners and joints. List access." },
        { "BakeLeaders",      "Button: bakes straight lines (Annotation::Lines), measured curves (Annotation::Curves) and their leaders (LineLeader / CurveLeader). Replaces the old ones unless KeepLeaders is on. Item access." },
        { "BakePieceLeaders", "Button: replaces the edge pieces (Annotation::Pieces) and their leaders (Annotation::PieceLeader) - all of them, or with KeepLeaders on only those on the edges given now. Item access." },
        { "UseLineLength",    "Toggle: curve leaders show the straight LINE length (on) or the CURVE length along the surface (off, default). Item access." },
        { "KeepLeaders",      "Toggle: on = BakeLeaders adds to the earlier lines, curves and leaders; pieces are cut at ALL curves on Annotation::Curves; BakePieceLeaders keeps the pieces of other edges; nothing baked before is deleted, even for marks no longer given. Off (default) = both buttons replace everything. Item access." },
        { "LeaderLength",     "Number: distance from the edge to each leader's text, in model units. Empty = 14.4 x the drawn text height. Leaders are only lengthened (never shortened) to stay clear. Item access." },
        { "Lines",            "Straight lines from each mark to its edge point (+50 past the edge)." },
        { "LineLengths",      "3D length of each straight line, mark to edge point." },
        { "Curves",           "Measured curves on the panel surface, mark to edge." },
        { "CurveLengths",     "Length of each measured curve along the surface." },
        { "Leaders",          "Leaders of the measured curves (preview copy)." },
        { "FilledPanels",     "The panels with their holes filled." },
        { "Pieces",           "The edges cut at every measurement (and, with KeepLeaders, every kept curve), corner and joint." },
        { "PieceLeaders",     "Leaders of the edge pieces (preview copy)." },
        { "PieceLengths",     "Length of each edge piece, in the same order as Pieces." },
    };
    #endregion

    #region Settings
    const double Extra   = 50;    // straight line output runs this far past the edge
    const double MaxMark = 200;   // cross lines longer than this are not centre marks
    const double JoinTol = 0.1;   // as the Join Curves component
    const double Same    = 0.5;   // two measurements closer than this are the same one
    const double MarkTol = 1.0;   // a baked line starts at its mark within this (in plan)

    // leader shape, in multiples of the drawn text height
    const double Out1H = 6.4;     // straight out from the edge
    const double KinkH = 4.8;     // angled part, where a label is moved along its row
    const double Out2H = 3.2;     // last straight part; the text sits at its end
    const double GapH  = 0.8;     // clear space between two texts in a row

    static readonly double[] TriesAuto = { 1, 0.65, 0.4, 0.25, 1.4, 1.8, 2.3, 2.9, 3.6, 4.5, 5.5 };   // leader lengths tried
    static readonly double[] TriesSet  = { 1, 1.2, 1.4, 1.7, 2.0, 2.4, 2.9, 3.5, 4.2, 5.0 };          // with LeaderLength: never shorter
    double[] Tries = TriesAuto;
    static readonly int[]    Slides = { 0, 1, -1, 2, -2, 3, -3, 4, -4, 5, -5, 6, -6, 7, -7 };          // steps along the edge tried

    const string LyRoot        = "Annotation";
    const string LyLines       = "Annotation::Lines";
    const string LyCurves      = "Annotation::Curves";
    const string LyLineLeader  = "Annotation::LineLeader";
    const string LyCurveLeader = "Annotation::CurveLeader";
    const string LyPieces      = "Annotation::Pieces";
    const string LyPieceLeader = "Annotation::PieceLeader";
    const string LyMark        = "Annotation::Mark";
    #endregion

    #region Types
    class Item   { public Curve C; public double Len; public double LineLen; public Line Straight; public Point3d Hit; }
    class Label  { public Point3d A; public string Text; public bool Piece; public Item It; public RhinoObject Src; public int Seg; public double S; public double T; public Leader L; }
    class Placed { public Point3d Arrow; public List<Line> Segs; public BoundingBox Box; }
    class Edge   { public Curve Crv; public List<Curve> Segs; public List<Curve> SegsFlat; public List<Item> Items = new List<Item>(); public Curve[] Pieces; public List<Label> Labels = new List<Label>(); }
    class Stats  { public int Blocked, OffPanel, Moved, Flipped, Unresolved, BakedLines, BakedCurves, BakedLeaders, BakedPieces, BakedPieceCurves, RemovedPieces, RemovedPieceLeaders, RemovedLineObjs, KeptCuts, KeptCurves, KeptLeaders, KeptPieces, KeptPieceLeaders, OverPanel, ReplacedSame, MarkPoints, MarksAdded, MarksRemoved; }
    #endregion

    #region State for one run
    RhinoDoc _doc;
    double _tol;
    double _th;                     // text height as drawn (current style)
    double _out1, _kink, _out2;     // leader shape for this style
    double _step;                   // centre-to-centre distance of two texts in a row
    DimensionStyle _style;
    Mesh _footprint;                // the panels (holes kept open) flattened to plan: leaders must stay off it
    #endregion

    private void RunScript(
		List<object> CentreMarks,
		List<object> Panels,
		List<object> Edges,
		object BakeLeaders,
		object BakePieceLeaders,
		object UseLineLength,
		object KeepLeaders,
		object LeaderLength,
		ref object Lines,
		ref object LineLengths,
		ref object Curves,
		ref object CurveLengths,
		ref object Leaders,
		ref object FilledPanels,
		ref object Pieces,
		ref object PieceLeaders,
		ref object PieceLengths)
    {
        DescribeComponent();

        _doc = RhinoDoc.ActiveDoc;
        _tol = _doc != null ? _doc.ModelAbsoluteTolerance : 0.01;
        bool bakeLeaders = IsOn(BakeLeaders)      && _doc != null;
        bool bakePieces  = IsOn(BakePieceLeaders) && _doc != null;
        bool useLine     = IsOn(UseLineLength);           // default: curve length
        bool keep        = IsOn(KeepLeaders);             // default: both buttons replace
        SetupStyle();
        double leaderLen = ReadNumber(LeaderLength);
        if (leaderLen > 0) { double f = leaderLen / (_out1 + _kink + _out2); _out1 *= f; _kink *= f; _out2 *= f; Tries = TriesSet; }
        else Tries = TriesAuto;

        // ---- read inputs
        var marks  = ReadMarks(CentreMarks);
        var rawPanels = new List<Brep>();
        var panels = ReadPanels(Panels, rawPanels);
        _footprint = Footprint(rawPanels);
        var edges  = ReadEdges(Edges);
        var stats  = new Stats();

        // ---- KeepLeaders keeps everything baked before, also the lines, curves and leaders of marks no longer given

        // ---- empty what a bake replaces: pieces (all, or with KeepLeaders only those on these edges),
        //      lines / curves / their leaders unless KeepLeaders
        int lyPieces = -1, lyPiece = -1;
        if (bakePieces)
        {
            lyPieces = LayerPath(LyPieces,      System.Drawing.Color.FromArgb(200, 100, 0));
            lyPiece  = LayerPath(LyPieceLeader, System.Drawing.Color.FromArgb(0, 90, 200));
            stats.RemovedPieces       = keep ? RemoveOnEdges(lyPieces, edges) : ClearLayer(lyPieces);
            stats.RemovedPieceLeaders = keep ? RemoveOnEdges(lyPiece, edges)  : ClearLayer(lyPiece);
        }
        int lyLines = -1, lyCurves = -1, lyLineLd = -1;
        if (bakeLeaders)
        {
            lyLines  = LayerPath(LyLines,  System.Drawing.Color.FromArgb(90, 90, 90));
            lyCurves = LayerPath(LyCurves, System.Drawing.Color.Red);
            lyLineLd = LayerPath(useLine ? LyLineLeader : LyCurveLeader, System.Drawing.Color.FromArgb(0, 160, 0));
            if (!keep)
                stats.RemovedLineObjs = ClearLayer(lyLines) + ClearLayer(lyCurves) +
                                        ClearLayer(_doc.Layers.FindByFullPath(LyLineLeader, -1)) +
                                        ClearLayer(_doc.Layers.FindByFullPath(LyCurveLeader, -1));
        }

        // ---- KeepLeaders: the curves and leaders already baked stay in the drawing, so pieces and labels follow them too
        var keptCurves = new List<Curve>(); var keptLeaders = new List<Leader>();
        if (keep && _doc != null) ReadKept(edges, keptCurves, keptLeaders, stats);

        // ---- pass 1: measure (lines, curves, pieces) - all edges first, so labels can avoid every curve
        var outLines = new List<Line>(); var outLineLens = new List<double>();
        var measured = new List<Line>();
        for (int ei = 0; ei < edges.Count; ei++)
            MeasureEdge(edges, ei, marks, panels, keptCurves, outLines, outLineLens, measured, stats);

        // kept curves of earlier bakes (not this run's) are obstacles for the labels
        var items = edges.SelectMany(e => e.Items).ToList();
        foreach (var kc in keptCurves)
        {
            if (items.Any(x => SameCurve(x.C, kc))) continue;
            measured.Add(new Line(Flat(kc.PointAtStart), Flat(kc.PointAtEnd))); stats.KeptCurves++;
        }

        // ---- KeepLeaders + BakeLeaders: this run's lines, curves and leaders replace the same ones baked before (no copies)
        if (bakeLeaders && keep) stats.ReplacedSame = RemoveSame(items);

        // ---- bake the new pieces before labelling, so each piece leader links to its Rhino curve (live length)
        if (bakePieces)
            foreach (var ed in edges)
                foreach (var pc in ed.Pieces)
                    if (_doc.Objects.AddCurve(pc, new ObjectAttributes { LayerIndex = lyPieces }) != Guid.Empty) stats.BakedPieceCurves++;

        // ---- pass 2: labels (kept leaders of earlier bakes are already placed)
        var middle = Point3d.Origin; foreach (var m in marks) middle += Flat(m); if (marks.Count > 0) middle /= marks.Count;
        var placed = new List<Placed>();
        foreach (var kl in keptLeaders)
        {
            var pts = kl.Points3D; if (pts == null || pts.Length < 2) continue;
            if (items.Any(x => Flat(x.Hit).DistanceTo(Flat(pts[0])) < Same)) continue;   // this run's own label
            placed.Add(new Placed { Arrow = Flat(pts[0]), Segs = FlatSegs(pts), Box = LeaderTextBox(kl, pts) }); stats.KeptLeaders++;
        }
        foreach (var ed in edges) LabelEdge(ed, middle, useLine, placed, measured, stats);

        // ---- outputs and baking
        var outCurves = new List<Curve>(); var outLens = new List<double>(); var outLeaders = new List<Leader>();
        var outPieces = new List<Curve>(); var outPieceLen = new List<double>(); var outPieceLeaders = new List<Leader>();

        foreach (var ed in edges)
        {
            foreach (var it in ed.Items)
            {
                var lb = ed.Labels.FirstOrDefault(x => x.It == it);
                outCurves.Add(it.C); outLens.Add(it.Len);
                if (lb != null && lb.L != null) outLeaders.Add(lb.L);
                if (!bakeLeaders) continue;
                _doc.Objects.AddLine(it.Straight, new ObjectAttributes { LayerIndex = lyLines }); stats.BakedLines++;
                _doc.Objects.AddCurve(it.C, new ObjectAttributes { LayerIndex = lyCurves });     stats.BakedCurves++;
                if (lb != null && lb.L != null) { _doc.Objects.AddLeader(lb.L, new ObjectAttributes { LayerIndex = lyLineLd }); stats.BakedLeaders++; }
            }
            foreach (var pc in ed.Pieces) { outPieces.Add(pc); outPieceLen.Add(Math.Round(pc.GetLength(), 2)); }
            foreach (var lb in ed.Labels.Where(x => x.Piece && x.L != null))
            {
                outPieceLeaders.Add(lb.L);
                if (bakePieces && _doc.Objects.AddLeader(lb.L, new ObjectAttributes { LayerIndex = lyPiece }) != Guid.Empty) stats.BakedPieces++;
            }
        }
        if (bakeLeaders) BakeMarks(marks, keep, stats);
        if (bakeLeaders || bakePieces) _doc.Views.Redraw();

        Lines = outLines;   LineLengths = outLineLens;
        Curves = outCurves; CurveLengths = outLens; Leaders = outLeaders;
        FilledPanels = panels;
        Pieces = outPieces; PieceLengths = outPieceLen; PieceLeaders = outPieceLeaders;

        Report(edges.Count, marks.Count, outLines.Count, outCurves.Count, outPieces.Count, useLine, keep, bakeLeaders, bakePieces, stats, leaderLen);
    }

    #region Component metadata and report
    void DescribeComponent()
    {
        var c = Component;
        if (c == null) return;
        if (c.Name != CompName) c.Name = CompName;
        if (c.NickName != CompNick) c.NickName = CompNick;
        string desc = CompDesc + "  (v" + CompVersion + ")";
        if (c.Description != desc) c.Description = desc;
        foreach (var p in c.Params.Input.Concat(c.Params.Output))
        {
            string d;
            if (ParamInfo.TryGetValue(p.Name, out d) && p.Description != d) p.Description = d;
        }
    }

    void Report(int nEdges, int nMarks, int nLines, int nCurves, int nPieces, bool useLine, bool keep, bool bakeLeaders, bool bakePieces, Stats s, double leaderLen)
    {
        // short message under the component
        string msg = nCurves + " lines | " + nPieces + " pieces | " + (useLine ? "line len" : "curve len");
        if (keep) msg += " | keep leaders";
        if (s.Unresolved > 0) msg += " | " + s.Unresolved + " crowded";
        if (s.OverPanel > 0)  msg += " | " + s.OverPanel + " over panel";
        if (bakeLeaders || bakePieces) msg += " | baked";
        if (Component != null) Component.Message = msg;

        // full report on 'out'
        Print(CompName + " v" + CompVersion);
        Print("edges joined: " + nEdges + ", marks: " + nMarks + ", lines: " + nLines + ", curves: " + nCurves + ", pieces: " + nPieces);
        Print("curve leaders show: " + (useLine ? "LINE length (straight, mark to edge)" : "CURVE length (along the surface)"));
        Print(keep ? "KeepLeaders ON: BakeLeaders adds; BakePieceLeaders replaces only the pieces of these edges"
                   : "KeepLeaders OFF: BakeLeaders and BakePieceLeaders replace everything they baked before");
        if (keep) Print("kept from earlier bakes: " + s.KeptCurves + " curves (" + s.KeptCuts + " extra cuts in the pieces), " +
                        s.KeptLeaders + " leaders kept clear of (" + s.KeptPieceLeaders + " of them piece leaders of other edges)");
        Print("leader style: '" + _style.Name + "' (current), text " + _th.ToString("0.##") + " as drawn, label spacing " + _step.ToString("0.#"));
        Print("leader length (edge to text): " + (_out1 + _kink + _out2).ToString("0.#") + (leaderLen > 0 ? " (LeaderLength, only lengthened to stay clear)" : " (default 14.4 x text height)"));
        if (s.Blocked > 0)    Print("lines not drawn: another side or edge is in the way: " + s.Blocked);
        if (s.Moved > 0)      Print("leaders moved to stay clear: " + s.Moved);
        if (s.Flipped > 0)    Print("leaders put on the other side of the edge (no room): " + s.Flipped);
        if (s.Unresolved > 0) Print("leaders that still touch another: " + s.Unresolved);
        if (s.OverPanel > 0)  Print("leaders with no room off the panels (still over a panel): " + s.OverPanel);
        if (s.OffPanel > 0)   Print("skipped " + s.OffPanel + " line(s): the mark is not on a panel");
        if (bakeLeaders && keep && s.ReplacedSame > 0) Print("BakeLeaders replaced " + s.ReplacedSame + " earlier copies of this run's lines, curves and leaders");
        if (bakeLeaders) Print((keep ? "BakeLeaders added (old kept): " : "BakeLeaders replaced: removed " + s.RemovedLineObjs + " old objects; ") +
                               "baked " + s.BakedLines + " lines (" + LyLines + "), " + s.BakedCurves + " curves (" + LyCurves + "), " +
                               s.BakedLeaders + " leaders (" + (useLine ? LyLineLeader : LyCurveLeader) + "); marks: " +
                               s.MarkPoints + " points on " + LyMark + " (" + s.MarksAdded + " added, " + s.MarksRemoved + " removed)");
        if (bakePieces) Print("BakePieceLeaders replaced" + (keep ? " on these edges" : "") + ": removed " + s.RemovedPieces + " old pieces + " +
                              s.RemovedPieceLeaders + " old leaders; baked " + s.BakedPieceCurves + " pieces (" + LyPieces + ") + " +
                              s.BakedPieces + " piece leaders (" + LyPieceLeader + ")");
        if (bakeLeaders != bakePieces) Print("note: press the other bake button too, so all leaders come from this same layout");
    }
    #endregion

    #region Inputs
    static bool IsOn(object o) { return o != null && Convert.ToBoolean(o); }

    /// <summary>A number from the input, or 0 when empty / not a number.</summary>
    static double ReadNumber(object o)
    {
        if (o == null) return 0;
        var g = o as Grasshopper.Kernel.Types.IGH_Goo; if (g != null) o = g.ScriptVariable();
        try { return Convert.ToDouble(o, System.Globalization.CultureInfo.InvariantCulture); } catch { return 0; }
    }

    void SetupStyle()
    {
        _style = _doc != null ? _doc.DimStyles.Current : new DimensionStyle();
        _th = _style.TextHeight * _style.DimensionScale;
        if (_th <= 0) _th = _style.TextHeight > 0 ? _style.TextHeight : 2.5;
        _out1 = Out1H * _th; _kink = KinkH * _th; _out2 = Out2H * _th;
        _step = _th * 1.6 + GapH * _th;
    }

    /// <summary>Geometry as given, or the Rhino object behind an id (Guid, or text holding a Guid).</summary>
    object AsGeometry(object o)
    {
        if (o == null) return null;
        Guid id = Guid.Empty;
        if (o is Guid) id = (Guid)o;
        else if (o is string) Guid.TryParse((string)o, out id);
        if (id == Guid.Empty) return o;
        if (_doc == null) return null;
        var ro = _doc.Objects.FindId(id);
        return ro == null ? null : ro.Geometry;
    }

    /// <summary>The centre of each mark: a point, the middle of a short curve, or the centroid of a plug.</summary>
    List<Point3d> ReadMarks(List<object> items)
    {
        var cens = new List<Point3d>();
        Action<Point3d> add = m => { if (!cens.Any(q => q.DistanceTo(m) < 1.0)) cens.Add(m); };
        if (items == null) return cens;
        foreach (var item in items)
        {
            var m = MarkCentre(AsGeometry(item));
            if (m.IsValid) add(m);
        }
        return cens;
    }

    /// <summary>The centre of one mark (point, short curve, plug), or Unset when it is not a mark.</summary>
    static Point3d MarkCentre(object o)
    {
        if (o is Point) o = ((Point)o).Location;
        if (o is Extrusion) o = ((Extrusion)o).ToBrep();
        if (o is Surface) o = ((Surface)o).ToBrep();
        if (o is Point3d) return (Point3d)o;
        if (o is Curve) { var c = (Curve)o; return c.GetLength() <= MaxMark ? c.PointAtNormalizedLength(0.5) : Point3d.Unset; }
        if (o is Brep)
        {
            var b = (Brep)o; var amp = AreaMassProperties.Compute(b); if (amp == null) return Point3d.Unset;
            var f = b.Faces[0]; double u, v; f.ClosestPoint(amp.Centroid, out u, out v); return f.PointAt(u, v);
        }
        return Point3d.Unset;
    }

    /// <summary>The panels, with their holes filled.</summary>
    List<Brep> ReadPanels(List<object> items, List<Brep> raw)
    {
        var res = new List<Brep>();
        if (items == null) return res;
        foreach (var item in items)
        {
            var o = AsGeometry(item);
            Brep b = o as Brep;
            if (b == null && o is Surface) b = ((Surface)o).ToBrep();
            if (b == null && o is Extrusion) b = ((Extrusion)o).ToBrep();
            if (b != null) { raw.Add(b); res.Add(b.RemoveHoles(_tol) ?? b.DuplicateBrep()); }
        }
        return res;
    }

    /// <summary>The panels as one mesh flattened to plan (holes stay open), or null without panels.</summary>
    static Mesh Footprint(List<Brep> panels)
    {
        var m = new Mesh();
        foreach (var b in panels)
        {
            var ms = Mesh.CreateFromBrep(b, MeshingParameters.FastRenderMesh);
            if (ms != null) foreach (var x in ms) m.Append(x);
        }
        if (m.Vertices.Count == 0) return null;
        m.Transform(Transform.PlanarProjection(Plane.WorldXY));
        return m;
    }

    /// <summary>The edges joined into loops/chains, each split into sides at corners and joints.</summary>
    List<Edge> ReadEdges(List<object> items)
    {
        var curves = new List<Curve>();
        if (items != null) foreach (var item in items) { var g = AsGeometry(item) as Curve; if (g != null) curves.Add(g); }
        var res = new List<Edge>();
        foreach (var crv in Curve.JoinCurves(curves, JoinTol))
        {
            var ed = new Edge { Crv = crv, Segs = Sides(crv) };
            ed.SegsFlat = ed.Segs.Select(FlatCurve).ToList();
            res.Add(ed);
        }
        return res;
    }

    /// <summary>What earlier bakes left in the model: measured curves (Annotation::Curves), curve leaders (LineLeader /
    /// CurveLeader) and the piece leaders of OTHER edges (those on these edges are this run's to replace).
    /// </summary>
    void ReadKept(List<Edge> edges, List<Curve> curves, List<Leader> leaders, Stats stats)
    {
        int lc = _doc.Layers.FindByFullPath(LyCurves, -1);
        if (lc >= 0)
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[lc]) ?? new RhinoObject[0])
                if (ro.Geometry is Curve) curves.Add((Curve)ro.Geometry);
        foreach (var path in new[] { LyLineLeader, LyCurveLeader })
        {
            int ll = _doc.Layers.FindByFullPath(path, -1);
            if (ll < 0) continue;
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[ll]) ?? new RhinoObject[0])
                if (ro.Geometry is Leader) leaders.Add((Leader)ro.Geometry);
        }
        int lp = _doc.Layers.FindByFullPath(LyPieceLeader, -1);
        if (lp >= 0)
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[lp]) ?? new RhinoObject[0])
            {
                var ld = ro.Geometry as Leader;
                if (ld == null || ld.Points3D == null || ld.Points3D.Length == 0 || OnEdges(edges, ld.Points3D[0])) continue;
                leaders.Add(ld); stats.KeptPieceLeaders++;
            }
        int lpc = _doc.Layers.FindByFullPath(LyPieces, -1);
        if (lpc >= 0)
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[lpc]) ?? new RhinoObject[0])
                if (ro.Geometry is Curve && !OnEdges(edges, ((Curve)ro.Geometry).PointAtNormalizedLength(0.5))) stats.KeptPieces++;
    }

    #endregion

    #region Measuring
    /// <summary>Lines from every mark to the sides of one edge, laid onto the panels; then the edge pieces.</summary>
    void MeasureEdge(List<Edge> edges, int ei, List<Point3d> marks, List<Brep> panels, List<Curve> keptCurves,
                     List<Line> outLines, List<double> outLineLens, List<Line> measured, Stats stats)
    {
        var ed = edges[ei];
        foreach (var cen in marks)
        for (int si = 0; si < ed.Segs.Count; si++)
        {
            // square-on point of this side, seen from the mark (in plan)
            var sf = ed.SegsFlat[si]; var c0 = Flat(cen);
            double t; if (!sf.ClosestPoint(c0, out t)) continue;
            var v = sf.PointAt(t) - c0; double lf = v.Length;
            if (lf < _tol) continue;
            if (Math.Abs(v * sf.TangentAt(t)) / lf > 1e-3) continue;   // nearest point is a corner: not square-on

            var q = ed.Segs[si].PointAt(t);                             // the edge point, in 3D
            var dir = q - cen; double len = dir.Length; dir.Unitize();
            var line = new Line(cen, q + dir * Extra);

            if (!FirstHitIsTarget(edges, ei, si, line, sf.PointAt(t))) { stats.Blocked++; continue; }
            if (panels.Count == 0) { outLines.Add(line); outLineLens.Add(len); continue; }

            var cut = LayOnPanels(line, q, panels, stats);
            if (cut == null) continue;
            if (ed.Items.Any(x => x.C.PointAtStart.DistanceTo(cut.PointAtStart) < Same && x.C.PointAtEnd.DistanceTo(cut.PointAtEnd) < Same)) continue;

            outLines.Add(line); outLineLens.Add(len);
            ed.Items.Add(new Item { C = cut, Len = cut.GetLength(), LineLen = len, Straight = new Line(cen, q), Hit = cut.PointAtEnd });
            measured.Add(new Line(Flat(cut.PointAtStart), Flat(cut.PointAtEnd)));
        }

        // pieces: cut where each measurement meets the edge (this run's and the kept ones), then at every corner and joint
        var ts = new List<double>(); var hits = new List<Point3d>();
        foreach (var it in ed.Items) { double tt; if (ed.Crv.ClosestPoint(it.C.PointAtEnd, out tt)) { ts.Add(tt); hits.Add(ed.Crv.PointAt(tt)); } }
        double onEdge = OnEdgeTol();
        foreach (var kc in keptCurves)
        {
            foreach (var end in new[] { kc.PointAtEnd, kc.PointAtStart })
            {
                double tt; if (!ed.Crv.ClosestPoint(end, out tt)) continue;
                var at = ed.Crv.PointAt(tt);
                if (at.DistanceTo(end) > onEdge) continue;              // this end is not on this edge
                if (!hits.Any(h => h.DistanceTo(at) < Same)) { ts.Add(tt); hits.Add(at); stats.KeptCuts++; }
                break;
            }
        }
        ts.Sort();
        var cutPieces = ts.Count > 0 ? ed.Crv.Split(ts) : null;
        if (cutPieces == null || cutPieces.Length == 0) cutPieces = new[] { ed.Crv };
        ed.Pieces = cutPieces.SelectMany(Sides).Where(pc => pc.GetLength() > _tol).ToArray();
    }

    /// <summary>True when the first edge the line meets (in plan, any edge) is the side it was aimed at.</summary>
    bool FirstHitIsTarget(List<Edge> edges, int ei, int si, Line line, Point3d targetFlat)
    {
        var lf = new LineCurve(Flat(line.From), Flat(line.To));
        double firstT = double.MaxValue; int fe = -1, fs = -1;
        for (int ej = 0; ej < edges.Count; ej++)
        for (int sj = 0; sj < edges[ej].SegsFlat.Count; sj++)
        {
            var xs = Rhino.Geometry.Intersect.Intersection.CurveCurve(lf, edges[ej].SegsFlat[sj], _tol, _tol);
            if (xs == null) continue;
            foreach (var x in xs)
                if (x.ParameterA > lf.Domain.Min + 1e-6 && x.ParameterA < firstT - 1e-6) { firstT = x.ParameterA; fe = ej; fs = sj; }
        }
        if (fe < 0) return false;
        return (fe == ei && fs == si) || lf.PointAt(firstT).DistanceTo(targetFlat) < _tol * 10;
    }

    /// <summary>The line laid onto the panels from above, from the mark to exactly the edge point (3D).</summary>
    Curve LayOnPanels(Line line, Point3d q, List<Brep> panels, Stats stats)
    {
        Curve c = new LineCurve(line); var start = c.PointAtStart;
        var pr = Curve.ProjectToBrep(new[] { c }, panels, Vector3d.ZAxis, _tol);
        if (pr == null || pr.Length == 0) { stats.OffPanel++; return null; }
        var joined = Curve.JoinCurves(pr, _tol * 10);
        var piece = joined.OrderBy(j => Math.Min(j.PointAtStart.DistanceTo(start), j.PointAtEnd.DistanceTo(start))).First();
        if (piece.PointAtEnd.DistanceTo(start) < piece.PointAtStart.DistanceTo(start)) piece.Reverse();
        if (Flat(piece.PointAtStart).DistanceTo(Flat(start)) > 1.0) { stats.OffPanel++; return null; }      // mark not on a panel
        double ct; if (!piece.ClosestPoint(q, out ct)) return null;                                          // stop at the edge in 3D
        if (piece.PointAt(ct).DistanceTo(q) > Math.Max(_tol * 10, 0.1)) { stats.OffPanel++; return null; } // panel misses the edge
        return piece.Trim(piece.Domain.Min, ct) ?? piece;
    }

    /// <summary>Same measured curve: same ends (either way round).</summary>
    static bool SameCurve(Curve a, Curve b)
    {
        return (a.PointAtStart.DistanceTo(b.PointAtStart) < Same && a.PointAtEnd.DistanceTo(b.PointAtEnd) < Same) ||
               (a.PointAtStart.DistanceTo(b.PointAtEnd) < Same && a.PointAtEnd.DistanceTo(b.PointAtStart) < Same);
    }

    double OnEdgeTol() { return Math.Max(_tol * 20, 0.2); }

    /// <summary>True when the point lies on one of the edges given now (3D).</summary>
    bool OnEdges(List<Edge> edges, Point3d p)
    {
        double tol = OnEdgeTol();
        foreach (var ed in edges) { double t; if (ed.Crv.ClosestPoint(p, out t) && ed.Crv.PointAt(t).DistanceTo(p) < tol) return true; }
        return false;
    }
    #endregion

    #region Labels
    /// <summary>Builds and places every label of one edge: one per measured curve, one per piece.</summary>
    void LabelEdge(Edge ed, Point3d middle, bool useLine, List<Placed> placed, List<Line> measured, Stats stats)
    {
        foreach (var it in ed.Items)
            ed.Labels.Add(new Label { A = it.Hit, Text = (useLine ? it.LineLen : it.Len).ToString("0.0"), It = it });
        foreach (var pc in ed.Pieces)
        {
            double t; if (!pc.NormalizedLengthParameter(0.5, out t)) t = pc.Domain.Mid;
            Guid id = FindInDoc(pc);
            ed.Labels.Add(new Label { A = pc.PointAt(t), Text = Math.Round(pc.GetLength(), 2).ToString("0.00"), Piece = true,
                                      Src = id == Guid.Empty ? null : _doc.Objects.FindId(id) });
        }
        foreach (var lb in ed.Labels) lb.Seg = NearestSeg(ed.SegsFlat, Flat(lb.A));

        for (int si = 0; si < ed.Segs.Count; si++)
        {
            var row = ed.Labels.Where(lb => lb.Seg == si).ToList();
            if (row.Count == 0) continue;
            var sf = ed.SegsFlat[si];
            foreach (var lb in row) { double t; sf.ClosestPoint(Flat(lb.A), out t); lb.S = sf.GetLength(new Interval(sf.Domain.Min, t)); }

            // out = away from the marks
            var refLb = row.FirstOrDefault(x => x.It != null) ?? row[0];
            var inside = refLb.It != null ? Flat(refLb.It.C.PointAtStart) : middle;
            double sgn = (inside - Flat(refLb.A)) * Normal(sf, refLb.S, 1) > 0 ? -1 : 1;
            int off = OffPanelSide(sf, row);       // out = off the panels, when the panels tell
            if (off != 0) sgn = off;

            row = row.OrderBy(lb => lb.S).ToList();
            Spread(row, _step);
            foreach (var lb in row) PlaceLabel(lb, sf, sgn, placed, measured, stats);
        }
    }

    /// <summary>Tries the planned leader at other lengths, then slid along the edge, then on the other side.</summary>
    void PlaceLabel(Label lb, Curve sf, double sgn, List<Placed> placed, List<Line> measured, Stats stats)
    {
        Point3d[] best = null; Placed bestP = null; Vector3d bestTx = Vector3d.XAxis, bestTy = Vector3d.YAxis;
        bool found = false, bestOff = false; int tryNo = 0;
        foreach (double side in new[] { sgn, -sgn })
        {
            foreach (int sl in Slides)
            {
                foreach (double k in Tries)
                {
                    double T = lb.T + sl * _step;
                    var n0 = Normal(sf, lb.S, side);
                    Vector3d nT; var at = AtLength(sf, T, side, out nT);
                    bool straight = Math.Abs(T - lb.S) < 1e-6;
                    if (straight) nT = n0;
                    Vector3d tx = Math.Abs(nT.Y) > Math.Abs(nT.X) ? Vector3d.YAxis : Vector3d.XAxis;
                    var ty = Vector3d.CrossProduct(Vector3d.ZAxis, tx);
                    var pts = Shape(lb.A, n0, at, nT, straight, k);
                    var pl = new Placed { Arrow = Flat(lb.A), Segs = FlatSegs(pts), Box = TextBox(pts, lb.Text, tx, ty) };
                    bool offPanel = !LeaderOverPanel(pts, pl.Box);
                    if (tryNo++ == 0 || (offPanel && !bestOff)) { best = pts; bestP = pl; bestTx = tx; bestTy = ty; bestOff = offPanel; }
                    if (!offPanel) continue;                                       // never over a panel
                    if (Clashes(pl, placed, measured)) continue;
                    best = pts; bestP = pl; bestTx = tx; bestTy = ty; found = true;
                    if (side != sgn) stats.Flipped++; else if (tryNo > 1) stats.Moved++;
                    break;
                }
                if (found) break;
            }
            if (found) break;
        }
        if (!found) stats.Unresolved++;
        if (!bestOff) stats.OverPanel++;
        placed.Add(bestP);

        var ld = Leader.Create(lb.Text, new Plane(best[0], bestTx, bestTy), _style, best);
        if (ld == null) return;
        ld.DimensionStyleId = _style.Id;      // belong to the current style itself ...
        ld.ClearPropertyOverrides();          // ... with no copied overrides
        if (lb.Piece && lb.Src != null)       // live length field when the piece is a Rhino curve
            ld.RichText = "{\\rtf1\\deff0{\\fonttbl{\\f0 " + _style.Font.FamilyName + ";}}\\f0 %<CurveLength(\"" + lb.Src.Id + "\")>%}";
        lb.L = ld;
    }

    /// <summary>+1 / -1: the side of the flat edge that is off the panels (most labels of the row agree), 0 when both or neither are.</summary>
    int OffPanelSide(Curve sf, List<Label> row)
    {
        if (_footprint == null) return 0;
        double d = 2 * _th; int vote = 0;
        foreach (var lb in row)
        {
            Vector3d n; var p = AtLength(sf, lb.S, 1, out n);
            bool plusOn = OverPanel(p + n * d), minusOn = OverPanel(p - n * d);
            if (plusOn && !minusOn) vote--; else if (minusOn && !plusOn) vote++;
        }
        return Math.Sign(vote);
    }

    /// <summary>True when the point lies over a panel in plan.</summary>
    bool OverPanel(Point3d p)
    {
        if (_footprint == null) return false;
        var q = Flat(p); var c = _footprint.ClosestPoint(q);
        return c.IsValid && c.DistanceTo(q) < Math.Max(_tol, 0.01);
    }

    /// <summary>True when any part of the leader (past its arrow) or its text lies over a panel in plan.</summary>
    bool LeaderOverPanel(Point3d[] pts, BoundingBox box)
    {
        if (_footprint == null) return false;
        double step = 0.5 * _th, skip = 0.5 * _th;
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Point3d a = Flat(pts[i]), b = Flat(pts[i + 1]); double L = a.DistanceTo(b);
            if (L < 1e-9) continue;
            for (double s = (i == 0 ? skip : 0); s < L; s += step) if (OverPanel(a + (b - a) * (s / L))) return true;
            if (OverPanel(b)) return true;
        }
        double x0 = box.Min.X, x1 = box.Max.X, y0 = box.Min.Y, y1 = box.Max.Y;
        foreach (double fx in new[] { 0, 0.5, 1.0 })
            foreach (double fy in new[] { 0, 0.5, 1.0 })
                if (OverPanel(new Point3d(x0 + (x1 - x0) * fx, y0 + (y1 - y0) * fy, 0))) return true;
        return false;
    }

    /// <summary>Leader points: straight out, or out - angled kink - out; k scales the length.</summary>
    Point3d[] Shape(Point3d a, Vector3d n0, Point3d at, Vector3d nT, bool straight, double k)
    {
        Point3d[] pts;
        if (straight) pts = new[] { a, a + n0 * ((_out1 + _kink) * k + _out2) };
        else { var p1 = a + n0 * (_out1 * k); var p2 = at + nT * ((_out1 + _kink) * k); pts = new[] { a, p1, p2, p2 + nT * _out2 }; }
        for (int i = 0; i < pts.Length; i++) pts[i].Z = a.Z;
        return pts;
    }

    /// <summary>The text's box in plan, on the side the last leg points to.</summary>
    BoundingBox TextBox(Point3d[] pts, string text, Vector3d tx, Vector3d ty)
    {
        var last = Flat(pts[pts.Length - 1]); var d = last - Flat(pts[pts.Length - 2]);
        double sg = d * tx >= 0 ? 1 : -1;
        double w = text.Length * 0.72 * _th + 0.3 * _th;
        return new BoundingBox(new[] { last + tx * sg * 0.08 * _th - ty * _th * 0.6, last + tx * sg * w + ty * _th * 0.6 });
    }

    /// <summary>The text box of a leader already in the model, in plan (its real text, else the estimate).</summary>
    BoundingBox LeaderTextBox(Leader ld, Point3d[] pts)
    {
        // the estimate at the drawn text height - an exploded leader's text comes back at the unscaled height (1/DimensionScale)
        var d = Flat(pts[pts.Length - 1]) - Flat(pts[pts.Length - 2]);
        Vector3d tx = Math.Abs(d.Y) > Math.Abs(d.X) ? Vector3d.YAxis : Vector3d.XAxis;
        var box = TextBox(pts, ld.PlainText ?? "", tx, Vector3d.CrossProduct(Vector3d.ZAxis, tx));
        var parts = ld.Explode();
        if (parts != null)
            foreach (var g in parts)
                if (g is TextEntity)
                {
                    var bb = g.GetBoundingBox(true);
                    if (bb.IsValid) box.Union(new BoundingBox(Flat(bb.Min), Flat(bb.Max)));
                }
        return box;
    }

    /// <summary>Moves labels along the row as little as possible so no two are closer than 'step' (order kept).</summary>
    static void Spread(List<Label> row, double step)
    {
        var starts = new List<double>(); var firsts = new List<int>(); var counts = new List<int>();
        for (int i = 0; i < row.Count; i++)
        {
            firsts.Add(i); counts.Add(1); starts.Add(row[i].S);
            while (starts.Count > 1)
            {
                int k = starts.Count - 1;
                double prevEnd = starts[k - 1] + (counts[k - 1] - 1) * step;
                if (starts[k] >= prevEnd + step - 1e-9) break;
                int f = firsts[k - 1], n = counts[k - 1] + counts[k];
                double sum = 0; for (int j = 0; j < n; j++) sum += row[f + j].S - j * step;
                counts[k - 1] = n; starts[k - 1] = sum / n;
                firsts.RemoveAt(k); counts.RemoveAt(k); starts.RemoveAt(k);
            }
        }
        for (int b = 0; b < starts.Count; b++)
            for (int j = 0; j < counts[b]; j++) row[firsts[b] + j].T = starts[b] + j * step;
    }

    /// <summary>True when a leader touches anything placed before it or a measured curve.</summary>
    static bool Clashes(Placed me, List<Placed> placed, List<Line> measured)
    {
        foreach (var m in measured)
        {
            if (LineThroughBox(m, me.Box)) return true;                                   // text on a measured curve
            bool touchesArrow = m.ClosestPoint(me.Arrow, true).DistanceTo(me.Arrow) < 0.05;
            foreach (var s in me.Segs)
            {
                if (touchesArrow && s.From.DistanceTo(me.Arrow) < 0.05) continue;          // its own curve meets the edge here
                if (Crosses(s, m)) return true;
            }
        }
        foreach (var o in placed)
        {
            if (BoxesTouch(me.Box, o.Box)) return true;
            bool sameArrow = me.Arrow.DistanceTo(o.Arrow) < 0.05;
            foreach (var s in me.Segs)
            {
                if (LineThroughBox(s, o.Box)) return true;
                if (sameArrow) continue;
                foreach (var t in o.Segs) if (Crosses(s, t)) return true;
            }
            foreach (var t in o.Segs) if (LineThroughBox(t, me.Box)) return true;
        }
        return false;
    }
    #endregion

    #region Geometry helpers
    static Point3d Flat(Point3d p) { return new Point3d(p.X, p.Y, 0); }

    static Curve FlatCurve(Curve c)
    {
        var d = c.DuplicateCurve(); d.Transform(Transform.PlanarProjection(Plane.WorldXY)); return d;
    }

    static List<Line> FlatSegs(Point3d[] pts)
    {
        var l = new List<Line>();
        for (int i = 0; i < pts.Length - 1; i++) l.Add(new Line(Flat(pts[i]), Flat(pts[i + 1])));
        return l;
    }

    static bool BoxesTouch(BoundingBox a, BoundingBox b)
    {
        return a.Min.X < b.Max.X && b.Min.X < a.Max.X && a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y;
    }

    /// <summary>Does the line SEGMENT (not the endless line) pass through the box (in plan).</summary>
    static bool LineThroughBox(Line l, BoundingBox b)
    {
        var bb = new BoundingBox(new Point3d(b.Min.X, b.Min.Y, -1), new Point3d(b.Max.X, b.Max.Y, 1));
        Interval iv;
        if (!Rhino.Geometry.Intersect.Intersection.LineBox(l, bb, 1e-6, out iv)) return false;
        return iv.Max >= 0 && iv.Min <= 1;
    }

    static bool Crosses(Line s, Line t)
    {
        double a, b;
        return Rhino.Geometry.Intersect.Intersection.LineLine(s, t, out a, out b, 1e-6, true);
    }

    /// <summary>A curve split at every joint between two curves and every corner; a smooth single curve stays whole.</summary>
    static List<Curve> Sides(Curve c)
    {
        var res = new List<Curve>();
        var segs = c.DuplicateSegments();
        var parts = (segs != null && segs.Length > 0) ? segs : new[] { c.DuplicateCurve() };
        foreach (var p in parts) res.AddRange(SplitAtKinks(p));
        return res;
    }

    static List<Curve> SplitAtKinks(Curve c)
    {
        var ts = new List<double>();
        double t1 = c.Domain.Max, cur = c.Domain.Min, t;
        while (c.GetNextDiscontinuity(Continuity.G1_locus_continuous, cur, t1, out t))
        {
            if (t <= cur + 1e-9) break;
            if (t < t1 - 1e-9) ts.Add(t);
            cur = t;
        }
        if (ts.Count > 0) { var parts = c.Split(ts); if (parts != null && parts.Length > 0) return parts.ToList(); }
        return new List<Curve> { c };
    }

    /// <summary>Unit vector square to the flat side at a length along it, turned by sgn.</summary>
    static Vector3d Normal(Curve sf, double s, double sgn)
    {
        double len = sf.GetLength(), t;
        if (s <= 0) t = sf.Domain.Min; else if (s >= len) t = sf.Domain.Max; else if (!sf.LengthParameter(s, out t)) t = sf.Domain.Mid;
        var tg = sf.TangentAt(t); tg.Z = 0; tg.Unitize();
        var n = Vector3d.CrossProduct(tg, Vector3d.ZAxis) * sgn; n.Unitize();
        return n;
    }

    /// <summary>Point at a length along the flat side; beyond its ends it carries on straight.</summary>
    static Point3d AtLength(Curve sf, double s, double sgn, out Vector3d n)
    {
        double len = sf.GetLength();
        n = Normal(sf, s, sgn);
        if (s < 0)   { var tg = sf.TangentAtStart; tg.Z = 0; tg.Unitize(); return sf.PointAtStart + tg * s; }
        if (s > len) { var tg = sf.TangentAtEnd;   tg.Z = 0; tg.Unitize(); return sf.PointAtEnd + tg * (s - len); }
        double t; if (!sf.LengthParameter(s, out t)) t = sf.Domain.Mid;
        return sf.PointAt(t);
    }

    static int NearestSeg(List<Curve> segs, Point3d p)
    {
        int best = -1; double dmin = double.MaxValue;
        for (int i = 0; i < segs.Count; i++) { double tt; segs[i].ClosestPoint(p, out tt); double d = segs[i].PointAt(tt).DistanceTo(p); if (d < dmin) { dmin = d; best = i; } }
        return best;
    }
    #endregion

    #region Rhino document helpers
    /// <summary>The layer at a full path like "Annotation::PieceLeader", made (with its parents) when missing.</summary>
    int LayerPath(string path, System.Drawing.Color col)
    {
        int idx = _doc.Layers.FindByFullPath(path, -1);
        if (idx >= 0) return idx;
        var parts = path.Split(new[] { "::" }, StringSplitOptions.None);
        Guid parent = Guid.Empty; string cur = "";
        for (int i = 0; i < parts.Length; i++)
        {
            cur = i == 0 ? parts[0] : cur + "::" + parts[i];
            int li = _doc.Layers.FindByFullPath(cur, -1);
            if (li < 0)
            {
                var ly = new Layer { Name = parts[i], ParentLayerId = parent };
                if (i == parts.Length - 1) ly.Color = col;
                li = _doc.Layers.Add(ly);
            }
            parent = _doc.Layers[li].Id; idx = li;
        }
        return idx;
    }

    /// <summary>BakeLeaders: one point on Annotation::Mark at every centre mark of this run (and the starts of the lines on
    /// Annotation::Lines). KeepLeaders on: every earlier point stays (only exact doubles are removed); off: earlier points
    /// that are not this run's marks are deleted.</summary>
    void BakeMarks(List<Point3d> marks, bool keep, Stats stats)
    {
        int ly = LayerPath(LyMark, System.Drawing.Color.FromArgb(220, 0, 160));
        var want = new List<Point3d>();
        Action<Point3d> add = p => { if (!want.Any(q => q.DistanceTo(p) < MarkTol)) want.Add(p); };
        foreach (var m in marks) add(m);
        int ll = _doc.Layers.FindByFullPath(LyLines, -1);
        if (ll >= 0)
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[ll]) ?? new RhinoObject[0])
                if (ro.Geometry is Curve) add(((Curve)ro.Geometry).PointAtStart);
        var have = new List<Point3d>();
        foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[ly]) ?? new RhinoObject[0])
        {
            var pt = ro.Geometry as Point; if (pt == null) continue;
            if ((!keep && !want.Any(q => q.DistanceTo(pt.Location) < MarkTol)) || have.Any(q => q.DistanceTo(pt.Location) < MarkTol))
            { if (_doc.Objects.Delete(ro, true)) stats.MarksRemoved++; }
            else have.Add(pt.Location);
        }
        foreach (var p in want)
            if (!have.Any(q => q.DistanceTo(p) < MarkTol) && _doc.Objects.AddPoint(p, new ObjectAttributes { LayerIndex = ly }) != Guid.Empty)
                { have.Add(p); stats.MarksAdded++; }
        stats.MarkPoints = have.Count;
    }

    /// <summary>Deletes every object on one layer (not its sublayers); returns how many went.</summary>
    int ClearLayer(int layerIndex)
    {
        if (_doc == null || layerIndex < 0) return 0;
        var objs = _doc.Objects.FindByLayer(_doc.Layers[layerIndex]);
        if (objs == null) return 0;
        int n = 0;
        foreach (var ro in objs) if (_doc.Objects.Delete(ro, true)) n++;
        return n;
    }

    /// <summary>Deletes the pieces (middle on an edge) and piece leaders (arrow on an edge) of the edges given now;
    /// those of other edges stay. Returns how many went.</summary>
    int RemoveOnEdges(int layerIndex, List<Edge> edges)
    {
        if (_doc == null || layerIndex < 0) return 0;
        var objs = _doc.Objects.FindByLayer(_doc.Layers[layerIndex]);
        if (objs == null) return 0;
        int n = 0;
        foreach (var ro in objs)
        {
            Point3d p = Point3d.Unset;
            var ld = ro.Geometry as Leader;
            if (ld != null && ld.Points3D != null && ld.Points3D.Length > 0) p = ld.Points3D[0];
            else if (ro.Geometry is Curve) p = ((Curve)ro.Geometry).PointAtNormalizedLength(0.5);
            if (!p.IsValid || !OnEdges(edges, p)) continue;
            if (_doc.Objects.Delete(ro, true)) n++;
        }
        return n;
    }

    /// <summary>KeepLeaders: deletes the lines, curves and curve/line leaders already baked that are the same as this run's
    /// (same ends, or leader arrow at the same edge point), so a bake never stacks copies. Returns how many went.</summary>
    int RemoveSame(List<Item> items)
    {
        if (_doc == null || items.Count == 0) return 0;
        int n = 0;
        foreach (var path in new[] { LyLines, LyCurves, LyLineLeader, LyCurveLeader })
        {
            int li = _doc.Layers.FindByFullPath(path, -1);
            if (li < 0) continue;
            foreach (var ro in _doc.Objects.FindByLayer(_doc.Layers[li]) ?? new RhinoObject[0])
            {
                bool same = false;
                var ld = ro.Geometry as Leader;
                if (ld != null)
                {
                    if (ld.Points3D != null && ld.Points3D.Length > 0)
                        same = items.Any(x => Flat(x.Hit).DistanceTo(Flat(ld.Points3D[0])) < Same);
                }
                else if (ro.Geometry is Curve)
                {
                    var c = (Curve)ro.Geometry;
                    same = items.Any(x => SameCurve(x.C, c) || SameCurve(new LineCurve(x.Straight), c));
                }
                if (same && _doc.Objects.Delete(ro, true)) n++;
            }
        }
        return n;
    }

    /// <summary>The Rhino curve with the same ends and length as this one (for a live length field), if any.</summary>
    Guid FindInDoc(Curve c)
    {
        if (_doc == null) return Guid.Empty;
        double tol = _tol * 10, len = c.GetLength();
        int lyPieces = _doc.Layers.FindByFullPath(LyPieces, -1);
        Guid other = Guid.Empty;
        foreach (var r in _doc.Objects.GetObjectList(ObjectType.Curve))
        {
            var k = r.Geometry as Curve;
            if (k == null || Math.Abs(k.GetLength() - len) > tol) continue;
            bool same = k.PointAtStart.DistanceTo(c.PointAtStart) < tol && k.PointAtEnd.DistanceTo(c.PointAtEnd) < tol;
            bool flip = k.PointAtStart.DistanceTo(c.PointAtEnd) < tol && k.PointAtEnd.DistanceTo(c.PointAtStart) < tol;
            if (!same && !flip) continue;
            if (r.Attributes.LayerIndex == lyPieces) return r.Id;     // the baked piece first
            if (other == Guid.Empty) other = r.Id;
        }
        return other;
    }
    #endregion
}

