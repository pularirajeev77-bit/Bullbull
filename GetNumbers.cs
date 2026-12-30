// Version : 0.0.1
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

public class Script_Instance : GH_ScriptInstance
{
    // String: item access -- Grasshopper runs this once per input string and
    // builds the output tree itself (one branch of numbers per input item),
    // so the output always matches the input structure.
    // (lowercase "string" is a C# keyword and can't be a parameter name.)
    private void RunScript(string String, ref object NumbersOnly)
    {
    SetPinTips();   // pin tooltips (kept up to date, matched by name)

        // Set Component Metadata (Rhino 8 feature)
        Component.Message = "GetNumbers v0.0.1";
        Component.NickName = "GetNumbers";
        Component.Name = "GetNumbers";
        Component.Description = "Takes only the numbers out of a text, in the order they appear.";

        // Null/empty input: output an empty list rather than a text message,
        // so downstream Number params never receive a non-numeric value
        if (string.IsNullOrEmpty(String))
        {
            NumbersOnly = new List<double>();
            return;
        }

        NumbersOnly = ExtractNumbers(String);
    }

    // Core Logic: Extract numbers without Regex
    public List<double> ExtractNumbers(string text)
    {
        var numbers = new List<double>();
        var current = new StringBuilder();
        bool decimalFound = false;
        bool digitFound = false;

        // ASCII digits only: char.IsDigit also accepts Unicode digits
        // (e.g. Arabic-Indic), which InvariantCulture can't parse, so
        // those numbers would be silently dropped
        bool IsAsciiDigit(char ch) => ch >= '0' && ch <= '9';

        void Flush()
        {
            // digitFound guards against a lone "-" or "." being parsed
            if (digitFound &&
                double.TryParse(current.ToString(), NumberStyles.Float,
                                CultureInfo.InvariantCulture, out double value))
            {
                numbers.Add(value);
            }
            current.Clear();
            decimalFound = false;
            digitFound = false;
        }

        for (int i = 0; i < text.Length; i++)
        {
            char c    = text[i];
            char prev = i > 0 ? text[i - 1] : '\0';
            char next = i + 1 < text.Length ? text[i + 1] : '\0';

            if (IsAsciiDigit(c))
            {
                current.Append(c);
                digitFound = true;
            }
            // Decimal point: accept after digits ("12.5") or directly before
            // one (".5", "-.5")
            else if (c == '.' && !decimalFound && (digitFound || IsAsciiDigit(next)))
            {
                current.Append(c);
                decimalFound = true;
            }
            // Minus sign: only when it starts a number AND isn't glued to a
            // preceding letter/digit -- so "B-12" gives 12 (not -12) and
            // "100-200" gives 100, 200, while "x = -5" still gives -5
            else if (c == '-' && current.Length == 0 && !char.IsLetterOrDigit(prev)
                     && (IsAsciiDigit(next) || next == '.'))
            {
                current.Append(c);
            }
            else
            {
                Flush();
            }
        }

        // Catch the last number if the string ends with digits
        Flush();

        return numbers;
    }

  // ---------------------------------------------------------------- pin tooltips
  private void SetPinTips()
  {
    if (Component == null || !PinsChanged()) return;
    TipPin(Component.Params.Input, "String", "The text (a list works; you get one branch of numbers per text). Item access.");
    TipPin(Component.Params.Output, "NumbersOnly", "The numbers found, in order.");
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
