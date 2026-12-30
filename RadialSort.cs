/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-04)
  Component: RadialSort
  Purpose: Sort a list of points by angle around a plane, counter-clockwise.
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
  private void RunScript(List<Point3d> Points, Rhino.Geometry.Plane Plane, ref object SortedPoints)
  {
    // --- Metadata + pin tooltips (kept up to date) ---
    bool newComponent = this.Component != null && this.Component.Name != "RadialSort";
    if (this.Component != null && (PinsChanged() | newComponent))
    {
      this.Component.Name = "RadialSort";
      if (newComponent) this.Component.NickName = "RadialSort";
      this.Component.Message = "RadialSort v0.0.1";
      this.Component.Description = "Sorts points by angle around a plane, counter-clockwise.";

      SetTip(this.Component.Params.Input, 0, "Points",
        "Points to sort by angle around the plane. List access.");
      SetTip(this.Component.Params.Input, 1, "Plane",
        "Plane to sort around. Its origin is the centre, its X axis is angle 0, and its normal sets the CCW direction. Invalid = World XY. Item access.");
      SetTip(this.Component.Params.Output, 0, "SortedPoints",
        "The points ordered counter-clockwise, starting from the plane's X axis.");
    }

    // --- Safety ---
    if (Points == null || Points.Count == 0)
    {
      SortedPoints = new List<Point3d>();
      return;
    }

    // Default to WorldXY if plane is invalid
    Rhino.Geometry.Plane plane = Plane.IsValid ? Plane : Rhino.Geometry.Plane.WorldXY;

    Point3d origin = plane.Origin;
    Vector3d xAxis = plane.XAxis;
    Vector3d yAxis = plane.YAxis;

    // --- Compute angle for each point ---
    // Tuple stores: <Angle, OriginalPoint>
    List<Tuple<double, Point3d>> anglePairs = new List<Tuple<double, Point3d>>();

    foreach (Point3d pt in Points)
    {
      Vector3d vec = pt - origin;

      // Project onto the plane's axes
      double x = vec * xAxis;
      double y = vec * yAxis;

      // Angle 0..2PI, CCW from the plane X axis
      double angle = Math.Atan2(y, x);
      if (angle < 0) angle += 2 * Math.PI;

      anglePairs.Add(new Tuple<double, Point3d>(angle, pt));
    }

    // --- Sort by angle ---
    anglePairs.Sort((a, b) => a.Item1.CompareTo(b.Item1));

    // --- Collect sorted points ---
    List<Point3d> sorted = new List<Point3d>();
    foreach (var pair in anglePairs)
      sorted.Add(pair.Item2);

    SortedPoints = sorted;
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
