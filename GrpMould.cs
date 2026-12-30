// Grasshopper Script Instance
// GrpMould - v0.0.1 (2026-12-30) - Rajeev Pulari
// Rhino 8 | Grasshopper C# Script. Branch: Bullbull/Shape
#region Usings
using System;
using System.Collections.Generic;
using System.Linq;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
#endregion

public class Script_Instance : GH_ScriptInstance
{
/*
================================================================================
Visual Meta Data:
- Component Name : GrpMould v0.0.1
- Author         : Rajeev Pulari
- Category       : Intersect
- Subcategory    : Shape
- Description    : GRP (fibreglass) female mould for hand lay-up from a product
                   shape: foam block and plug, split dams, mould pieces with
                   bolted flanges, GRP part and pull directions.
================================================================================
Inputs (sizes in mm whatever the model units are):
    Product            (object, item)       : The product (plug shape) to mould.
    SplitBreps         (List<object>, list) : Optional split surfaces.
    MouldType          (object, item)       : 0 = Auto, 1 to 4 = pieces. Default 0.
    PartThickness      (object, item)       : GRP part laminate. Default 6.
    MouldThickness     (object, item)       : Mould laminate. Default 2 x PartThickness.
    FlangeWidth        (object, item)       : Rim and split flanges. Default 100.
    BoltHoleDiameter        (object, item)       : Bolt hole diameter. Default 11 (M10).
    BoltSpacing        (object, item)       : Bolt pitch along a split. Default 150.
    FoamBaseThickness  (object, item)       : Foam board under the plug. Default 50.
    MinDraftAngle      (object, item)       : Draft needed to release, deg. Default 2.
    Bake               (object, item)       : Connect a Button. REPLACES the last bake.
Outputs:
    FoamBlock          (object)             : Foam stock to machine the plug from.
    FoamPlug           (object)             : The machined foam plug.
    SplitDams          (object)             : Boards to lay the split flanges up on.
    MouldPieces        (object)             : All mould pieces.
    MouldPieceA        (object)             : Mould piece 1.
    MouldPieceB        (object)             : Mould piece 2.
    GrpPart            (object)             : The finished GRP part.
    PieceCount         (object)             : Number of mould pieces.
    PullDirections     (object)             : Demoulding direction of each piece.

CAUTION - Bake DELETES EVERY object on the six GRP Mould sublayers (01 Foam Block to
06 Pull Directions), including anything you drew or moved there yourself, then
adds the new results. One Ctrl+Z in Rhino undoes it. Feed ONE product at a time:
with several, each bake replaces the one before it.
================================================================================
*/

    // Change log, newest first. Raise the version by one for every change (0.0.2, 0.0.3, ...)
    // and add a line here each time.
    //   0.0.1  2026-12-30  Which side of a split a piece lies on is judged from points spread over it (a revolved
    //                      shell has too few vertices: a split could be skipped). A piece that moulds no product face (a corner wedge between two end boards) is not made, nor
    //                      its boards. An open-surface product keeps its opening as the open side: it is never turned
    //                      onto another face; when the opening does not face down, the work is done turned and the
    //                      results are put back where the product is.
    //                      First numbered version. Split breps (any surface, polysurface, brep, mesh, SubD) cut the mould
    //                      on exact half-spaces, so a polysurface split never leaves a piece unsplit; stray copies of
    //                      mould material are dropped; every piece gets its own split dams (named piece / surface);
    //                      a piece that would only cover a flat face lying on a flat split is not made - the board
    //                      across it is the end board; the mould's back, flanges and boards follow the product before
    //                      its recess (Split Recess), with reported fallbacks when an offset fails. Input SplitSurface
    //                      renamed SplitBreps and moved below Product.
    const string Version = "0.0.1";

    // GRP (fibreglass) female mould for hand lay-up, with an automatic number of pieces, plus the foam plug to machine.
    // The Product is the plug shape: its outer faces become the mould face (gelcoat side),
    // its flat base (lowest face) is the open side of the mould and of the GRP part.
    //
    // PRODUCT can be any of: closed polysurface / solid, extrusion, surface, open polysurface (joined and its flat openings
    //   capped), mesh (holes filled; a dense scan mesh is rebuilt as a smooth surface), SubD, block instance, or several
    //   solids (unioned; if they do not touch, the largest is used).
    // ORIENTATION: a flat face at the bottom is the open side - unless it would not release in one piece and another flat
    //   face the whole product sits behind would: then the product is turned onto that face. With no flat face at the bottom
    //   the largest such face is turned down. With no flat face at all (sphere, torus, egg ...) it gets ONE mould in 2 pieces (clamshell)
    //   split across the direction that releases best (world X, Y, Z and its principal axes are tried), bolted through a
    //   flange on the joint, with one foam plug (the product), a parting board, and the GRP part as two half-shells to bond.
    //   The mould is made around the product where it is.
    //
    // INPUTS (sizes in mm whatever the model units are; they are converted)
    //   Product            see above
    //   SplitBreps         optional, a list: planes, surfaces, polysurfaces or breps crossing the mould; it is cut into pieces on all of them at once,
    //                      with a bolted flange along each, parting boards and the pull direction of each piece (MouldType not used)
    //   MouldType          0 = Auto, 1..4 = that many pieces
    //   PartThickness      GRP part laminate, mm (6)
    //   MouldThickness     mould laminate, mm (2 x PartThickness)
    //   FlangeWidth        rim and split flanges, mm (100)
    //   BoltHoleDiameter        split-flange bolt holes, mm (11, for M10)
    //   BoltSpacing        bolt pitch along a split, mm (150)
    //   FoamBaseThickness  foam board under the plug, mm (50)
    //   MinDraftAngle      degrees a mould face needs to release (2)
    //   Bake               true = put the results in Rhino on the GRP Mould sublayers (replaces the last bake there)
    // OUTPUTS, raw material -> finished product (one item per mould; two when the product was split, top first)
    //   FoamBlock  FoamPlug  SplitDams  MouldPieces  MouldPieceA  MouldPieceB  GrpPart  PieceCount  PullDirections
    //   One mould: MouldPieceA / B are its piece 1 / 2.  Split product: MouldPieceA = all top-half pieces, B = all bottom-half pieces.
    //   A stage that fails still leaves the results made before it.
    //
    // Auto: samples the mould faces and measures draft for each way the mould can come off.
    //   1 piece pulls straight up; N pieces are cut by N vertical half-planes through the base centroid, each piece pulls
    //   outward along its bisector, tilted up at its best angle, with the split rotated to its best position.
    //   It takes the fewest pieces whose worst draft is >= MinDraftAngle.
    //
    // Tested on: drafted tray, straight box, dome, cylinder, ball with undercut, thin plate, L-shape, vase with a waist,
    //   block with a through hole, rounded box, sphere, ellipsoid, standing torus, CAD mesh, dense mesh, SubD, extrusion,
    //   open surface, tray on its side, tray upside down, touching and separate solids, open loft with a wavy opening.

    double unit = 1;   // model units per mm
    List<string> offsetNotes = new List<string>();   // offsets that needed a fallback, reported once
    Vector3d openDir = Vector3d.Unset;   // an open-surface product: the outward normal of its capped opening (its open side)
    Brep back = null;   // a recessed product's shape before the recess (Split Recess): the mould's back and flanges follow it

    // the shape to build the mould's back and flanges from: the product before its recess when that is known and in place
    Brep Back(Brep p)
    {
        if (back == null) return p;
        var a = back.GetBoundingBox(true); var b = p.GetBoundingBox(true);
        // in place: the product lies inside it (a recess only takes material away) and differs from it by less than 20 mm
        // (a recess at an edge trims the bounding box a little, so it is never compared exactly)
        var ai = a; ai.Inflate(0.1 * unit);
        bool inside = ai.Contains(b.Min) && ai.Contains(b.Max);
        double dev = Math.Max(a.Min.DistanceTo(b.Min), a.Max.DistanceTo(b.Max));
        return inside && dev < 20 * unit ? back : p;
    }

    class Opt { public int Mode; public double TMm, MtMm, FMm, BoltDMm, BoltSMm, FoamBaseMm, MinDraft, Mm, M2, M3; }
    class Job
    {
        public string Name = "";
        public Brep Block, Plug, Part;
        public List<Brep> MoreParts = new List<Brep>();   // the second GRP half-shell of a 2-piece mould
        public List<Brep> Dams = new List<Brep>(), Pieces = new List<Brep>();
        public List<string> DamNames = new List<string>();   // which piece and split surface each dam is for (when known)
        public List<Line> Pulls = new List<Line>();
        public int N;
        public List<string> Log = new List<string>();
        public void Move(Transform x)
        {
            foreach (var b in new[] { Block, Plug, Part }.Concat(Dams).Concat(Pieces).Concat(MoreParts)) b?.Transform(x);
            for (int i = 0; i < Pulls.Count; i++) { var l = Pulls[i]; l.Transform(x); Pulls[i] = l; }
        }
    }

    private void RunScript(
        object Product,
        List<object> SplitBreps,
        object MouldType,
        object PartThickness,
        object MouldThickness,
        object FlangeWidth,
        object BoltHoleDiameter,
        object BoltSpacing,
        object FoamBaseThickness,
        object MinDraftAngle,
        object Bake,
        ref object FoamBlock,
        ref object FoamPlug,
        ref object SplitDams,
        ref object MouldPieces,
        ref object MouldPieceA,
        ref object MouldPieceB,
        ref object GrpPart,
        ref object PieceCount,
        ref object PullDirections)
    {
        // ---------- visual metadata, tooltips and messages ----------
        SetMetadata();
        Component.NickName = "GrpMould";
        Component.Message = "GrpMould v" + Version;

        var rdoc = RhinoDoc.ActiveDoc;
        double tol = rdoc != null ? rdoc.ModelAbsoluteTolerance : 0.01;
        var us = rdoc != null ? rdoc.ModelUnitSystem : UnitSystem.Millimeters;
        double mm = RhinoMath.UnitScale(UnitSystem.Millimeters, us);   // model units per mm
        double toM = RhinoMath.UnitScale(us, UnitSystem.Meters);       // metres per model unit
        unit = mm;

        // ---------- any geometry -> one closed solid ----------
        var notes = new List<string>();
        openDir = Vector3d.Unset;
        Brep prod = ToSolid(Product, tol, notes);
        foreach (var n in notes) Say(n);
        if (prod == null) { Warn("Product: no closed solid could be made from it - give a closed polysurface, solid, closed mesh or SubD."); return; }
        prod = Clean(prod, tol);
        if (!prod.IsSolid) { Warn("Product is no longer a closed solid after cleaning its faces - check it with ShowEdges."); return; }

        // a thin-walled part given as the product (e.g. a 5 mm GRP part): the mould is made from its outer skin, the part is the GRP part
        Brep givenPart = null;
        double wall = 2 * prod.GetVolume() / prod.GetArea();
        if (wall < 25 * mm && wall < 0.05 * prod.GetBoundingBox(true).Diagonal.Length)
        {
            var fill = ThinFill(prod, tol);
            if (fill != null)
            {
                givenPart = prod;
                prod = Clean(fill, tol);
                Note(string.Format("The product is a thin-walled part ({0:0.0} mm walls): the mould is made on its outer skin, closed flat at the open base, and the part itself is the GRP part.", wall / mm));
            }
        }

        var o = new Opt();
        o.Mode = (int)Math.Round(Num(MouldType, 0));
        o.TMm = Num(PartThickness, 6); o.MtMm = Num(MouldThickness, 2 * o.TMm); o.FMm = Num(FlangeWidth, 100);
        o.BoltDMm = Num(BoltHoleDiameter, 11); o.BoltSMm = Num(BoltSpacing, 150); o.FoamBaseMm = Num(FoamBaseThickness, 50);
        o.MinDraft = Num(MinDraftAngle, 2);
        o.Mm = mm; o.M2 = toM * toM; o.M3 = toM * toM * toM;
        bool bake = false; GH_Convert.ToBoolean(Bake, out bake, GH_Conversion.Both);
        if (o.TMm <= 0 || o.MtMm <= 0) { Warn("PartThickness and MouldThickness must be > 0."); return; }

        // ---------- a product Split Recess baked carries its shape before the recess ----------
        back = null; offsetNotes.Clear();
        var pgoo = Component.Params.Input[0].VolatileData.AllData(true).FirstOrDefault() as Grasshopper.Kernel.Types.IGH_GeometricGoo;
        var pobj = (rdoc != null && pgoo != null && pgoo.IsReferencedGeometry) ? rdoc.Objects.FindId(pgoo.ReferenceID) : null;
        object origObj;
        if (givenPart == null && pobj != null && pobj.Attributes.UserDictionary.TryGetValue("SplitRecessOriginal", out origObj) && origObj is Brep ob && ob.IsSolid)
        {
            back = Clean(ob, tol);
            if (Back(prod) == back) Note("The product has a recess (Split Recess): the mould face follows it, the mould's back and flanges follow the shape before it, so they stay straight.");
            else back = null;
        }

        // ---------- an open-surface product: its opening is the open side, always ----------
        // when it does not face down, the work is done with the product (and the split breps) turned so it does, and every
        // result is put back where the product is
        Transform toDown = Transform.Identity, toBack = Transform.Identity;
        bool keepOpening = openDir.IsValid && givenPart == null;
        if (keepOpening && openDir * -Vector3d.ZAxis < 1 - 1e-6)
        {
            var vmpO = VolumeMassProperties.Compute(prod);
            var cenO = vmpO != null ? vmpO.Centroid : prod.GetBoundingBox(true).Center;
            toDown = Transform.Rotation(openDir, -Vector3d.ZAxis, cenO);
            toDown.TryGetInverse(out toBack);
            prod.Transform(toDown);
            Note("The product is an open surface whose opening does not face down: the mould is worked out with the opening down and put back where the product is.");
        }

        // ---------- a split surface given: the mould is cut on it ----------
        var jobs = new List<Job>();
        var cutters = ToCutters(SplitBreps);
        if (!toDown.IsIdentity) foreach (var cb in cutters) cb.Transform(toDown);
        if (cutters.Count > 0) jobs.Add(SurfaceSplit(prod, cutters, o, tol));
        else
        {
        // ---------- orientation: which flat face is the open side ----------
        var supports = SupportPlanes(prod, tol);
        if (keepOpening)
        {
            // the opening is the open side: never turned onto another face, however badly it drafts as modelled
            double cur = BaseLoop(prod, tol) != null ? OnePieceDraft(prod, tol) : 90;
            if (cur < o.MinDraft) Warn(string.Format("The product is an open surface: its opening stays the open side (a 1-piece mould has {0:0.0} deg draft this way - more pieces or split breps are needed).", cur));
        }
        else if (BaseLoop(prod, tol) != null)
        {
            double cur = OnePieceDraft(prod, tol);
            if (cur < o.MinDraft)
            {
                Brep bestB = null; double bestD = cur;
                foreach (var pl in supports)
                {
                    var r = Turn(prod, pl.Item1);
                    if (BaseLoop(r, tol) == null) continue;
                    double d = OnePieceDraft(r, tol);
                    if (d > bestD + 0.5) { bestD = d; bestB = r; }
                }
                if (bestB != null && bestD >= o.MinDraft)
                {
                    prod = bestB;
                    Note(string.Format("The product was turned onto another flat face: as modelled a 1-piece mould has {0:0.0} deg draft, this way {1:0.0} deg.", cur, bestD));
                }
            }
        }
        else if (supports.Count > 0 && supports[0].Item2 >= 0.02 * prod.GetArea())
        {
            prod = Turn(prod, supports[0].Item1);
            Note("No flat face at the bottom: the product was turned onto its largest flat face, which is now the base (open side).");
        }

        if (BaseLoop(prod, tol) != null) jobs.Add(Build(prod, o, tol, ""));
        else
        {
            // closed all round: ONE mould in 2 pieces (clamshell), joined on a flat bolted flange across the direction that releases best
            string dirName; double score;
            var up = PartingDirection(prod, tol, out dirName, out score);
            var vmp = VolumeMassProperties.Compute(prod);
            var cen = vmp != null ? vmp.Centroid : prod.GetBoundingBox(true).Center;
            var toUp = Transform.Rotation(up, Vector3d.ZAxis, cen);
            bool turned = up * Vector3d.ZAxis < 1 - 1e-9;
            if (turned) prod.Transform(toUp);
            double zs = WidestLevel(prod, tol);
            if (double.IsNaN(zs)) { Warn("The product has no flat face and no joint line could be found for a 2-piece mould."); return; }
            var job = Clamshell(prod, zs, o, tol, dirName);
            Transform back;
            if (turned && toUp.TryGetInverse(out back)) job.Move(back);   // the mould sits around the product where it is
            if (o.Mode >= 1 && o.Mode != 2) Warn("MouldType is not used for a product with no flat face: it always gets one mould in 2 pieces.");
            jobs.Add(job);
        }

        }

        if (!toBack.IsIdentity) foreach (var j in jobs) j.Move(toBack);   // back where the product is

        if (givenPart != null)
            foreach (var j in jobs)
            {
                j.Part = givenPart; j.MoreParts.Clear();
                j.Log.Add(string.Format("GRP part = your part as given: {0:0.0000} m3, about {1:0} kg at 1.5 g/cm3 (any GRP part line above is the {2} mm laminate the mould itself would give)", givenPart.GetVolume() * o.M3, givenPart.GetVolume() * o.M3 * 1500, o.TMm));
            }

        // ---------- outputs, raw material -> finished product ----------
        FoamBlock = jobs.Select(j => j.Block).ToList();
        FoamPlug = jobs.Select(j => j.Plug).ToList();
        SplitDams = jobs.SelectMany(j => j.Dams).ToList();
        MouldPieces = jobs.SelectMany(j => j.Pieces).ToList();
        if (jobs.Count == 1)
        {
            MouldPieceA = jobs[0].Pieces.Count > 0 ? jobs[0].Pieces[0] : null;
            MouldPieceB = jobs[0].Pieces.Count > 1 ? jobs[0].Pieces[1] : null;
        }
        else { MouldPieceA = jobs[0].Pieces; MouldPieceB = jobs[1].Pieces; }
        GrpPart = jobs.SelectMany(j => new[] { j.Part }.Concat(j.MoreParts)).ToList();
        PieceCount = jobs.Select(j => j.N).ToList();
        PullDirections = jobs.SelectMany(j => j.Pulls).ToList();

        foreach (var l in offsetNotes.Distinct()) Say(l);
        foreach (var j in jobs) foreach (var l in j.Log) Say(l);
        if (jobs.Count > 1)
        {
            double pv = jobs.Where(j => j.Part != null).Sum(j => j.Part.GetVolume()) * o.M3;
            Note(string.Format("WHOLE PART: {0:0.0000} m3 of GRP, about {1:0} kg, from 2 half-shells. Bond them at the joint with a 50 mm GRP strap inside, or with a joggled lip.", pv, pv * 1500));
        }

        if (bake) BakeAll(jobs);
    }

    // ---------- input: any geometry -> one closed, outward-facing solid ----------
    Brep ToSolid(object input, double tol, List<string> notes)
    {
        var gb = GH_Convert.ToGeometryBase(input);
        if (gb == null) { notes.Add("Product: no geometry came in" + (input == null ? "." : " (got " + input.GetType().Name + ").")); return null; }
        var parts = new List<Brep>();
        Collect(gb, Transform.Identity, parts, notes, tol, 0);
        if (parts.Count == 0) return null;

        var solids = parts.Where(p => p.IsSolid).ToList();
        var open = parts.Where(p => !p.IsSolid).ToList();
        if (open.Count > 0)
        {
            var joined = open.Count > 1 ? Brep.JoinBreps(open, tol * 10) : open.ToArray();
            foreach (var j in joined ?? new Brep[0])
            {
                var loops = j.IsSolid ? new Curve[0] : Curve.JoinCurves(j.DuplicateNakedEdgeCurves(true, false), tol * 10);
                var s = j.IsSolid ? j : CloseUp(j, tol, notes);
                if (s != null && s.IsSolid)
                {
                    solids.Add(s); notes.Add("Product: an open surface was " + (open.Count > 1 ? "joined and " : "") + "closed to make it a solid.");
                    // its largest flat opening is the open side of the part: remember which way it faces (outward of the solid)
                    var lp = loops.Where(c => c.IsClosed && c.IsPlanar(tol * 10)).OrderByDescending(c => { var a = AreaMassProperties.Compute(c); return a == null ? 0 : a.Area; }).FirstOrDefault();
                    Plane lpl;
                    if (lp != null && lp.TryGetPlane(out lpl, tol * 10))
                    {
                        if (s.SolidOrientation == BrepSolidOrientation.Inward) s.Flip();
                        var cen = AreaMassProperties.Compute(lp).Centroid;
                        var n = lpl.ZAxis; n.Unitize();
                        // outward: a point just off the opening on the outside is not inside the solid
                        if (s.IsPointInside(cen + n * 1.0 * unit, tol, false)) n = -n;
                        openDir = n;
                    }
                }
                else notes.Add("Product: an open piece with " + j.Edges.Count(e => e.Valence == EdgeAdjacency.Naked) + " naked edges could not be closed (its openings are not flat) - left out.");
            }
        }
        if (solids.Count == 0) return null;
        foreach (var s in solids) if (s.SolidOrientation == BrepSolidOrientation.Inward) s.Flip();
        if (solids.Count == 1) return solids[0];
        var u = Brep.CreateBooleanUnion(solids, tol);
        var list = (u != null && u.Length > 0) ? u.ToList() : solids;
        if (list.Count > 1) notes.Add("Product: " + list.Count + " separate solids that do not touch - moulding the largest; give the others one at a time.");
        else notes.Add("Product: " + solids.Count + " solids were joined into one (Boolean union).");
        return list.OrderByDescending(x => Math.Abs(x.GetVolume())).First();
    }

    void Collect(GeometryBase g, Transform xf, List<Brep> outp, List<string> notes, double tol, int depth)
    {
        Brep b = null;
        switch (g)
        {
            case Brep br: b = br.DuplicateBrep(); break;
            case Extrusion ex: b = ex.ToBrep(true); break;
            case Surface s: b = Brep.CreateFromSurface(s); break;
            case SubD sd: b = sd.ToBrep(SubDToBrepOptions.Default); if (b != null) notes.Add("Product: SubD converted to NURBS."); break;
            case Mesh m: b = MeshToBrep(m, tol, notes); break;
            case InstanceReferenceGeometry ir:
                var def = RhinoDoc.ActiveDoc?.InstanceDefinitions.FindId(ir.ParentIdefId);
                if (def == null || depth > 8) { notes.Add("Product: a block whose definition was not found - left out."); return; }
                foreach (var ob in def.GetObjects()) Collect(ob.Geometry, xf * ir.Xform, outp, notes, tol, depth + 1);
                return;
            default:
                notes.Add("Product: a " + g.GetType().Name + " is not a solid shape - left out.");
                return;
        }
        if (b == null) { notes.Add("Product: could not convert a " + g.GetType().Name + "."); return; }
        if (!xf.IsIdentity) b.Transform(xf);
        var pieces = b.GetConnectedComponents();   // one Brep may hold several separate pieces
        if (pieces != null && pieces.Length > 1) outp.AddRange(pieces); else outp.Add(b);
    }

    // closes an open brep: flat openings capped, the others filled by a surface lofted to their centre
    Brep CloseUp(Brep j, double tol, List<string> notes)
    {
        var c = j.CapPlanarHoles(tol * 10);
        if (c != null && c.IsSolid) return c;
        var b = c ?? j;
        var loops = Curve.JoinCurves(b.DuplicateNakedEdgeCurves(true, false), tol * 10).Where(x => x.IsClosed).ToList();
        if (loops.Count == 0) return null;
        var pieces = new List<Brep> { b };
        foreach (var lp in loops)
        {
            // a band lofted from the opening (so it joins exactly) to a flat copy of it shrunk to 80 %, plus a flat cap;
            // a loft to the centre point when that fails (its tip can stop the offsets)
            var pts = lp.DivideByCount(64, true).Select(t => lp.PointAt(t)).ToList();
            var cen = new Point3d(pts.Average(p => p.X), pts.Average(p => p.Y), pts.Average(p => p.Z));
            Plane fit;
            Brep[] band = null, cap = null;
            if (Plane.FitPlaneToPoints(pts, out fit) == PlaneFitResult.Success)
            {
                fit.Origin = cen;
                var flat = lp.DuplicateCurve();
                flat.Transform(Transform.PlanarProjection(fit));
                flat.Transform(Transform.Scale(cen, 0.8));
                band = Brep.CreateFromLoft(new[] { lp, flat }, Point3d.Unset, Point3d.Unset, LoftType.Normal, false);
                cap = Brep.CreatePlanarBreps(flat, tol);
            }
            if (band != null && band.Length > 0 && cap != null && cap.Length > 0) { pieces.AddRange(band); pieces.AddRange(cap); }
            else
            {
                var f = Brep.CreateFromLoft(new[] { lp }, Point3d.Unset, cen, LoftType.Normal, false);
                if (f != null) pieces.AddRange(f);
            }
        }
        var joined = Brep.JoinBreps(pieces, tol * 10);
        var s = joined == null ? null : joined.FirstOrDefault(x => x.IsSolid);
        if (s != null) notes.Add("Product: " + loops.Count + " opening(s) that are not flat were closed with a band and a flat cap.");
        return s;
    }

    // a CAD mesh is converted face by face (flat faces merged); a curved or dense mesh is quad-remeshed and rebuilt as a smooth surface
    Brep MeshToBrep(Mesh m0, double tol, List<string> notes)
    {
        var m = m0.DuplicateMesh();
        m.Vertices.CombineIdentical(true, true);
        m.Faces.CullDegenerateFaces();
        m.Compact();
        if (!m.IsClosed) { m.FillHoles(); if (m.IsClosed) notes.Add("Product: the holes in the mesh were filled."); }
        if (!m.IsClosed) notes.Add("Product: the mesh still has holes that could not be filled.");
        m.UnifyNormals();
        if (m.Faces.Count <= 2000)
        {
            var b = Brep.CreateFromMesh(m, true);
            if (b != null) { b.MergeCoplanarFaces(tol); b.Compact(); }
            if (b != null && b.Faces.Count <= 150)   // a CAD mesh: its flat faces merge into a few
            {
                notes.Add("Product: mesh of " + m.Faces.Count + " faces converted to a polysurface of " + b.Faces.Count + " faces.");
                return b;
            }
        }
        var qp = new QuadRemeshParameters { TargetQuadCount = 300, AdaptiveSize = 50, DetectHardEdges = true };
        var q = m.QuadRemesh(qp);
        var sd = q == null ? null : SubD.CreateFromMesh(q);
        var r = sd?.ToBrep(SubDToBrepOptions.Default);
        notes.Add(r != null
            ? "Product: dense mesh (" + m.Faces.Count + " faces) rebuilt as a smooth surface through about 300 quads - check it follows the mesh closely enough."
            : "Product: the dense mesh (" + m.Faces.Count + " faces) could not be rebuilt as a surface.");
        return r;
    }

    // flat faces the whole product sits behind (planes facing out of the product), largest first, with their areas
    List<Tuple<Plane, double>> SupportPlanes(Brep b, double tol)
    {
        var res = new List<Tuple<Plane, double>>();
        foreach (var fc in b.Faces)
        {
            Plane pl;
            if (!fc.TryGetPlane(out pl, tol)) continue;
            var amp = AreaMassProperties.Compute(fc.DuplicateFace(false));
            if (amp == null) continue;
            var p = pl.ClosestPoint(amp.Centroid);
            var lp = new Plane(p, pl.ZAxis);
            var lb = b.GetBoundingBox(Transform.PlaneToPlane(lp, Plane.WorldXY));
            if (lb.Max.Z <= tol * 10) { }                                   // the product lies behind the face: its normal points out
            else if (lb.Min.Z >= -tol * 10) lp = new Plane(p, -pl.ZAxis);   // the product lies in front of it: flip
            else continue;                                                   // product on both sides: not a base
            res.Add(Tuple.Create(lp, amp.Area));
        }
        return res.OrderByDescending(x => x.Item2).ToList();
    }

    // a copy of b turned so the plane faces straight down
    Brep Turn(Brep b, Plane outward)
    {
        var r = b.DuplicateBrep();
        r.Transform(Transform.Rotation(outward.ZAxis, -Vector3d.ZAxis, outward.Origin));
        return r;
    }

    // worst draft of a 1-piece mould pulled straight up
    double OnePieceDraft(Brep b, double tol)
    {
        var s = Sample(b, b.GetBoundingBox(true).Min.Z, tol);
        return s.Count == 0 ? 90 : s.Min(x => Draft(x.Item2, Vector3d.ZAxis));
    }

    // the direction to cut a closed product across: world Z, Y, X and the principal axes are tried; for each the cut is at
    // the widest level and each half pulls away from the joint; the one with the best worst draft wins (Z keeps ties)
    Vector3d PartingDirection(Brep b, double tol, out string label, out double bestScore)
    {
        var vmp = VolumeMassProperties.Compute(b);
        var c = vmp != null ? vmp.Centroid : b.GetBoundingBox(true).Center;
        var cands = new List<Tuple<Vector3d, string>>
        {
            Tuple.Create(Vector3d.ZAxis, "world Z (as modelled)"),
            Tuple.Create(Vector3d.YAxis, "world Y"),
            Tuple.Create(Vector3d.XAxis, "world X"),
        };
        double m1, m2, m3; Vector3d a1, a2, a3;
        if (vmp != null && vmp.CentroidCoordinatesPrincipalMoments(out m1, out a1, out m2, out a2, out m3, out a3))
            foreach (var a in new[] { a1, a2, a3 })
            {
                var d = a; if (!d.Unitize()) continue;
                if (cands.All(k => Math.Abs(k.Item1 * d) < 0.99)) cands.Add(Tuple.Create(d, "principal axis (" + d.X.ToString("0.00") + ", " + d.Y.ToString("0.00") + ", " + d.Z.ToString("0.00") + ")"));
            }
        Vector3d best = Vector3d.ZAxis; label = cands[0].Item2; bestScore = double.NegativeInfinity;
        foreach (var cd in cands)
        {
            var r = b.DuplicateBrep();
            if (cd.Item1 * Vector3d.ZAxis < 1 - 1e-9) r.Transform(Transform.Rotation(cd.Item1, Vector3d.ZAxis, c));
            double zs = WidestLevel(r, tol);
            if (double.IsNaN(zs)) continue;
            var smp = Sample(r, r.GetBoundingBox(true).Min.Z - 1e6, tol);
            if (smp.Count == 0) continue;
            double score = smp.Min(s => s.Item1.Z >= zs ? Draft(s.Item2, Vector3d.ZAxis) : Draft(s.Item2, -Vector3d.ZAxis));
            if (score > bestScore + 0.5) { bestScore = score; best = cd.Item1; label = cd.Item2; }
        }
        if (double.IsNegativeInfinity(bestScore)) bestScore = 0;
        return best;
    }

    // ---------- one mould: draft check, GRP part, foam plug, mould pieces, dams, pull directions ----------
    Job Build(Brep prod, Opt o, double tol, string name)
    {
        var job = new Job { Name = name };
        double mm = o.Mm, m2 = o.M2, m3 = o.M3, minDraft = o.MinDraft;
        double t = o.TMm * mm, mt = o.MtMm * mm, f = o.FMm * mm, boltD = o.BoltDMm * mm, boltS = o.BoltSMm * mm, foamBase = o.FoamBaseMm * mm;
        double foamMargin = 25 * mm, stockAllow = 10 * mm, damT = 20 * mm, pullLen = 300 * mm;

        var bb = prod.GetBoundingBox(true);
        double z0 = bb.Min.Z;
        double big = bb.Diagonal.Length * 2;
        var baseLoop = BaseLoop(prod, tol);
        var amp = baseLoop == null ? null : AreaMassProperties.Compute(baseLoop);
        if (amp == null) { job.Log.Add(name + "The product needs a flat base (its lowest face)."); return job; }
        var c = new Point3d(amp.Centroid.X, amp.Centroid.Y, z0);

        // ---------- draft analysis ----------
        var samples = Sample(prod, z0, tol);
        var opts = new List<Split>();
        opts.Add(new Split { N = 1, Rot = 0, Dirs = new[] { Vector3d.ZAxis }, Min = samples.Count == 0 ? 90 : samples.Min(s => Draft(s.Item2, Vector3d.ZAxis)) });
        for (int n = 2; n <= 4; n++) opts.Add(BestSplit(n, samples, c));
        var lines = new List<string>();
        lines.Add("Draft check (worst point, needs >= " + minDraft.ToString("0.#") + " deg): " + string.Join(" | ", opts.Select(x => x.N + (x.N == 1 ? " piece " : " pieces ") + x.Min.ToString("0.0") + " deg" + (x.Min >= minDraft ? " OK" : " no"))));

        Split pick;
        if (o.Mode >= 1 && o.Mode <= 4) { pick = opts[o.Mode - 1]; lines.Add("Mould type: " + o.Mode + " piece(s), chosen by you" + (pick.Min < minDraft ? " - WARNING: worst draft " + pick.Min.ToString("0.0") + " deg is below " + minDraft + ", it may lock" : "")); }
        else
        {
            pick = opts.FirstOrDefault(x => x.Min >= minDraft);
            if (pick != null) lines.Add("AUTO: " + pick.N + " piece(s) - the fewest that release (worst draft " + pick.Min.ToString("0.0") + " deg)");
            else
            {
                pick = opts.OrderByDescending(x => x.Min).First();
                lines.Add("AUTO: no rigid mould of 1-4 pieces reaches " + minDraft + " deg. Best is " + pick.N + " pieces at " + pick.Min.ToString("0.0") + " deg - the part has undercuts: add draft to the product, use more pieces or loose inserts, or a flexible (silicone) mould.");
            }
        }
        int N = pick.N;
        job.N = N;

        // ---------- GRP part: product minus its inward offset; Rhino's Shell (base face removed) when that fails ----------
        var prodCut = ExtendDown(prod, z0 - mm, tol);
        var inner = Offset(prod, -t, tol);
        var innerCut = inner == null ? null : ExtendDown(inner, z0 - mm, tol);
        Brep part = innerCut == null ? null : Diff(prod, innerCut, tol);
        if (part == null) part = Shell(prod, t, tol);
        job.Part = part;
        double area = 0;
        foreach (var fc in prod.Faces) { var fb = fc.GetBoundingBox(true); if (fb.Max.Z - z0 > tol) area += AreaMassProperties.Compute(fc.DuplicateFace(false)).Area; }
        string partLine = part != null
            ? string.Format("GRP part {0} mm: area {1:0.00} m2, {2:0.0000} m3, about {3:0} kg at 1.5 g/cm3", o.TMm, area * m2, part.GetVolume() * m3, part.GetVolume() * m3 * 1500)
            : (inner == null ? "GRP part failed: the inward " + o.TMm + " mm offset failed - the product is thinner than 2 x PartThickness somewhere, or has a detail smaller than that." : "GRP part failed (boolean).");
        Job Fail(string msg) { job.Log.Add(name + msg); job.Log.Add(partLine); job.Log.AddRange(lines); return job; }
        if (prodCut == null) return Fail("Could not extend the product below its base.");

        // ---------- foam plug + block ----------
        if (foamBase > 0)
        {
            var boardLoop = OffsetOut(baseLoop, mt + Math.Max(f, 0) + foamMargin, tol);
            var bl = boardLoop?.DuplicateCurve(); bl?.Translate(0, 0, -foamBase);
            var board = bl == null ? null : Prism(bl, new Vector3d(0, 0, foamBase), tol);
            if (board != null)
            {
                job.Plug = Union(board, prodCut, tol);
                var pb = job.Plug.GetBoundingBox(true);
                var sb = new BoundingBox(pb.Min.X - stockAllow, pb.Min.Y - stockAllow, pb.Min.Z, pb.Max.X + stockAllow, pb.Max.Y + stockAllow, pb.Max.Z + stockAllow);
                job.Block = new Box(sb).ToBrep();
                double sv = sb.Diagonal.X * sb.Diagonal.Y * sb.Diagonal.Z;
                lines.Add(string.Format("Foam plug {0:0.0000} m3 on a {1} mm board | foam block {2:0} x {3:0} x {4:0} mm = {5:0.000} m3", job.Plug.GetVolume() * m3, o.FoamBaseMm, sb.Diagonal.X / mm, sb.Diagonal.Y / mm, sb.Diagonal.Z / mm, sv * m3));
            }
            else lines.Add("Foam plug failed.");
        }

        // ---------- mould shell + rim flange ----------
        var outer = Offset(Back(prod), mt, tol);
        if (outer == null) return Fail("Outward offset failed (" + o.MtMm + " mm). Try a slightly different MouldThickness, or rebuild sharp, tangent or very small faces on the product.");
        var below = new Box(new BoundingBox(bb.Min.X - big, bb.Min.Y - big, z0 - big, bb.Max.X + big, bb.Max.Y + big, z0)).ToBrep();
        var mould = Diff(Diff(outer, below, tol), prodCut, tol);
        if (mould == null) return Fail("Mould shell boolean failed.");
        if (f > 0)
        {
            var off = OffsetOut(baseLoop, mt + f, tol);
            var plate = off == null ? null : Prism(off, new Vector3d(0, 0, mt), tol);
            var ring = plate == null ? null : Diff(plate, prodCut, tol);
            if (ring != null) mould = Union(mould, ring, tol); else lines.Add("Rim flange failed.");
        }

        var pieces = job.Pieces;
        var pulls = job.Pulls;
        var dams = job.Dams;
        if (N == 1)
        {
            pieces.Add(mould);
            var mb = mould.GetBoundingBox(true);
            pulls.Add(new Line(new Point3d(c.X, c.Y, mb.Max.Z), Vector3d.ZAxis, pullLen));
        }
        else
        {
            double sec = 2 * Math.PI / N;
            var flangeOuter = Around(prod, mt + f, tol, "split flange");
            var boltPath = Around(prod, mt + f / 2, tol, "bolt line");
            var damOuter = Around(prod, mt + f + foamMargin, tol, "split dam");
            Vector3d U(int j) { double a = pick.Rot + j * sec; return new Vector3d(Math.Cos(a), Math.Sin(a), 0); }
            Vector3d Nn(int j) { double a = pick.Rot + j * sec; return new Vector3d(-Math.Sin(a), Math.Cos(a), 0); }
            Brep Slab(int j, double n0, double n1) => new Box(new Plane(c, U(j), Nn(j)), new Interval(0, big), new Interval(n0, n1), new Interval(0, big)).ToBrep();

            // bolt holes per split line
            var holes = new List<Brep>[N];
            for (int j = 0; j < N; j++)
            {
                holes[j] = new List<Brep>();
                if (boltPath == null || boltD <= 0 || boltS <= 0) continue;
                Curve[] secs; Point3d[] pts;
                Rhino.Geometry.Intersect.Intersection.BrepPlane(boltPath, new Plane(c, U(j), Vector3d.ZAxis), tol, out secs, out pts);
                foreach (var s in Curve.JoinCurves(secs ?? new Curve[0], tol))
                {
                    var ps = s.DivideEquidistant(boltS);
                    if (ps == null) continue;
                    foreach (var hp in ps)
                    {
                        if ((hp - c) * U(j) < f || hp.Z < z0 + mt + boltD) continue; // on this ray, clear of the rim flange
                        var circ = new Circle(new Plane(hp - Nn(j) * (mt + mm), Nn(j)), boltD / 2);
                        holes[j].Add(new Cylinder(circ, 2 * mt + 2 * mm).ToBrep(true, true));
                    }
                }
            }

            for (int i = 0; i < N; i++)
            {
                // sector prism between split line i and i+1
                var poly = new Polyline { c };
                int steps = Math.Max(2, (int)Math.Ceiling(sec / (Math.PI / 6)));
                for (int k = 0; k <= steps; k++) { double a = pick.Rot + i * sec + sec * k / steps; poly.Add(c + big * new Vector3d(Math.Cos(a), Math.Sin(a), 0)); }
                poly.Add(c);
                var pc = poly.ToPolylineCurve(); pc.Translate(0, 0, -big);
                var prism = Prism(pc, new Vector3d(0, 0, 3 * big), tol);
                var pieceArr = prism == null ? null : Brep.CreateBooleanIntersection(mould, prism, tol);
                if (pieceArr == null || pieceArr.Length == 0) { lines.Add("Piece " + (i + 1) + " failed."); continue; }
                Brep piece = pieceArr.OrderByDescending(x => x.IsSolid ? x.GetVolume() : 0).First();

                // split flanges on its two split lines: line i (piece on +n side), line i+1 (piece on -n side)
                int j2 = (i + 1) % N;
                foreach (var sl in new[] { Slab(i, 0, mt), Slab(j2, -mt, 0) })
                {
                    if (flangeOuter == null || f <= 0) break;
                    var fl = Brep.CreateBooleanIntersection(flangeOuter, sl, tol);
                    var flc = (fl != null && fl.Length > 0) ? Diff(fl.OrderByDescending(x => x.GetVolume()).First(), prodCut, tol) : null;
                    if (flc != null) piece = Union(piece, flc, tol); else lines.Add("Split flange on piece " + (i + 1) + " failed.");
                }
                foreach (var h in holes[i].Concat(holes[j2])) { var d = Diff(piece, h, tol); if (d != null) piece = d; }
                pieces.Add(piece);

                double mid = pick.Rot + (i + 0.5) * sec;
                var r = new Vector3d(Math.Cos(mid), Math.Sin(mid), 0);
                var start = c + r * (bb.Diagonal.Length * 0.35) + Vector3d.ZAxis * ((bb.Max.Z - z0) * 0.5);
                pulls.Add(new Line(start, pick.Dirs[i], pullLen));
            }

            // foam dams: EVERY piece gets its own, on the far side of both its split lines (piece i lies on the +n side of line i
            // and the -n side of line i+1) - so each piece can be laid up by its own team on its own boards
            if (damOuter != null)
                for (int i = 0; i < N; i++)
                {
                    int j2 = (i + 1) % N;
                    foreach (var side in new[] { Tuple.Create(i, Slab(i, -damT, 0)), Tuple.Create(j2, Slab(j2, 0, damT)) })
                    {
                        var di = Brep.CreateBooleanIntersection(damOuter, side.Item2, tol);
                        var dam = (di != null && di.Length > 0) ? Diff(di.OrderByDescending(x => x.GetVolume()).First(), prodCut, tol) : null;
                        if (dam == null) { lines.Add("Split dam for piece " + (i + 1) + " on split line " + (side.Item1 + 1) + " failed."); continue; }
                        dams.Add(dam);
                        job.DamNames.Add("split dam - piece " + (i + 1) + ", split line " + (side.Item1 + 1));
                    }
                }
            lines.Add(string.Format("{0} split lines through ({1:0.#}, {2:0.#}), first at {3:0.#} deg | {4} bolt holes D{5} at {6} mm | {7} foam dams 20 mm, every piece has its own 2",
                N, c.X, c.Y, RhinoMath.ToDegrees(pick.Rot), holes.Sum(h => h.Count), o.BoltDMm, o.BoltSMm, dams.Count));
            lines.Add("Lay-up: every piece has its own 2 dams (SplitDams), so separate teams can each take a piece. Two pieces that share a split line use the same place on the plug: on ONE plug lay them up one after the other (remove the first piece's dams, wax its flange, then fix the next piece's); with a plug each, teams can work at the same time. Drill bolt holes through both flanges together.");
            for (int i = 0; i < N; i++)
            {
                var dir = pick.Dirs[i];
                lines.Add(string.Format("  piece {0}: {1:0.0000} m3, pulls off {2:0} deg up from horizontal, worst draft {3:0.0} deg", i + 1, i < pieces.Count ? pieces[i].GetVolume() * m3 : 0, RhinoMath.ToDegrees(Math.Asin(dir.Z)), pick.SectorMin[i]));
            }
        }

        job.Log.Add(string.Format("{0}{1} PIECE GRP MOULD | laminate {2} mm | flange {3} mm | mould total {4:0.0000} m3", name, N, o.MtMm, o.FMm, pieces.Sum(p => p.GetVolume()) * m3));
        job.Log.Add(partLine);
        job.Log.AddRange(lines);
        return job;
    }

    // ---------- a product closed all round: ONE mould in 2 pieces split on the plane z = zs, bolted through the flanges on the joint ----------
    // Each half is moulded like an open product (its joint face as the base), then the bottom half's mould is put back under the
    // top one, so their rim flanges meet back to back on the joint; the bolt holes go through both flanges together.
    Job Clamshell(Brep prod, double zs, Opt o, double tol, string dirName)
    {
        var job = new Job { N = 2 };
        double mm = o.Mm, m3 = o.M3;
        double mt = o.MtMm * mm, f = o.FMm * mm, boltD = o.BoltDMm * mm, boltS = o.BoltSMm * mm;
        double foamMargin = 25 * mm, stockAllow = 10 * mm, damT = 20 * mm;
        var bb = prod.GetBoundingBox(true);
        double big = bb.Diagonal.Length * 2;
        BoundingBox Zone(double z0, double z1) => new BoundingBox(bb.Min.X - big, bb.Min.Y - big, z0, bb.Max.X + big, bb.Max.Y + big, z1);

        var top = Half(prod, Zone(zs, bb.Max.Z + big), tol);
        var bot = Half(prod, Zone(bb.Min.Z - big, zs), tol);
        var joint = top == null ? null : BaseLoop(top, tol);
        if (top == null || bot == null || joint == null) { job.Log.Add("Cutting the product in two on the joint line failed."); return job; }

        // the bottom half turned joint-face-down, moulded, and turned back into place under the top half
        var flip = Transform.Rotation(Math.PI, Vector3d.XAxis, new Point3d(bb.Center.X, bb.Center.Y, zs));
        bot.Transform(flip);
        var one = new Opt { Mode = 1, TMm = o.TMm, MtMm = o.MtMm, FMm = o.FMm, BoltDMm = o.BoltDMm, BoltSMm = o.BoltSMm, FoamBaseMm = 0, MinDraft = o.MinDraft, Mm = o.Mm, M2 = o.M2, M3 = o.M3 };
        var jt = Build(top, one, tol, "TOP PIECE: ");
        var jb = Build(bot, one, tol, "BOTTOM PIECE: ");
        jb.Move(flip);

        job.Part = jt.Part;
        if (jb.Part != null) job.MoreParts.Add(jb.Part);
        job.Pulls.AddRange(jt.Pulls); job.Pulls.AddRange(jb.Pulls);

        // foam: the plug is the product itself (machine it in two halves split on the joint line), from one block
        job.Plug = prod.DuplicateBrep();
        var sb = bb; sb.Inflate(stockAllow);
        job.Block = new Box(sb).ToBrep();

        // bolt holes through both joint flanges, evenly round the middle of the flange, about BoltSpacing apart
        var holes = new List<Brep>();
        var path = f > 0 ? OffsetOut(joint, mt + f / 2, tol) : null;
        if (path != null && boltD > 0 && boltS > 0)
        {
            int n = Math.Max(4, (int)Math.Round(path.GetLength() / boltS));
            foreach (var tt in path.DivideByCount(n, true) ?? new double[0])
            {
                var hp = path.PointAt(tt);
                holes.Add(new Cylinder(new Circle(new Plane(new Point3d(hp.X, hp.Y, zs - mt - mm), Vector3d.ZAxis), boltD / 2), 2 * mt + 2 * mm).ToBrep(true, true));
            }
        }
        var extra = new List<string>();
        foreach (var pair in new[] { Tuple.Create(jt, "top"), Tuple.Create(jb, "bottom") })
        {
            if (pair.Item1.Pieces.Count == 0) { extra.Add("The " + pair.Item2 + " piece failed."); continue; }
            var piece = pair.Item1.Pieces[0];
            if (holes.Count > 0)
            {
                var r = Brep.CreateBooleanDifference(new[] { piece }, holes, tol);
                if (r != null && r.Length > 0) piece = r.OrderByDescending(x => Math.Abs(x.GetVolume())).First();
                else extra.Add("Bolt holes could not be cut in the " + pair.Item2 + " piece - drill them on assembly.");
            }
            job.Pieces.Add(piece);
        }

        // parting board round the plug, just under the joint: the top piece and its flange are laid up on it first
        var boardLoop = OffsetOut(joint, mt + f + foamMargin, tol);
        if (boardLoop != null)
        {
            var bl = boardLoop.DuplicateCurve(); bl.Translate(0, 0, -damT);
            var board = Prism(bl, new Vector3d(0, 0, damT), tol);
            foreach (var d in board == null ? new List<Brep>() : DiffAll(board, prod, tol)) job.Dams.Add(d);
        }

        double pv = new[] { job.Part }.Concat(job.MoreParts).Where(x => x != null).Sum(x => x.GetVolume()) * m3;
        job.Log.Add(string.Format("ONE GRP MOULD IN 2 PIECES (clamshell) split across {0} | laminate {1} mm | joint flanges {2} mm with {3} bolt holes D{4} at about {5} mm through both | mould total {6:0.0000} m3",
            dirName, o.MtMm, o.FMm, holes.Count, o.BoltDMm, o.BoltSMm, job.Pieces.Sum(p => p.GetVolume()) * m3));
        job.Log.Add(string.Format("GRP part {0} mm: 2 half-shells, {1:0.0000} m3, about {2:0} kg at 1.5 g/cm3 - bond them at the joint with a 50 mm GRP strap inside", o.TMm, pv, pv * 1500));
        job.Log.Add(string.Format("Foam plug {0:0.0000} m3 (the product; machine it in two halves split on the joint line) | foam block {1:0} x {2:0} x {3:0} mm = {4:0.000} m3 | parting board {5} mm",
            prod.GetVolume() * m3, sb.Diagonal.X / mm, sb.Diagonal.Y / mm, sb.Diagonal.Z / mm, sb.Volume * m3, damT / mm));
        foreach (var l in jt.Log.Concat(jb.Log))
            if (!l.StartsWith("Mould type:") && !l.StartsWith("Foam plug") && !l.Contains(" PIECE GRP MOULD")) job.Log.Add(l);
        job.Log.AddRange(extra);
        for (int i = 0; i < job.Pieces.Count; i++) job.Log.Add(string.Format("  {0} piece: {1:0.0000} m3, pulls straight off the joint", i == 0 ? "top" : "bottom", job.Pieces[i].GetVolume() * m3));
        job.Log.Add("Lay-up order: fix the parting board (SplitDams) round the plug on the joint line and wax it; lay up the top piece and its flange on it; turn the plug over, remove the board, wax the top flange and lay up the bottom piece against it. Drill the bolt holes through both flanges together. Then lay up one GRP half-shell in each piece and bond them.");
        return job;
    }

    List<Brep> DiffAll(Brep a, Brep b, double tol)
    {
        var r = Brep.CreateBooleanDifference(a, b, tol);
        return r == null ? new List<Brep>() : r.Where(x => x.IsSolid).ToList();
    }

    // a product that is already a thin-walled part, open underneath (e.g. a 5 mm GRP part): its solid plug is the outer skin
    // (the faces pointing away from the hollow) closed flat at the base; null when it is not such a part
    Brep ThinFill(Brep b, double tol)
    {
        var bb = b.GetBoundingBox(true);
        double z0 = bb.Min.Z;
        var c = bb.Center;
        if (b.IsPointInside(c, tol, false)) return null;
        double step = Math.Max(unit, tol * 100);
        var outer = new List<Brep>();
        foreach (var f in b.Faces)
        {
            var fb = f.GetBoundingBox(true);
            if (f.IsPlanar(tol) && Math.Abs(fb.Max.Z - z0) < tol && Math.Abs(fb.Min.Z - z0) < tol) continue;   // the open base edge
            var amp = AreaMassProperties.Compute(f.DuplicateFace(false));
            if (amp == null) continue;
            double u, v;
            f.ClosestPoint(amp.Centroid, out u, out v);
            var p = f.PointAt(u, v);
            var n = f.NormalAt(u, v); n.Unitize();
            if (b.IsPointInside(p + n * step, tol, false)) n.Reverse();   // outward from the material
            if ((c - p) * n <= 0) outer.Add(f.DuplicateFace(false));       // facing away from the hollow: the outer skin
        }
        var j = Brep.JoinBreps(outer, tol * 10);
        if (j == null || j.Length == 0) return null;
        var cap = j.OrderByDescending(x => x.GetArea()).First().CapPlanarHoles(tol * 10);
        if (cap == null || !cap.IsSolid) return null;
        if (cap.SolidOrientation == BrepSolidOrientation.Inward) cap.Flip();
        return cap.GetVolume() > 3 * b.GetVolume() ? cap : null;
    }

    // ---------- SplitBreps given: the mould is cut into pieces by those surfaces, with a bolted flange along each ----------
    List<Brep> ToCutters(IEnumerable<object> inputs)
    {
        var res = new List<Brep>();
        if (inputs == null) return res;
        foreach (var input in inputs)
        {
            var g = GH_Convert.ToGeometryBase(input);
            Brep b = null;
            if (g is Brep gb) b = gb.DuplicateBrep();
            else if (g is Surface s) b = Brep.CreateFromSurface(s);
            else if (g is Extrusion e) b = e.ToBrep();
            else if (g is SubD sd) b = sd.ToBrep(SubDToBrepOptions.Default);
            else if (g is Mesh m) b = Brep.CreateFromMesh(m, true);
            if (b == null || !b.IsValid) { if (g != null) Warn("A split item could not be used (" + g.GetType().Name + ") - left out."); continue; }
            // a brep of separate pieces: each piece is its own split surface
            var cc = b.GetConnectedComponents();
            if (cc != null && cc.Length > 1) res.AddRange(cc); else res.Add(b);
        }
        return res;
    }

    // Plus / Minus: the two halves of a box round the mould, split by a curved or polysurface split surface (Plus on its
    // normal side) - exact half-spaces, used to cut and to tell the sides apart
    class Cutter { public Brep B, Plus, Minus; public bool Planar; public Plane P; }

    // points spread over a brep, to tell which side of a split it lies on: its vertices and its render-mesh vertices (a curved
    // or revolved shell has only a few vertices, all near its seam, which can all lie on one side of a split it crosses)
    List<Point3d> Probe(Brep b)
    {
        var pts = b.Vertices.Select(v => v.Location).ToList();
        foreach (var m in Mesh.CreateFromBrep(b, MeshingParameters.FastRenderMesh) ?? new Mesh[0])
            foreach (var v in m.Vertices) pts.Add(v);
        return pts;
    }

    Job SurfaceSplit(Brep prod, List<Brep> cutterBreps, Opt o, double tol)
    {
        var job = new Job();
        double mm = o.Mm, m3 = o.M3;
        double mt = o.MtMm * mm, f = o.FMm * mm, boltD = o.BoltDMm * mm, boltS = o.BoltSMm * mm;
        double foamMargin = 25 * mm, damT = 20 * mm, pullLen = 300 * mm, stockAllow = 10 * mm;
        var bb = prod.GetBoundingBox(true);
        double z0 = bb.Min.Z, big = bb.Diagonal.Length * 2;
        bool open = BaseLoop(prod, tol) != null;
        var lines = new List<string>();
        Job Fail(string msg) { job.Log.Add(msg); job.Log.AddRange(lines); return job; }

        // each split surface: a plane (cut with exact boxes on each side) or any surface (thickened on each side)
        var cs = new List<Cutter>();
        foreach (var b in cutterBreps)
        {
            var c = new Cutter { B = b };
            Plane p;
            c.Planar = b.Faces.Count == 1 && b.Faces[0].TryGetPlane(out p, tol * 10);
            if (c.Planar) { b.Faces[0].TryGetPlane(out p, tol * 10); c.P = p; }
            cs.Add(c);
        }
        int nc = cs.Count;
        var cutterMoved = new double[nc];
        // the box round everything that is cut (mould, flanges, boards), split exactly by a curved or polysurface split surface
        var hb = bb; hb.Inflate(mt + f + foamMargin + 5 * mm);
        var hbox = new Box(hb).ToBrep();
        double Side(int k, Point3d pt, out Vector3d n)   // signed distance from surface k, + on its normal side
        {
            var c = cs[k];
            if (c.Planar) { n = c.P.ZAxis; return c.P.DistanceTo(pt); }
            Point3d q; ComponentIndex ci; double s, t;
            c.B.ClosestPoint(pt, out q, out ci, out s, out t, 0, out n);
            // a polysurface: the face normal is unreliable round its corners, so the side is read from the exact half-space
            // (n then points to the + side)
            if (c.Plus != null && hb.Contains(pt))
            {
                bool inP = c.Plus.IsPointInside(pt, tol, false);
                if (((pt - q) * n > 0) != inP) n = -n;
                return inP ? pt.DistanceTo(q) : -pt.DistanceTo(q);
            }
            return (pt - q) * n;
        }
        Brep Slab(int k, double t)   // the solid between surface k and its offset by t (t > 0 on the normal side)
        {
            var c = cs[k];
            if (c.Planar) return new Box(c.P, new Interval(-big, big), new Interval(-big, big), t > 0 ? new Interval(0, t) : new Interval(t, 0)).ToBrep();
            if (Math.Abs(t) >= big && c.Plus != null) return t > 0 ? c.Plus : c.Minus;   // a whole side: the exact half-space
            Brep[] bl, wl;
            var r = Brep.CreateOffsetBrep(c.B, t, true, true, tol, out bl, out wl);
            if (r == null || r.Length == 0 || !r[0].IsSolid) return null;
            if (r[0].SolidOrientation == BrepSolidOrientation.Inward) r[0].Flip();   // an inside-out slab breaks every boolean
            return r[0];
        }
        void HalfSpaces(int k)
        {
            var c = cs[k]; c.Plus = c.Minus = null;
            if (c.Planar) return;
            var sp = Brep.CreateBooleanSplit(hbox, c.B, tol);
            if (sp == null || sp.Length != 2 || !sp.All(x => x.IsSolid))
            {
                lines.Add("Split surface " + (k + 1) + " does not cut right through the box round the mould (" + ((mt + f + foamMargin) / mm + 5).ToString("0") + " mm past the product on every side) - it is cut with its offset instead, which can go wrong on a polysurface: extend it past the mould.");
                return;
            }
            foreach (var x in sp) if (x.SolidOrientation == BrepSolidOrientation.Inward) x.Flip();
            foreach (var fc in c.B.Faces)   // the + side holds a point just off the surface on its normal side
            {
                var amp = AreaMassProperties.Compute(fc.DuplicateFace(false));
                if (amp == null) continue;
                double u, v;
                if (!fc.ClosestPoint(amp.Centroid, out u, out v)) continue;
                var q = fc.PointAt(u, v);
                if (!hb.Contains(q)) continue;
                var probe = q + fc.NormalAt(u, v) * mm;
                int ip = sp[0].IsPointInside(probe, tol, false) ? 0 : sp[1].IsPointInside(probe, tol, false) ? 1 : -1;
                if (ip < 0) continue;
                c.Plus = sp[ip]; c.Minus = sp[1 - ip];
                return;
            }
        }
        for (int k = 0; k < nc; k++) HalfSpaces(k);

        // the whole mould first: an open product as a 1-piece mould with its rim flange, a closed one as a shell
        Brep mould, prodCut, below = null;
        if (open)
        {
            var one = new Opt { Mode = 1, TMm = o.TMm, MtMm = o.MtMm, FMm = o.FMm, BoltDMm = o.BoltDMm, BoltSMm = o.BoltSMm, FoamBaseMm = o.FoamBaseMm, MinDraft = o.MinDraft, Mm = o.Mm, M2 = o.M2, M3 = o.M3 };
            var b = Build(prod, one, tol, "");
            if (b.Pieces.Count == 0) { lines.AddRange(b.Log); return Fail("The mould could not be made, so it was not split."); }
            mould = b.Pieces[0]; job.Plug = b.Plug; job.Block = b.Block; job.Part = b.Part;
            foreach (var l in b.Log) if (l.StartsWith("GRP part") || l.StartsWith("Foam plug")) lines.Add(l);
            prodCut = ExtendDown(prod, z0 - mm, tol);
            below = new Box(new BoundingBox(bb.Min.X - big, bb.Min.Y - big, z0 - big, bb.Max.X + big, bb.Max.Y + big, z0)).ToBrep();
        }
        else
        {
            var outer = Offset(prod, mt, tol);
            mould = outer == null ? null : Diff(outer, prod, tol);
            if (mould == null) return Fail("Mould shell failed (the outward " + o.MtMm + " mm offset of the closed product).");
            prodCut = prod;
            job.Plug = prod.DuplicateBrep();
            var sb = bb; sb.Inflate(stockAllow); job.Block = new Box(sb).ToBrep();
        }

        var halfSlab = new Brep[nc][];
        for (int k = 0; k < nc; k++)
        {
            halfSlab[k] = new[] { Slab(k, big), Slab(k, -big) };
            if (halfSlab[k].Any(x => x == null)) return Fail("Split surface " + (k + 1) + " could not be thickened to cut with - give a plane or a smoother surface that reaches past the mould.");
        }
        var split = Dedupe(SplitAll(mould));   // before the flanges and holes: a surface may be moved 0.1 mm here
        // a boolean can hand back a stray copy of part of a piece lying inside another: it is dropped, never a piece of its own
        List<Tuple<Brep, int[]>> Dedupe(List<Tuple<Brep, int[]>> all)
        {
            var kept = new List<Tuple<Brep, int[]>>();
            int dropped = 0;
            foreach (var x in all.OrderByDescending(y => Math.Abs(y.Item1.GetVolume())))
            {
                double vx = Math.Abs(x.Item1.GetVolume());
                var vmp = VolumeMassProperties.Compute(x.Item1);
                bool inside = vmp != null && kept.Any(kp =>
                {
                    if (!kp.Item1.IsPointInside(vmp.Centroid, tol, false)) return false;
                    var r = Brep.CreateBooleanIntersection(kp.Item1, x.Item1, tol);
                    return r != null && r.Sum(z => Math.Abs(z.GetVolume())) > 0.5 * vx;
                });
                if (inside) { dropped++; continue; }
                kept.Add(x);
            }
            if (dropped > 0) lines.Add(dropped + " stray copy(ies) of mould material lying inside another piece were dropped.");
            return kept;
        }
        // pieces with their side (+1 / -1) of every surface. A surface lying exactly on a product face can make the boolean
        // miss one side: then it is moved 0.1 mm and the cut tried again.
        List<Tuple<Brep, int[]>> SplitAll(Brep whole)
        {
            var cur = new List<Tuple<Brep, int[]>> { Tuple.Create(whole, new int[nc]) };
            double vMin = 1e-6 * Math.Abs(whole.GetVolume());
            for (int k = 0; k < nc; k++)
            {
                List<Tuple<Brep, int[]>> next = null;
                bool missed = true;
                foreach (double shift in new[] { 0.0, 0.1 * mm, -0.2 * mm })   // tries 0, +0.1, -0.1 mm
                {
                    if (shift != 0) MoveCutter(k, shift);
                    next = TryCut(cur, k, vMin, out missed);
                    if (!missed) break;
                }
                if (cutterMoved[k] != 0 && !missed) lines.Add(string.Format("Split surface {0} lies on a face of the product: it was moved {1:0.0} mm so the cut works.", k + 1, cutterMoved[k] / mm));
                if (missed) lines.Add("Split surface " + (k + 1) + " did not cut every piece it crosses - check that it reaches past the mould.");
                if (next.Count == 0) { lines.Add("Split surface " + (k + 1) + " could not cut the mould."); continue; }
                cur = next;
            }
            return cur;
        }
        List<Tuple<Brep, int[]>> TryCut(List<Tuple<Brep, int[]>> cur, int k, double vMin, out bool missed)
        {
            missed = false;
            var next = new List<Tuple<Brep, int[]>>();
            foreach (var pc in cur)
            {
                int pos = 0, neg = 0;
                foreach (var pt in Probe(pc.Item1)) { Vector3d nn; double d = Side(k, pt, out nn); if (d > mm) pos++; else if (d < -mm) neg++; }
                if (pos == 0 || neg == 0)   // wholly on one side: kept as it is (a boolean with nothing to cut returns nothing)
                {
                    var sg1 = (int[])pc.Item2.Clone(); sg1[k] = pos > 0 ? 1 : -1;
                    next.Add(Tuple.Create(pc.Item1, sg1));
                    continue;
                }
                for (int i = 0; i < 2; i++)
                {
                    var r = Brep.CreateBooleanIntersection(pc.Item1, halfSlab[k][i], tol);
                    var got = r == null ? new List<Brep>() : r.Where(x => x.IsSolid && Math.Abs(x.GetVolume()) > vMin).ToList();
                    if (got.Count == 0 && pos > 0 && neg > 0) missed = true;
                    foreach (var x in got) { var sg = (int[])pc.Item2.Clone(); sg[k] = i == 0 ? 1 : -1; next.Add(Tuple.Create(x, sg)); }
                }
            }
            return next;
        }
        void MoveCutter(int k, double d)
        {
            var c = cs[k];
            if (c.Planar) c.P = new Plane(c.P.Origin + c.P.ZAxis * d, c.P.XAxis, c.P.YAxis);
            else { Vector3d n; Side(k, bb.Center, out n); n.Unitize(); c.B.Translate(n * d); c.Plus?.Translate(n * d); c.Minus?.Translate(n * d); }
            cutterMoved[k] += d;
            halfSlab[k] = new[] { Slab(k, big), Slab(k, -big) };
        }
        // the part of b on a piece's side of every surface except one
        List<Brep> Clip(Brep b, int[] sg, int skip)
        {
            var cur = new List<Brep> { b };
            for (int k = 0; k < nc; k++)
            {
                if (k == skip || sg[k] == 0) continue;
                var nx = new List<Brep>();
                foreach (var x in cur)
                {
                    int pos = 0, neg = 0;
                    foreach (var pt in Probe(x)) { Vector3d nn; double d = Side(k, pt, out nn); if (d > tol * 10) pos++; else if (d < -tol * 10) neg++; }
                    if ((sg[k] > 0 ? neg : pos) == 0) { nx.Add(x); continue; }   // wholly on the wanted side
                    if ((sg[k] > 0 ? pos : neg) == 0) continue;                  // wholly on the other side
                    var r = Brep.CreateBooleanIntersection(x, halfSlab[k][sg[k] > 0 ? 0 : 1], tol);
                    if (r != null) nx.AddRange(r.Where(y => y.IsSolid));
                }
                cur = nx;
            }
            return cur;
        }
        List<Brep> Minus(Brep a, Brep b)   // a - b; a when they do not meet
        {
            var r = Brep.CreateBooleanDifference(a, b, tol);
            if (r == null || r.Length == 0) return a.GetBoundingBox(true).Min.Z >= z0 - tol || below == null ? new List<Brep> { a } : new List<Brep>();
            return r.Where(x => x.IsSolid).ToList();
        }
        // material of an outward offset lying within t of surface k, outside the product, above the base
        List<Brep> Band(int k, Brep outerOff, double t)
        {
            var res = new List<Brep>();
            var sl = Slab(k, t);
            if (outerOff == null || sl == null) return res;
            foreach (var a in Brep.CreateBooleanIntersection(outerOff, sl, tol) ?? new Brep[0])
                foreach (var d in Minus(a, prodCut))
                    res.AddRange(below == null ? new List<Brep> { d } : Minus(d, below));
            return res;
        }

        var flOuter = f > 0 ? Around(prod, mt + f, tol, "split flange") : null;
        var boltPath = f > 0 ? Around(prod, mt + f / 2, tol, "bolt line") : null;
        var damOuter = Around(prod, mt + f + foamMargin, tol, "split dam");

        // bolt holes along the middle of every split flange, square to its surface, clear of the rim flange
        var holes = new List<Brep>();
        var holesPer = new int[nc];
        var holeAxes = new List<Tuple<int, Point3d, Vector3d>>();   // surface, centre, axis - the parting boards get the same holes
        for (int k = 0; k < nc; k++)
        {
            if (boltPath == null || boltD <= 0 || boltS <= 0) break;
            Curve[] xc; Point3d[] xp;
            if (cs[k].Planar) Rhino.Geometry.Intersect.Intersection.BrepPlane(boltPath, cs[k].P, tol, out xc, out xp);
            else Rhino.Geometry.Intersect.Intersection.BrepBrep(boltPath, cs[k].B, tol, out xc, out xp);
            foreach (var c in Curve.JoinCurves(xc ?? new Curve[0], tol))
            {
                int n = Math.Max(1, (int)Math.Round(c.GetLength() / boltS));
                foreach (var tt in c.DivideByCount(n, true) ?? new double[0])
                {
                    var hp = c.PointAt(tt);
                    if (open && hp.Z < z0 + mt + boltD) continue;
                    Vector3d nv; Side(k, hp, out nv); nv.Unitize();
                    holes.Add(new Cylinder(new Circle(new Plane(hp - nv * (mt + mm), nv), boltD / 2), 2 * mt + 2 * mm).ToBrep(true, true));
                    holesPer[k]++;
                    holeAxes.Add(Tuple.Create(k, hp, nv));
                }
            }
        }

        // SMART PIECES: a piece whose mould face is nothing but flat product faces lying ON a flat split surface is not made -
        // the split dam of the piece across that surface already lies flat on those faces, so that board moulds them as an
        // end board (bolted to the flange). Less mould, less lay-up work. Never when it would leave fewer than 1 piece.
        var endK = new List<int>();
        split = DropBoardOnly(split);
        List<Tuple<Brep, int[]>> DropBoardOnly(List<Tuple<Brep, int[]>> all)
        {
            var keep = new List<Tuple<Brep, int[]>>();
            var drop = new List<Tuple<Brep, int[], int>>();
            var empty = new List<Tuple<Brep, int[]>>();
            foreach (var pc in all)
            {
                int onK = -1; bool only = true, any = false;
                bool moulds = false;   // does any face of the piece lie on the product at all?
                foreach (var fc in pc.Item1.Faces)
                {
                    var fb = fc.DuplicateFace(false);
                    var amp = AreaMassProperties.Compute(fb);
                    if (amp == null) continue;
                    var q = fb.ClosestPoint(amp.Centroid);
                    if (prod.ClosestPoint(q).DistanceTo(q) > 0.05 * mm) continue;   // not on the product: not a mould face
                    if (open && Math.Abs(q.Z - z0) < tol && fc.IsPlanar(tol)) continue;  // the open base
                    any = true; moulds = true;
                    Plane fp; int hitK = -1;
                    if (fc.TryGetPlane(out fp, tol * 10))
                        for (int k = 0; k < nc; k++)
                            if (cs[k].Planar && Math.Abs(Math.Abs(fp.ZAxis * cs[k].P.ZAxis) - 1) < 1e-4 && Math.Abs(cs[k].P.DistanceTo(q)) < 0.5 * mm) { hitK = k; break; }
                    if (hitK < 0 || (onK >= 0 && hitK != onK)) { only = false; break; }
                    onK = hitK;
                }
                if (!moulds) { empty.Add(pc); continue; }   // moulds no product face (a corner wedge between boards): not made
                if (any && only && onK >= 0) drop.Add(Tuple.Create(pc.Item1, pc.Item2, onK)); else keep.Add(pc);
            }
            if (keep.Count == 0) return all;
            if (empty.Count > 0) lines.Add(empty.Count + " piece(s) that would mould no product face (corner wedges between boards) are not made - no laminate, no boards for them.");
            if (drop.Count == 0) return keep;
            foreach (var d in drop)
            {
                // the pieces across that surface must exist to carry the board
                if (!keep.Any(x => x.Item2[d.Item3] == -d.Item2[d.Item3])) { keep.Add(Tuple.Create(d.Item1, d.Item2)); continue; }
                endK.Add(d.Item3);
            }
            return keep;
        }

        // the pieces, each with a flange along every surface it borders, on its own side; holes through all of them
        var signs = new List<int[]>();
        foreach (var pc in split)
        {
            var piece = pc.Item1;
            for (int k = 0; k < nc; k++)
                foreach (var band in Band(k, flOuter, pc.Item2[k] * mt))
                    foreach (var part in Clip(band, pc.Item2, k))
                        piece = Union(piece, part, tol);
            var pbb = piece.GetBoundingBox(true);
            var mine = holes.Where(h => BoundingBox.Intersection(pbb, h.GetBoundingBox(true)).IsValid).ToList();   // only the holes that reach this piece
            if (mine.Count > 0)
            {
                var r = Brep.CreateBooleanDifference(new[] { piece }, mine, tol);
                if (r != null && r.Length > 0) piece = r.OrderByDescending(x => Math.Abs(x.GetVolume())).First();
                else foreach (var h in mine) { var d = Diff(piece, h, tol); if (d != null) piece = d; }
            }
            job.Pieces.Add(piece);
            signs.Add(pc.Item2);
        }
        job.N = job.Pieces.Count;

        // split dams: EVERY piece gets its own, on the far side of each split surface it borders and only as long as its own
        // stretch of that joint - so each piece can be laid up by its own team on its own boards. Each board carries that
        // joint's bolt holes right through its thickness, as the drilling guide for the flange.
        var damsPer = new int[job.Pieces.Count];
        for (int i = 0; i < job.Pieces.Count; i++)
        {
            var pbb = job.Pieces[i].GetBoundingBox(true); pbb.Inflate(damT + mm);
            for (int k = 0; k < nc; k++)
            {
                if (signs[i][k] == 0) continue;
                var dh = holeAxes.Where(h => h.Item1 == k).Select(h => new Cylinder(new Circle(new Plane(h.Item2 - h.Item3 * (damT + mm), h.Item3), boltD / 2), 2 * damT + 2 * mm).ToBrep(true, true)).ToList();
                foreach (var band in Band(k, damOuter, -signs[i][k] * damT))
                    foreach (var board in Clip(band, signs[i], k))
                    {
                        if (!BoundingBox.Intersection(pbb, board.GetBoundingBox(true)).IsValid) continue;   // not along this piece
                        var b2 = board;
                        var mine = dh.Where(h => BoundingBox.Intersection(b2.GetBoundingBox(true), h.GetBoundingBox(true)).IsValid).ToList();
                        if (mine.Count > 0)
                        {
                            var r = Brep.CreateBooleanDifference(new[] { board }, mine, tol);
                            if (r != null && r.Length > 0) b2 = r.OrderByDescending(x => Math.Abs(x.GetVolume())).First();
                            else foreach (var h in mine) { var d = Diff(b2, h, tol); if (d != null) b2 = d; }
                        }
                        job.Dams.Add(b2);
                        job.DamNames.Add("split dam - piece " + (i + 1) + ", surface " + (k + 1));
                        damsPer[i]++;
                    }
            }
        }

        foreach (var k in endK.Distinct())
        {
            var who = job.DamNames.Where(nm => nm.EndsWith(", surface " + (k + 1))).ToList();
            if (who.Count == 0) { lines.Add("WARNING: split surface " + (k + 1) + " lies flat on a product face and no mould piece is made there, but no split dam could be made to mould it - check the lines above."); continue; }
            lines.Add("Split surface " + (k + 1) + " lies flat on a product face: no mould piece is made there - " + string.Join(" and ", who) + " is the END BOARD that moulds that face. Make it from a smooth sealed board (melamine faced MDF or similar), wax it like the mould, bolt it to the flange through its holes and take it off along its face normal when demoulding.");
        }

        // a closed product's GRP part comes in the same pieces
        if (!open)
        {
            var inner = Offset(prod, -o.TMm * mm, tol);
            var hollow = inner == null ? null : Diff(prod, inner, tol);
            if (hollow != null)
            {
                var hp = SplitAll(hollow).Select(x => x.Item1).ToList();
                if (hp.Count > 0) { job.Part = hp[0]; job.MoreParts.AddRange(hp.Skip(1)); }
            }
        }

        // pull direction of each piece: straight up, or away from a surface it borders tilted up, whichever drafts best
        var smp = Sample(prod, open ? z0 : z0 - big, tol);
        var smpSign = smp.Select(x => Enumerable.Range(0, nc).Select(k => { Vector3d nn; return Side(k, x.Item1 + x.Item2 * mm, out nn) > 0 ? 1 : -1; }).ToArray()).ToList();   // judged 1 mm out, on the mould side: a face lying on a split surface goes with the piece that covers it
        for (int i = 0; i < job.Pieces.Count; i++)
        {
            var sg = signs[i];
            var grp = smp.Where((x, j) => Enumerable.Range(0, nc).All(k => smpSign[j][k] == sg[k])).Select(x => x.Item2).ToList();
            var pcen = job.Pieces[i].GetBoundingBox(true).Center;
            var cands = new List<Vector3d>();
            if (open) cands.Add(Vector3d.ZAxis);
            for (int k = 0; k < nc; k++)
            {
                Vector3d nk; Side(k, pcen, out nk); nk.Unitize();
                for (int deg = 0; deg <= (open ? 85 : 0); deg += 5)
                {
                    double a = RhinoMath.ToRadians(deg);
                    var v = nk * sg[k] * Math.Cos(a) + Vector3d.ZAxis * Math.Sin(a); v.Unitize();
                    cands.Add(v);
                }
            }
            double best = -999; Vector3d bd = Vector3d.ZAxis;
            foreach (var v in cands)
            {
                double m = grp.Count == 0 ? 90 : grp.Min(nv => Draft(nv, v));
                if (m > best + 1e-9) { best = m; bd = v; }
            }
            job.Pulls.Add(new Line(pcen, bd, pullLen));
            lines.Add(string.Format("  piece {0}: {1:0.0000} m3, pulls off at {2:0} deg from horizontal, worst draft {3:0.0} deg{4}",
                i + 1, job.Pieces[i].GetVolume() * m3, RhinoMath.ToDegrees(Math.Asin(Math.Max(-1, Math.Min(1, bd * Vector3d.ZAxis)))), best,
                best < o.MinDraft ? " - WARNING: below " + o.MinDraft + " deg, it may lock" : ""));
        }

        job.Log.Add(string.Format("GRP MOULD IN {0} PIECE" + (job.Pieces.Count == 1 ? "" : "S") + " split on your {1} surface(s) | laminate {2} mm | split flanges {3} mm with {4} bolt holes D{5} at about {6} mm ({7}) | mould total {8:0.0000} m3",
            job.Pieces.Count, nc, o.MtMm, o.FMm, holes.Count, o.BoltDMm, o.BoltSMm, string.Join(" + ", holesPer.Select((h, k) => h + " on surface " + (k + 1))), job.Pieces.Sum(p => p.GetVolume()) * m3));
        job.Log.AddRange(lines);
        job.Log.Add(job.Pieces.Count == 1 ? "Split dams: " + job.Dams.Count + " board(s) for the one piece - fix them on the plug on the split lines, wax them, lay up the piece with its flanges against them; put a pin or a waxed bolt through each board hole so the flange is drilled true." : "Split dams: " + job.Dams.Count + " boards, every piece has its own (" + string.Join(", ", damsPer.Select((d, i) => "piece " + (i + 1) + ": " + d)) + ") - so separate teams can each take a piece. Fix a piece's boards on the plug on its split lines, wax them, lay up the piece with its flanges against them. The boards carry the bolt holes: put a pin or a waxed bolt through each board hole before laying up so the flange is drilled true. Two pieces that share a joint use the same place on the plug, so on ONE plug lay them up one after the other (remove the first piece's boards before fixing the next piece's); with a plug each, both teams can work at the same time. Drill the second flange through the first with the pieces clamped.");
        return job;
    }

    // Rhino's Shell: the base face removed and the rest thickened inward; kept only when it is a closed solid inside the product
    Brep Shell(Brep b, double t, double tol)
    {
        var fc = BaseFace(b, tol);
        if (fc == null) return null;
        var r = Brep.CreateShell(b, new[] { fc.FaceIndex }, t, tol);
        if (r == null) return null;
        var bb = b.GetBoundingBox(true); bb.Inflate(tol * 10);
        double v = b.GetVolume();
        return r.Where(x => x.IsSolid && bb.Contains(x.GetBoundingBox(true), false) && x.GetVolume() < v).OrderByDescending(x => x.GetVolume()).FirstOrDefault();
    }

    // ---------- bake to GRP Mould::01..06, one colour per layer; each bake replaces the last one on those layers ----------
    void BakeAll(List<Job> jobs)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (doc == null) { Warn("Bake: no Rhino document."); return; }
        bool two = jobs.Count > 1;
        string Who(Job j) => two ? (j == jobs[0] ? "Top " : "Bottom ") : "";
        // the split dams, each named for its piece and split surface when that is known
        List<Tuple<GeometryBase, string>> DamsNamed()
        {
            var res = new List<Tuple<GeometryBase, string>>();
            foreach (var j in jobs)
            {
                if (j.DamNames.Count != j.Dams.Count) { res.AddRange(Named(x => x == j ? x.Dams : new List<Brep>(), "split dam")); continue; }
                for (int k = 0; k < j.Dams.Count; k++) if (j.Dams[k] != null) res.Add(Tuple.Create((GeometryBase)j.Dams[k], Who(j) + j.DamNames[k]));
            }
            return res;
        }
        List<Tuple<GeometryBase, string>> Named(Func<Job, IEnumerable<GeometryBase>> pick, string what)
        {
            var res = new List<Tuple<GeometryBase, string>>();
            foreach (var j in jobs)
            {
                var items = pick(j).Where(g => g != null).ToList();
                for (int k = 0; k < items.Count; k++) res.Add(Tuple.Create(items[k], Who(j) + what + (items.Count > 1 ? " " + (k + 1) : "")));
            }
            return res;
        }
        uint undo = doc.BeginUndoRecord("Bake GRP Mould");
        try
        {
            int parent = EnsureLayer(doc, "GRP Mould", System.Drawing.Color.Black, Guid.Empty);
            Guid pid = doc.Layers[parent].Id;
            var groups = new List<Tuple<string, System.Drawing.Color, List<Tuple<GeometryBase, string>>>>
            {
                Tuple.Create("01 Foam Block",      System.Drawing.Color.FromArgb(190, 190, 190), Named(j => new GeometryBase[] { j.Block }, "foam block")),
                Tuple.Create("02 Foam Plug",       System.Drawing.Color.FromArgb(255, 190, 60),  Named(j => new GeometryBase[] { j.Plug }, "foam plug")),
                Tuple.Create("03 Split Dams",      System.Drawing.Color.FromArgb(255, 120, 0),   DamsNamed()),
                Tuple.Create("04 Mould Pieces",    System.Drawing.Color.FromArgb(40, 110, 220),  Named(j => j.Pieces, "mould piece")),
                Tuple.Create("05 GRP Part",        System.Drawing.Color.FromArgb(0, 170, 90),    Named(j => new GeometryBase[] { j.Part }.Concat(j.MoreParts), "GRP part")),
                Tuple.Create("06 Pull Directions", System.Drawing.Color.FromArgb(220, 30, 30),   Named(j => j.Pulls.Select(l => (GeometryBase)new LineCurve(l)), "pull direction")),
            };
            var report = new List<string>();
            foreach (var g in groups)
            {
                int li = EnsureLayer(doc, g.Item1, g.Item2, pid);
                int removed = 0;
                foreach (var ob in doc.Objects.FindByLayer(doc.Layers[li]) ?? new Rhino.DocObjects.RhinoObject[0]) if (doc.Objects.Delete(ob, true)) removed++;
                int added = 0;
                foreach (var it in g.Item3)
                {
                    var nm = it.Item2.Length > 0 ? char.ToUpper(it.Item2[0]) + it.Item2.Substring(1) : it.Item2;
                    var attr = new Rhino.DocObjects.ObjectAttributes { LayerIndex = li, Name = nm };
                    if (doc.Objects.Add(it.Item1, attr) != Guid.Empty) added++;
                }
                report.Add(g.Item1 + ": " + added + (removed > 0 ? " (replaced " + removed + ")" : ""));
            }
            Note("BAKED to GRP Mould:: " + string.Join(" | ", report));
        }
        finally { doc.EndUndoRecord(undo); doc.Views.Redraw(); }
    }

    int EnsureLayer(RhinoDoc doc, string name, System.Drawing.Color colour, Guid parent)
    {
        string full = parent == Guid.Empty ? name : "GRP Mould::" + name;
        int i = doc.Layers.FindByFullPath(full, -1);
        if (i >= 0) return i;   // keep the user's own colour if they changed it
        var layer = new Rhino.DocObjects.Layer { Name = name, Color = colour };
        if (parent != Guid.Empty) layer.ParentLayerId = parent;
        return doc.Layers.Add(layer);
    }

    class Split { public int N; public double Rot; public Vector3d[] Dirs; public double Min; public double[] SectorMin; }

    static double Draft(Vector3d n, Vector3d pull) => RhinoMath.ToDegrees(Math.Asin(Math.Max(-1, Math.Min(1, n * pull))));

    // best rotation and per-piece pull directions for an N-piece radial split
    Split BestSplit(int n, List<Tuple<Point3d, Vector3d>> samples, Point3d c)
    {
        double sec = 2 * Math.PI / n;
        Split best = null;
        for (double rot = 0; rot < sec - 1e-9; rot += RhinoMath.ToRadians(5))
        {
            var groups = new List<Vector3d>[n];
            for (int i = 0; i < n; i++) groups[i] = new List<Vector3d>();
            foreach (var s in samples)
            {
                double a = Math.Atan2(s.Item1.Y - c.Y, s.Item1.X - c.X) - rot;
                a = ((a % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
                groups[Math.Min(n - 1, (int)(a / sec))].Add(s.Item2);
            }
            var dirs = new Vector3d[n]; var mins = new double[n];
            for (int i = 0; i < n; i++)
            {
                double mid = rot + (i + 0.5) * sec;
                var r = new Vector3d(Math.Cos(mid), Math.Sin(mid), 0);
                double bm = -999; Vector3d bd = r;
                for (int deg = 0; deg <= 85; deg += 5)
                {
                    double tilt = RhinoMath.ToRadians(deg);
                    var v = r * Math.Cos(tilt) + Vector3d.ZAxis * Math.Sin(tilt);
                    double m = groups[i].Count == 0 ? 90 : groups[i].Min(nv => Draft(nv, v));
                    if (m > bm + 1e-9) { bm = m; bd = v; }
                }
                dirs[i] = bd; mins[i] = bm;
            }
            double total = mins.Min();
            if (best == null || total > best.Min + 1e-9) best = new Split { N = n, Rot = rot, Dirs = dirs, Min = total, SectorMin = mins };
        }
        return best;
    }

    // points and OUTWARD normals on every face except the flat base.
    // The direction is checked per face (a 1 mm step along the normal must land outside the solid),
    // because face orientation flags are not reliable after flips and face splits.
    List<Tuple<Point3d, Vector3d>> Sample(Brep b, double z0, double tol)
    {
        var res = new List<Tuple<Point3d, Vector3d>>();
        const int g = 14;
        double step = Math.Max(unit, tol * 100);
        foreach (var fc in b.Faces)
        {
            var fb = fc.GetBoundingBox(true);
            if (fc.IsPlanar(tol) && fb.Max.Z - z0 < tol) continue;
            var du = fc.Domain(0); var dv = fc.Domain(1);
            int sign = 0;
            for (int i = 0; i < g; i++)
                for (int j = 0; j < g; j++)
                {
                    double u = du.ParameterAt((i + 0.5) / g), v = dv.ParameterAt((j + 0.5) / g);
                    if (fc.IsPointOnFace(u, v) == PointFaceRelation.Exterior) continue;
                    var p = fc.PointAt(u, v);
                    var nv = fc.NormalAt(u, v);
                    if (!nv.Unitize()) continue;   // singular point (a revolve's pole)
                    if (sign == 0) sign = b.IsPointInside(p + nv * step, tol, false) ? -1 : 1;
                    res.Add(Tuple.Create(p, nv * sign));
                }
        }
        return res;
    }

    // split kinked faces (a loft's sides, a revolve's base) and merge coplanar slivers (tapered extrusions): both break offsets
    Brep Clean(Brep b, double tol)
    {
        b = b.DuplicateBrep();
        if (b.SolidOrientation == BrepSolidOrientation.Inward) b.Flip();
        b.Faces.SplitKinkyFaces();
        b.MergeCoplanarFaces(tol);
        b.Compact();
        return b;
    }

    // the level (z) where the product's horizontal section is largest; the middle of it when several levels tie
    double WidestLevel(Brep b, double tol)
    {
        var bb = b.GetBoundingBox(true);
        const int n = 50;
        var zs = new List<double>(); var areas = new List<double>();
        for (int i = 1; i < n; i++)
        {
            double z = bb.Min.Z + (bb.Max.Z - bb.Min.Z) * i / n;
            Curve[] cs; Point3d[] ps;
            if (!Rhino.Geometry.Intersect.Intersection.BrepPlane(b, new Plane(new Point3d(0, 0, z), Vector3d.ZAxis), tol, out cs, out ps) || cs == null) continue;
            double a = 0;
            foreach (var cv in Curve.JoinCurves(cs, tol * 10))
                if (cv.IsClosed) { var m = AreaMassProperties.Compute(cv); if (m != null) a = Math.Max(a, m.Area); }
            zs.Add(z); areas.Add(a);
        }
        if (areas.Count == 0 || areas.Max() <= 0) return double.NaN;
        double max = areas.Max();
        var ties = zs.Where((z, i) => areas[i] >= max * (1 - 1e-4)).ToList();
        return ties[ties.Count / 2];
    }

    // the part of b inside a box, as a clean solid
    Brep Half(Brep b, BoundingBox box, double tol)
    {
        var r = Brep.CreateBooleanIntersection(b, new Box(box).ToBrep(), tol);
        if (r == null || r.Length == 0) return null;
        var h = r.OrderByDescending(x => x.IsSolid ? Math.Abs(x.GetVolume()) : 0).First();
        h = Clean(h, tol);
        return h.IsSolid ? h : null;
    }

    // closed extrusion of a closed curve, always facing outward
    Brep Prism(Curve cv, Vector3d dir, double tol)
    {
        var b = Brep.CreateFromSurface(Surface.CreateExtrusion(cv, dir))?.CapPlanarHoles(tol);
        if (b != null && b.SolidOrientation == BrepSolidOrientation.Inward) b.Flip();
        return b;
    }

    Brep Diff(Brep a, Brep b, double tol)
    {
        if (a == null || b == null) return null;
        var r = Brep.CreateBooleanDifference(a, b, tol);
        if (r == null || r.Length == 0) return null;
        return r.OrderByDescending(x => x.IsSolid ? Math.Abs(x.GetVolume()) : 0).First();
    }

    Brep Union(Brep a, Brep b, double tol)
    {
        var r = Brep.CreateBooleanUnion(new[] { a, b }, tol);
        return (r != null && r.Length > 0) ? r.OrderByDescending(x => x.IsSolid ? Math.Abs(x.GetVolume()) : 0).First() : a;
    }

    // the product pushed down below its base, so booleans cut cleanly through the open side. It overlaps the base by 1 mm;
    // when that union fails (sides meeting the base almost vertically) it just touches it. Holes in the base are cut out
    // of the extension, so a through-hole stays open.
    Brep ExtendDown(Brep b, double zFrom, double tol)
    {
        var fc = BaseFace(b, tol);
        var loop = fc == null ? null : LoopCurve(fc.OuterLoop, tol);
        if (loop == null) return null;
        double zb = fc.GetBoundingBox(true).Min.Z;
        foreach (var overlap in new[] { unit, 0.0 })
        {
            var cc = loop.DuplicateCurve(); cc.Translate(0, 0, zFrom - zb);
            var prism = Prism(cc, new Vector3d(0, 0, (zb - zFrom) + overlap), tol);
            if (prism == null) continue;
            foreach (var lp in fc.Loops)
            {
                if (lp.LoopType != BrepLoopType.Inner) continue;
                var hc = LoopCurve(lp, tol);
                if (hc == null) continue;
                hc.Translate(0, 0, zFrom - zb - unit);
                var d = Diff(prism, Prism(hc, new Vector3d(0, 0, (zb - zFrom) + 3 * unit), tol), tol);
                if (d != null) prism = d;
            }
            var r = Brep.CreateBooleanUnion(new[] { b, prism }, tol);
            if (r != null && r.Length == 1 && r[0].IsSolid) return r[0];
        }
        return null;
    }

    // solid offset; tries extended faces first, then rounded corners.
    // Coplanar faces are merged after, because offsetting a revolve splits its flat base in two.
    // the shape round the product at distance d, for flanges, bolt paths and boards: the product before its recess (or the
    // product) offset; when that fails (a detail narrower than 2 x d), the offset of its outer hull (the product with its
    // grooves filled, made from a coarser offset in and out); last, its bounding box grown by d - each fallback is reported
    Brep Around(Brep p, double d, double tol, string what)
    {
        var b = Back(p);
        var r = Offset(b, d, tol);
        if (r != null) return r;
        if (b != p) { r = Offset(p, d, tol); if (r != null) return r; }
        // fill the narrow grooves: offset out by a smaller step, then that offset out by the rest
        foreach (var step in new[] { 0.5, 0.25 })
        {
            var a = Offset(b, d * step, tol);
            var r2 = a == null ? null : Offset(a, d * (1 - step), tol);
            if (r2 != null) { offsetNotes.Add(what + ": the " + (d / unit).ToString("0") + " mm offset of the product failed, it was made in two steps"); return r2; }
        }
        var bb = b.GetBoundingBox(true); bb.Inflate(d);
        offsetNotes.Add("WARNING " + what + ": the " + (d / unit).ToString("0") + " mm offset of the product failed - its bounding box grown by that much was used, so this " + what + " is square to the box, not to the product");
        return new Box(bb).ToBrep();
    }

    Brep Offset(Brep b, double d, double tol)
    {
        foreach (var extend in new[] { true, false })
        {
            Brep[] bl, wl;
            var r = Brep.CreateOffsetBrep(b, d, false, extend, tol, out bl, out wl);
            if (r == null || r.Length == 0 || !r[0].IsSolid) continue;
            var o = r[0];
            o.MergeCoplanarFaces(tol);
            o.Compact();
            return o;
        }
        return null;
    }

    // the largest flat face at the very bottom
    BrepFace BaseFace(Brep b, double tol)
    {
        double zMin = b.GetBoundingBox(true).Min.Z;
        BrepFace best = null; double bestA = 0;
        foreach (var fc in b.Faces)
        {
            var fb = fc.GetBoundingBox(true);
            if (!fc.IsPlanar(tol) || Math.Abs(fb.Max.Z - zMin) > tol || Math.Abs(fb.Min.Z - zMin) > tol) continue;
            var a = AreaMassProperties.Compute(fc.DuplicateFace(false));
            if (a != null && a.Area > bestA) { bestA = a.Area; best = fc; }
        }
        return best;
    }

    // a face loop as one closed curve: its real edges only (a revolve's seam and pole are left out)
    Curve LoopCurve(BrepLoop lp, double tol)
    {
        var segs = lp.Trims
            .Where(tr => tr.Edge != null && tr.TrimType != BrepTrimType.Seam && tr.TrimType != BrepTrimType.Singular)
            .Select(tr => tr.Edge.DuplicateCurve());
        return Curve.JoinCurves(segs, tol * 10).Where(cv => cv.IsClosed).OrderByDescending(cv => cv.GetLength()).FirstOrDefault();
    }

    Curve BaseLoop(Brep b, double tol)
    {
        var fc = BaseFace(b, tol);
        return fc == null ? null : LoopCurve(fc.OuterLoop, tol);
    }

    Curve OffsetOut(Curve cv, double d, double tol)
    {
        if (cv == null) return null;
        var pl = new Plane(cv.PointAtStart, Vector3d.ZAxis);
        double a0 = AreaMassProperties.Compute(cv).Area;
        foreach (var s in new[] { d, -d })
        {
            var o = cv.Offset(pl, s, tol, CurveOffsetCornerStyle.Sharp);
            if (o != null && o.Length == 1 && o[0].IsClosed && AreaMassProperties.Compute(o[0]).Area > a0) return o[0];
        }
        return null;
    }

    double Num(object o, double def)
    {
        double v;
        if (o != null && GH_Convert.ToDouble(o, out v, GH_Conversion.Both)) return v;
        return def;
    }

    #region Messages
    // Print() is not used: problems show as a warning on the component, results as a remark.
    private static readonly string[] ProblemWords =
    {
        "warning", "failed", "could not", "did not", "does not cut", "no rigid mould", "needs a flat base", "left out",
        "no geometry came in", "moulding the largest", "check it follows"
    };

    private void Warn(string text) { Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, text); }
    private void Note(string text) { Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, text); }

    // a report line: a warning when it tells of a problem, else a remark; the text itself is unchanged
    private void Say(string text)
    {
        if (ProblemWords.Any(w => text.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0)) Warn(text); else Note(text);
    }
    #endregion

    #region Metadata and tooltips
    private void SetMetadata()
    {
        if (Component == null || !PinsChanged()) return;

        Component.Name = "GrpMould";
        Component.NickName = "GrpMould";
        Component.Description =
            "Makes a GRP (fibreglass) female mould for hand lay-up from a product shape: foam block and plug, split dams, " +
            "mould pieces with bolted flanges, GRP part and pull directions. Bake replaces the last bake. Rajeev Pulari, v" + Version + ".";

        var ins = Component.Params.Input;
        SetTip(ins, "Product", "The product (plug shape): closed solid, surface, open polysurface, extrusion, mesh, SubD or block. Its flat base is the open side of the mould. One product at a time. Object, item access.");
        SetTip(ins, "SplitBreps", "Optional: planes, surfaces, polysurfaces, breps, meshes or SubDs that cross the mould and reach past it. The mould is cut on all of them and MouldType is not used. Object, list access.");
        SetTip(ins, "MouldType", "Number of mould pieces: 0 = Auto (the fewest that release), 1 to 4 = that many. Default 0. Object (number), item access.");
        SetTip(ins, "PartThickness", "GRP part laminate thickness in mm. Must be above 0. Default 6. Object (number), item access.");
        SetTip(ins, "MouldThickness", "Mould laminate thickness in mm. Must be above 0. Default 2 x PartThickness. Object (number), item access.");
        SetTip(ins, "FlangeWidth", "Width of the rim and split flanges in mm. 0 = no flanges. Default 100. Object (number), item access.");
        SetTip(ins, "BoltHoleDiameter", "Diameter of the split-flange bolt holes in mm. 0 = no holes. Default 11, for M10. Object (number), item access.");
        SetTip(ins, "BoltSpacing", "Bolt pitch along a split in mm. Default 150. Object (number), item access.");
        SetTip(ins, "FoamBaseThickness", "Thickness of the foam board under the plug in mm. 0 = no board and, for a product with a flat base, no plug or block either. Default 50. Object (number), item access.");
        SetTip(ins, "MinDraftAngle", "Draft in degrees a mould face needs to release. Default 2. Object (number), item access.");
        SetTip(ins, "Bake", "Connect a Button. On press: DELETES everything on the six GRP Mould sublayers in Rhino and adds the new results there (one Ctrl+Z in Rhino undoes it). Object (true/false), item access.");

        var outs = Component.Params.Output;
        SetTip(outs, "FoamBlock", "The foam stock to machine the plug from, 10 mm larger than the plug. Brep.");
        SetTip(outs, "FoamPlug", "The foam plug to machine, on its base board. Brep.");
        SetTip(outs, "SplitDams", "The boards the split flanges are laid up against, or the parting board of a 2-piece closed mould. List of breps.");
        SetTip(outs, "MouldPieces", "All mould pieces with their flanges and bolt holes. List of breps.");
        SetTip(outs, "MouldPieceA", "Mould piece 1. Brep.");
        SetTip(outs, "MouldPieceB", "Mould piece 2. Empty for a 1-piece mould. Brep.");
        SetTip(outs, "GrpPart", "The finished GRP part; two or more shells when the product is closed all round. List of breps.");
        SetTip(outs, "PieceCount", "Number of mould pieces. Integer.");
        SetTip(outs, "PullDirections", "The direction each mould piece is pulled off, 300 mm long. List of lines.");
    }

    // Match pins by Name (the script variable), fall back to NickName.
    // Only NickName/Description are changed - never Name.
    private void SetTip(IList<IGH_Param> ps, string name, string tip)
    {
        if (ps == null) return;
        IGH_Param hit = null;
        foreach (IGH_Param p in ps)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
        if (hit == null)
            foreach (IGH_Param p in ps)
                if (string.Equals(p.NickName, name, StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
        if (hit == null) return;
        hit.NickName = name;
        hit.Description = tip;
    }

    // ---- tooltips stay up to date
    // True when inputs / outputs were added, renamed, recreated or lost their text
    // since the last check, so the names and tooltips are written again.
    private string _knownPins = null;
    private bool _pinsSettled = false;

    private bool PinsChanged()
    {
        var state = new System.Text.StringBuilder();
        foreach (Grasshopper.Kernel.IGH_Param p in Component.Params.Input)
            state.Append(p.InstanceGuid).Append(p.Name).Append(p.NickName).Append(p.Description).Append('|');
        foreach (Grasshopper.Kernel.IGH_Param p in Component.Params.Output)
            state.Append(p.InstanceGuid).Append(p.Name).Append(p.NickName).Append(p.Description).Append('|');

        string now = state.ToString();
        if (now != _knownPins)
        {
            _knownPins = now;
            _pinsSettled = false;
            return true;
        }
        if (_pinsSettled) return false;
        _pinsSettled = true;    // one more pass, then quiet until something changes
        return true;
    }
    #endregion
}
