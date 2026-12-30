/*
  Author: Rajeev Pulari + Assistant
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-11)
  Component: PolylinePlus

  Description:
    Creates joined curves (polyline + arc segments) branch-wise.
    • If arc ranges are given (ArcStartIndices, ArcEndIndices) → arcs are fitted.
    • Otherwise → pure polyline.
    • Optionally closes the curve based on the 'Close' boolean.
    • Preserves input tree structure of Points.
*/

using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;
using Grasshopper;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    // Inputs:
    //   Points         - points, tree access: one curve is made per branch
    //   ArcStartIndices - point index where each arc starts (same for every branch)
    //   ArcEndIndices   - point index where each arc ends, paired with ArcStartIndices
    //   Close       - true: close the curve back to the first point
    // Output:
    //   Curve         - one joined curve per branch (null for branches with < 2 points)
    private void RunScript(
		DataTree<Point3d> Points,
		List<int> ArcStartIndices,
		List<int> ArcEndIndices,
		bool Close,
		ref object Curve)
    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        // 1. Set Component Metadata (Rhino 8 Native)
        this.Component.Message = "PolylinePlus v0.0.1";
        this.Component.NickName = "PolylinePlus";
        this.Component.Name = "PolylinePlus";
        this.Component.Description = "Draws one joined curve through points, with arcs between the point numbers you choose.";

        // 2. Setup & Output Initialization
        double tol = RhinoDoc.ActiveDoc?.ModelAbsoluteTolerance ?? 0.001;
        var resultTree = new DataTree<object>();

        try
        {
            if (Points == null || Points.BranchCount == 0)
            {
                // Warning balloon + empty tree. Before, the text
                // "⚠ Empty input Points tree." was sent out as if it were
                // a curve, which breaks anything downstream.
                this.Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Empty input Points tree.");
                Curve = resultTree;
                return;
            }

            // Collect arc ranges into a modern C# tuple list
            var arcRanges = new List<(int start, int end)>();
            if (ArcStartIndices != null && ArcEndIndices != null)
            {
                if (ArcStartIndices.Count == ArcEndIndices.Count)
                {
                    for (int j = 0; j < ArcStartIndices.Count; j++)
                        arcRanges.Add((ArcStartIndices[j], ArcEndIndices[j]));
                }
                else
                {
                    // Before: all arcs were silently dropped
                    this.Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                        "ArcStartIndices and ArcEndIndices have different counts - no arcs made.");
                }
            }

            // 3. Process each branch independently
            for (int b = 0; b < Points.BranchCount; b++)
            {
                GH_Path path = Points.Path(b);
                List<Point3d> pts = Points.Branch(b);

                if (pts == null || pts.Count < 2)
                {
                    resultTree.Add(null, path);
                    continue;
                }

                var segments = new List<Rhino.Geometry.Curve>();
                int i = 0;

                while (i < pts.Count - 1)
                {
                    bool isArc = false;
                    int arcEnd = -1;

                    // Detect arc start using tuple decomposition
                    foreach (var (rStart, rEnd) in arcRanges)
                    {
                        if (i == rStart)
                        {
                            isArc = true;
                            arcEnd = rEnd;
                            break;
                        }
                    }

                    if (isArc && arcEnd > i + 1 && arcEnd < pts.Count)
                    {
                        // Construct Arc through start, a middle point and end.
                        // The middle point is the one halfway through the
                        // range (was always pts[i + 1]). For points on a true
                        // arc it's the same arc; for long ranges it's far
                        // better conditioned than a point right next to the
                        // start, and the arc follows the points more closely.
                        Point3d p0 = pts[i];
                        Point3d pm = pts[(i + arcEnd) / 2];
                        Point3d p2 = pts[arcEnd];
                        bool ok = false;

                        try
                        {
                            Arc arc = new Arc(p0, pm, p2);
                            if (arc.IsValid)
                            {
                                segments.Add(arc.ToNurbsCurve());
                                ok = true;
                            }
                        }
                        catch { /* Fallback to line */ }

                        if (!ok) AddLine(segments, p0, p2, tol);

                        i = arcEnd;
                    }
                    else
                    {
                        // Construct Line Segment
                        AddLine(segments, pts[i], pts[i + 1], tol);
                        i += 1;
                    }
                }

                // Append closing segment if Close is true and start/end points don't already match
                if (Close)
                {
                    Point3d firstPt = pts[0];
                    Point3d lastPt = pts[pts.Count - 1];

                    if (firstPt.DistanceTo(lastPt) > tol)
                    {
                        AddLine(segments, lastPt, firstPt, tol);
                    }
                }

                if (segments.Count == 0)
                {
                    resultTree.Add(null, path);
                    continue;
                }

                // Join segments back into a single curve per branch
                Rhino.Geometry.Curve[] joined = Rhino.Geometry.Curve.JoinCurves(segments, tol);
                if (joined != null && joined.Length > 0)
                {
                    if (joined.Length > 1)
                        this.Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                            "Branch " + path + ": segments did not join into one curve; only the first piece is output.");
                    resultTree.Add(joined[0], path);
                }
                else
                {
                    resultTree.Add(null, path);
                }
            }
        }
        catch (Exception ex)
        {
            // Red balloon on the component, not only the output window
            this.Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Error in PolylinePlus: " + ex.Message);
        }

        // 4. Final Assignment
        Curve = resultTree;
    }

    // Adds a straight segment, skipping zero-length ones. Before, two
    // identical points in a row made Line.ToNurbsCurve() return null; the
    // null went into JoinCurves, which threw -- and that error wiped out the
    // curves of every branch after it, not just the one with the duplicate.
    private void AddLine(List<Rhino.Geometry.Curve> segments, Point3d a, Point3d b, double tol)
    {
        if (a.DistanceTo(b) <= tol) return;
        Rhino.Geometry.Curve c = new Line(a, b).ToNurbsCurve();
        if (c != null) segments.Add(c);
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Points", "The points, in order. One curve per branch. Tree access.");
    TipPin(Component.Params.Input, "ArcStartIndices", "Point number where each arc starts (0 = first point). List access.");
    TipPin(Component.Params.Input, "ArcEndIndices", "Point number where each arc ends — paired with ArcStartIndices (1st start ↔ 1st end …). List access.");
    TipPin(Component.Params.Input, "Close", "True → adds a straight segment back to the first point. Item access.");
    TipPin(Component.Params.Output, "Curve", "One joined curve per branch, same branch paths as Points.");
  }

  // Match pins by Name (the script variable), fall back to NickName.
  // Only NickName/Description are changed - never Name.
  private void TipPin(System.Collections.Generic.IList<Grasshopper.Kernel.IGH_Param> ps, string name, string tip)
  {
    if (ps == null) return;
    Grasshopper.Kernel.IGH_Param hit = null;
    foreach (Grasshopper.Kernel.IGH_Param p in ps)
      if (string.Equals(p.Name, name, System.StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
    if (hit == null)
      foreach (Grasshopper.Kernel.IGH_Param p in ps)
        if (string.Equals(p.NickName, name, System.StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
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
}
