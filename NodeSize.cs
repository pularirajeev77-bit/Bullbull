/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-06)
  Component: NodeSize v0.0.1
  Description: Defines node sizes based on curve midpoints and proximity vectors.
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
		List<Curve> Lines,
		Point3d UniquePoint,
		double Thickness,
		double Diameter,
		double RoundTo,
		ref object Angle,
		ref object Length,
		ref object Radius,
		ref object ReferencePoint)
    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        // --------------------------------------------------------------
        // 0️⃣ Set Component Metadata
        // --------------------------------------------------------------
        if (this.Component != null)
        {
            this.Component.Name     = "NodeSize";
            this.Component.NickName = "NodeSize";
            this.Component.Description = "Works out the size of a space-frame node from its members: smallest angle, node length and rounded radius.";
            this.Component.Message  = "NodeSize v0.0.1";
        }

        // --------------------------------------------------------------
        // 1️⃣ Apply Default Values if inputs are unset / zero
        // --------------------------------------------------------------
        const double DEFAULT_DISTANCE = 30.0;
        const double DEFAULT_THK      = 10.0;
        const double DEFAULT_DIA      = 12.0;
        const double DEFAULT_ROUND    = 1.0;

        double _distance = DEFAULT_DISTANCE;          // ← internal only, no longer exposed
        double _thk      = (Thickness   <= 0) ? DEFAULT_THK   : Thickness;
        double _dia      = (Diameter   <= 0) ? DEFAULT_DIA   : Diameter;
        double _round    = (RoundTo <= 0) ? DEFAULT_ROUND : RoundTo;

        // --------------------------------------------------------------
        // 2️⃣ Initialize internal variables
        // --------------------------------------------------------------
        Point3d out_pointA   = Point3d.Unset;
        Point3d out_pointB   = Point3d.Unset;
        double  out_angle    = 0.0;
        double  out_length   = 0.0;
        double  out_radius   = 0.0;
        double  out_min_dist = double.MaxValue;

        if (!UniquePoint.IsValid || Lines == null || Lines.Count == 0) return;

        // --------------------------------------------------------------
        // 3️⃣ Reference Point Output
        // --------------------------------------------------------------
        ReferencePoint = UniquePoint;

        // --------------------------------------------------------------
        // 4️⃣ Process Curves relative to the Center Point (internal)
        // --------------------------------------------------------------
        List<Point3d> ptsList = new List<Point3d>();
        foreach (Curve crv in Lines)
        {
            if (crv == null) continue;

            Point3d  mid = crv.PointAtNormalizedLength(0.5);
            Vector3d vec = mid - UniquePoint;
            if (vec.IsZero) continue;

            vec.Unitize();
            vec *= _distance;
            ptsList.Add(UniquePoint + vec);
        }

        // --------------------------------------------------------------
        // 5️⃣ Find Closest Pair (internal)
        // --------------------------------------------------------------
        if (ptsList.Count >= 2)
        {
            for (int i = 0; i < ptsList.Count; i++)
            {
                for (int j = i + 1; j < ptsList.Count; j++)
                {
                    double d = ptsList[i].DistanceTo(ptsList[j]);
                    if (d < out_min_dist)
                    {
                        out_min_dist = d;
                        out_pointA   = ptsList[i];
                        out_pointB   = ptsList[j];
                    }
                }
            }
        }

        // --------------------------------------------------------------
        // 6️⃣ Compute Geometry
        // --------------------------------------------------------------
        if (out_pointA.IsValid && out_pointB.IsValid)
        {
            Vector3d v1 = out_pointA - UniquePoint;
            Vector3d v2 = out_pointB - UniquePoint;
            v1.Unitize();
            v2.Unitize();

            double dot     = Math.Max(-1.0, Math.Min(1.0, v1 * v2));
            double rad_val = Math.Acos(dot);
            out_angle      = RhinoMath.ToDegrees(rad_val);

            double sinHalf = Math.Sin(rad_val * 0.5);
            if (Math.Abs(sinHalf) > 1e-9)
            {
                out_length = (_dia / sinHalf) + _thk;
                out_radius = Math.Ceiling(out_length / _round) * _round;
            }

            Angle  = out_angle;
            Length = out_length;
            Radius = out_radius;
        }
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Lines", "Centre lines of the members that meet at this node. List access.");
    TipPin(Component.Params.Input, "UniquePoint", "Centre point of the node where the members meet. Item access.");
    TipPin(Component.Params.Input, "Thickness", "Added wall thickness (0 or less uses 10). Item access.");
    TipPin(Component.Params.Input, "Diameter", "Member diameter to clear (0 or less uses 12). Item access.");
    TipPin(Component.Params.Input, "RoundTo", "Radius rounds up to a multiple of this (0 or less uses 1). Item access.");
    TipPin(Component.Params.Output, "Angle", "Smallest angle between two members, degrees.");
    TipPin(Component.Params.Output, "Length", "Node length: Diameter / sin(Angle / 2) + Thickness.");
    TipPin(Component.Params.Output, "Radius", "Node radius: the calculated length rounded up to the RoundTo step.");
    TipPin(Component.Params.Output, "ReferencePoint", "The node centre point, passed through for the next component.");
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
