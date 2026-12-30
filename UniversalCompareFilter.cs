// Grasshopper Script Instance  |  Rhino 8  |  C# (Roslyn) Script Component
// ---------------------------------------------------------------------------
// Component : UniversalCompareFilter
// NickName  : UniversalCompareFilter
// Author    : Rajeev Pulari
// Version   : 0.0.1  (2026-12-09)
// Purpose   : One component that builds a filter rule ("Key  operator  Value"),
//             combines it with other rules (AND / OR / NOT), shows the rule as
//             readable text, and splits a list of objects into Pass / Fail.
//
// INPUT / OUTPUT SETUP  (right-click each parameter on the component)
// ---------------------------------------------------------------------------
//  Name        | Type Hint | Access | Tooltip
//  ------------|-----------|--------|----------------------------------------
//  Objects     | object    | List   | Items to test (Rhino objects, referenced
//              |           |        | geometry, Guids, numbers, text...).
//  Key         | string    | Item   | Property path, e.g. Layer.Parent, Name,
//              |           |        | ObjectType, UserText.Floor. Empty = item.
//  Value       | object    | Item   | Value to compare against.
//  Operator    | string    | Item   | Equal, Not equal, <, <=, >, >=, Contains,
//              |           |        | Starts with, Ends with, Text equals,
//              |           |        | Wildcards, Regular expression.
//  IgnoreCase  | bool      | Item   | True = upper/lower case ignored.
//  Negate      | bool      | Item   | True = flips this component's result (NOT).
//  Chain       | object    | List   | Filters from other Compare components.
//  Join        | string    | Item   | How Chain + this rule combine: And / Or.
//  ------------|-----------|--------|----------------------------------------
//  Filter      | object    | -      | Reusable filter. Feed into another Chain.
//  Expression  | object    | -      | Readable rule, e.g. x => (x.Name = "A").
//  Pass        | object    | -      | Objects that match the filter.
//  Fail        | object    | -      | Objects that do not match.
//  Mask        | object    | -      | True / False per object (for Cull Pattern).
//
// NOTES
//  - If Operator is not connected, a drop-down list with every operator is
//    created and wired automatically (works like the right-click menu).
//  - If Value is empty, this component does no comparison of its own and
//    only combines the Chain filters (pure AND / OR / NOT component).
//  - Logic preservation: inputs and outputs above are the fixed contract.
// ---------------------------------------------------------------------------

#region Usings
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

using Rhino;
using Rhino.DocObjects;

using Grasshopper.Kernel;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;

using FilterItem = System.Tuple<string, System.Func<System.Object, bool>>;
#endregion

public class Script_Instance : GH_ScriptInstance
{
    #region Constants
    private const string ComponentName     = "UniversalCompareFilter";
    private const string ComponentNickName = "UniversalCompareFilter";
    private const string OperatorParamName = "Operator";
    private const string ObjectsParamName  = "Objects";
    private const double NumberTolerance   = 1e-9;
    #endregion

    #region Fields
    private bool _operatorListBuilt;

    // Marks "this property does not exist on the object".
    private static readonly object NotFound = new object();
    #endregion

    #region Operator table
    private enum CompareOp
    {
        Equal,
        NotEqual,
        LessThan,
        LessOrEqual,
        GreaterThan,
        GreaterOrEqual,
        Contains,
        StartsWith,
        EndsWith,
        TextEquals,
        Wildcards,
        Regex
    }

    // Label shown in the drop-down, value sent to the Operator input, symbol on the component.
    private static readonly string[][] OperatorTable =
    {
        new[] { "Equal  =",            "Equal",          "=" },
        new[] { "Not equal  ≠",        "NotEqual",       "≠" },
        new[] { "Less than  <",        "LessThan",       "<" },
        new[] { "Less or equal  ≤",    "LessOrEqual",    "≤" },
        new[] { "Greater than  >",     "GreaterThan",    ">" },
        new[] { "Greater or equal  ≥", "GreaterOrEqual", "≥" },
        new[] { "Contains",            "Contains",       "∋" },
        new[] { "Starts with",         "StartsWith",     "a.." },
        new[] { "Ends with",           "EndsWith",       "..z" },
        new[] { "Text equals",         "TextEquals",     "\"=\"" },
        new[] { "Wildcards",           "Wildcards",      "*?" },
        new[] { "Regular expression",  "Regex",          ".*" }
    };
    #endregion

    private void RunScript(
        List<System.Object> Objects,
        string Key,
        object Value,
        string Operator,
        bool IgnoreCase,
        bool Negate,
        List<System.Object> Chain,
        string Join,
        ref object Filter,
        ref object Expression,
        ref object Pass,
        ref object Fail,
        ref object Mask)
    {
        // ---- Visual metadata ------------------------------------------------
        Component.Name        = ComponentName;
        Component.NickName    = ComponentNickName;
        Component.Description = "Builds a Key / Operator / Value filter, combines filters with And / Or / Not, and splits objects into Pass / Fail.";
        Component.Message     = "…";
        ApplyTooltips();
        EnsureOperatorList();

        RhinoDoc doc = RhinoDocument ?? RhinoDoc.ActiveDoc;

        // ---- Parse settings -------------------------------------------------
        CompareOp op;
        if (!TryParseOperator(Operator, out op))
        {
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                "Operator '" + Operator + "' is not recognised. Using Equal.");
            op = CompareOp.Equal;
        }

        bool useOr;
        if (!TryParseJoin(Join, out useOr))
        {
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                "Join '" + Join + "' is not recognised. Use And or Or. Using And.");
            useOr = false;
        }

        string key = (Key ?? string.Empty).Trim();
        bool hasOwnRule = Value != null && !(Value is string && ((string)Value).Length == 0);

        // ---- Collect filters ------------------------------------------------
        var parts = new List<FilterItem>();

        if (Chain != null)
        {
            int badChain = 0;
            foreach (object raw in Chain)
            {
                if (raw == null) continue;
                FilterItem item = AsFilter(raw);
                if (item == null) { badChain++; continue; }
                parts.Add(item);
            }

            if (badChain > 0)
                Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                    badChain + " Chain item(s) are not filters. Connect the Filter output of another Compare component.");
        }

        FilterItem ownRule = null;
        if (hasOwnRule)
        {
            string regexError;
            ownRule = BuildRule(key, Value, op, IgnoreCase, doc, out regexError);
            if (regexError != null)
                Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                    "Pattern is not valid: " + regexError + " Every object will fail.");
            parts.Add(ownRule);
        }

        if (parts.Count == 0)
        {
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                "Nothing to filter. Supply a Value, or connect filters to Chain.");
            Component.Message = "No rule";
            return;
        }

        FilterItem combined = Combine(parts, useOr, Negate);
        Filter     = combined;
        Expression = "x => " + combined.Item1;

        // ---- Component label ------------------------------------------------
        var label = new StringBuilder();
        label.Append(hasOwnRule ? OperatorTable[(int)op][2] : (useOr ? "|" : "&"));
        if (hasOwnRule && IgnoreCase) label.Append("  Aa");
        if (parts.Count > 1) label.Append(useOr ? "  | " : "  & ").Append(parts.Count);
        if (Negate) label.Append("  !");
        Component.Message = label.ToString();

        // ---- Apply to objects -----------------------------------------------
        if (Objects == null || Objects.Count == 0)
            return;

        List<System.Object> items = GetOriginalItems(Objects);
        var pass = new List<System.Object>();
        var fail = new List<System.Object>();
        var mask = new List<bool>();
        int missingKey = 0;

        foreach (object item in items)
        {
            bool ok = SafeInvoke(combined.Item2, item);
            mask.Add(ok);
            if (ok) pass.Add(item); else fail.Add(item);

            if (hasOwnRule && key.Length > 0 && ReferenceEquals(ReadKey(item, key, doc), NotFound))
                missingKey++;
        }

        if (missingKey > 0)
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                "Key '" + key + "' was not found on " + missingKey + " of " + items.Count + " object(s). Those objects fail the test.");

        Pass = pass;
        Fail = fail;
        Mask = mask;
    }

    #region Rule building

    private static FilterItem BuildRule(string key, object value, CompareOp op, bool ignoreCase, RhinoDoc doc, out string regexError)
    {
        regexError = null;

        object expected      = Unwrap(value);
        string expectedText  = ToText(expected);
        double expectedNumber;
        bool expectedIsNumber = TryNumber(expected, out expectedNumber);

        Regex pattern = null;
        if (op == CompareOp.Wildcards || op == CompareOp.Regex)
        {
            string source = op == CompareOp.Wildcards
                ? "^" + Regex.Escape(expectedText).Replace("\\*", ".*").Replace("\\?", ".") + "$"
                : expectedText;
            try
            {
                pattern = new Regex(source, ignoreCase ? RegexOptions.IgnoreCase | RegexOptions.CultureInvariant : RegexOptions.CultureInvariant);
            }
            catch (ArgumentException ex)
            {
                regexError = ex.Message;
            }
        }

        StringComparison comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        Func<System.Object, bool> test = item =>
        {
            object actual = ReadKey(item, key, doc);
            if (ReferenceEquals(actual, NotFound)) return false;

            string actualText = ToText(actual);
            double actualNumber = 0.0;
            bool bothNumbers = expectedIsNumber && TryNumber(actual, out actualNumber);

            switch (op)
            {
                case CompareOp.Equal:          return AreEqual(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison);
                case CompareOp.NotEqual:       return !AreEqual(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison);
                case CompareOp.LessThan:       return Order(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison) < 0;
                case CompareOp.LessOrEqual:    return Order(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison) <= 0;
                case CompareOp.GreaterThan:    return Order(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison) > 0;
                case CompareOp.GreaterOrEqual: return Order(actualText, expectedText, bothNumbers, actualNumber, expectedNumber, comparison) >= 0;
                case CompareOp.Contains:       return actualText.IndexOf(expectedText, comparison) >= 0;
                case CompareOp.StartsWith:     return actualText.StartsWith(expectedText, comparison);
                case CompareOp.EndsWith:       return actualText.EndsWith(expectedText, comparison);
                case CompareOp.TextEquals:     return string.Equals(actualText, expectedText, comparison);
                case CompareOp.Wildcards:
                case CompareOp.Regex:          return pattern != null && pattern.IsMatch(actualText);
                default:                       return false;
            }
        };

        return Tuple.Create(Describe(key, expected, expectedIsNumber, op, ignoreCase), test);
    }

    private static FilterItem Combine(List<FilterItem> parts, bool useOr, bool negate)
    {
        string text;
        Func<System.Object, bool> test;

        if (parts.Count == 1)
        {
            text = parts[0].Item1;
            test = parts[0].Item2;
        }
        else
        {
            string glue = useOr ? " | " : " & ";
            text = string.Join(glue, parts.Select(p => "(" + p.Item1 + ")"));
            Func<System.Object, bool>[] tests = parts.Select(p => p.Item2).ToArray();
            test = useOr
                ? (Func<System.Object, bool>)(x => tests.Any(t => SafeInvoke(t, x)))
                : (x => tests.All(t => SafeInvoke(t, x)));
        }

        if (negate)
        {
            Func<System.Object, bool> inner = test;
            text = "!(" + text + ")";
            test = x => !SafeInvoke(inner, x);
        }

        return Tuple.Create(text, test);
    }

    private static string Describe(string key, object expected, bool expectedIsNumber, CompareOp op, bool ignoreCase)
    {
        string subject = key.Length == 0 ? "x" : "x." + key;
        string literal = expectedIsNumber && !(expected is string)
            ? ToText(expected)
            : "\"" + ToText(expected).Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        string caseArg  = ignoreCase ? ", IgnoreCase" : string.Empty;
        string caseFlag = ignoreCase ? " /i" : string.Empty;

        switch (op)
        {
            case CompareOp.Equal:          return subject + " = "  + literal + caseFlag;
            case CompareOp.NotEqual:       return subject + " != " + literal + caseFlag;
            case CompareOp.LessThan:       return subject + " < "  + literal;
            case CompareOp.LessOrEqual:    return subject + " <= " + literal;
            case CompareOp.GreaterThan:    return subject + " > "  + literal;
            case CompareOp.GreaterOrEqual: return subject + " >= " + literal;
            case CompareOp.Contains:       return subject + ".Contains("   + literal + caseArg + ")";
            case CompareOp.StartsWith:     return subject + ".StartsWith(" + literal + caseArg + ")";
            case CompareOp.EndsWith:       return subject + ".EndsWith("   + literal + caseArg + ")";
            case CompareOp.TextEquals:     return subject + ".TextEquals(" + literal + caseArg + ")";
            case CompareOp.Wildcards:      return subject + ".Like("       + literal + caseArg + ")";
            case CompareOp.Regex:          return subject + ".Matches("    + literal + caseArg + ")";
            default:                       return subject;
        }
    }

    #endregion

    #region Comparison helpers

    private static bool AreEqual(string a, string b, bool numbers, double x, double y, StringComparison comparison)
    {
        if (numbers) return Math.Abs(x - y) <= NumberTolerance * Math.Max(1.0, Math.Max(Math.Abs(x), Math.Abs(y)));

        bool ba, bb;
        if (bool.TryParse(a, out ba) && bool.TryParse(b, out bb)) return ba == bb;

        return string.Equals(a, b, comparison);
    }

    private static int Order(string a, string b, bool numbers, double x, double y, StringComparison comparison)
    {
        if (numbers)
        {
            if (AreEqual(a, b, true, x, y, comparison)) return 0;
            return x < y ? -1 : 1;
        }
        return string.Compare(a, b, comparison);
    }

    private static bool TryNumber(object value, out double number)
    {
        number = 0.0;
        if (value == null || value is bool || value is Enum) return false;

        if (value is double || value is float || value is int || value is long ||
            value is short || value is decimal || value is uint || value is ulong ||
            value is ushort || value is byte || value is sbyte)
        {
            number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            return true;
        }

        string text = value as string;
        return text != null && double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);
    }

    private static string ToText(object value)
    {
        if (value == null) return string.Empty;

        string s = value as string;
        if (s != null) return s;

        Layer layer = value as Layer;
        if (layer != null) return layer.Name ?? string.Empty;

        RhinoObject rhinoObject = value as RhinoObject;
        if (rhinoObject != null) return rhinoObject.Id.ToString();

        if (value is Color)
        {
            Color c = (Color)value;
            return c.IsNamedColor ? c.Name : c.R + "," + c.G + "," + c.B;
        }

        IFormattable formattable = value as IFormattable;
        if (formattable != null && !(value is Enum)) return formattable.ToString(null, CultureInfo.InvariantCulture);

        // Objects with no readable text of their own (e.g. Rhino 8 model layers): use their Name.
        string plain = value.ToString();
        Type type = value.GetType();
        if (plain == type.FullName || plain == type.Name)
        {
            object name = ReflectMember(value, "Name");
            if (name is string) return (string)name;
        }

        return plain;
    }

    private static bool SafeInvoke(Func<System.Object, bool> test, object item)
    {
        try { return test(item); }
        catch { return false; }
    }

    #endregion

    #region Property path reading

    // Reads "Layer.Parent.Name" style paths. Returns NotFound when a step does not exist.
    private static object ReadKey(object item, string key, RhinoDoc doc)
    {
        RhinoObject rhinoObject = AsRhinoObject(item, doc);
        object root = rhinoObject ?? Unwrap(item);

        if (string.IsNullOrEmpty(key)) return root;

        string[] steps = key.Split('.');
        object result = Walk(root, steps, doc);

        // Rhino 8 model objects etc.: retry through their document object (Id).
        if (ReferenceEquals(result, NotFound) && rhinoObject == null && root != null)
        {
            RhinoObject viaId = AsRhinoObject(ReadMember(root, "Id", doc), doc);
            if (viaId != null) result = Walk(viaId, steps, doc);
        }

        return result;
    }

    private static object Walk(object current, string[] steps, RhinoDoc doc)
    {
        foreach (string rawStep in steps)
        {
            string step = rawStep.Trim();
            if (step.Length == 0) continue;
            if (current == null) return null; // e.g. a top-level layer has no parent

            current = ReadMember(current, step, doc);
            if (ReferenceEquals(current, NotFound)) return NotFound;
        }
        return current;
    }

    private static object ReadMember(object target, string name, RhinoDoc doc)
    {
        if (target == null) return NotFound;

        // ---- Friendly names for Rhino objects ---------------------------------
        RhinoObject rhinoObject = target as RhinoObject;
        if (rhinoObject != null)
        {
            RhinoDoc owner = rhinoObject.Document ?? doc;
            ObjectAttributes attributes = rhinoObject.Attributes;

            switch (name.ToLowerInvariant())
            {
                case "layer":    return owner == null ? null : owner.Layers.FindIndex(attributes.LayerIndex);
                case "name":     return attributes.Name ?? string.Empty;
                case "color":
                case "colour":   return owner == null ? attributes.ObjectColor : attributes.DrawColor(owner);
                case "usertext": return new UserTextView(attributes);
            }

            object direct = ReflectMember(target, name);
            if (!ReferenceEquals(direct, NotFound)) return direct;

            object fromAttributes = ReflectMember(attributes, name);
            if (!ReferenceEquals(fromAttributes, NotFound)) return fromAttributes;

            return ReflectMember(rhinoObject.Geometry, name);
        }

        // ---- Layers -----------------------------------------------------------
        Layer layer = target as Layer;
        if (layer != null)
        {
            string lower = name.ToLowerInvariant();
            if (lower == "parent")
            {
                if (layer.ParentLayerId == Guid.Empty || doc == null) return null;
                return doc.Layers.FindId(layer.ParentLayerId);
            }
            if (lower == "usertext") return new UserTextView(layer);
        }

        // ---- User text --------------------------------------------------------
        UserTextView userText = target as UserTextView;
        if (userText != null)
        {
            string text = userText.Get(name);
            return text ?? NotFound;
        }

        // ---- Dictionaries -----------------------------------------------------
        IDictionary dictionary = target as IDictionary;
        if (dictionary != null && dictionary.Contains(name)) return dictionary[name];

        return ReflectMember(target, name);
    }

    // Public property, field or parameterless method, upper/lower case ignored.
    private static object ReflectMember(object target, string name)
    {
        if (target == null) return NotFound;

        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase;
        Type type = target.GetType();

        try
        {
            PropertyInfo property = type.GetProperties(flags)
                .FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)
                                  && p.GetIndexParameters().Length == 0);
            if (property != null) return property.GetValue(target, null);

            FieldInfo field = type.GetField(name, flags);
            if (field != null) return field.GetValue(target);

            MethodInfo method = type.GetMethods(flags)
                .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase)
                                  && m.GetParameters().Length == 0
                                  && m.ReturnType != typeof(void)
                                  && !m.IsGenericMethodDefinition);
            if (method != null) return method.Invoke(target, null);
        }
        catch
        {
            return NotFound;
        }

        return NotFound;
    }

    private static RhinoObject AsRhinoObject(object item, RhinoDoc doc)
    {
        if (item == null || doc == null) return null;

        RhinoObject direct = item as RhinoObject;
        if (direct != null) return direct;

        IGH_GeometricGoo geometricGoo = item as IGH_GeometricGoo;
        if (geometricGoo != null && geometricGoo.IsReferencedGeometry)
            return doc.Objects.FindId(geometricGoo.ReferenceID);

        object value = Unwrap(item);
        if (value is Guid && (Guid)value != Guid.Empty)
            return doc.Objects.FindId((Guid)value);

        return null;
    }

    private static object Unwrap(object item)
    {
        GH_ObjectWrapper wrapper = item as GH_ObjectWrapper;
        if (wrapper != null) return wrapper.Value;

        IGH_Goo goo = item as IGH_Goo;
        if (goo != null) return goo.ScriptVariable();

        return item;
    }

    private static FilterItem AsFilter(object raw)
    {
        object value = Unwrap(raw);
        return value as FilterItem;
    }

    // Small helper so "UserText.Floor" reads the user text key "Floor".
    private sealed class UserTextView
    {
        private readonly ObjectAttributes _attributes;
        private readonly Layer _layer;

        public UserTextView(ObjectAttributes attributes) { _attributes = attributes; }
        public UserTextView(Layer layer) { _layer = layer; }

        public string Get(string key)
        {
            if (_attributes != null) return _attributes.GetUserString(key);
            if (_layer != null) return _layer.GetUserString(key);
            return null;
        }

        public override string ToString() { return "UserText"; }
    }

    #endregion

    #region Grasshopper helpers

    // Uses the raw input items (with their Rhino reference) when the input is a single list.
    private List<System.Object> GetOriginalItems(List<System.Object> objects)
    {
        IGH_Param param = Component.Params.Input.FirstOrDefault(p => p.Name == ObjectsParamName);
        if (param != null && param.VolatileData.PathCount == 1 && param.VolatileData.DataCount == objects.Count)
        {
            IList branch = param.VolatileData.get_Branch(0);
            if (branch != null && branch.Count == objects.Count)
                return branch.Cast<System.Object>().ToList();
        }
        return objects;
    }

    private static bool TryParseOperator(string text, out CompareOp op)
    {
        op = CompareOp.Equal;
        if (string.IsNullOrWhiteSpace(text)) return true;

        string t = text.Trim().ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty);

        int index;
        if (int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out index)
            && index >= 0 && index < OperatorTable.Length)
        {
            op = (CompareOp)index;
            return true;
        }

        switch (t)
        {
            case "=": case "==": case "equal": case "equals": case "eq":
                op = CompareOp.Equal; return true;
            case "!=": case "≠": case "<>": case "notequal": case "ne":
                op = CompareOp.NotEqual; return true;
            case "<": case "lessthan": case "lt":
                op = CompareOp.LessThan; return true;
            case "<=": case "≤": case "lessorequal": case "le":
                op = CompareOp.LessOrEqual; return true;
            case ">": case "greaterthan": case "gt":
                op = CompareOp.GreaterThan; return true;
            case ">=": case "≥": case "greaterorequal": case "ge":
                op = CompareOp.GreaterOrEqual; return true;
            case "contains": case "∋":
                op = CompareOp.Contains; return true;
            case "startswith": case "starts":
                op = CompareOp.StartsWith; return true;
            case "endswith": case "ends":
                op = CompareOp.EndsWith; return true;
            case "textequals": case "text":
                op = CompareOp.TextEquals; return true;
            case "wildcards": case "wildcard": case "like":
                op = CompareOp.Wildcards; return true;
            case "regex": case "regularexpression": case "re":
                op = CompareOp.Regex; return true;
        }
        return false;
    }

    private static bool TryParseJoin(string text, out bool useOr)
    {
        useOr = false;
        if (string.IsNullOrWhiteSpace(text)) return true;

        switch (text.Trim().ToLowerInvariant())
        {
            case "and": case "&": case "&&": useOr = false; return true;
            case "or":  case "|": case "||": useOr = true;  return true;
        }
        return false;
    }

    // Builds a drop-down list of every operator and wires it into Operator (once).
    private void EnsureOperatorList()
    {
        if (_operatorListBuilt) return;
        _operatorListBuilt = true;

        IGH_Param param = Component.Params.Input.FirstOrDefault(p => p.Name == OperatorParamName);
        GH_Document ghDoc = Component.OnPingDocument();
        if (param == null || ghDoc == null || param.SourceCount > 0) return;

        ghDoc.ScheduleSolution(5, d =>
        {
            if (param.SourceCount > 0) return;

            var list = new GH_ValueList();
            list.CreateAttributes();
            list.NickName = "Operator";
            list.ListMode = GH_ValueListMode.DropDown;
            list.ListItems.Clear();
            foreach (string[] row in OperatorTable)
                list.ListItems.Add(new GH_ValueListItem(row[0], "\"" + row[1] + "\""));
            list.SelectItem(0);

            RectangleF bounds = param.Attributes.Bounds;
            list.Attributes.Pivot = new PointF(bounds.Left - 200f, bounds.Top);

            d.AddObject(list, false);
            param.AddSource(list);
            Component.ExpireSolution(false);
        });
    }

    private void ApplyTooltips()
    {
        if (Component == null || !PinsChanged()) return;
        // Matched by parameter name, so reordering parameters does not shift the tips.
        var tips = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "Objects",    "Objects (object list): Items to test. Rhino objects, referenced geometry, Guids, numbers or text. Optional: leave empty to only build a Filter. List access." },
            { "Key",        "Key (string): Property to read from each object, e.g. 'Layer.Parent', 'Name', 'ObjectType', 'Layer.FullPath', 'UserText.Floor'. Empty = compare the object itself. Item access." },
            { "Value",      "Value (object): Value to compare against, e.g. 'Mesh', 'subtract', 3.5. Empty = no rule of its own; only Chain filters are combined. Item access." },
            { "Operator",   "Operator (string): Equal, NotEqual, LessThan, LessOrEqual, GreaterThan, GreaterOrEqual, Contains, StartsWith, EndsWith, TextEquals, Wildcards, Regex. Symbols like = != < <= > >= also work. Item access." },
            { "IgnoreCase", "IgnoreCase (bool): True = 'WALL' and 'wall' count as the same text. Default False. Item access." },
            { "Negate",     "Negate (bool): True = flips the final result of this component (NOT). Default False. Item access." },
            { "Chain",      "Chain (object list): Filter outputs of other Compare components, combined with this rule using Join. List access." },
            { "Join",       "Join (string): And or Or. How Chain filters and this rule are combined. Default And. Item access." },
            { "Filter",     "Filter (object): The finished filter. Connect it to the Chain input of another Compare component." },
            { "Expression", "Expression (string): The filter as readable text, e.g. x => (x.Layer.Parent.Contains(\"subtract\")) & (x.ObjectType = \"Mesh\")." },
            { "Pass",       "Pass (object list): Objects that match the filter. Referenced Rhino objects keep their reference." },
            { "Fail",       "Fail (object list): Objects that do not match the filter." },
            { "Mask",       "Mask (bool list): True / False for every object, same order as Objects. Use with Cull Pattern or Dispatch." }
        };

        string tip;
        foreach (IGH_Param param in Component.Params.Input)
            if (tips.TryGetValue(param.Name, out tip)) param.Description = tip;

        foreach (IGH_Param param in Component.Params.Output)
            if (tips.TryGetValue(param.Name, out tip)) param.Description = tip;

    }

    #endregion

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
