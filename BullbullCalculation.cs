/*
  Author: Rajeev Pulari + ChatGPT
  Rhino 8 | Grasshopper C#
  Version: 0.0.2  (2026-12-31)
  Component: BullbullCalculation
  Description:
    Calculates weight (kg), area (m²), and volume (m³) from Breps.
    Auto-adaptive (item/list/tree via GH access modes).
*/

using System;
using System.Collections.Generic;
using Rhino.Geometry;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;

public class Script_Instance : GH_ScriptInstance
{
    // Professional Signature: Strongly Typed Inputs for Rhino 8
    // Outputs: ref object Weight, ref object Area, ref object Volume, ref object VolumeRaw
    private void RunScript(
		List<Brep> Breps,
		double Density,
		string ModelUnits,
		ref object Weight,
		ref object Area,
		ref object Volume,
		ref object VolumeRaw)
    {
        // 1. Set Component Metadata (Rhino 8 Native)
        // Check prevents unnecessary UI refreshes which can disrupt data streams
        bool newComponent = this.Component != null && this.Component.Message != "BullbullCalculation v0.0.2";
        if (this.Component != null && (PinsChanged() | newComponent))
        {
            this.Component.Message = "BullbullCalculation v0.0.2";
            if (newComponent) this.Component.NickName = "BullbullCalculation";
            this.Component.Name = "BullbullCalculation";
            this.Component.Description = "Weight, area and volume of solids (Breps).";

            // Tooltips: hover text shown on each input/output pin. Set once,
            // inside the same guard, so it isn't rewritten every solution.
            SetTip(this.Component.Params.Input,  0, "Breps",      "Closed solids (Breps) to measure (list). List access.");
            SetTip(this.Component.Params.Input,  1, "Density",    "Material density in kg/m3 (steel ~ 7850, concrete ~ 2400). Item access.");
            SetTip(this.Component.Params.Input,  2, "ModelUnits", "Rhino file units: mm, cm or m. Anything else gives 0. Item access.");
            SetTip(this.Component.Params.Output, 0, "Weight",         "Weight in kilograms (volume in m3 x Density).");
            SetTip(this.Component.Params.Output, 1, "Area",       "Surface area in square metres (m2).");
            SetTip(this.Component.Params.Output, 2, "Volume",        "Volume in cubic metres (m3).");
            SetTip(this.Component.Params.Output, 3, "VolumeRaw",     "Volume in the model's own units, before conversion.");

            // The built-in "out" text pin is not needed: errors show on the component.
            HideOutPin();
        }

        // 2. Initialize Output Lists
        var weights = new List<double>();
        var areas = new List<double>();
        var volumes = new List<double>();
        var raws = new List<double>();

        try
        {
            // 3. Early exit if no geometry
            if (Breps == null || Breps.Count == 0)
            {
                Weight = weights; Area = areas; Volume = volumes; VolumeRaw = raws;
                return;
            }

            // 4. Unit Conversion Setup
            string units = (ModelUnits ?? "mm").Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(units)) units = "mm";

            // 5. Process each Brep independently
            foreach (Brep brep in Breps)
            {
                if (brep == null)
                {
                    weights.Add(double.NaN);
                    areas.Add(double.NaN);
                    volumes.Add(double.NaN);
                    raws.Add(double.NaN);
                    continue;
                }

                // Compute Mass Properties
                VolumeMassProperties vProps = VolumeMassProperties.Compute(brep);
                AreaMassProperties aProps = AreaMassProperties.Compute(brep);

                if (vProps == null || aProps == null)
                {
                    weights.Add(double.NaN);
                    areas.Add(double.NaN);
                    volumes.Add(double.NaN);
                    raws.Add(double.NaN);
                    continue;
                }

                double rawVol = vProps.Volume;
                double rawArea = aProps.Area;
                double vol_m3 = 0;
                double area_m2 = 0;

                // Professional Unit Conversion (Logic Preserved)
                switch (units)
                {
                    case "mm": 
                        vol_m3 = rawVol * 1e-9; 
                        area_m2 = rawArea * 1e-6; 
                        break;
                    case "cm": 
                        vol_m3 = rawVol * 1e-6; 
                        area_m2 = rawArea * 1e-4; 
                        break;
                    case "m":  
                        vol_m3 = rawVol;         
                        area_m2 = rawArea;         
                        break;
                    default:   
                        vol_m3 = 0; 
                        area_m2 = 0; 
                        break;
                }

                double weight_kg = vol_m3 * Density;

                weights.Add(weight_kg);
                areas.Add(area_m2);
                volumes.Add(vol_m3);
                raws.Add(rawVol);
            }
        }
        catch (Exception ex)
        {
            // Errors show as a warning balloon on the component itself
            if (this.Component != null)
                this.Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "BullbullCalculation: " + ex.Message);
            Weight = Area = Volume = VolumeRaw = null;
            return;
        }

        // 6. Final Assignment to Output Pins
        Weight = weights;
        Area = areas;
        Volume = volumes;
        VolumeRaw = raws;
    }

    // Turns off Rhino 8's built-in "out" text pin (same as right-click >
    // Standard Output/Error Parameter). Pins must not change while Grasshopper is
    // calculating, so the switch is made just before the next solution.
    private void HideOutPin()
    {
        IGH_Component comp = this.Component;
        GH_Document doc = this.GrasshopperDocument;
        if (comp == null || doc == null) return;

        var outSwitch = comp.GetType().GetProperty("UsingStandardOutputParam");
        if (outSwitch == null || !outSwitch.CanWrite || !true.Equals(outSwitch.GetValue(comp, null))) return;

        doc.ScheduleSolution(5, d =>
        {
            outSwitch.SetValue(comp, false, null);
            var pins = comp as IGH_VariableParameterComponent;
            if (pins != null) pins.VariableParameterMaintenance();
            comp.Params.OnParametersChanged();
            comp.ExpireSolution(false);
        });
    }

    // Sets the name, nickname and hover tooltip of one input/output pin,
    // guarding the index in case the component has fewer params than expected.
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