// ✅ Search Text – Rhino 8 Grasshopper C#
// Author: Rajeev Pulari + ChatGPT
// Version: 0.0.1  (2025-06-03)
// Inputs: Texts (List<string>), Words (List<string>)
// Output: Result (List<bool>) -- one bool per entry in Texts, same order/length

using System;
using System.Collections;
using System.Collections.Generic;

public class Script_Instance : GH_ScriptInstance
{
  private void RunScript(
		List<object> Texts,
		List<object> Words,
		ref object Result)
  {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

    // Set Component Metadata (Rhino 8 feature)
        Component.Message = "SearchText v0.0.1";
        Component.NickName = "SearchText";
        Component.Name = "SearchText";
        Component.Description = "Checks each text for whole words and gives True where at least one word is found.";

    // --- Convert inputs ---
    List<string> textList = ToStringList(Texts);
    List<string> wordList = ToStringList(Words);

    // --- Validate inputs ---
    // Keep the output length matched to textList so downstream components
    // that expect one bool per text still line up correctly.
    if (textList.Count == 0)
    {
      Result = new List<bool>();
      return;
    }
    if (wordList.Count == 0)
    {
      Result = textList.ConvertAll(_ => false);
      return;
    }

    // --- Prepare match set (case-insensitive) ---
    // Trim + drop blanks so a stray empty entry in `Words` (e.g. a trailing
    // comma in a panel) can't sit in the set and false-match empty tokens
    // produced by double spaces below.
    HashSet<string> matchWords = new HashSet<string>();
    foreach (string w in wordList)
    {
      string cleaned = (w ?? "").Trim().ToLower();
      if (cleaned.Length > 0) matchWords.Add(cleaned);
    }

    // --- Core logic ---
    List<bool> output = new List<bool>();

    foreach (string txt in textList)
    {
      bool matchFound = false;
      if (!string.IsNullOrEmpty(txt))
      {
        // RemoveEmptyEntries so double/leading/trailing spaces don't
        // produce an empty "" token that could match a blank word entry
        string[] tokens = txt.ToLower().Split(
          new char[] { ' ', '\t', '\n', '\r' },
          StringSplitOptions.RemoveEmptyEntries);

        foreach (string w in tokens)
        {
          if (matchWords.Contains(w))
          {
            matchFound = true;
            break;
          }
        }
      }
      output.Add(matchFound);
    }

    // --- Output ---
    Result = output;
  }

  // <Custom additional code>

  // Converts any GH input to List<string>. Handles item access (a single
  // object), list access (an IEnumerable), and null/unconnected inputs.
  // string implements IEnumerable<char>, so it's checked explicitly before
  // the generic IEnumerable branch — otherwise a single item-input string
  // would get exploded into individual characters.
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
    TipPin(Component.Params.Input, "Texts", "Texts to search in (list). List access.");
    TipPin(Component.Params.Input, "Words", "Words to look for (list). One match is enough. List access.");
    TipPin(Component.Params.Output, "Result", "One True/False per text, same order as Texts.");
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
