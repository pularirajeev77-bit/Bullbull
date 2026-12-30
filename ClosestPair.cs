/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-03)
  Component: ClosestPair
  Purpose: Find the two points in a list that are closest together.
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
		ref object PointA,
		ref object PointB,
		ref object MinDistance)
  {
    // --- Metadata + pin tooltips (kept up to date) ---
    bool newComponent = this.Component != null && this.Component.Name != "ClosestPair";
    if (this.Component != null && (PinsChanged() | newComponent))
    {
      this.Component.Name = "ClosestPair";
      if (newComponent) this.Component.NickName = "ClosestPair";
      this.Component.Message = "ClosestPair v0.0.1";
      this.Component.Description = "Finds the two points in a list that are closest together.";

      SetTip(this.Component.Params.Input, 0, "Points",
        "The points to search (need at least 2). List access.");
      SetTip(this.Component.Params.Output, 0, "PointA",
        "One of the two closest points.");
      SetTip(this.Component.Params.Output, 1, "PointB",
        "The other of the two closest points.");
      SetTip(this.Component.Params.Output, 2, "MinDistance",
        "Distance between PointA and PointB.");
    }

    // --- Safety: handle empty or insufficient input ---
    if (Points == null || Points.Count < 2)
    {
      PointA = Point3d.Unset;
      PointB = Point3d.Unset;
      MinDistance = 0.0;
      return;
    }

    // --- Initialize ---
    double minDist = double.MaxValue;
    Point3d pointA = Point3d.Unset;
    Point3d pointB = Point3d.Unset;

    // --- Double loop to find closest pair ---
    // Compares every pair (O(n^2)); fine for typical lists, but a few
    // thousand points and up will get slow.
    for (int i = 0; i < Points.Count; i++)
    {
      for (int j = i + 1; j < Points.Count; j++)
      {
        double dist = Points[i].DistanceTo(Points[j]);
        if (dist < minDist)
        {
          minDist = dist;
          pointA = Points[i];
          pointB = Points[j];
        }
      }
    }

    // --- Outputs ---
    PointA = pointA;
    PointB = pointB;
    MinDistance = minDist;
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
