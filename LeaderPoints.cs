// Version : 0.0.1
using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    // Professional Rhino 8 Signature
    // Inputs: Plane (Plane), LeaderLength (double), Parameter (double), LandingLeg (double)
    // Outputs: LeaderCurve (object), Points (object)
    private void RunScript(
		Plane Plane,
		double LeaderLength,
		double Parameter,
		double LandingLeg,
		ref object LeaderCurve,
		ref object Points)

    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        // Set Component Metadata (Rhino 8 feature)
        Component.Message = "LeaderPoints v0.0.1";
        Component.NickName = "LeaderPoints";
        Component.Name = "LeaderPoints";
        Component.Description = "Makes the three points and the polyline of a leader with a landing leg, starting from a plane.";

        // Initialize outputs to prevent "unassigned" errors
        LeaderCurve = null;
        Points = null;

        try
        {
            // 1. Core Geometry Logic
            double angle = Parameter * 2.0 * Math.PI;

            // Compute coordinates on the circle relative to plane origin
            double x = LeaderLength * Math.Cos(angle);
            double y = LeaderLength * Math.Sin(angle);

            // 2. Determine Vector Direction
            // Landing leg points the same way the leader leans (left/right).
            // Based on the actual x coordinate instead of the old
            // "Parameter > 0.25 && Parameter < 0.75" test, which broke for
            // parameters outside 0..1: e.g. 1.4 draws the leader on the left
            // (same as 0.4) but the old test sent the landing leg right.
            double direction = (x < 0) ? -1.0 : 1.0;

            // 3. Create the Landing Leg Vector
            Vector3d vec = Plane.XAxis;
            vec.Unitize();
            vec *= (LandingLeg * direction);

            // 4. Construct the Point Sequence
            Point3d pt0 = Plane.Origin;
            Point3d pt1 = Plane.PointAt(x, y);
            Point3d pt2 = pt1 + vec;

            // 5. Generate the List Output
            var pointList = new List<Point3d> { pt0, pt1, pt2 };
            Points = pointList;

            // 6. Generate the Polyline Output
            // A zero LeaderLength or LandingLeg makes two points coincide,
            // and a polyline with a zero-length segment is an invalid curve.
            // Drop the duplicate points; skip the curve if under 2 remain.
            double tol = RhinoDoc.ActiveDoc != null
                ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance
                : RhinoMath.ZeroTolerance;

            Polyline pl = new Polyline(pointList);
            pl.DeleteShortSegments(tol);

            if (pl.Count >= 2)
                LeaderCurve = new PolylineCurve(pl);
        }
        catch (Exception ex)
        {
            // Show the error as a red balloon on the component, not only
            // in the output window where it's easy to miss
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Error,
                "Error in LeaderPoints: " + ex.Message);
        }
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Plane", "Where the leader starts, and its orientation. Item access.");
    TipPin(Component.Params.Input, "LeaderLength", "Distance from origin to the elbow. Item access.");
    TipPin(Component.Params.Input, "Parameter", "Direction of the elbow, as a fraction of a full turn: 0 = plane X direction, 0.25 = plane Y, 0.5 = −X, 0.75 = −Y. Item access.");
    TipPin(Component.Params.Input, "LandingLeg", "Length of the short landing leg at the end of the leader. Item access.");
    TipPin(Component.Params.Output, "LeaderCurve", "The leader and its landing leg as one polyline.");
    TipPin(Component.Params.Output, "Points", "Its 3 points: origin, elbow, end of landing leg.");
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
