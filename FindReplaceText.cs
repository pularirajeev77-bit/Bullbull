// Version : 0.0.1
// ✅ Find & Replace Text – Rhino 8 Grasshopper C#
// Author: Rajeev Pulari + ChatGPT
// Inputs: T (item access, one string per run), F (list of find strings), R (list of replace strings)
// Output: Result (one processed string per run — Grasshopper matches it to T's list shape automatically)

using System;
using System.Collections;
using System.Collections.Generic;

public class Script_Instance : GH_ScriptInstance
{
  private void RunScript(
		object Text,
		List<object> Find,
		List<object> Replace,
		ref object Result)
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    // Set Component Metadata (Rhino 8 feature)
        Component.Message = "FindReplaceText v0.0.1";
        Component.NickName = "FindReplaceText";
        Component.Name = "FindReplaceText";
        Component.Description = "Finds words in a text and replaces each one with its partner: F[0] becomes R[0], F[1] becomes R[1].";

    // T is item access: Grasshopper calls RunScript once per entry in the
    // input list and reassembles the outputs into a matching list on its
    // own, as long as Result stays a single value per call (not a list) --
    // that's what keeps the output list shaped like the input instead of
    // nesting each result into its own one-item branch.
    string text = Text == null ? "" : Text.ToString();

    List<string> findList = ToStringList(Find);
    List<string> replList = ToStringList(Replace);

    if (findList.Count == 0)
    {
      Result = text; // nothing to find/replace: pass the text through unchanged
      return;
    }

    // --- Extend replacement list to match find list ---
    string last = (replList.Count > 0) ? replList[replList.Count - 1] : "";
    while (replList.Count < findList.Count)
      replList.Add(last);

    // --- Perform find & replace ---
    string modified = text;
    for (int i = 0; i < findList.Count; i++)
    {
      string find = findList[i];
      string replace = replList[i];
      if (!string.IsNullOrEmpty(find))
        modified = modified.Replace(find, replace);
    }

    // --- Output ---
    Result = modified;
  }

  // <Custom additional code>

  // Converts any GH input to List<string>. Handles item access (a single
  // object), list access (an IEnumerable), and null/unconnected inputs.
  // string implements IEnumerable<char>, so it's checked explicitly before
  // the generic IEnumerable branch — otherwise a single item-input string
  // like "Beam" would get exploded into "B","e","a","m".
  List<string> ToStringList(object input)
  {
    var list = new List<string>();
    if (input == null) return list;

    if (input is string s)
    {
      list.Add(s);
      return list;
    }

    if (input is IEnumerable enumerable)
    {
      foreach (var item in enumerable)
        if (item != null) list.Add(item.ToString());
    }
    else
    {
      list.Add(input.ToString());
    }
    return list;
  }

  // </Custom additional code>

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "Text", "The text to change (a list works; output keeps the same shape)");
    TipPin(Component.Params.Input, "Find", "Words to find (list). Each one is replaced by the item at the same position in R. List access.");
    TipPin(Component.Params.Input, "Replace", "Replacement words — Replace[0] replaces Find[0], Replace[1] replaces Find[1], …. List access.");
    TipPin(Component.Params.Output, "Result", "The changed text, one per input text.");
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
