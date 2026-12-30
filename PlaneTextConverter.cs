using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Geometry;
using Grasshopper;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
  private void RunScript(
		List<Plane> Planes,
		List<string> Texts,
		ref object Text,
		ref object Plane)
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    // Set Component Metadata for Rhino 8
        Component.Message = "PlaneTextConverter v0.0.1";
        Component.NickName = "PlaneTextConverter";
        Component.Name = "PlaneTextConverter";
        Component.Description = "Turns planes into text for Excel or CSV, and turns that text back into planes.";

    /*
      PlaneText Converter v0.0.1
      ✅ Both conversions run independently
      ✅ No warnings/orange balloons
      ✅ Handles single or list inputs
      ✅ Silent when inputs are empty
      Author: Rajeev Pulari + ChatGPT
      Rhino 8 | Grasshopper C#
      Version: 0.0.1  (2025-11-04)
    */

    var textOut  = new List<string>();
    var planeOut = new List<Plane>();

    // --- 1. Plane → Text ---
    if (Planes != null && Planes.Count > 0)
    {
      foreach (Plane pl in Planes)
      {
        try
        {
          string o_str = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F6},{1:F6},{2:F6}", pl.OriginX, pl.OriginY, pl.OriginZ);
          string x_str = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F6},{1:F6},{2:F6}", pl.XAxis.X, pl.XAxis.Y, pl.XAxis.Z);
          string y_str = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F6},{1:F6},{2:F6}", pl.YAxis.X, pl.YAxis.Y, pl.YAxis.Z);

          textOut.Add(string.Format("O{{{0}}}&X{{{1}}}&Y{{{2}}}", o_str, x_str, y_str));
        }
        catch { /* skip malformed plane silently */ }
      }
    }

    // --- 2. Text → Plane ---
    if (Texts != null && Texts.Count > 0)
    {
      foreach (string tx in Texts)
      {
        try
        {
          if (string.IsNullOrWhiteSpace(tx)) continue;

          string[] parts = tx.Trim().Split('&');
          if (parts.Length != 3) continue; // skip silently

          // trims each segment (handles stray whitespace/newlines from
          // copy-paste or a CSV round-trip) and checks length before
          // slicing off the "O{"/"X{"/"Y{" prefix and trailing "}", so a
          // malformed segment fails the length check instead of relying
          // on Substring to throw
          Func<string, double[]> parse = (s) =>
          {
            string trimmed = s.Trim();
            if (trimmed.Length < 3) throw new FormatException("segment too short: " + s);
            string clean = trimmed.Substring(2, trimmed.Length - 3);
            return clean.Split(',')
                        .Select(v => double.Parse(v.Trim(), System.Globalization.CultureInfo.InvariantCulture))
                        .ToArray();
          };

          double[] o = parse(parts[0]);
          double[] x = parse(parts[1]);
          double[] y = parse(parts[2]);

          planeOut.Add(new Plane(
            new Point3d(o[0], o[1], o[2]),
            new Vector3d(x[0], x[1], x[2]),
            new Vector3d(y[0], y[1], y[2])
          ));
        }
        catch { /* skip malformed text silently */ }
      }
    }

    // --- 3. Outputs ---
    Text  = textOut;
    Plane = planeOut;
  }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Planes", "Planes to turn into text, for storing in Excel or CSV. List access.");
    TipPin(Component.Params.Input, "Texts", "Texts to turn back into planes. List access.");
    TipPin(Component.Params.Output, "Text", "One text per plane in Planes.");
    TipPin(Component.Params.Output, "Plane", "One plane per valid text in Texts.");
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
