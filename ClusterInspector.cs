/*
  Component : ClusterInspector
  Author    : Rajeev Pulari
  Version   : 0.0.1  (2026-12-30)
  Platform  : Rhino 8 | Grasshopper C# Script

  Purpose
  -------
  Finds a named GH_Cluster on the canvas and, by reflection, reads its first
  internal (non-public) field - a 16-byte value - as Base64. When Overwrite is
  On, that field is replaced with a fixed built-in value. Used to inspect, and
  optionally patch, the internal GUID field of locked clusters.

  Inputs
  ------
  Overwrite   (item) False = read only (default). True = replace the field.
  ClusterName (item) NickName of the target cluster on the canvas.

  Outputs
  -------
  Log         Status and result lines: the field name, its Base64 value before,
              and (when overwritten) after.

  Notes
  -----
  - The target is the FIRST non-public instance field of GH_Cluster. That order
    is not guaranteed by .NET and can differ between Grasshopper builds, so the
    field read/overwritten may not be the one intended - check the Log.
  - A cluster password is not a real security feature in Grasshopper.
*/

using System;
using System.Collections.Generic;
using System.Reflection;
using Grasshopper.Kernel;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(bool Overwrite, string ClusterName, ref object Log)
    {
        SetMetadata();

        Component.Message = Overwrite ? "OVERWRITE" : "READ ONLY";

        var logLines = new System.Text.StringBuilder();
        logLines.AppendLine("=== Cluster Inspector ===");
        logLines.AppendLine("Target : " + ClusterName);
        logLines.AppendLine("Mode   : " + (Overwrite ? "OVERWRITE - internal field will be replaced" : "READ ONLY"));
        logLines.AppendLine("----------------------------");

        // Invalid input: warn (never throw) and stop - project standard.
        if (string.IsNullOrEmpty(ClusterName))
        {
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                "ClusterName is empty - type the NickName of the target cluster.");
            logLines.AppendLine("STATUS : No cluster name given.");
            Log = logLines.ToString();
            return;
        }

        try
        {
            // 1. Resolve the active GH_Document safely.
            GH_Document activeDoc = this.Component.OnPingDocument();
            if (activeDoc == null)
            {
                IGH_Component ownerComponent = this.GrasshopperDocument.Owner as IGH_Component;
                if (ownerComponent != null)
                    activeDoc = ownerComponent.OnPingDocument();
            }
            if (activeDoc == null)
                throw new Exception("Could not resolve active GH_Document.");

            // 2. Find the cluster by NickName.
            var docObjects = activeDoc.Objects;
            object targetObject = null;
            for (int i = 0; i < docObjects.Count; i++)
            {
                if (docObjects[i].NickName == ClusterName)
                {
                    targetObject = docObjects[i];
                    break;
                }
            }
            if (targetObject == null)
                throw new Exception("Cluster not found: \"" + ClusterName + "\"");

            // 3. Cast to GH_Cluster.
            Grasshopper.Kernel.Special.GH_Cluster cluster =
                targetObject as Grasshopper.Kernel.Special.GH_Cluster;
            if (cluster == null)
                throw new Exception("Object \"" + ClusterName + "\" is not a GH_Cluster.");

            // 4. Reflect non-public instance fields.
            Type clusterType = typeof(Grasshopper.Kernel.Special.GH_Cluster);
            FieldInfo[] fields = clusterType.GetFields(
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (fields == null || fields.Length == 0)
                throw new Exception("No non-public instance fields found on GH_Cluster.");

            // 5. Read and log the current field value as Base64.
            string fieldName = fields[0].Name;
            string currentValue = Convert.ToBase64String((byte[]) fields[0].GetValue(cluster));
            logLines.AppendLine("Field  : " + fieldName);
            logLines.AppendLine("Before : " + currentValue);

            // 6. Optionally overwrite the field with the fixed value.
            if (Overwrite)
            {
                fields[0].SetValue(
                    cluster,
                    Convert.FromBase64String("WcakCiz/0YCBPRn/NG5u5A=="));

                string patchedValue = Convert.ToBase64String((byte[]) fields[0].GetValue(cluster));
                logLines.AppendLine("After  : " + patchedValue);
                logLines.AppendLine("----------------------------");
                logLines.AppendLine("STATUS : Internal field overwritten.");
                Component.Message = "OVERWRITTEN";
            }
            else
            {
                logLines.AppendLine("----------------------------");
                logLines.AppendLine("STATUS : Read complete. No changes made.");
            }
        }
        catch (Exception ex)
        {
            logLines.AppendLine("ERROR  : " + ex.Message);
            Component.Message = "ERROR";
            Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, ex.Message);
        }

        Log = logLines.ToString();
    }

    // -------------------------------------------------------------- metadata

    private void SetMetadata()
    {
        if (Component == null || !PinsChanged()) return;

        Component.Name = "ClusterInspector";
        Component.NickName = "ClusterInspector";
        Component.Description =
            "Finds a named GH_Cluster and reads its first internal (non-public) field as Base64; " +
            "when Overwrite is On, replaces that field with a fixed value. " +
            "For inspecting/patching locked clusters. Rajeev Pulari, v0.0.1.";

        SetTip(Component.Params.Input, "Overwrite",
            "False = read only (default). True = replace the cluster's first internal field " +
            "with the fixed built-in value. Item access.");
        SetTip(Component.Params.Input, "ClusterName",
            "NickName of the target cluster on the canvas. Item access.");
        SetTip(Component.Params.Output, "Log",
            "Status and result lines: the field name, its Base64 value before, " +
            "and (when overwritten) after.");
    }

    // Match a pin by Name (the script variable), fall back to NickName.
    // Only NickName/Description are changed - never Name.
    private void SetTip(IList<IGH_Param> ps, string name, string tip)
    {
        if (ps == null) return;
        IGH_Param hit = null;
        foreach (IGH_Param p in ps)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
        if (hit == null)
            foreach (IGH_Param p in ps)
                if (string.Equals(p.NickName, name, StringComparison.OrdinalIgnoreCase)) { hit = p; break; }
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
        foreach (IGH_Param p in Component.Params.Input)
            state.Append(p.InstanceGuid).Append(p.Name).Append(p.NickName).Append(p.Description).Append('|');
        foreach (IGH_Param p in Component.Params.Output)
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
