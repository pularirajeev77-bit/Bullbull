/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2026-04-05)
  Component: DeleteFiles
  Description:
    Deletes all files in a specified folder matching a given extension.
    Triggered by a Boolean push button. Deletion is PERMANENT (no Recycle Bin).
*/

using System;
using System.IO;
using System.Collections.Generic;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
		string FolderPath,
		string FileExtension,
		bool Button,
		ref object Deleted,
		ref object Message)
    {
        // 1. Set Component Metadata + pin tooltips (kept up to date)
        bool newComponent = this.Component != null && this.Component.Message != "DeleteFiles v0.0.1";
        if (this.Component != null && (PinsChanged() | newComponent))
        {
            this.Component.Message = "DeleteFiles v0.0.1";
            if (newComponent) this.Component.NickName = "DeleteFiles";
            this.Component.Name = "DeleteFiles";
            this.Component.Description =
                "Deletes all files with a given extension from a folder. PERMANENT - files do not go to the Recycle Bin. Runs only when Button is True.";

            SetTip(this.Component.Params.Input, 0, "FolderPath",
                "Folder to delete files from (absolute path). Only this folder, not sub-folders. Item access.");
            SetTip(this.Component.Params.Input, 1, "FileExtension",
                "Extension to match, e.g. .bak or txt. Only files with exactly this extension are deleted. Item access.");
            SetTip(this.Component.Params.Input, 2, "Button",
                "Set True (a button) to delete NOW. Deletion is PERMANENT - no Recycle Bin. Item access.");
            SetTip(this.Component.Params.Output, 0, "Deleted",
                "Names of the files that were deleted (and any that failed, marked with their error).");
            SetTip(this.Component.Params.Output, 1, "Message",
                "Message about the last run: how many files were deleted, or why none were.");
        }

        // 2. Initialize safe outputs
        var deletedList = new List<string>();
        string message = "";

        try
        {
            // 3. Safety checks
            if (!Button)
            {
                Message = "Toggle Button to True to delete files.";
                Deleted = deletedList;
                return;
            }

            if (string.IsNullOrWhiteSpace(FolderPath) || !Directory.Exists(FolderPath))
            {
                message = "Folder not found: " + FolderPath;
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, message);
                Message = message;
                Deleted = deletedList;
                return;
            }

            if (string.IsNullOrWhiteSpace(FileExtension))
            {
                message = "No file extension provided (e.g. '.txt' or '.bak').";
                this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, message);
                Message = message;
                Deleted = deletedList;
                return;
            }

            // 4. File Deletion Logic
            // Normalize extension
            string ext = FileExtension.Trim();
            if (!ext.StartsWith(".")) ext = "." + ext;

            // Collect matching files, then filter to an EXACT extension match.
            // Directory.GetFiles("*.bak") also returns files whose extension
            // merely STARTS with "bak" when the pattern extension is 3 chars
            // (a documented Windows quirk, e.g. "*.xls" also matches ".xlsx"),
            // so without this filter it could delete more than intended.
            string[] found = Directory.GetFiles(FolderPath, "*" + ext, SearchOption.TopDirectoryOnly);

            var files = new List<string>();
            foreach (string f in found)
            {
                if (string.Equals(Path.GetExtension(f), ext, StringComparison.OrdinalIgnoreCase))
                    files.Add(f);
            }

            int count = 0;
            int failed = 0;

            foreach (string file in files)
            {
                try
                {
                    File.Delete(file);
                    deletedList.Add(Path.GetFileName(file));
                    count++;
                }
                catch (Exception ex)
                {
                    // Track specific file errors (e.g. file in use)
                    deletedList.Add(Path.GetFileName(file) + " -> FAILED: " + ex.Message);
                    failed++;
                }
            }

            // 5. Final Message status
            if (count == 0 && failed == 0)
                message = "No '" + ext + "' files found in folder.";
            else
            {
                message = "Deleted " + count + " file(s) with extension '" + ext + "'.";
                if (failed > 0)
                {
                    message += " " + failed + " could not be deleted.";
                    this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                        failed + " file(s) could not be deleted (see Deleted output).");
                }
            }
        }
        catch (Exception ex)
        {
            message = "System Error: " + ex.Message;
            this.Component?.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }

        // 6. Final Assignment to Output Pins
        Deleted = deletedList;
        Message = message;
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
