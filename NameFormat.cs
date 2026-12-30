// Version : 0.0.1
using System;
using System.Collections.Generic;

public class Script_Instance : GH_ScriptInstance
{
  private void RunScript(
		List<object> Prefix,
		object StartNumber,
		object Count,
		object PadDigits,
		List<object> Suffix,
		ref object Names) // Output list
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    // Set Component Metadata (Rhino 8 feature)
        Component.Message = "NameFormat v0.0.1";
        Component.NickName = "NameFormat";
        Component.Name = "NameFormat";
        Component.Description = "Makes numbered names: prefix + zero-padded number + suffix, for example B001, B002, B003.";
    // --- Safe converters ---
    Func<object, string> S = o => o == null ? "" : o.ToString();
    Func<object, int> I = o =>
    {
      if (o == null) return 0;
      if (o is int) return (int)o;
      if (o is double) return (int)(double)o;
      int vi;
      if (int.TryParse(o.ToString(), out vi)) return vi;
      double vd;
      if (double.TryParse(o.ToString(), out vd)) return (int)vd;
      return 0;
    };

    // --- Convert inputs to lists ---
    List<string> prefixes = new List<string>();
    List<string> suffixes = new List<string>();

    // handle prefix input
    if (Prefix is List<object>)
      foreach (var p in (List<object>)Prefix) prefixes.Add(S(p));
    else
      prefixes.Add(S(Prefix));

    // handle suffix input
    if (Suffix is List<object>)
      foreach (var s in (List<object>)Suffix) suffixes.Add(S(s));
    else
      suffixes.Add(S(Suffix));

    // guard against an explicitly empty list (as opposed to unconnected/null,
    // which already falls into the else-branch above) — without this,
    // prefixes[Math.Min(i, prefixes.Count - 1)] indexes at -1 and throws
    if (prefixes.Count == 0) prefixes.Add("");
    if (suffixes.Count == 0) suffixes.Add("");

    int start = I(StartNumber);
    int count = Math.Max(0, I(Count));
    int padDigits = Math.Max(0, I(PadDigits)); // PadLeft throws on a negative length

    // --- Generate names ---
    List<string> result = new List<string>();

    for (int i = 0; i < count; i++)
    {
      string prefix = prefixes[Math.Min(i, prefixes.Count - 1)];
      string suffix = suffixes[Math.Min(i, suffixes.Count - 1)];
      int num = start + i;
      string padded = num.ToString().PadLeft(padDigits, '0');
      result.Add(prefix + padded + suffix);
    }

    // --- Output ---
    Names = result;
  }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Prefix", "Prefix text. Name *i* uses prefix *i*; if the list is shorter, the last prefix is reused. List access.");
    TipPin(Component.Params.Input, "StartNumber", "Number of the first name, for example 1. Item access.");
    TipPin(Component.Params.Input, "Count", "How many names to make. 0 or less gives none. Item access.");
    TipPin(Component.Params.Input, "PadDigits", "Pad digits — total width of the number, filled with zeros. Item access.");
    TipPin(Component.Params.Input, "Suffix", "Suffix text, matched to names like Prefix. List access.");
    TipPin(Component.Params.Output, "Names", "The numbered names, for example B001, B002, B003.");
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
