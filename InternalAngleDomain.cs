/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-05)
  Component: InternalAngleDomain
  Description:
    Detects vertices where INTERNAL angle is BETWEEN min-max (domain).
    Inputs:
      • Crv → Curve (Polyline)
      • Dom → Angle domain [min, max] radians
    Outputs:
      • P → Points where min <= internal angle <= max
      • N → Bisector vector at that corner (pointing inside the shape)
      • T → Parameter values on Crv
*/

using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
		Curve Crv,
		Interval Dom,
		ref object P,
		ref object N,
		ref object T)
    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        this.Component.Message = "InternalAngleDomain v0.0.1";
        // "InternalAngleDomain" so it can't be confused with InternalAngleFilter (< Ang)
        // component when both are on the canvas
        this.Component.NickName = "InternalAngleDomain";
        this.Component.Name = "InternalAngleDomain";
        this.Component.Description = "Finds the polyline corners whose internal angle lies inside an angle range (radians).";

        // Min/Max instead of T0/T1: a domain typed the other way round
        // (e.g. 2.0 To 1.0) used to match nothing at all
        double angMin = Dom.Min;
        double angMax = Dom.Max;

        var outP = new List<Point3d>();
        var outN = new List<Vector3d>();
        var outT = new List<double>();

        double tol = RhinoDoc.ActiveDoc != null
            ? RhinoDoc.ActiveDoc.ModelAbsoluteTolerance
            : RhinoMath.ZeroTolerance;

        try
        {
            if (Crv == null || !Crv.TryGetPolyline(out Polyline pline))
            {
                P = outP; N = outN; T = outT;
                return;
            }

            // Merge repeated points. Before, a corner drawn with a doubled
            // vertex (A, B, B, C) was never tested: each copy of B had a
            // zero-length edge on one side and was skipped.
            pline.DeleteShortSegments(tol);

            var pts = new List<Point3d>(pline);
            bool isClosed = Crv.IsClosed;
            if (isClosed && pts.Count >= 2 && pts[0].DistanceTo(pts[pts.Count - 1]) <= tol)
                pts.RemoveAt(pts.Count - 1);  // treat as n unique vertices

            int count = pts.Count;
            if (count < 3) { P = outP; N = outN; T = outT; return; }

            // For a closed polyline: the Newell normal. It always points so
            // the polyline runs counter-clockwise around it, which tells us
            // which side is inside -- needed to tell a sharp corner from a
            // concave (reflex) one.
            Vector3d polyNormal = Vector3d.Zero;
            bool useInside = false;
            if (isClosed)
            {
                polyNormal = NewellNormal(pts);
                useInside = polyNormal.Unitize();
            }

            for (int i = 0; i < count; i++)
            {
                if (!isClosed && (i == 0 || i == count - 1)) continue;

                Point3d curr = pts[i];
                Point3d prev = pts[(i + count - 1) % count];
                Point3d next = pts[(i + 1) % count];

                Vector3d uIn = curr - prev;
                Vector3d uOut = next - curr;
                if (!uIn.Unitize() || !uOut.Unitize()) continue;

                double angle;
                bool reflex = false;

                if (useInside)
                {
                    // TRUE internal angle, 0..360°. Before, VectorAngle only
                    // gave 0..180°, so the concave corner of an L-shape
                    // (270° inside) was reported as 90° and flagged as sharp.
                    double turn = Math.Atan2(
                        Vector3d.CrossProduct(uIn, uOut) * polyNormal,
                        uIn * uOut);
                    angle = Math.PI - turn;
                    reflex = angle > Math.PI;
                }
                else
                {
                    // Open polyline: no inside, so use the angle between
                    // the two edges (0..180°)
                    angle = Vector3d.VectorAngle(-uIn, uOut);
                }

                if (angle >= angMin && angle <= angMax && angle > RhinoMath.ZeroTolerance)
                {
                    outP.Add(curr);

                    // Parameter on the input curve itself. Before, this was
                    // the Polyline's own index parameter (0, 1, 2 ... per
                    // vertex), which doesn't match Crv's domain.
                    Crv.ClosestPoint(curr, out double tc);
                    outT.Add(tc);

                    // Bisector of the corner, pointing inside the shape
                    Vector3d bisector = -uIn + uOut;
                    if (reflex) bisector = -bisector;
                    if (!bisector.Unitize())
                    {
                        // Straight vertex (only reached when the domain includes 180°)
                        Vector3d up = useInside ? polyNormal : Vector3d.ZAxis;
                        bisector = Vector3d.CrossProduct(up, uIn);
                        if (!bisector.Unitize()) bisector.PerpendicularTo(uIn);
                        bisector.Unitize();
                    }
                    outN.Add(bisector);
                }
            }
        }
        catch (Exception ex)
        {
            // Red balloon on the component, not only the output window
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Error: " + ex.Message);
        }

        P = outP;
        N = outN;
        T = outT;
    }

    // Normal of a closed polygon (Newell's method), oriented so the
    // points run counter-clockwise around it
    private Vector3d NewellNormal(List<Point3d> pts)
    {
        var n = Vector3d.Zero;
        for (int i = 0; i < pts.Count; i++)
        {
            Point3d a = pts[i];
            Point3d b = pts[(i + 1) % pts.Count];
            n.X += (a.Y - b.Y) * (a.Z + b.Z);
            n.Y += (a.Z - b.Z) * (a.X + b.X);
            n.Z += (a.X - b.X) * (a.Y + b.Y);
        }
        return n;
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Crv", "A polyline (a list works; you get one branch per curve). Item access.");
    TipPin(Component.Params.Input, "Dom", "Angle range as a domain, in radians, min and max included. Item access.");
    TipPin(Component.Params.Output, "P", "The corner points whose angle is within Dom.");
    TipPin(Component.Params.Output, "N", "At each of those corners, the direction splitting the angle in half, pointing inside the shape.");
    TipPin(Component.Params.Output, "T", "Where each corner is on the curve (curve parameter)");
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
