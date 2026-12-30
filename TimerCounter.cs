/*
  Author: Rajeev Pulari + Gemini
  Rhino 8 | Grasshopper C#
  Version: 0.0.1  (2025-11-10)
  Component: TimerCounter v0.0.1
  Description:
    A counter driven by System.Diagnostics.Stopwatch. Counts up from start to
    end, one step per 'Delay' milliseconds, and can loop or reset. State is
    kept PER COMPONENT across solutions, so several timers can run at once.
*/

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

using Rhino;
using Rhino.Geometry;

using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Types;

public class Script_Instance : GH_ScriptInstance
{
  // Per-component state. The original used STATIC fields, so every Timer
  // Counter on the canvas shared one counter/stopwatch and fought each other.
  // Keyed by the component's InstanceGuid, each component now keeps its own
  // state, and it still persists across solutions.
  private class TState
  {
    public double counter = 0;
    public bool isRunning = false;
    public Stopwatch watch = new Stopwatch();
  }
  private static readonly Dictionary<Guid, TState> _states = new Dictionary<Guid, TState>();

  private void RunScript(
		int Start,
		int End,
		double Delay,
		bool Loop,
		bool Run,
		bool Reset,
		ref object Value,
		ref object Percent)
  {
    // 0) Metadata (names/tooltips once) + live status message every solve
    if (this.Component != null)
    {
      bool newComponent = this.Component.Name != "TimerCounter";
      if (PinsChanged() | newComponent)
      {
        this.Component.Name = "TimerCounter";
        if (newComponent) this.Component.NickName = "TimerCounter";
        this.Component.Description =
            "Counts up from Start to End, one step per 'Delay' ms. Can loop or reset. Each component keeps its own state.";

        SetTip(this.Component.Params.Input, 0, "Start", "First value of the count. Item access.");
        SetTip(this.Component.Params.Input, 1, "End",   "Last count value (must be greater than Start). Item access.");
        SetTip(this.Component.Params.Input, 2, "Delay", "Milliseconds per step. 0 or less uses 100. Item access.");
        SetTip(this.Component.Params.Input, 3, "Loop",  "True = jump back to Start after reaching End instead of stopping. Item access.");
        SetTip(this.Component.Params.Input, 4, "Run",   "True = count. False = pause (keeps the current value). Item access.");
        SetTip(this.Component.Params.Input, 5, "Reset", "True = set the count back to Start and stop. Item access.");
        SetTip(this.Component.Params.Output, 0, "Value",   "Current value of the count.");
        SetTip(this.Component.Params.Output, 1, "Percent", "Progress from Start to End, 0-100 %.");
      }
      this.Component.Message = Run ? "Counting..." : "Paused";
    }

    // Get this component's own state
    Guid key = (this.Component != null) ? this.Component.InstanceGuid : Guid.Empty;
    TState st;
    if (!_states.TryGetValue(key, out st))
    {
      st = new TState { counter = Start };
      _states[key] = st;
    }

    // 1) Safety defaults
    if (Delay <= 0) Delay = 100;

    // end must be strictly greater than Start (this counter only counts up).
    // Original only handled end == start; end < start would snap straight to
    // end. Both degenerate cases now return cleanly.
    if (End <= Start)
    {
      st.isRunning = false;
      st.watch.Reset();
      Value = (double)Start;
      Percent = 100.0;
      return;
    }

    // 2) Reset
    if (Reset)
    {
      st.counter = Start;
      st.isRunning = false;
      st.watch.Reset();
    }

    // 3) Run
    if (Run)
    {
      if (!st.isRunning)
      {
        st.watch.Restart();
        st.isRunning = true;
      }
      else
      {
        double elapsed = st.watch.Elapsed.TotalMilliseconds;
        if (elapsed >= Delay)
        {
          int steps = (int)(elapsed / Delay);
          st.counter += steps;
          st.watch.Restart();

          if (st.counter >= End)
          {
            if (Loop)
              st.counter = Start;
            else
            {
              st.counter = End;
              st.isRunning = false;
              st.watch.Reset();
            }
          }
        }
      }

      // Re-run on the next frame while counting. This is the standard
      // self-updating-timer trick; the stopwatch above is what actually
      // paces the steps, so this just keeps the component alive.
      if (st.isRunning)
        this.Component.ExpireSolution(true);
    }
    else
    {
      st.isRunning = false;
      st.watch.Stop(); // pause, keep progress
    }

    // 4) Outputs
    Value = st.counter;

    double totalRange = (double)End - Start;
    double pctVal = ((st.counter - Start) / totalRange) * 100.0;
    Percent = Math.Max(0.0, Math.Min(100.0, pctVal));
  }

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
