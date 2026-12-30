/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-05)
  Component: RhinoModelFolder

  Description:
    Retrieves:
      • RhinoPath - the folder that contains the saved Rhino model (.3dm)
      • GrasshopperPath - the full path of the saved Grasshopper file (.gh / .ghx)
    Works only when the files have been saved.
*/

using System;
using System.IO;
using Rhino;
using Grasshopper;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(bool Get, ref object RhinoPath, ref object GrasshopperPath)
    {
        // 1. Set Component Metadata + pin tooltips (kept up to date)
        bool newComponent = this.Component != null && this.Component.Message != "RhinoModelFolder v0.0.1";
        if (this.Component != null && (PinsChanged() | newComponent))
        {
            this.Component.Message = "RhinoModelFolder v0.0.1";
            if (newComponent) this.Component.NickName = "RhinoModelFolder";
            this.Component.Name = "RhinoModelFolder";
            this.Component.Description =
                "Gets the folder of the saved Rhino model (.3dm) and the full path of the saved Grasshopper file. Works only after the files are saved.";

            SetTip(this.Component.Params.Input, 0, "Get",
                "Set True to read the paths. False = idle. Item access.");
            SetTip(this.Component.Params.Output, 0, "RhinoPath",
                "Folder that contains the saved .3dm file. Warns if the Rhino file is not saved yet.");
            SetTip(this.Component.Params.Output, 1, "GrasshopperPath",
                "Full path of the saved Grasshopper file (.gh / .ghx). Warns if it is not saved yet.");
        }

        // 2. Defaults (safe startup)
        RhinoPath = "Toggle Get to True";
        GrasshopperPath = "Toggle Get to True";

        if (!Get) return;

        try
        {
            // 3. Rhino model (.3dm) folder
            RhinoDoc doc = RhinoDoc.ActiveDoc;
            if (doc == null || string.IsNullOrEmpty(doc.Path))
            {
                RhinoPath = "Rhino document not saved.";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Rhino document not saved.");
            }
            else
            {
                RhinoPath = Path.GetDirectoryName(doc.Path);
            }

            // 4. Grasshopper document (.gh / .ghx) path
            // Use THIS component's own document rather than the active canvas:
            // OnPingDocument() returns the document the component lives in, so
            // it still works when another Grasshopper window has focus.
            GH_Document ghDoc = this.Component?.OnPingDocument();
            if (ghDoc == null)
                ghDoc = Grasshopper.Instances.ActiveCanvas?.Document;

            if (ghDoc == null || string.IsNullOrEmpty(ghDoc.FilePath))
            {
                GrasshopperPath = "Grasshopper file not saved.";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Grasshopper file not saved.");
            }
            else
            {
                GrasshopperPath = ghDoc.FilePath;
            }
        }
        catch (Exception ex)
        {
            // Show the error on the pin AND as a red balloon
            RhinoPath = "Error: " + ex.Message;
            GrasshopperPath = "Error: " + ex.Message;
            this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Path retrieval error: " + ex.Message);
        }
    }

    // Sets the name, nickname and hover tooltip of one input/output pin,
    // guarded by index in case the component has fewer params than expected.
    private void SetTip(System.Collections.Generic.IList<IGH_Param> ps, int i, string name, string tip)
  {
    // Pins are matched by NAME (the script variable), not by position 'i':
    // Rhino 8 script components can have an extra "out" pin first, which
    // shifted position-based tooltips onto the wrong pins. Name is never
    // changed (it is the script variable) - only NickName and Description.
    if (ps == null) return;
    IGH_Param hit = null;
    foreach (IGH_Param p in ps)
      if (string.Equals(p.Name, name, System.StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
    if (hit == null)
      foreach (IGH_Param p in ps)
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
