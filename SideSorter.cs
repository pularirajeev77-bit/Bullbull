/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-03)
  Component: SideSorter
  Purpose: Separate points into "Left" and "Right" sides of a curve.
*/

using System;
using System.Collections;
using System.Collections.Generic;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

public class Script_Instance : GH_ScriptInstance
{
  private void RunScript(
		List<Point3d> Points,
		Rhino.Geometry.Curve Curve,
		Rhino.Geometry.Plane Plane,
		ref object LeftPoints,
		ref object RightPoints,
		ref object LeftIndices,
		ref object RightIndices)
  {
    // --- Metadata + pin tooltips (kept up to date) ---
    bool newComponent = this.Component != null && this.Component.Name != "SideSorter";
    if (this.Component != null && (PinsChanged() | newComponent))
    {
      this.Component.Name = "SideSorter";
      if (newComponent) this.Component.NickName = "SideSorter";
      this.Component.Message = "SideSorter v0.0.1";
      this.Component.Description = "Sorts points into Left and Right of a curve, judged in a plane.";

      SetTip(this.Component.Params.Input, 0, "Points",
        "Points to sort into left and right of the curve. List access.");
      SetTip(this.Component.Params.Input, 1, "Curve",
        "The dividing curve. 'Left'/'Right' follow the curve's direction. Item access.");
      SetTip(this.Component.Params.Input, 2, "Plane",
        "Plane whose normal defines 'up' for the left/right test. Invalid = World XY. Item access.");
      SetTip(this.Component.Params.Output, 0, "LeftPoints",
        "Points on the left of the curve.");
      SetTip(this.Component.Params.Output, 1, "RightPoints",
        "Points on the right of the curve (points exactly on the curve go here).");
      SetTip(this.Component.Params.Output, 2, "LeftIndices",
        "Original indices of the left points.");
      SetTip(this.Component.Params.Output, 3, "RightIndices",
        "Original indices of the right points.");
    }

    // --- Safety checks ---
    if (Points == null || Points.Count == 0 || Curve == null || !Curve.IsValid)
    {
      LeftPoints = new List<Point3d>();
      RightPoints = new List<Point3d>();
      LeftIndices = new List<int>();
      RightIndices = new List<int>();
      return;
    }

    // Default to WorldXY if plane is invalid
    Rhino.Geometry.Plane plane = Plane.IsValid ? Plane : Rhino.Geometry.Plane.WorldXY;

    // --- Initialize outputs ---
    List<Point3d> leftPts = new List<Point3d>();
    List<Point3d> rightPts = new List<Point3d>();
    List<int> leftIdx = new List<int>();
    List<int> rightIdx = new List<int>();

    // --- Iterate through each point ---
    for (int i = 0; i < Points.Count; i++)
    {
      Point3d pt = Points[i];

      double t;
      if (!Curve.ClosestPoint(pt, out t)) continue;

      Point3d crvPt = Curve.PointAt(t);
      Vector3d vec = pt - crvPt;

      // Cross product of curve tangent and test vector
      Vector3d tangent = Curve.TangentAt(t);
      Vector3d cross = Vector3d.CrossProduct(tangent, vec);

      // Dot with plane normal to determine which side
      // side > 0 is "Left" in a right-handed coordinate system.
      // side == 0 (point on the curve, or straight above/below it out of the
      // plane) falls to Right.
      double side = Vector3d.Multiply(cross, plane.Normal);

      if (side > 0)
      {
        leftPts.Add(pt);
        leftIdx.Add(i);
      }
      else
      {
        rightPts.Add(pt);
        rightIdx.Add(i);
      }
    }

    // --- Outputs ---
    LeftPoints = leftPts;
    RightPoints = rightPts;
    LeftIndices = leftIdx;
    RightIndices = rightIdx;
  }

  private void SetTip(System.Collections.Generic.IList<IGH_Param> ps, int i, string name, string tip)
  {
    // Pins are matched by NAME (the script variable), not by position 'i':
    // Rhino 8 script components can have an extra "out" pin first, which
    // shifted position-based tooltips onto the wrong pins. Name is never
    // changed (it is the script variable) - only NickName and Description.
    if (ps == null) return;
    IGH_Param hit = null;
    foreach (IGH_Param p in ps)
      if (string.Equals(p.Name, name, System.StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
    if (hit == null)
      foreach (IGH_Param p in ps)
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
