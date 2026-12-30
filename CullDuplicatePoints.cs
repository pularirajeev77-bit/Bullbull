/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-03)
  Component: CullDuplicatePoints
  Purpose: Remove duplicate points from a list, within a distance tolerance.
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
  private void RunScript(List<Point3d> Points, double Tolerance, ref object UniquePoints)
  {
    // --- Metadata + pin tooltips (kept up to date) ---
    bool newComponent = this.Component != null && this.Component.Name != "CullDuplicatePoints";
    if (this.Component != null && (PinsChanged() | newComponent))
    {
      this.Component.Name = "CullDuplicatePoints";
      if (newComponent) this.Component.NickName = "CullDuplicatePoints";
      this.Component.Message = "CullDuplicatePoints v0.0.1";
      this.Component.Description = "Removes duplicate points from a list, within a distance tolerance.";

      SetTip(this.Component.Params.Input, 0, "Points",
        "The points to de-duplicate (list). List access.");
      SetTip(this.Component.Params.Input, 1, "Tolerance",
        "Two points closer than this are treated as the same. 0 or less uses the model tolerance. Item access.");
      SetTip(this.Component.Params.Output, 0, "UniquePoints",
        "The points with duplicates removed, first occurrence of each kept.");
    }

    // --- Safety: handle empty input ---
    if (Points == null || Points.Count == 0)
    {
      UniquePoints = new List<Point3d>();
      return;
    }

    // Tolerance: fall back to the model tolerance when 0/negative
    double tol = (Tolerance > 0)
      ? Tolerance
      : (RhinoDoc.ActiveDoc != null ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance : 0.001);

    // Drop invalid points up front
    var valid = new List<Point3d>();
    foreach (Point3d pt in Points)
      if (pt.IsValid) valid.Add(pt);

    if (valid.Count == 0)
    {
      UniquePoints = new List<Point3d>();
      return;
    }

    // True distance-based de-duplication. The original built a string key by
    // rounding each coordinate to 6 decimals, which is NOT a real tolerance
    // test: two points a hair apart but across a rounding boundary (e.g.
    // 0.12345649 and 0.12345651) round to different strings and were both
    // kept, while the tolerance was fixed at 1e-6 regardless of model units.
    // Point3d.CullDuplicates does a proper within-tolerance cull.
    Point3d[] culled = Point3d.CullDuplicates(valid, tol);

    UniquePoints = (culled != null) ? new List<Point3d>(culled) : valid;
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
