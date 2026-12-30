/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-05)
  Component: CreateFolder
  Description:
    Creates a folder at the specified path + name.
    Executes only when 'Create' toggle is True.
*/

using System;
using System.IO;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
		string Path,
		string Name,
		bool Create,
		ref object FolderPath,
		ref object Message)
    {
        // 1. Set Component Metadata + pin tooltips (kept up to date)
        bool newComponent = this.Component != null && this.Component.Message != "CreateFolder v0.0.1";
        if (this.Component != null && (PinsChanged() | newComponent))
        {
            this.Component.Message = "CreateFolder v0.0.1";
            if (newComponent) this.Component.NickName = "CreateFolder";
            this.Component.Name = "CreateFolder";
            this.Component.Description =
                "Creates a folder at Path\\Name. Runs only when Create is True.";

            SetTip(this.Component.Params.Input, 0, "Path",
                "Base folder that will contain the new folder (an absolute path like C:\\Jobs). Item access.");
            SetTip(this.Component.Params.Input, 1, "Name",
                "Name of the folder to create inside Path. May include sub-folders (a\\b makes both). Item access.");
            SetTip(this.Component.Params.Input, 2, "Create",
                "Set True to actually create the folder. False = preview the path only, nothing is written. Item access.");
            SetTip(this.Component.Params.Output, 0, "FolderPath",
                "The full path (Path + Name), whether or not it was created.");
            SetTip(this.Component.Params.Output, 1, "Message",
                "Status: created, already exists, waiting for Create, or an error.");
        }

        // 2. Initialize defaults
        FolderPath = null;
        Message = "";

        try
        {
            // 3. Input validation
            if (string.IsNullOrWhiteSpace(Path))
            {
                Message = "Please provide a valid base path.";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, (string)Message);
                return;
            }

            if (string.IsNullOrWhiteSpace(Name))
            {
                Message = "Please provide a folder name.";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, (string)Message);
                return;
            }

            // Trim leading slashes on Name. Path.Combine("C:\\Jobs", "\\Sub")
            // ignores the base and returns "\\Sub", so a stray leading slash
            // would silently create the folder in the wrong place.
            string cleanName = Name.Trim().TrimStart('\\', '/');

            // Reject characters that are never legal in a path. Separators
            // (\ /) are NOT in this set, so a sub-folder name like a\b still
            // works; anything else illegal is left to the try/catch below.
            if (cleanName.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0)
            {
                Message = "Folder name contains invalid characters.";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, (string)Message);
                return;
            }

            // 4. Path Logic
            string target = System.IO.Path.Combine(Path.Trim(), cleanName);
            FolderPath = target;

            if (!Create)
            {
                Message = "Set 'Create' = True to make the folder.";
                return;
            }

            // 5. Execution Logic
            if (!Directory.Exists(target))
            {
                Directory.CreateDirectory(target);
                Message = "Folder created: " + target;
            }
            else
            {
                Message = "Folder already exists: " + target;
            }
        }
        catch (Exception ex)
        {
            // Show the error on the output pin AND as a red balloon
            Message = "Error: " + ex.Message;
            this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Folder creation error: " + ex.Message);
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
