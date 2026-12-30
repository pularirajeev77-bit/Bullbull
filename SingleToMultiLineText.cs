// Version : 0.0.1
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Geometry;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

public class Script_Instance : GH_ScriptInstance
{
  /*
    Members:
      RhinoDoc RhinoDocument
      GH_Document GrasshopperDocument
      IGH_Component Component
      int Iteration

    Methods (Virtual & overridable):
      Print(string text)
      Print(string format, params object[] args)
      Reflect(object obj)
      Reflect(object obj, string method_name)
  */

  private void RunScript(List<string> SingleLineText, ref object MultiLineText)
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    // Set Component Metadata (Rhino 8 feature)
        Component.Message = "SingleToMultiLineText v0.0.1";
        Component.NickName = "SingleToMultiLineText";
        Component.Name = "SingleToMultiLineText";
        Component.Description = "Splits texts at their line breaks into a list with one line per item.";

    // SingleLineText is declared List<string>, so Grasshopper always hands us a
    // list here (an unconnected list input defaults to empty, not a bare
    // string or null) -- the original "is IList" / "single string" /
    // "null" three-way split was dead code, since only the list branch
    // could ever actually run. Kept a defensive null-check on SingleLineText
    // itself as cheap insurance, but dropped the unreachable branches.
    List<string> output = new List<string>();

    if (SingleLineText != null)
    {
      foreach (string item in SingleLineText)
      {
        if (item == null) continue;
        // If a list element is itself multi-line text, split it
        string[] parts = item.Split(new string[] { "\r\n", "\n" }, StringSplitOptions.None);
        output.AddRange(parts);
      }
    }

    MultiLineText = output;
  }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "SingleLineText", "One or more texts that may contain line breaks. List access.");
    TipPin(Component.Params.Output, "MultiLineText", "The separate lines, one list item per line.");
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
