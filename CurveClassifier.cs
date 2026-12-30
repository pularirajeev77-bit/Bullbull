/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-08)
  Component: CurveClassifier
  Description:
    Classifies and groups curves by type (Line, Polyline, Arc, Circle,
    Ellipse, EllipticalArc, PolyCurve, Other).
    Only activates outputs for detected curve types.
    Always returns a Type output with classification names.
*/

using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;
using Grasshopper;
using Grasshopper.Kernel.Data;

public class Script_Instance : GH_ScriptInstance
{
  // Curve is tree access, so item, list and tree input all work and the
  // input's branch paths are kept. (As "object Curve", a list arrived as
  // List<object> and a tree as DataTree<object>, which matched neither
  // IList<Curve> nor DataTree<Curve> -- so list/tree input fell through
  // to "Invalid Input".)
  private void RunScript(
		DataTree<Rhino.Geometry.Curve> Curve,
		ref object Type,
		ref object Lines,
		ref object Polylines,
		ref object Arcs,
		ref object Circles,
		ref object Ellipses,
		ref object EllipticalArcs,
		ref object PolyCurves,
		ref object Others)
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    this.Component.Message = "CurveClassifier v0.0.1";
    this.Component.NickName = "CurveClassifier";
    this.Component.Name = "CurveClassifier";
    this.Component.Description = "Sorts curves by type: lines, polylines, arcs, circles, ellipses, polycurves and others.";

    // --- Prepare grouped trees ---
    var lines     = new DataTree<object>();
    var polylines = new DataTree<object>();
    var arcs      = new DataTree<object>();
    var circles   = new DataTree<object>();
    var ellipses  = new DataTree<object>();
    var ellipArcs = new DataTree<object>();
    var polycurves= new DataTree<object>();
    var others    = new DataTree<object>();
    var typeTree  = new DataTree<object>();

    // Classification tolerance: the model tolerance. The parameterless
    // TryGetArc/TryGetEllipse use a near-zero tolerance, so arcs and
    // circles from imports or other software were often missed.
    double tol = RhinoDoc.ActiveDoc != null
      ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance
      : 0.001;

    // --- Classification ---
    if (Curve != null)
    {
      foreach (GH_Path path in Curve.Paths)
      {
        foreach (Rhino.Geometry.Curve crv in Curve.Branch(path))
        {
          if (crv == null)
          {
            // Keep Type aligned item-for-item with the input
            typeTree.Add(null, path);
            continue;
          }

          string type = Classify(crv, tol);
          typeTree.Add(type, path);

          switch (type)
          {
            case "Line":           lines.Add(crv, path); break;
            case "Polyline":       polylines.Add(crv, path); break;
            case "Arc":            arcs.Add(crv, path); break;
            case "Circle":         circles.Add(crv, path); break;
            case "Ellipse":        ellipses.Add(crv, path); break;
            case "EllipticalArc":  ellipArcs.Add(crv, path); break;
            case "PolyCurve":      polycurves.Add(crv, path); break;
            default:               others.Add(crv, path); break;
          }
        }
      }
    }

    // --- Assign outputs only if populated ---
    Type          = typeTree.BranchCount > 0 ? typeTree : null;
    Lines         = lines.BranchCount > 0 ? lines : null;
    Polylines     = polylines.BranchCount > 0 ? polylines : null;
    Arcs          = arcs.BranchCount > 0 ? arcs : null;
    Circles       = circles.BranchCount > 0 ? circles : null;
    Ellipses      = ellipses.BranchCount > 0 ? ellipses : null;
    EllipticalArcs= ellipArcs.BranchCount > 0 ? ellipArcs : null;
    PolyCurves    = polycurves.BranchCount > 0 ? polycurves : null;
    Others        = others.BranchCount > 0 ? others : null;
  }

  // --------------------------------------------------------------------------
  // Detection works on the shape, not on the curve's object type. The old
  // checks only looked at specific types (e.g. polyline only as
  // PolylineCurve/PolyCurve), so a degree-1 NURBS polyline -- common from
  // imports and many Grasshopper operations -- came out as "Other", and a
  // 2-point PolylineCurve was called "Polyline" instead of "Line".
  private string Classify(Rhino.Geometry.Curve crv, double tol)
  {
    // Straight curve of any kind (LineCurve, 2-point polyline, straight NURBS)
    if (crv.IsLinear(tol)) return "Line";

    Polyline pl;
    if (crv.TryGetPolyline(out pl) && pl.Count > 2) return "Polyline";

    Circle circle;
    if (crv.IsClosed && crv.TryGetCircle(out circle, tol)) return "Circle";

    Arc arc;
    if (crv.TryGetArc(out arc, tol)) return arc.IsCircle ? "Circle" : "Arc";

    Ellipse ellipse;
    if (crv.TryGetEllipse(out ellipse, tol)) return crv.IsClosed ? "Ellipse" : "EllipticalArc";

    if (crv is PolyCurve) return "PolyCurve";

    return "Other";
  }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Curve", "The curves (a single curve or a list works too). Tree access.");
    TipPin(Component.Params.Output, "Type", "The type name of every curve, in input order.");
    TipPin(Component.Params.Output, "Lines", "Curves that are straight lines.");
    TipPin(Component.Params.Output, "Polylines", "Polylines with 3 or more points.");
    TipPin(Component.Params.Output, "Arcs", "Curves that are open circular arcs.");
    TipPin(Component.Params.Output, "Circles", "Curves that are full circles.");
    TipPin(Component.Params.Output, "Ellipses", "Curves that are full, closed ellipses.");
    TipPin(Component.Params.Output, "EllipticalArcs", "Curves that are open parts of an ellipse.");
    TipPin(Component.Params.Output, "PolyCurves", "Joined curves that are none of the other types.");
    TipPin(Component.Params.Output, "Others", "Everything else (e.g. free-form NURBS)");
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
