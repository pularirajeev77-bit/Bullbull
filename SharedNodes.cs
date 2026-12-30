/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-06)
  Component: SharedNodes v0.0.1
  Description: Groups curves based on shared nodes/points with 6-decimal tolerance.
*/

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
		List<Curve> Curves,
		List<Point3d> Points,
		ref object Lines,
		ref object LineIndex,
		ref object EndPoints,
		ref object NodeIndex,
		ref object UniquePoints)
    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        // --------------------------------------------------------------
        // 0️⃣ Set Component Metadata (Rhino 8 Native)
        // --------------------------------------------------------------
        if (this.Component != null)
        {
            this.Component.Name = "SharedNodes";
            this.Component.NickName = "SharedNodes";
            this.Component.Description = "Groups the curves that start or end at the same node point, one branch per node.";
            this.Component.Message = "SharedNodes v0.0.1";
        }

        // 1. Initialize Outputs as DataTrees
        DataTree<Curve> treeLines = new DataTree<Curve>();
        DataTree<int> treeLinIndex = new DataTree<int>();
        DataTree<Point3d> treePts = new DataTree<Point3d>();
        DataTree<int> treePtIndex = new DataTree<int>();
        DataTree<Point3d> treeUniquePts = new DataTree<Point3d>();

        // 2. Setup Point Mapping (Tolerance-based key using a Tuple)
        var point_map = new Dictionary<Tuple<double, double, double>, int>();
        if (Points != null)
        {
            for (int i = 0; i < Points.Count; i++)
            {
                var key = PointKey(Points[i]);
                if (!point_map.ContainsKey(key))
                {
                    point_map[key] = i;
                }
            }
        }

        // 3. Prepare list of lists for processing
        int count = Points != null ? Points.Count : 0;
        if (count == 0) return;

        List<Curve>[] groupedLines = new List<Curve>[count];
        List<int>[] groupedIndex = new List<int>[count];
        List<Point3d>[] groupedPts = new List<Point3d>[count];
        List<int>[] groupedPtIndex = new List<int>[count];

        for (int i = 0; i < count; i++)
        {
            groupedLines[i] = new List<Curve>();
            groupedIndex[i] = new List<int>();
            groupedPts[i] = new List<Point3d>();
            groupedPtIndex[i] = new List<int>();
        }

        // 4. Process Curves
        if (Curves != null)
        {
            for (int i = 0; i < Curves.Count; i++)
            {
                Curve crv = Curves[i];
                if (crv == null) continue;

                Point3d[] ends = new Point3d[] { crv.PointAtStart, crv.PointAtEnd };

                foreach (Point3d pt in ends)
                {
                    var key = PointKey(pt);
                    if (point_map.ContainsKey(key))
                    {
                        int idx = point_map[key];
                        groupedLines[idx].Add(crv);
                        groupedIndex[idx].Add(i);
                        groupedPts[idx].Add(pt);
                        groupedPtIndex[idx].Add(idx);
                    }
                }
            }
        }

        // 5. Build Trees and Handle Unique Points per branch
        for (int i = 0; i < count; i++)
        {
            GH_Path path = new GH_Path(i);
            
            treeLines.AddRange(groupedLines[i], path);
            treeLinIndex.AddRange(groupedIndex[i], path);
            treePts.AddRange(groupedPts[i], path);
            treePtIndex.AddRange(groupedPtIndex[i], path);

            // Per-branch de-duplication logic
            HashSet<Tuple<double, double, double>> seenInBranch = new HashSet<Tuple<double, double, double>>();
            foreach (Point3d pt in groupedPts[i])
            {
                var k = PointKey(pt);
                if (!seenInBranch.Contains(k))
                {
                    seenInBranch.Add(k);
                    treeUniquePts.Add(pt, path);
                }
            }
        }

        // 6. Assign to Outputs
        Lines = treeLines;
        LineIndex = treeLinIndex;
        EndPoints = treePts;
        NodeIndex = treePtIndex;
        UniquePoints = treeUniquePts;
    }

    // Helper method for point key (Rounding to 6 decimals)
    private Tuple<double, double, double> PointKey(Point3d pt)
    {
        return new Tuple<double, double, double>(
            Math.Round(pt.X, 6),
            Math.Round(pt.Y, 6),
            Math.Round(pt.Z, 6)
            );
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Curves", "Curves (frame members) to group. List access.");
    TipPin(Component.Params.Input, "Points", "Node points to test the curve ends against. List access.");
    TipPin(Component.Params.Output, "Lines", "Curves that start or end at each node, one branch per node.");
    TipPin(Component.Params.Output, "LineIndex", "Index in Curves of each of those curves.");
    TipPin(Component.Params.Output, "EndPoints", "The matching curve end point, once per touching curve.");
    TipPin(Component.Params.Output, "NodeIndex", "Index in Points of the node, once per touching curve.");
    TipPin(Component.Params.Output, "UniquePoints", "The node point once per branch (duplicates removed)");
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
