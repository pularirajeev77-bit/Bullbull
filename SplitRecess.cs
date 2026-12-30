// Grasshopper Script Instance
// SplitRecess - v0.0.1 (2026-12-30) - Rajeev Pulari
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
- Component Name : SplitRecess v0.0.1
- Author         : Rajeev Pulari
- Category       : Intersect
- Subcategory    : Shape
- Description    : Cuts a recess (Width x Depth) into a surface, polysurface or
                   solid along every line where a split surface crosses it.
================================================================================
Inputs:
    Product      (object, item)       : The product to recess.
    SplitSurfaces     (List<object>, list) : The split surfaces.
    Width        (object, item)       : Recess width at the floor, mm. Default 50.
    Depth        (object, item)       : Recess depth, mm. Default 3.
    WallAngle    (object, item)       : Wall angle, 0 to 80 degrees. Default 0.
    Bake         (object, item)       : Connect a Button. REPLACES the Rhino object.
Outputs:
    Recessed     (object)             : The product with the recesses.
    RecessParts  (object)             : The recess parts, to check.

CAUTION - Bake replaces the Rhino object that Product references, and writes user
text and data on it. One Ctrl+Z in Rhino undoes it. Feed ONE product at a time:
the object is always looked up from the first item of Product.
================================================================================
*/

    // Change log, newest first. Raise the version by one for every change (0.0.2, 0.0.3, ...)
    // and add a line here each time.
    //   0.0.1  2026-12-30  First numbered version.
    //                      - Recess along every split surface (Width, Depth). Bake replaces the Rhino object, keeps its
    //                        shape before any recess and its split surfaces, and records this version on it.
    //                      - Sloped walls (WallAngle), mitred where two walls meet, on surfaces, polysurfaces and closed
    //                        solids: a solid's skin is recessed and closed again on its flat base. Sloped walls of a
    //                        polysurface break at its own corners (mitred face by face).
    //                      - Split surfaces can be anything: surfaces, polysurfaces, closed breps, extrusions, SubDs,
    //                        meshes, in a list or a tree (flattened); a brep of separate pieces counts as one split
    //                        surface per piece; kinked faces are split. A failed polysurface offset falls back to face
    //                        by face.
    //                      - A sloped wall piece is shrunk to its own outline before it is tilted (tilting the whole
    //                        untrimmed surface stretched it metres long, which can break later booleans and offsets);
    //                        every face of the result and of the recess parts is shrunk to its own outline too.
    const string Version = "0.0.1";

    // Cuts a recess along every line where a split surface crosses the product: Width wide (half on each side of the
    // surface) and Depth deep, always against the product's surface normal (into a closed solid: inward).
    // INPUTS  Product the product: a surface, an open polysurface, a closed polysurface / solid, or an extrusion
    //                 - closed: the recess is cut into the solid; a flat base stays whole
    //                 - open: the recess is pressed into the surface against its normal (Dir in Rhino flips the side)
    //                   and the stepped surface comes out
    //         SplitSurfaces the split surfaces, a list: surfaces or polysurfaces, open or closed (a closed one cuts along its skin)
    //         Width   recess width, mm (50)
    //         Depth   recess depth, mm (3)
    //         WallAngle wall angle, degrees from the surface normal (0 = straight walls). Width stays the floor width; the
    //                 opening at the surface is Width + 2 x Depth x tan(WallAngle). Surfaces, polysurfaces and solids.
    //         Bake    button: replaces the Rhino object Product comes from with the result (one Ctrl+Z in Rhino undoes it).
    //                 The object is then marked, so the recess is never cut into it twice, and it keeps its shape before
    //                 the recess for GRP Mould (the mould's back stays straight).
    // OUTPUTS Recessed the product with the recesses - wire it into GRP Mould's Product
    //         RecessParts  the material cut away (solid) or the recess floor and wall pieces (surface), to check
    // A product face lying on a flat split surface is not hollowed - the recess then runs along that face's edges.

    double unit = 1;   // model units per mm

    class Cutter { public Brep B, Hole; public bool Planar, Solid; public Plane P; public int Of; }   // Of: which split surface (a face of one)

    private void RunScript(
        object Product,
        List<object> SplitSurfaces,
        object Width,
        object Depth,
        object WallAngle,
        object Bake,
        ref object Recessed,
        ref object RecessParts)
    {
        // ---------- visual metadata, tooltips and messages ----------
        SetMetadata();
        Component.NickName = "SplitRecess";
        Component.Message = "SplitRecess v" + Version;
        _problems.Clear();

        var rdoc = RhinoDoc.ActiveDoc;
        double tol = rdoc != null ? rdoc.ModelAbsoluteTolerance : 0.01;
        var us = rdoc != null ? rdoc.ModelUnitSystem : UnitSystem.Millimeters;
        double mm = RhinoMath.UnitScale(UnitSystem.Millimeters, us);
        double toM = RhinoMath.UnitScale(us, UnitSystem.Meters);
        unit = mm;
        double wMm = Num(Width, 50), dMm = Num(Depth, 3);
        double w = wMm * mm, dep = dMm * mm;
        bool bake = false; GH_Convert.ToBoolean(Bake, out bake, GH_Conversion.Both);
        double aDeg = Num(WallAngle, 0);
        if (aDeg < 0 || aDeg > 80) { Warn("WallAngle must be 0 to 80 degrees (got " + aDeg + ")."); Recessed = Product; return; }
        bool sloped = false;   // a closed solid that got sloped walls
        double taper = dep * Math.Tan(RhinoMath.ToRadians(aDeg));   // how far each wall leans out over Depth

        // ---------- Product: any surface or polysurface ----------
        var geo = ToBrep(GH_Convert.ToGeometryBase(Product));
        if (geo == null) { Warn("Product must be a surface, a polysurface or a closed polysurface" + (Product == null ? "." : " (got " + Product.GetType().Name + ").")); Recessed = Product; return; }
        geo.Faces.SplitKinkyFaces(); geo.MergeCoplanarFaces(tol); geo.Compact();
        bool closed = geo.IsSolid;
        if (closed && geo.SolidOrientation == BrepSolidOrientation.Inward) geo.Flip();
        string outward = "";
        if (!closed) outward = OrientOpen(geo, tol);
        Recessed = geo;

        // the Rhino object Product comes from, and whether it already has its recess
        Guid refId = Guid.Empty;
        var goo = Component.Params.Input[0].VolatileData.AllData(true).FirstOrDefault() as Grasshopper.Kernel.Types.IGH_GeometricGoo;
        if (goo != null && goo.IsReferencedGeometry) refId = goo.ReferenceID;
        var srcObj = rdoc != null && refId != Guid.Empty ? rdoc.Objects.FindId(refId) : null;
        string done = srcObj == null ? null : srcObj.Attributes.GetUserString("SplitRecess");
        Brep before = null;   // the shape before any recess, kept in the object by its first Bake
        if (srcObj != null) { object ov; if (srcObj.Attributes.UserDictionary.TryGetValue("SplitRecessOriginal", out ov)) before = ov as Brep; }
        var stored = new List<Brep>();   // the split surfaces of earlier Bakes, kept in the object
        if (srcObj != null) foreach (var kv in srcObj.Attributes.UserDictionary) if (kv.Key.StartsWith("SplitRecessCutter") && kv.Value is Brep sb) stored.Add(sb);
        if (!string.IsNullOrEmpty(done) && before == null) { Warn("This Rhino object already has a recess (" + done + ") made before its shape was kept, so it is not known which split surfaces are done - nothing more is cut. Ctrl+Z in Rhino brings back the object without it."); return; }
        if (w <= 0 || dep <= 0) { Warn("Width and Depth must be > 0."); return; }

        // ---------- SplitSurfaces: any surface, polysurface or closed brep ----------
        var cutters = new List<Cutter>();
        var items = AsList(SplitSurfaces).Where(o => o != null).ToList();
        var conv = items.Select(o => ToBrep(GH_Convert.ToGeometryBase(o))).ToList();
        int skipped = conv.Count(x => x == null || !x.IsValid);
        if (skipped > 0) Warn(skipped + " of the " + items.Count + " split items are not a surface, polysurface, brep, extrusion, SubD or mesh (or are invalid) - left out.");
        // a brep of several separate pieces: each piece is its own split surface
        var given = conv.Where(x => x != null && x.IsValid).SelectMany(x => { var cc = x.GetConnectedComponents(); return cc != null && cc.Length > 1 ? cc : new[] { x }; }).ToList();
        int fromStore = 0;
        foreach (var sb in stored) if (!given.Any(x => SameBrep(x, sb, tol))) { given.Add(sb.DuplicateBrep()); fromStore++; }
        var raw = new List<Brep>();
        foreach (var b0 in given)
        {
            var b = b0.DuplicateBrep();
            raw.Add(b0.DuplicateBrep());
            b.Faces.SplitKinkyFaces(); b.MergeCoplanarFaces(tol); b.Compact();
            if (b.IsSolid && b.SolidOrientation == BrepSolidOrientation.Inward) b.Flip();
            // a split surface that stops at the product's edge would leave the band short there: extend it past its edges
            if (!b.IsSolid) b = ExtendSurface(b, geo.GetBoundingBox(true).Diagonal.Length + 2 * w);
            var c = new Cutter { B = b, Solid = b.IsSolid, Of = cutters.Count };
            Plane p;
            c.Planar = !c.Solid && b.Faces.Count == 1 && b.Faces[0].TryGetPlane(out p, tol * 10);
            if (c.Planar) { b.Faces[0].TryGetPlane(out p, tol * 10); c.P = p; }
            cutters.Add(c);
        }
        if (cutters.Count == 0) { Warn("No split surface: nothing recessed."); return; }
        // a recessed object is always rebuilt from its shape before any recess, with every split surface it has had (kept in
        // the object by earlier Bakes) plus the new ones - so recesses never stack, and crossings stay Depth deep
        if (before != null)
        {
            geo = before.DuplicateBrep(); geo.Faces.SplitKinkyFaces(); geo.MergeCoplanarFaces(tol); geo.Compact();
            closed = geo.IsSolid;
            if (closed && geo.SolidOrientation == BrepSolidOrientation.Inward) geo.Flip();
            Say(stored.Count == 0 && !string.IsNullOrEmpty(done), "Rebuilt from the shape before any recess, with " + cutters.Count + " split surface(s)" + (fromStore > 0 ? " (" + fromStore + " of them kept in the object from earlier Bakes)" : "")
                + (stored.Count == 0 && !string.IsNullOrEmpty(done) ? " - this object was recessed before its split surfaces were kept: give ALL its split surfaces in SplitSurfaces, or its earlier recesses are left out" : "") + ".");
        }

        var bb = geo.GetBoundingBox(true);
        double big = bb.Diagonal.Length * 2 + 10 * w;

        var cuts = new List<Brep>();
        var report = new List<string>();
        Brep outB = null;
        // an open surface: only each band is cut out, pushed in and walled - earlier recesses elsewhere stay as they are
        if (!closed)
        {
            outB = RecessOpen(geo, before, cutters, w / 2, dep, taper, big, tol, report, cuts);
            // where the surface folds across a recess, face-by-face floors leave a gap: then it is recessed through a
            // temporary solid (the surface thickened inward), exactly like a solid, and only its outer side is kept
            if (outB != null && Holes(outB, tol) > Holes(geo, tol))
            {
                var tmpCuts = new List<Brep>(); var tmpRep = new List<string>();
                var alt = OpenByTroughs(geo, cutters, w / 2, taper, dep, big, tol, tmpRep, tmpCuts);
                if (alt != null && Holes(alt, tol) <= Holes(geo, tol))
                {
                    outB = alt; cuts.Clear(); cuts.AddRange(tmpCuts);
                    report.Add("the surface folds across a recess: it was recessed through a temporary solid, so the fold stays closed");
                }
                else report.Add(Problem("WARNING: the recessed surface has " + (Holes(outB, tol) - Holes(geo, tol)) + " gap(s) where it folds across a recess" + (tmpRep.Count > 0 ? " (" + tmpRep.Last() + ")" : "")));
            }
            if (outB == null) { report.Add(Problem("(the band-by-band method failed - the whole-surface method was tried)")); cuts.Clear(); }
        }
        // a closed solid with sloped walls: cut as exact sloped troughs - one per flat product face and flat split face,
        // kept to that face's outline - so product edges and the split surface's own corners come out mitred
        if (outB == null && closed && taper > 0)
        {
            var troughs = new List<Brep>();
            var solid = SlopedSolid(geo, cutters, w / 2, taper, dep, big, tol, report, troughs);
            if (solid != null) { outB = solid; cuts.AddRange(troughs); sloped = true; }
            else report.Add(Problem("WallAngle: this recess has straight walls (see the line above)"));
        }
        if (outB == null && taper > 0 && !closed) report.Add(Problem("WallAngle: the sloped walls failed - this recess has straight walls"));
        if (outB == null)
        {
        // ---------- the body to cut, and the skin layer Depth deep under its outer side (reaching 1 mm outside) ----------
        Brep work, skin;
        if (closed)
        {
            work = geo;
            var inner = Offset(geo, -dep, tol);
            var outer = Offset(geo, mm, tol);
            if (inner == null || outer == null) { Warn("The " + dMm + " mm inward offset failed - the product is thinner than 2 x Depth somewhere, or has a detail smaller than that."); return; }
            if (BaseFace(geo, tol) != null)   // a flat base stays whole: the inner solid is pushed down through it
            {
                var down = ExtendDown(inner, bb.Min.Z - 3 * mm, tol);
                if (down != null) inner = down;
            }
            skin = Diff(outer, inner, tol);
            if (skin == null) { Warn("Making the " + dMm + " mm skin failed."); return; }
        }
        else
        {
            // an open surface is thickened inward into a temporary body; only its outer side is recessed and kept
            work = Thicken(geo, -(2 * dep + mm), tol);
            var under = Thicken(geo, -dep, tol);
            var over = Thicken(geo, mm, tol);
            if (work == null || under == null || over == null) { Warn("The surface could not be thickened by " + dMm + " mm - it may fold over itself within that distance."); return; }
            var u = Brep.CreateBooleanUnion(new[] { under, over }, tol);
            skin = u != null && u.Length == 1 && u[0].IsSolid ? u[0] : under;
        }

        // ---------- the recess along each split surface ----------
        for (int k = 0; k < cutters.Count; k++)
        {
            var c = cutters[k];
            var band = Band(c, w / 2, big, tol);
            if (band.Count == 0) { report.Add(Problem("surface " + (k + 1) + ": could not be thickened - give a plane or a smoother surface")); continue; }
            var lumps = new List<Brep>();
            foreach (var bd in band)
                foreach (var x in Brep.CreateBooleanIntersection(skin, bd, tol) ?? new Brep[0]) if (x.IsSolid) lumps.Add(x);
            if (c.Hole != null)   // a closed split brep: what lies more than half the width inside it is not recessed
            {
                var kept = new List<Brep>();
                foreach (var l in lumps)
                {
                    var d = Brep.CreateBooleanDifference(l, c.Hole, tol);
                    if (d != null && d.Length > 0) { kept.AddRange(d.Where(y => y.IsSolid)); continue; }
                    var vm = VolumeMassProperties.Compute(l);
                    if (vm == null || !c.Hole.IsPointInside(vm.Centroid, tol, false)) kept.Add(l);   // not touching the hole: wholly outside it
                }
                lumps = kept;
            }

            // a product face lying on a flat split surface keeps its skin: the recess runs along its edges only
            int onFace = 0;
            if (c.Planar)
                foreach (var f in geo.Faces)
                {
                    Plane fp;
                    if (!f.TryGetPlane(out fp, tol * 10) || Math.Abs(Math.Abs(fp.ZAxis * c.P.ZAxis) - 1) > 1e-6 || Math.Abs(c.P.DistanceTo(fp.Origin)) > tol * 10) continue;
                    onFace++;
                    var keep = new List<Brep>();
                    var fb = f.DuplicateFace(false);
                    foreach (var t in new[] { dep + mm, -(dep + mm) }) { var r = Thicken(fb, t, tol); if (r != null) keep.Add(r); }
                    var next = new List<Brep>();
                    foreach (var l in lumps)
                    {
                        var cur = new List<Brep> { l };
                        foreach (var kp in keep)
                        {
                            var nx = new List<Brep>();
                            foreach (var x in cur) { var d = Brep.CreateBooleanDifference(x, kp, tol); if (d == null) nx.Add(x); else nx.AddRange(d.Where(y => y.IsSolid)); }
                            cur = nx;
                        }
                        next.AddRange(cur);
                    }
                    lumps = next;
                }
            double v = lumps.Sum(x => Math.Abs(x.GetVolume()));
            double len = v / (w * (dep + mm));
            report.Add(string.Format("surface {0}: recess about {1:0} mm long{2}", k + 1, len / mm, onFace > 0 ? " - it lies on a product face, so the recess runs along that face's edges (on the product side only)" : ""));
            cuts.AddRange(lumps);
        }
        if (cuts.Count == 0) { Warn("No recess was made - do the surfaces cross the product?"); foreach (var l in report) Say(_problems.Contains(l), l); return; }

        var res = Brep.CreateBooleanDifference(new[] { work }, cuts, tol);
        if (res == null || res.Length == 0)
        {
            var cur = work;
            foreach (var c in cuts) { var d = Diff(cur, c, tol); if (d != null) cur = d; }
            res = new[] { cur };
        }
        var body = res.OrderByDescending(x => Math.Abs(x.GetVolume())).First();

        if (closed) outB = body;
        else
        {
            // keep the faces on the outer side - the original surface, the recess floor (Depth down) and the step walls: every
            // point of a kept face lies within Depth of the original surface (the temporary body's back and edge walls do not)
            var keepF = new List<Brep>();
            foreach (var f in body.Faces)
            {
                var fb = f.DuplicateFace(false);
                var meshes = Mesh.CreateFromBrep(fb, MeshingParameters.FastRenderMesh);
                double far = 0;
                foreach (var m in meshes ?? new Mesh[0])
                    foreach (var vtx in m.Vertices) { var p = (Point3d)vtx; far = Math.Max(far, geo.ClosestPoint(p).DistanceTo(p)); }
                if (meshes != null && meshes.Length > 0 && far <= dep + 20 * tol) keepF.Add(fb);
            }
            var j = Brep.JoinBreps(keepF, tol * 10);
            if (j == null || j.Length == 0) { Warn("The recessed surface could not be rebuilt."); return; }
            outB = j.OrderByDescending(x => x.GetArea()).First();
            if (j.Length > 1) report.Add(Problem(j.Length + " separate surface pieces came out - the largest is used"));
        }
        }
        // every face only as big as its own outline (a cut or tilted face keeps the long surface it was made from)
        outB.Faces.ShrinkFaces();
        foreach (var c in cuts) c?.Faces.ShrinkFaces();
        Recessed = outB;
        RecessParts = cuts;
        if (closed)
            Note(string.Format("RECESS {0} mm wide x {1} mm deep on {2} surface(s) | {3:0.000} L of material removed", wMm, dMm, cutters.Count, (geo.GetVolume() - outB.GetVolume()) * toM * toM * toM * 1000));
        else
            Note(string.Format("RECESS {0} mm wide x {1} mm deep pressed into the {2}surface on {3} split surface(s) | result: open, {4} faces{5}",
                wMm, dMm, geo.Faces.Count > 1 ? "poly" : "", cutters.Count, outB.Faces.Count, outward));
        if (taper > 0 && (!closed || sloped)) Note(string.Format("walls at {0} deg: {1:0.##} mm wide at the floor, {2:0.##} mm at the surface", aDeg, wMm, (w + 2 * taper) / mm));
        foreach (var l in report) Say(_problems.Contains(l), l);

        // ---------- Bake: the Rhino object is replaced by the result, as one undo step, and marked ----------
        if (!bake) { Note(srcObj != null ? "Preview only - press Bake to replace the Rhino object with this result." : "Product is not a Rhino object (internalised or made in Grasshopper) - Bake has nothing to replace."); return; }
        if (srcObj == null) { Warn("Bake: Product is not a Rhino object, so there is nothing to replace."); return; }
        string mark = string.Format("{0} x {1} mm{3} on {2} surface(s)", wMm, dMm, cutters.Count, aDeg > 0 ? ", walls " + aDeg + " deg" : "");
        uint undo = rdoc.BeginUndoRecord("Split Recess");
        try
        {
            bool ok = rdoc.Objects.Replace(refId, outB);
            var now = rdoc.Objects.FindId(refId);
            if (ok && now != null)
            {
                var attr = now.Attributes.Duplicate();
                attr.SetUserString("SplitRecess", mark);
                attr.SetUserString("SplitRecessVersion", Version);
                if (before == null) attr.UserDictionary.Set("SplitRecessOriginal", geo);   // the shape before any recess: GRP Mould builds the mould's back from it
                foreach (var key in attr.UserDictionary.Keys.Where(x => x.StartsWith("SplitRecessCutter")).ToList()) attr.UserDictionary.Remove(key);
                for (int i = 0; i < raw.Count; i++) attr.UserDictionary.Set("SplitRecessCutter" + i, raw[i]);   // every split surface, for the next rebuild
                rdoc.Objects.ModifyAttributes(now, attr, true);
                Note("BAKED: the Rhino object was replaced by the recessed product (" + mark + "). One Ctrl+Z in Rhino undoes it.");
            }
            else Warn("Bake: Rhino did not accept the replacement - the object is unchanged.");
        }
        finally { rdoc.EndUndoRecord(undo); rdoc.Views.Redraw(); }
    }

    // an open surface, all split surfaces at once: the surface is split along the two edges of every band (Width wide);
    // each piece inside any band is pushed Depth against the normal ONCE (so crossing recesses stay Depth deep), and a step
    // wall is made only where a pushed-in piece meets a piece that stays at the surface. A piece that an earlier recess
    // already put at depth is left as it is; an earlier step wall that now lies inside a band is removed.
    Brep RecessOpen(Brep geo, Brep before, List<Cutter> cutters, double half, double dep, double taper, double big, double tol, List<string> report, List<Brep> floors)
    {
        var reference = before ?? geo;   // the shape before any recess
        var edges = new List<Brep>();
        for (int k = 0; k < cutters.Count; k++)
        {
            var c = cutters[k];
            foreach (var t in taper > 0 ? new[] { half, -half, half + taper, -(half + taper) } : new[] { half, -half })
            {
                if (c.Planar)
                {
                    var pl = new Plane(c.P.Origin + c.P.ZAxis * t, c.P.XAxis, c.P.YAxis);
                    edges.Add(Brep.CreateFromSurface(new PlaneSurface(pl, new Interval(-big, big), new Interval(-big, big))));
                }
                else
                {
                    Brep[] bl, wl;
                    var r = Brep.CreateOffsetBrep(c.B, t, false, true, tol, out bl, out wl);
                    if (r != null && r.Length > 0) edges.AddRange(r);
                    else
                    {
                        int made = 0;   // a polysurface whose offset fails: each face offset on its own
                        foreach (var f in c.B.Faces) { var rf = Brep.CreateOffsetBrep(f.DuplicateFace(false), t, false, true, tol, out bl, out wl); if (rf != null && rf.Length > 0) { edges.AddRange(rf); made++; } }
                        if (made == 0) report.Add(Problem("surface " + (k + 1) + ": one edge of its band could not be made"));
                        else if (made < c.B.Faces.Count) report.Add(Problem("surface " + (k + 1) + ": the band edge was made on " + made + " of its " + c.B.Faces.Count + " faces"));
                    }
                }
            }
        }
        var split = geo.Split(edges, tol);
        if (split == null || split.Length < 2) { report.Add(Problem("no band crosses the surface - nothing recessed")); return geo; }
        // worked face by face: a piece may mix levels where an earlier recess runs through it
        var pieces = split.SelectMany(x => x.Faces.Select(f => f.DuplicateFace(false))).ToArray();

        // which pieces lie in a band, and which band(s)
        int n = pieces.Length;
        var inBand = new bool[n];
        var bandOf = new List<int>[n];
        var ringOf = new int[n];   // the split surface whose sloped wall this piece becomes (-1: none)
        var ringAll = new List<int>[n];   // every split surface whose sloped wall reaches this piece (2 at a corner)
        for (int i = 0; i < n; i++)
        {
            bandOf[i] = new List<int>(); ringOf[i] = -1; ringAll[i] = new List<int>(); double best = double.MaxValue;
            for (int k = 0; k < cutters.Count; k++)
            {
                double bd = BandDist(cutters[k], pieces[i], tol);
                if (bd < half) { inBand[i] = true; bandOf[i].Add(k); }
                else if (taper > 0 && bd < half + taper) { ringAll[i].Add(k); if (bd < best) { best = bd; ringOf[i] = k; } }
            }
        }

        var parts = new List<Brep>();
        var level = new List<Brep>();          // pieces staying at the surface (outside every band)
        var pushed = new List<Tuple<Brep, Brep>>();   // band piece, its floor
        var hit = new HashSet<int>();
        int dropped = 0, kept = 0, hips = 0;
        for (int i = 0; i < n; i++)
        {
            var p = pieces[i];
            if (!inBand[i] && ringOf[i] >= 0)   // between the floor edge and the wall's top edge: sloped down to the floor
            {
                // where two sloped walls cross (a corner), the piece is split along the line where both are equally deep
                // and each half slopes to its own split surface - a hip, so the two walls meet without a gap
                // a polysurface split surface counts face by face, so its walls also break at its own corners
                var bits = new List<Brep> { p };
                var near = new List<Cutter>();
                foreach (var k0 in ringAll[i]) near.AddRange(Facets(cutters[k0], p, half + taper, tol));
                for (int a = 0; a < near.Count; a++)
                    for (int b = a + 1; b < near.Count; b++)
                    {
                        var bis = Bisector(near[a], near[b], CentreOn(p));
                        if (!bis.IsValid) continue;
                        var cutB = Brep.CreateFromSurface(new PlaneSurface(bis, new Interval(-big, big), new Interval(-big, big)));
                        var nb = new List<Brep>();
                        foreach (var x in bits) { var sp = x.Split(cutB, tol); if (sp != null && sp.Length > 1) nb.AddRange(sp); else nb.Add(x); }
                        bits = nb;
                    }
                foreach (var x in bits)
                {
                    var q = CentreOn(x);
                    var sc = near.Count > 1 ? PickFacet(near, q) : near[0];
                    var wl2 = x.DuplicateBrep();
                    wl2.Faces.ShrinkFaces();   // only its own outline: tilting a whole untrimmed surface would stretch it metres long
                    if (!wl2.Transform(Slope(sc, x, half, taper, dep, tol))) { report.Add(Problem("a sloped wall piece could not be made")); return null; }
                    parts.Add(wl2); floors.Add(wl2); hit.Add(sc.Of);
                }
                if (bits.Count > 1) hips++;
                continue;
            }
            if (!inBand[i]) { parts.Add(p); level.Add(p); continue; }
            var dist = PointsOn(p).Select(q => reference.ClosestPoint(q).DistanceTo(q)).ToList();
            double dMin = dist.Count > 0 ? dist.Min() : 0, dMax = dist.Count > 0 ? dist.Max() : 0;
            if (dMin > 0.5 * dep) { parts.Add(p); kept++; continue; }   // already at depth from an earlier recess
            if (dMax > 0.5 * dep) { dropped++; continue; }              // an earlier step wall, now inside a band
            Brep[] bl, wl;
            var off = Brep.CreateOffsetBrep(p, -dep, false, false, tol, out bl, out wl);
            if (off == null || off.Length == 0) { report.Add(Problem("a band piece could not be pushed in by Depth")); return null; }
            parts.Add(off[0]); floors.Add(off[0]);
            pushed.Add(Tuple.Create(p, off[0]));
            foreach (var k in bandOf[i]) hit.Add(k);
        }

        // step walls: where a pushed-in piece meets a piece that stays at the surface
        var levelEdges = level.SelectMany(x => x.DuplicateNakedEdgeCurves(true, false)).ToList();
        var wallSide = new Dictionary<int, HashSet<int>>();
        foreach (var pf in pushed)
        {
            var bots = pf.Item2.DuplicateNakedEdgeCurves(true, false).ToList();
            foreach (var e in pf.Item1.DuplicateNakedEdgeCurves(true, false))
            {
                var mid = e.PointAt(e.Domain.Mid);
                bool shared = levelEdges.Any(le => { double tt; le.ClosestPoint(mid, out tt); return le.PointAt(tt).DistanceTo(mid) < tol * 10 && Math.Abs(le.GetLength() - e.GetLength()) < Math.Max(tol * 100, 0.01 * e.GetLength()); });
                if (!shared) continue;
                var o = bots.OrderBy(x => { double tt; x.ClosestPoint(mid, out tt); return x.PointAt(tt).DistanceTo(mid); }).FirstOrDefault();
                if (o == null) continue;
                var seg = o.DuplicateCurve();
                if (seg.PointAtStart.DistanceTo(e.PointAtStart) > seg.PointAtStart.DistanceTo(e.PointAtEnd)) seg.Reverse();
                var wall = Brep.CreateFromLoft(new[] { e, seg }, Point3d.Unset, Point3d.Unset, LoftType.Straight, false);
                if (wall != null) parts.AddRange(wall);
                // which side of which split surface this wall is on
                for (int k = 0; k < cutters.Count; k++)
                {
                    double d = SignedDist(cutters[k], mid, tol);
                    if (Math.Abs(Math.Abs(d) - half) < tol * 100) { if (!wallSide.ContainsKey(k)) wallSide[k] = new HashSet<int>(); wallSide[k].Add(Math.Sign(d)); }
                }
            }
        }
        var j = Brep.JoinBreps(parts, tol * 10);
        if (j == null || j.Length == 0) { report.Add(Problem("the pieces could not be joined")); return null; }
        var cur = j.OrderByDescending(x => x.GetArea()).First();
        cur.Faces.ShrinkFaces();
        if (j.Length > 1) report.Add(Problem(j.Length + " separate pieces came out - the largest is kept"));

        // a split line that is this surface's edge: what now reaches past that split surface is trimmed off,
        // so the edge lines up with the surface on the other side
        for (int k = 0; k < cutters.Count; k++)
        {
            var c = cutters[k];
            Curve[] lx; Point3d[] lp;
            double len = Rhino.Geometry.Intersect.Intersection.BrepBrep(geo, c.B, tol, out lx, out lp) && lx != null ? lx.Sum(x => x.GetLength()) : 0;
            // one side only: the split line lies on this surface's own open edge (measured), never for a closed split brep
            bool oneSide = false;
            if (hit.Contains(k) && !c.Solid && lx != null && lx.Length > 0)
            {
                var rim = Curve.JoinCurves(geo.DuplicateNakedEdgeCurves(true, false), tol * 10);
                var dd = new List<double>();
                foreach (var cv in lx) foreach (var t in cv.DivideByCount(8, false) ?? new double[0]) { var q = cv.PointAt(t); dd.Add(rim.Length == 0 ? double.MaxValue : rim.Min(r => { double tt; r.ClosestPoint(q, out tt); return r.PointAt(tt).DistanceTo(q); })); }
                dd.Sort();
                oneSide = dd.Count > 0 && dd[dd.Count / 2] < Math.Max(tol * 100, 0.5 * dep);
            }
            if (!hit.Contains(k)) { report.Add(Problem("surface " + (k + 1) + ": no part of the surface lies in its band (or it is already recessed there)")); continue; }
            if (oneSide)
            {
                var cutB = c.Planar ? Brep.CreateFromSurface(new PlaneSurface(c.P, new Interval(-big, big), new Interval(-big, big))) : c.B;
                double side = Math.Sign(MedianDist(c, cur, tol));
                var cs2 = cur.Split(cutB, tol);
                if (cs2 != null && cs2.Length > 1)
                {
                    var keepP = cs2.Where(x => MedianDist(c, x, tol) * side > 0).ToList();
                    var jj = keepP.Count > 0 ? Brep.JoinBreps(keepP, tol * 10) : null;
                    if (jj != null && jj.Length > 0) cur = jj.OrderByDescending(x => x.GetArea()).First();
                }
            }
            report.Add(string.Format("surface {0}: recess about {1:0} mm long{2}", k + 1, len / unit,
                oneSide ? " - on one side only: the split line is this surface's edge, so it gets its half of the band (the other half belongs to the surface on the other side)" : ""));
        }
        if (hips > 0) report.Add(hips + " corner(s) where two sloped walls meet were mitred (split on the diagonal)");
        if (kept > 0) report.Add(kept + " piece(s) already at depth from an earlier recess were left as they are");
        if (dropped > 0) report.Add(dropped + " earlier step wall(s) inside a new band were removed");
        return cur;
    }

    // a sloped wall: the piece between the floor's edge (Half from the split surface) and the wall's top edge (Half + Taper
    // away) tilted down - a point Half away goes down Depth, a point Half + Taper away stays, in between in proportion.
    // An affine map (exact for a flat piece and a flat split surface; a curved one is taken at the piece's centre)
    Transform Slope(Cutter c, Brep p, double half, double taper, double dep, double tol)
    {
        var q = CentreOn(p);
        var face = p.Faces[0]; double u, v; face.ClosestPoint(q, out u, out v);
        var n = face.NormalAt(u, v); n.Unitize();
        Point3d o; Vector3d cn;
        if (c.Planar) { o = c.P.Origin; cn = c.P.ZAxis; }
        else { ComponentIndex ci; double s1, t1; c.B.ClosestPoint(q, out o, out ci, out s1, out t1, 0, out cn); }
        cn.Unitize();
        double sgn = Math.Sign((q - o) * cn); if (sgn == 0) sgn = 1;
        double k = dep * sgn / taper;   // p' = p - n * dep * (half + taper - sgn * cn.(p - o)) / taper
        var tr = Transform.Identity;
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) tr[i, j] += k * n[i] * cn[j];
        double off = -dep * (half + taper) / taper - k * (cn * (Vector3d)o);
        for (int i = 0; i < 3; i++) tr[i, 3] = n[i] * off;
        return tr;
    }

    // the faces of a split surface within reach of a piece, each as a split surface of its own (a single face: itself)
    List<Cutter> Facets(Cutter c, Brep p, double reach, double tol)
    {
        var res = new List<Cutter>();
        if (c.B.Faces.Count > 1)
        {
            var pts = PointsOn(p);
            foreach (var f in c.B.Faces)
            {
                var fb = f.DuplicateFace(false);
                if (!pts.Any(q => fb.ClosestPoint(q).DistanceTo(q) < reach + 10 * tol)) continue;
                Plane pl; bool flat = f.TryGetPlane(out pl, tol * 10);
                res.Add(new Cutter { B = fb, Planar = flat, P = pl, Of = c.Of });
            }
        }
        if (res.Count == 0) res.Add(c);
        return res;
    }

    // a closed solid recessed with sloped walls. Each flat face of a split surface is bounded at its neighbours by the plane
    // halving the angle at their shared edge; each flat product face (not the base) gets, for every split face crossing it,
    // a trough: Half + Taper wide at the surface, Half wide at Depth, kept to the face's outline. All are cut at once.
    Brep SlopedSolid(Brep geo, List<Cutter> cutters, double half, double taper, double dep, double big, double tol, List<string> report, List<Brep> cuts, Func<BrepFace, bool> use = null)
    {
        var facets = new List<Tuple<Plane, List<Plane>>>();   // split face plane, the half-spaces it is kept to (front side)
        foreach (var c in cutters)
        {
            if (c.Solid) { report.Add(Problem("WallAngle: a closed split brep cannot get sloped walls on a solid")); return null; }
            var pls = new List<Plane>();
            foreach (var f in c.B.Faces) { Plane p; if (!f.TryGetPlane(out p, tol * 10)) { report.Add(Problem("WallAngle: sloped walls on a solid need flat split faces")); return null; } pls.Add(p); }
            for (int i = 0; i < c.B.Faces.Count; i++)
            {
                var bounds = new List<Plane>();
                var ci = AreaMassProperties.Compute(c.B.Faces[i].DuplicateFace(false)).Centroid;
                foreach (int ei in c.B.Faces[i].AdjacentEdges())
                {
                    var e = c.B.Edges[ei];
                    var other = e.AdjacentFaces().Where(x => x != i).ToList();
                    if (other.Count == 0) continue;
                    var cj = AreaMassProperties.Compute(c.B.Faces[other[0]].DuplicateFace(false)).Centroid;
                    var ed = e.PointAtEnd - e.PointAtStart; ed.Unitize();
                    var mid = e.PointAt(e.Domain.Mid);
                    var ui = ci - mid; ui -= ed * (ui * ed); ui.Unitize();
                    var uj = cj - mid; uj -= ed * (uj * ed); uj.Unitize();
                    var nb = Vector3d.CrossProduct(ed, ui + uj);
                    if (nb.Length < 1e-9) continue;
                    nb.Unitize(); if (nb * ui < 0) nb = -nb;
                    bounds.Add(new Plane(mid, nb));
                }
                facets.Add(Tuple.Create(pls[i], bounds));
            }
        }
        Brep Prism2(Curve cv, Vector3d dir)
        {
            var side = Brep.CreateFromSurface(Surface.CreateExtrusion(cv, dir));
            side?.Faces.SplitKinkyFaces();   // one flat face per side of the profile, never one kinked face
            var b = side?.CapPlanarHoles(tol);
            if (b != null && b.SolidOrientation == BrepSolidOrientation.Inward) b.Flip();
            return b != null && b.IsSolid ? b : null;
        }
        Brep Keep(Brep x, Plane side)   // x on the front side of a plane
        {
            var hs = new Box(new Plane(side.Origin, side.Normal), new Interval(-big, big), new Interval(-big, big), new Interval(0, big)).ToBrep();
            var r = Brep.CreateBooleanIntersection(x, hs, tol);
            return r == null || r.Length == 0 ? null : r.OrderByDescending(y => Math.Abs(y.GetVolume())).First();
        }
        var bf = BaseFace(geo, tol);
        var troughs = new List<Brep>();
        double up = 1 * unit;   // the trough reaches 1 mm above the surface, so it cuts cleanly
        foreach (var F in geo.Faces)
        {
            if (use != null ? !use(F) : (bf != null && F.FaceIndex == bf.FaceIndex)) continue;   // the flat base stays whole
            Plane pf;
            if (!F.TryGetPlane(out pf, tol * 10)) { report.Add(Problem("WallAngle: sloped walls on a solid need flat product faces (face " + F.FaceIndex + " is curved)")); return null; }
            var fb = F.DuplicateFace(false);
            var amp = AreaMassProperties.Compute(fb);
            double fu, fv; F.ClosestPoint(amp.Centroid, out fu, out fv);
            var nF = F.NormalAt(fu, fv); nF.Unitize();   // outward
            // the face's outline, from 1 mm above it to Depth under it
            var outer = Curve.JoinCurves(F.OuterLoop.Trims.Where(t => t.Edge != null).Select(t => t.Edge.DuplicateCurve()), tol * 10).FirstOrDefault(x => x.IsClosed);
            if (outer == null) continue;
            var oc = outer.DuplicateCurve(); oc.Translate(nF * up);
            var col = Prism2(oc, -nF * (dep + up));
            if (col == null) continue;
            foreach (var lp in F.Loops)
            {
                if (lp.LoopType != BrepLoopType.Inner) continue;
                var ic = Curve.JoinCurves(lp.Trims.Where(t => t.Edge != null).Select(t => t.Edge.DuplicateCurve()), tol * 10).FirstOrDefault(x => x.IsClosed);
                if (ic == null) continue;
                ic.Translate(nF * up);
                var hole = Prism2(ic, -nF * (dep + up));
                if (hole != null) { var dd = Diff(col, hole, tol); if (dd != null) col = dd; }
            }
            var colBox = col.GetBoundingBox(true);
            foreach (var fc in facets)
            {
                var nc = fc.Item1.ZAxis; nc.Unitize();
                if (Math.Abs(nF * nc) > 1 - 1e-6) continue;   // a product face parallel to the split face: its edges get the recess
                Line ln;
                if (!Rhino.Geometry.Intersect.Intersection.PlanePlane(new Plane(F.PointAt(fu, fv), nF), fc.Item1, out ln)) continue;
                var L = ln.Direction; L.Unitize();
                var e2 = Vector3d.CrossProduct(L, nF); e2.Unitize();
                double k1 = nc * e2, k2 = nc * nF;
                if (Math.Abs(k1) < 1e-9) continue;
                var o = ln.ClosestPoint(F.PointAt(fu, fv), false);
                Point3d At(double bh, double sg) { double W = half + taper * (1 + bh / dep); return o + e2 * ((sg * W - bh * k2) / k1) + nF * bh; }
                var prof = new Polyline { At(up, 1), At(up, -1), At(-dep, -1), At(-dep, 1), At(up, 1) };
                // quick reject: is the face's column near this split face at all?
                double reach = half + taper * 2 + colBox.Diagonal.Length;
                if (Math.Abs(fc.Item1.DistanceTo(colBox.Center)) > reach) continue;
                var pc = prof.ToPolylineCurve(); pc.Translate(-L * big);
                var tr = Prism2(pc, L * (2 * big));
                if (tr == null) continue;
                foreach (var bd in fc.Item2) { if (tr == null) break; tr = Keep(tr, bd); }
                if (tr == null || !BoundingBox.Intersection(tr.GetBoundingBox(true), colBox).IsValid) continue;
                var g = Brep.CreateBooleanIntersection(tr, col, tol);
                if (g != null) troughs.AddRange(g.Where(x => x.IsSolid && Math.Abs(x.GetVolume()) > 1e-9));
            }
        }
        if (troughs.Count == 0) { report.Add(Problem("WallAngle: no split face crosses the product")); return null; }
        // all at once; troughs that overlap (crossing recesses) joined first; else one by one
        Brep body = null;
        var res = Brep.CreateBooleanDifference(new[] { geo }, troughs, tol);
        if (res != null && res.Length > 0) body = res.OrderByDescending(x => Math.Abs(x.GetVolume())).First();
        if (body == null || !body.IsSolid)
        {
            var un = Brep.CreateBooleanUnion(troughs, tol);
            if (un != null && un.Length > 0) { res = Brep.CreateBooleanDifference(new[] { geo }, un, tol); if (res != null && res.Length > 0) body = res.OrderByDescending(x => Math.Abs(x.GetVolume())).First(); }
        }
        if (body == null || !body.IsSolid)
        {
            body = geo;
            foreach (var t in troughs) { var dd = Diff(body, t, tol); if (dd != null && dd.IsSolid) body = dd; }
            if (Math.Abs(body.GetVolume() - geo.GetVolume()) < 1e-9) body = null;
        }
        if (body == null) { report.Add(Problem("WallAngle: cutting the sloped troughs failed")); return null; }
        if (!body.IsSolid) { report.Add(Problem("WallAngle: the sloped recess did not come out as a closed solid")); return null; }
        body.Faces.SplitKinkyFaces(); body.MergeCoplanarFaces(tol); body.Compact();
        foreach (var t in troughs) { var m = Brep.CreateBooleanIntersection(t, geo, tol); if (m != null) cuts.AddRange(m); }
        report.Add(troughs.Count + " sloped trough(s) cut, mitred at the product's edges and the split surface's corners");
        return body;
    }

    // open edge loops of a brep (a surface's own outline counts too)
    int Holes(Brep b, double tol)
    {
        var nk = b.DuplicateNakedEdgeCurves(true, false);
        return nk == null || nk.Length == 0 ? 0 : Curve.JoinCurves(nk, tol * 10).Length;
    }

    // an open surface recessed through a temporary solid: thickened inward, troughs cut on its outer faces only, then the
    // faces within Depth of the original surface kept (the original side, the recess floors and walls)
    Brep OpenByTroughs(Brep geo, List<Cutter> cutters, double half, double taper, double dep, double big, double tol, List<string> report, List<Brep> cuts)
    {
        var work = Thicken(geo, -(2 * dep + unit), tol);
        if (work == null) { report.Add(Problem("the surface could not be thickened")); return null; }
        bool OnSkin(BrepFace f)
        {
            var fb = f.DuplicateFace(false); var a = AreaMassProperties.Compute(fb);
            if (a == null) return false;
            var q = fb.ClosestPoint(a.Centroid);
            return geo.ClosestPoint(q).DistanceTo(q) < 10 * tol;
        }
        var tmp = new List<Brep>();
        var body = SlopedSolid(work, cutters, half, taper, dep, big, tol, report, tmp, OnSkin);
        if (body == null) return null;
        var keepF = new List<Brep>();
        foreach (var f in body.Faces)
        {
            var fb = f.DuplicateFace(false);
            var meshes = Mesh.CreateFromBrep(fb, MeshingParameters.FastRenderMesh);
            double far = 0;
            foreach (var m in meshes ?? new Mesh[0]) foreach (var v in m.Vertices) { var p = (Point3d)v; far = Math.Max(far, geo.ClosestPoint(p).DistanceTo(p)); }
            if (meshes != null && meshes.Length > 0 && far <= dep + 20 * tol) keepF.Add(fb);
        }
        var j = Brep.JoinBreps(keepF, tol * 10);
        if (j == null || j.Length == 0) { report.Add(Problem("the recessed surface could not be rebuilt")); return null; }
        cuts.AddRange(tmp);
        return j.OrderByDescending(x => x.GetArea()).First();
    }

    // which split surface (or face of one) a sloped wall piece at q follows. Two faces of ONE polysurface: its band edges
    // are offset with sharp corners, so on the outside of a bend the wall follows the FARTHER face, on the inside the
    // nearer one. Separate split surfaces: their recesses add up, so the nearer one wins.
    Cutter PickFacet(List<Cutter> near, Point3d q)
    {
        double PlaneDist(Cutter c) { Point3d o; Vector3d n; Flat(c, q, out o, out n); return Math.Abs((q - o) * n); }
        var reps = new List<Cutter>();
        foreach (var g in near.GroupBy(c => c.Of))
        {
            var fs = g.ToList();
            if (fs.Count == 1) { reps.Add(fs[0]); continue; }
            if (fs.Count > 2) { reps.Add(fs.OrderBy(c => c.B.ClosestPoint(q).DistanceTo(q)).First()); continue; }
            var a = fs[0]; var b = fs[1];
            Point3d oa; Vector3d na; Flat(a, q, out oa, out na);
            var amp = AreaMassProperties.Compute(b.B);
            var cb = amp != null ? amp.Centroid : b.B.GetBoundingBox(true).Center;
            bool convex = Math.Sign((cb - oa) * na) != Math.Sign((q - oa) * na);   // b bends away from q's side of a
            double da = PlaneDist(a), db = PlaneDist(b);
            reps.Add(convex ? (da > db ? a : b) : (da < db ? a : b));
        }
        return reps.OrderBy(c => PlaneDist(c)).First();
    }

    // the plane where two split surfaces are equally far (each taken flat at q, on q's side): the diagonal of a corner
    Plane Bisector(Cutter c1, Cutter c2, Point3d q)
    {
        Point3d o1, o2; Vector3d n1, n2;
        Flat(c1, q, out o1, out n1); Flat(c2, q, out o2, out n2);
        double s1 = Math.Sign((q - o1) * n1), s2 = Math.Sign((q - o2) * n2);
        if (s1 == 0) s1 = 1; if (s2 == 0) s2 = 1;
        var m = s1 * n1 - s2 * n2;   // s1 n1.(p - o1) = s2 n2.(p - o2)
        if (m.Length < 1e-6) return Plane.Unset;   // parallel split surfaces: no corner
        double rhs = s1 * (n1 * (Vector3d)o1) - s2 * (n2 * (Vector3d)o2);
        double ml = m.Length; m.Unitize();
        return new Plane(q - m * (((Vector3d)q * (m * ml)) - rhs) / ml, m);
    }

    // a split surface taken flat at the point nearest q
    void Flat(Cutter c, Point3d q, out Point3d o, out Vector3d n)
    {
        if (c.Planar) { o = c.P.Origin; n = c.P.ZAxis; }
        else { ComponentIndex ci; double s1, t1; c.B.ClosestPoint(q, out o, out ci, out s1, out t1, 0, out n); }
        n.Unitize();
    }

    // how far a piece lies from a split surface: the area-weighted median over its faces' centres (each centre taken on the
    // face itself) - robust for strips that wrap round corners
    double BandDist(Cutter c, Brep p, double tol)
    {
        var dl = new List<Tuple<double, double>>();
        foreach (var f in p.Faces)
        {
            var fb = f.DuplicateFace(false);
            var amp = AreaMassProperties.Compute(fb);
            if (amp == null) continue;
            var q = fb.ClosestPoint(amp.Centroid);
            dl.Add(Tuple.Create(Math.Abs(SignedDist(c, q, tol)), amp.Area));
        }
        if (dl.Count == 0) return double.MaxValue;
        dl = dl.OrderBy(x => x.Item1).ToList();
        double tot = dl.Sum(x => x.Item2), acc = 0;
        foreach (var x in dl) { acc += x.Item2; if (acc >= tot / 2) return x.Item1; }
        return dl.Last().Item1;
    }

    // an untrimmed single surface extended by len past each of its edges (a closed direction, or a trimmed surface or a
    // polysurface, stays as it is)
    Brep ExtendSurface(Brep b, double len)
    {
        if (b.Faces.Count != 1 || !b.Faces[0].IsSurface) return b;
        bool rev = b.Faces[0].OrientationIsReversed;
        Surface s = b.Faces[0].UnderlyingSurface().ToNurbsSurface();
        if (s.IsClosed(0) || s.IsClosed(1)) return b;   // a surface closed on itself (a tube) is left as it is
        foreach (var side in new[] { IsoStatus.West, IsoStatus.East, IsoStatus.South, IsoStatus.North })
        {
            var e = s.Extend(side, len, true);
            if (e != null) s = e;
        }
        var r = Brep.CreateFromSurface(s);
        if (r == null) return b;
        if (rev) r.Flip();
        return r;
    }

    // points really on a brep (its render-mesh vertices - trims respected)
    List<Point3d> PointsOn(Brep b)
    {
        var pts = new List<Point3d>();
        foreach (var m in Mesh.CreateFromBrep(b, MeshingParameters.FastRenderMesh) ?? new Mesh[0])
            foreach (var v in m.Vertices) pts.Add(v);
        return pts;
    }

    // the point of a brep nearest its area centroid - on the brep itself, trims respected
    Point3d CentreOn(Brep b)
    {
        var amp = AreaMassProperties.Compute(b);
        if (amp == null) return PointOn(b);
        return b.ClosestPoint(amp.Centroid);
    }

    // the median signed distance of a brep from a split surface
    double MedianDist(Cutter c, Brep b, double tol)
    {
        var d = PointsOn(b).Select(p => SignedDist(c, p, tol)).OrderBy(x => x).ToList();
        return d.Count == 0 ? double.MaxValue : d[d.Count / 2];
    }

    // the range of signed distances of a brep from a split surface
    void DistRange(Cutter c, Brep b, double tol, out double min, out double max)
    {
        var d = PointsOn(b).Select(p => SignedDist(c, p, tol)).ToList();
        min = d.Count == 0 ? 0 : d.Min(); max = d.Count == 0 ? 0 : d.Max();
    }

    // a point on a brep (on its largest face)
    Point3d PointOn(Brep b)
    {
        var f = b.Faces.OrderByDescending(x => { var a = AreaMassProperties.Compute(x.DuplicateFace(false)); return a == null ? 0 : a.Area; }).First();
        var amp = AreaMassProperties.Compute(f.DuplicateFace(false));
        double u, v;
        f.ClosestPoint(amp != null ? amp.Centroid : f.PointAt(f.Domain(0).Mid, f.Domain(1).Mid), out u, out v);
        return f.PointAt(u, v);
    }

    // signed distance from a split surface (+ on its normal side)
    double SignedDist(Cutter c, Point3d p, double tol)
    {
        if (c.Planar) return c.P.DistanceTo(p);
        Point3d q; ComponentIndex ci; double s, t; Vector3d n;
        c.B.ClosestPoint(p, out q, out ci, out s, out t, 0, out n);
        return (p - q) * n;
    }

    // true when the object already has its recess along this split surface: where the surface crosses it, the object
    // lies about Depth below its shape before any recess
    bool AlreadyRecessed(Brep geo, Brep before, Brep cutter, double dep, double tol)
    {
        // where the split surface crosses the shape before any recess, the object now lies about Depth away
        Curve[] xc; Point3d[] xp;
        if (!Rhino.Geometry.Intersect.Intersection.BrepBrep(before, cutter, tol, out xc, out xp) || xc == null || xc.Length == 0) return false;
        var d = new List<double>();
        foreach (var cv in xc)
            foreach (var t in cv.DivideByCount(8, false) ?? new double[0]) { var p = cv.PointAt(t); d.Add(geo.ClosestPoint(p).DistanceTo(p)); }
        if (d.Count == 0) return false;
        d.Sort();
        return d[d.Count / 2] > 0.5 * dep;
    }

    // the same split surface given twice (same size and place)
    bool SameBrep(Brep a, Brep b, double tol)
    {
        var x = a.GetBoundingBox(true); var y = b.GetBoundingBox(true);
        return x.Min.DistanceTo(y.Min) < tol * 10 && x.Max.DistanceTo(y.Max) < tol * 10 && Math.Abs(a.GetArea() - b.GetArea()) <= 1e-3 * Math.Max(a.GetArea(), b.GetArea());
    }

    // any surface-like geometry as a Brep
    Brep ToBrep(GeometryBase g)
    {
        if (g is Brep b) return b.DuplicateBrep();
        if (g is Extrusion e) return e.ToBrep(true);
        if (g is Surface s) return Brep.CreateFromSurface(s);
        if (g is SubD sd) return sd.ToBrep(SubDToBrepOptions.Default);
        if (g is Mesh m) return Brep.CreateFromMesh(m, true);
        return null;
    }

    // an open surface is always recessed against its normal (Dir in Rhino flips the side)
    string OrientOpen(Brep b, double tol)
    {
        return " (recessed against the surface normal - flip the surface with Dir in Rhino to recess the other side)";
    }

    // the band Width wide around a split surface
    List<Brep> Band(Cutter c, double half, double big, double tol)
    {
        var res = new List<Brep>();
        if (c.Planar) { res.Add(new Box(c.P, new Interval(-big, big), new Interval(-big, big), new Interval(-half, half)).ToBrep()); return res; }
        if (c.Solid)
        {
            // a closed brep: the band is its offset out by half the width, less its offset in (Hole, taken away after the cut)
            var outer = Offset(c.B, half, tol); var inner = Offset(c.B, -half, tol);
            if (outer != null) { c.Hole = inner; res.Add(outer); return res; }
        }
        // an open brep (or a closed one whose offsets failed): its skin thickened half the width to each side
        foreach (var t in new[] { half, -half }) { var r = Thicken(c.B, t, tol); if (r != null) res.Add(r); }
        return res;
    }

    // an open surface or polysurface thickened into a solid by d along its normals (d < 0: against them)
    Brep Thicken(Brep b, double d, double tol)
    {
        foreach (var extend in new[] { true, false })
        {
            Brep[] bl, wl;
            var r = Brep.CreateOffsetBrep(b, d, true, extend, tol, out bl, out wl);
            if (r == null || r.Length == 0 || !r[0].IsSolid) continue;
            var o = r[0];
            if (o.SolidOrientation == BrepSolidOrientation.Inward) o.Flip();
            return o;
        }
        return null;
    }

    IEnumerable<object> AsList(object o)
    {
        if (o == null) yield break;
        if (o is System.Collections.IEnumerable en && !(o is string)) { foreach (var x in en) yield return x; }
        else yield return o;
    }

    Brep Offset(Brep b, double d, double tol)
    {
        foreach (var extend in new[] { true, false })
        {
            Brep[] bl, wl;
            var r = Brep.CreateOffsetBrep(b, d, false, extend, tol, out bl, out wl);
            if (r == null || r.Length == 0 || !r[0].IsSolid) continue;
            var o = r[0]; o.MergeCoplanarFaces(tol); o.Compact();
            return o;
        }
        return null;
    }

    Brep Diff(Brep a, Brep b, double tol)
    {
        if (a == null || b == null) return null;
        var r = Brep.CreateBooleanDifference(a, b, tol);
        if (r == null || r.Length == 0) return null;
        return r.OrderByDescending(x => x.IsSolid ? Math.Abs(x.GetVolume()) : 0).First();
    }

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

    // b pushed down to zFrom below its flat base (its base outline extruded and unioned)
    Brep ExtendDown(Brep b, double zFrom, double tol)
    {
        var fc = BaseFace(b, tol);
        if (fc == null) return null;
        var segs = fc.OuterLoop.Trims.Where(tr => tr.Edge != null && tr.TrimType != BrepTrimType.Seam && tr.TrimType != BrepTrimType.Singular).Select(tr => tr.Edge.DuplicateCurve());
        var loop = Curve.JoinCurves(segs, tol * 10).Where(cv => cv.IsClosed).OrderByDescending(cv => cv.GetLength()).FirstOrDefault();
        if (loop == null) return null;
        double zb = fc.GetBoundingBox(true).Min.Z;
        var cc = loop.DuplicateCurve(); cc.Translate(0, 0, zFrom - zb);
        var prism = Brep.CreateFromSurface(Surface.CreateExtrusion(cc, new Vector3d(0, 0, (zb - zFrom) + 0.5 * unit)))?.CapPlanarHoles(tol);
        if (prism == null) return null;
        if (prism.SolidOrientation == BrepSolidOrientation.Inward) prism.Flip();
        var r = Brep.CreateBooleanUnion(new[] { b, prism }, tol);
        return (r != null && r.Length == 1 && r[0].IsSolid) ? r[0] : null;
    }

    double Num(object o, double def)
    {
        double v;
        if (o != null && GH_Convert.ToDouble(o, out v, GH_Conversion.Both)) return v;
        return def;
    }

    #region Messages
    // Print() is not used: problems show as a warning on the component, results as a remark.
    private readonly HashSet<string> _problems = new HashSet<string>();   // report lines that are problems

    private void Warn(string text) { Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, text); }
    private void Note(string text) { Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, text); }
    private void Say(bool problem, string text) { if (problem) Warn(text); else Note(text); }

    // marks a report line as a problem; the text itself is unchanged
    private string Problem(string text) { _problems.Add(text); return text; }
    #endregion

    #region Metadata and tooltips
    private void SetMetadata()
    {
        if (Component == null || !PinsChanged()) return;

        Component.Name = "SplitRecess";
        Component.NickName = "SplitRecess";
        Component.Description =
            "Cuts a recess (Width x Depth) into a surface, polysurface or solid along every line where a split " +
            "surface crosses it, with straight or sloped walls. Bake replaces the Rhino object. Rajeev Pulari, v" + Version + ".";

        var ins = Component.Params.Input;
        SetTip(ins, "Product", "The product: a surface, polysurface, closed solid or extrusion. One product at a time - Bake replaces the Rhino object it references. Object, item access.");
        SetTip(ins, "SplitSurfaces", "Split surfaces: surfaces, polysurfaces, breps, extrusions, SubDs or meshes, open or closed. The recess follows each line where they cross the product. Object, list access.");
        SetTip(ins, "Width", "Recess width at the floor in mm, half on each side of the split surface. Default 50. Object (number), item access.");
        SetTip(ins, "Depth", "Recess depth in mm, against the product's surface normal. Default 3. Object (number), item access.");
        SetTip(ins, "WallAngle", "Wall angle in degrees from the surface normal, 0 to 80. 0 = straight walls. The opening is Width + 2 x Depth x tan(WallAngle). Default 0. Object (number), item access.");
        SetTip(ins, "Bake", "Connect a Button. On press: REPLACES the referenced Rhino object with the result (one Ctrl+Z in Rhino undoes it). Object (true/false), item access.");

        var outs = Component.Params.Output;
        SetTip(outs, "Recessed", "The product with the recesses. Without a valid recess, the product as it came in. Object.");
        SetTip(outs, "RecessParts", "The material cut away (solid), or the recess floor and wall pieces (surface), to check. Object.");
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
