#region Metadata
/*
  Author      : rajeev pulari / Claude
  Platform    : Rhino 8 | Grasshopper C#
  Version     : 0.0.1  (2026-11-18)
  Component   : LayoutFromTemplate
  NickName    : LayoutFromTemplate
  Description : Creates new layouts by copying template layouts: page size, detail
                views (position, view, scale, projection lock, display mode, layer)
                and all page-space objects (title block, text, lines ...).
                One template or a LIST of templates; names as a list or a TREE:
                  1 template            -> every name from it
                  templates + flat list -> template i -> name i
                  templates + tree      -> branch i -> template i
                (a shorter list reuses its last item, Grasshopper-style)
                Templates come from THIS file, or are picked from ANOTHER .3dm
                (TemplateFile): there they are only borrowed - imported once each,
                copied, then removed - so only the layouts in Names are added.

  Inputs:
    Run          : bool             (Item) - button or toggle; layouts are created once per click
    Template     : List<string>     (List) - template layout name(s) (or numbers, "2")
    Names        : DataTree<string> (Tree) - names of the new layouts (list or tree)
    TemplateFile : string           (Item) - optional .3dm file holding the templates

  Output:
    Report       : string - templates used, then created / skipped / failed per name

  Changes (2026-11-18)
    - Fix: the Run button froze and needed a second click. The layouts were made
      (ImportLayout commands, new pages) INSIDE the Grasshopper solution while the
      button was held, so Grasshopper never saw the release. Run now only queues the
      job; it runs on Rhino's Idle event once the mouse button is up, then the
      component refreshes to show the Report and its messages.
  Earlier changes (2026-10-29)
    - Fix: names were lost. Detail views now get ALL attributes of the template
      detail (object Name, colour, user text ...) - the name used to go only to the
      detail's title. Objects imported from TemplateFile get their Name and user
      text back from the .3dm itself when ImportLayout dropped them (matched by
      object type and position on the page).
    - Fix: every name was made from the FIRST template. If the pins kept the
      access of an older version (Template = item), Grasshopper ran the script once
      per template and the first run made all names from template 1. All templates
      and names are now read straight from the inputs (any access) in ONE run.
    - Fix: ImportLayout may ignore the layout name and bring the same layout every
      time. The imported layout's name is now checked; if it is not the requested
      one it is removed and the file is searched layout by layout (1, 2, 3 ...).
    - Report shows which layout each template resolved to.
    - Template is a list and Names a tree: copy several templates to several names
      (pairing rules above). Each template is imported once; all are removed after.
    - From TemplateFile the template is only borrowed (imported, copied, deleted with
      its page objects and imported layers left empty).
    - TemplateFile input; layout numbers; details copied as a whole view (scale fix).
*/
#endregion

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Display;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;

public class Script_Instance : GH_ScriptInstance
{
    private void RunScript(
		bool Run,
		List<string> Template,
		DataTree<string> Names,
		string TemplateFile,
		ref object Report)
    {
        SetMetadata();

        // All templates and names are read from the inputs below, so the work is done
        // once - later iterations (pins left at item / list access) do nothing.
        if (Iteration > 0) { Report = _lastReport ?? ""; return; }

        // Refresh after the Idle run: show its report and messages, never queue again
        if (_refreshing)
        {
            _refreshing = false;
            foreach (var m in _lastMessages) Component.AddRuntimeMessage(m.Key, m.Value);
            Report = _lastReport ?? "";
            return;
        }

        if (_queued) { Report = "Creating layouts..."; return; }

        if (!Run)
        {
            Report = _lastReport ?? "Press Run to create the layouts.";
            return;
        }

        RhinoDoc doc = RhinoDocument ?? RhinoDoc.ActiveDoc;
        if (doc == null) { _lastMessages.Clear(); Fail(ref Report, "No active Rhino document."); Component.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, Report.ToString()); return; }

        // Never make layouts inside the solution: capture the inputs now and run on Idle,
        // after the button is released (a held button cannot see its release otherwise)
        _qDoc = doc;
        _qTemplates = ReadAllStrings("Template", Template);
        _qNames = ReadTree("Names", Names);
        _qTemplateFile = TemplateFile;
        _queued = true;
        RhinoApp.Idle += OnIdleRun;
        Report = "Creating layouts...";
    }

    // <Custom additional code>
    private string _lastReport = null;

    // ---- run on Idle, once the Run button is released --------------------------------

    private bool _queued = false;
    private bool _refreshing = false;
    private RhinoDoc _qDoc;
    private List<string> _qTemplates;
    private DataTree<string> _qNames;
    private string _qTemplateFile;
    private readonly List<KeyValuePair<GH_RuntimeMessageLevel, string>> _lastMessages =
        new List<KeyValuePair<GH_RuntimeMessageLevel, string>>();

    private void OnIdleRun(object sender, EventArgs e)
    {
        // Button still held: wait for its release so Grasshopper sees it go back to False
        if (System.Windows.Forms.Control.MouseButtons != System.Windows.Forms.MouseButtons.None) return;

        RhinoApp.Idle -= OnIdleRun;
        _queued = false;
        _lastMessages.Clear();

        try
        {
            _lastReport = CreateLayouts(_qDoc, _qTemplates, _qNames, _qTemplateFile);
        }
        catch (Exception ex)
        {
            object r = null;
            Fail(ref r, "Error: " + ex.Message);
        }
        finally
        {
            _qDoc = null;
            _qTemplates = null;
            _qNames = null;
        }

        // Show Report and messages
        if (Component != null && Component.OnPingDocument() != null)
        {
            _refreshing = true;
            Component.ExpireSolution(true);
        }
    }

    private string CreateLayouts(RhinoDoc doc, List<string> templateInput, DataTree<string> Names, string TemplateFile)
    {
        object Report = null;

        var templates = (templateInput ?? new List<string>())
            .Select(t => t == null ? "" : t.Trim()).Where(t => t.Length > 0).ToList();
        if (templates.Count == 0) { Warn(ref Report, "Template: give the name(s) (or numbers) of the template layout(s)."); return Report as string; }
        if (Names == null || Names.DataCount == 0) { Warn(ref Report, "Names: give the names of the new layouts."); return Report as string; }

        bool fromFile = !string.IsNullOrWhiteSpace(TemplateFile);
        string path = fromFile ? TemplateFile.Trim().Trim('"') : null;
        var report = new StringBuilder();

        // 0. Pair names with templates -> jobs (template, name); skip existing / repeated names
        var jobs = new List<KeyValuePair<string, string>>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool flat = Names.BranchCount == 1;
        int flatIndex = 0;

        for (int b = 0; b < Names.BranchCount; b++)
        {
            List<string> branch = Names.Branch(b);
            for (int j = 0; j < branch.Count; j++)
            {
                string name = branch[j] == null ? "" : branch[j].Trim();
                if (name.Length == 0) continue;

                // flat list: template i -> name i;  tree: template i -> branch i  (last one reused)
                int ti = flat ? flatIndex++ : b;
                string tpl = templates[Math.Min(ti, templates.Count - 1)];

                if (!seen.Add(name)) { report.AppendLine("Skipped (repeated in Names): " + name); continue; }
                if (FindPageByName(doc, name) != null) { report.AppendLine("Skipped (already exists): " + name); continue; }
                jobs.Add(new KeyValuePair<string, string>(tpl, name));
            }
        }

        int used = flat ? Math.Min(templates.Count, flatIndex) : Math.Min(templates.Count, Names.BranchCount);
        if (templates.Count > used)
            _lastMessages.Add(new KeyValuePair<GH_RuntimeMessageLevel, string>(GH_RuntimeMessageLevel.Remark,
                (templates.Count - used) + " template(s) not used - more templates than " + (flat ? "names" : "branches") + "."));

        if (jobs.Count == 0)
        {
            report.AppendLine("Nothing to create - all names already exist.");
            Finish(ref Report, report, 0);
            return Report as string;
        }

        // 1. Template pages: imported once each from TemplateFile (temporary), or layouts of this file
        var srcPages = new Dictionary<string, RhinoPageView>(StringComparer.OrdinalIgnoreCase);
        var imported = new List<RhinoPageView>();
        HashSet<Guid> layersBefore = null;
        int made = 0;

        try
        {
            List<string> needed = jobs.Select(j => j.Key).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

            if (fromFile)
            {
                if (!File.Exists(path)) { Fail(ref Report, "Template file not found: " + path); return Report as string; }
                if (!path.EndsWith(".3dm", StringComparison.OrdinalIgnoreCase)) { Fail(ref Report, "TemplateFile must be a .3dm file: " + path); return Report as string; }
                layersBefore = new HashSet<Guid>(doc.Layers.Where(l => l != null && !l.IsDeleted).Select(l => l.Id));
            }

            foreach (string key in needed)
            {
                RhinoPageView page;
                if (fromFile)
                {
                    page = ImportTemplate(doc, path, key, report);
                    if (page != null) { imported.Add(page); RestoreNames(doc, page, path, report); }
                    else report.AppendLine("Could not import template '" + key + "' from " + Path.GetFileName(path) +
                                           " - check the name, or give its number (1 = first layout in that file).");
                }
                else
                {
                    page = FindPage(doc, key);
                    if (page != null) report.AppendLine("Template: layout '" + page.PageName + "' of this file.");
                    else report.AppendLine("Template layout not found in this file: " + key);
                }
                if (page != null) srcPages[key] = page;
            }

            if (srcPages.Count == 0)
            {
                Fail(ref Report, report + "No template layout available - nothing created.");
                return Report as string;
            }

            // 2. Contents of each template, collected once
            var contents = new Dictionary<string, TemplateContent>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in srcPages)
                contents[kv.Key] = Collect(doc, kv.Value);

            // 3. One new layout per job
            uint undo = doc.BeginUndoRecord("Layouts from template");
            try
            {
                foreach (var job in jobs)
                {
                    string name = job.Value;
                    TemplateContent tc;
                    if (!contents.TryGetValue(job.Key, out tc)) { report.AppendLine("Failed (template '" + job.Key + "' missing): " + name); continue; }

                    try
                    {
                        RhinoPageView page = doc.Views.AddPageView(name, tc.Width, tc.Height);
                        if (page == null) { report.AppendLine("Failed to create: " + name); continue; }

                        foreach (DetailViewObject sd in tc.Details)
                            CopyDetail(doc, sd, page);

                        foreach (RhinoObject so in tc.Others)
                        {
                            ObjectAttributes attr = so.Attributes.Duplicate();
                            attr.ViewportId = page.MainViewport.Id;
                            attr.Space = ActiveSpace.PageSpace;
                            doc.Objects.Add(so.Geometry.Duplicate(), attr);
                        }

                        made++;
                        report.AppendLine("Created: " + name + "   (from " + job.Key + ")");
                    }
                    catch (Exception ex)
                    {
                        report.AppendLine("Failed on '" + name + "': " + ex.Message);
                    }
                }
            }
            finally
            {
                doc.EndUndoRecord(undo);
            }
        }
        finally
        {
            // 4. Imported templates were only sources - remove them again
            if (imported.Count > 0) RemoveImported(doc, imported, layersBefore, report);
        }

        report.AppendLine("------------------------------------");
        report.AppendLine("Templates used  : " + string.Join(", ", srcPages.Keys) +
                          (fromFile ? "  (from " + Path.GetFileName(path) + ", not kept)" : ""));
        Finish(ref Report, report, made);
        return Report as string;
    }

    // ---- names lost by ImportLayout: take them back from the .3dm itself ----------

    private class SrcInfo { public ObjectType Type; public BoundingBox Box; public string Name; public System.Collections.Specialized.NameValueCollection UserText; public bool Used; }
    private string _indexPath = null;
    private List<SrcInfo> _index = null;

    private List<SrcInfo> PageObjectsOfFile(string path)
    {
        if (_index != null && string.Equals(_indexPath, path, StringComparison.OrdinalIgnoreCase))
        {
            foreach (var x in _index) x.Used = false;
            return _index;
        }
        var list = new List<SrcInfo>();
        Rhino.FileIO.File3dm f = Rhino.FileIO.File3dm.Read(path);
        if (f != null)
        {
            using (f)
            {
                foreach (Rhino.FileIO.File3dmObject o in f.Objects)
                {
                    if (o.Attributes == null || o.Geometry == null) continue;
                    if (o.Attributes.Space != ActiveSpace.PageSpace) continue;
                    list.Add(new SrcInfo
                    {
                        Type = o.Geometry.ObjectType,
                        Box = o.Geometry.GetBoundingBox(true),
                        Name = o.Attributes.Name ?? "",
                        UserText = o.Attributes.GetUserStrings()
                    });
                }
            }
        }
        _indexPath = path; _index = list;
        return list;
    }

    private static bool SameBox(BoundingBox a, BoundingBox b, double tol)
    {
        return a.IsValid && b.IsValid && a.Min.DistanceTo(b.Min) <= tol && a.Max.DistanceTo(b.Max) <= tol;
    }

    // Give imported page objects without a Name (or user text) the ones they have in the file
    private void RestoreNames(RhinoDoc doc, RhinoPageView page, string path, StringBuilder report)
    {
        List<SrcInfo> src;
        try { src = PageObjectsOfFile(path); }
        catch (Exception ex) { report.AppendLine("Note: could not read " + Path.GetFileName(path) + " to check object names (" + ex.Message + ")."); return; }
        if (src.Count == 0) return;

        double tol = Math.Max(doc.PageAbsoluteTolerance, 1e-6) * 10;
        int fixedNames = 0;
        foreach (RhinoObject o in doc.Objects.Where(x => x.Attributes.ViewportId == page.MainViewport.Id).ToList())
        {
            bool noName = string.IsNullOrEmpty(o.Attributes.Name);
            bool noText = o.Attributes.UserStringCount == 0;
            if (!noName && !noText) continue;

            BoundingBox bb = o.Geometry.GetBoundingBox(true);
            SrcInfo hit = src.FirstOrDefault(x => !x.Used && x.Type == o.Geometry.ObjectType && SameBox(x.Box, bb, tol)
                                                  && (x.Name.Length > 0 || (x.UserText != null && x.UserText.Count > 0)));
            if (hit == null) continue;
            hit.Used = true;

            ObjectAttributes a = o.Attributes.Duplicate();
            bool change = false;
            if (noName && hit.Name.Length > 0) { a.Name = hit.Name; change = true; }
            if (noText && hit.UserText != null)
                foreach (string k in hit.UserText.AllKeys) { a.SetUserString(k, hit.UserText[k]); change = true; }
            if (change && doc.Objects.ModifyAttributes(o.Id, a, true)) fixedNames++;
        }
        if (fixedNames > 0) report.AppendLine("Restored names / user text on " + fixedNames + " object(s) that ImportLayout dropped.");
    }
    private class TemplateContent
    {
        public double Width, Height;
        public List<DetailViewObject> Details = new List<DetailViewObject>();
        public List<RhinoObject> Others = new List<RhinoObject>();
    }

    private static TemplateContent Collect(RhinoDoc doc, RhinoPageView src)
    {
        var tc = new TemplateContent { Width = src.PageWidth, Height = src.PageHeight };
        foreach (RhinoObject o in doc.Objects)
        {
            if (o.Attributes.ViewportId != src.MainViewport.Id) continue;
            if (o is DetailViewObject d) tc.Details.Add(d);
            else tc.Others.Add(o);
        }
        return tc;
    }

    private void Finish(ref object Report, StringBuilder report, int made)
    {
        report.AppendLine("Layouts created : " + made);
        if (made > 0) RhinoDoc.ActiveDoc?.Views.Redraw();
        Component.Message = "LayoutFromTemplate v0.0.1 | " + made + " new";
        _lastReport = report.ToString();
        Report = _lastReport;
    }

    // ---- template lookup -------------------------------------------------------

    private static RhinoPageView FindPageByName(RhinoDoc doc, string name)
    {
        return doc.Views.GetPageViews().FirstOrDefault(v =>
            string.Equals(v.PageName, name, StringComparison.OrdinalIgnoreCase));
    }

    // By name; else, if key is a number, by layout number (1 = first layout)
    private static RhinoPageView FindPage(RhinoDoc doc, string key)
    {
        RhinoPageView byName = FindPageByName(doc, key);
        if (byName != null) return byName;
        int n;
        if (int.TryParse(key, out n))
            return doc.Views.GetPageViews().FirstOrDefault(v => v.PageNumber + 1 == n);   // PageNumber is 0-based
        return null;
    }

    // Import ONE layout from another .3dm with Rhino's ImportLayout command.
    // Brings the layout's page objects and details (and, as Rhino does, that file's layers).
    // The result is checked: by name first; if Rhino brings a different layout, the file is
    // searched layout by layout (by number, which ImportLayout always accepts).
    private RhinoPageView ImportTemplate(RhinoDoc doc, string path, string key, StringBuilder report)
    {
        string file = Path.GetFileName(path);
        int number;
        bool byNumber = int.TryParse(key, out number);

        if (byNumber)
        {
            List<RhinoPageView> got = RunImport(doc, path, key);
            if (got.Count == 0) { report.AppendLine("No layout number " + key + " in " + file + "."); return null; }
            RhinoPageView p = got[0];
            foreach (var extra in got.Skip(1)) RemovePage(doc, extra);
            report.AppendLine("Template " + key + " -> layout '" + p.PageName + "' from " + file + ".");
            return p;
        }

        // 1) by name
        List<RhinoPageView> added = RunImport(doc, path, "\"" + key + "\"");
        RhinoPageView page = added.FirstOrDefault(v => NameIs(v.PageName, key));
        foreach (var other in added.Where(v => page == null || v.MainViewport.Id != page.MainViewport.Id).ToList())
            RemovePage(doc, other);
        if (page != null)
        {
            report.AppendLine("Template '" + key + "' -> layout '" + page.PageName + "' from " + file + ".");
            return page;
        }

        // 2) layout by layout until the name matches
        for (int k = 1; k <= 200; k++)
        {
            List<RhinoPageView> got = RunImport(doc, path, k.ToString());
            if (got.Count == 0) break;                         // no more layouts in that file
            RhinoPageView hit = got.FirstOrDefault(v => NameIs(v.PageName, key));
            foreach (var other in got.Where(v => hit == null || v.MainViewport.Id != hit.MainViewport.Id).ToList())
                RemovePage(doc, other);
            if (hit != null)
            {
                report.AppendLine("Template '" + key + "' -> layout " + k + " '" + hit.PageName + "' from " + file + ".");
                return hit;
            }
        }

        report.AppendLine("No layout named '" + key + "' found in " + file + ".");
        return null;
    }

    // Runs ImportLayout and returns the layouts it added
    private static List<RhinoPageView> RunImport(RhinoDoc doc, string path, string layoutArg)
    {
        var before = new HashSet<Guid>(doc.Views.GetPageViews().Select(v => v.MainViewport.Id));
        RhinoApp.RunScript("_-ImportLayout \"" + path + "\" " + layoutArg + " _Enter", false);
        return doc.Views.GetPageViews().Where(v => !before.Contains(v.MainViewport.Id)).ToList();
    }

    // Same name, or the name with a number Rhino appends when the name is taken ("A1 (2)", "A1 2")
    private static bool NameIs(string pageName, string key)
    {
        if (string.Equals(pageName, key, StringComparison.OrdinalIgnoreCase)) return true;
        return System.Text.RegularExpressions.Regex.IsMatch(pageName ?? "",
            "^" + System.Text.RegularExpressions.Regex.Escape(key) + @"(\s*\(\d+\)|\s+\d+)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }

    // ---- read inputs whatever their access (item / list / tree) -----------------

    private IGH_Param FindInput(string name)
    {
        foreach (IGH_Param p in Component.Params.Input)
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)) return p;
        foreach (IGH_Param p in Component.Params.Input)
            if (string.Equals(p.NickName, name, StringComparison.OrdinalIgnoreCase)) return p;
        return null;
    }

    private List<string> ReadAllStrings(string name, List<string> fallback)
    {
        IGH_Param p = FindInput(name);
        if (p == null) return fallback ?? new List<string>();
        var list = new List<string>();
        foreach (var goo in p.VolatileData.AllData(true))
        {
            string v;
            if (GH_Convert.ToString(goo, out v, GH_Conversion.Both)) list.Add(v);
        }
        return list;
    }

    private DataTree<string> ReadTree(string name, DataTree<string> fallback)
    {
        IGH_Param p = FindInput(name);
        if (p == null) return fallback;
        var tree = new DataTree<string>();
        foreach (GH_Path path in p.VolatileData.Paths)
        {
            tree.EnsurePath(path);
            foreach (var goo in p.VolatileData.get_Branch(path))
            {
                string v;
                if (goo != null && GH_Convert.ToString(goo, out v, GH_Conversion.Both)) tree.Add(v, path);
            }
        }
        return tree;
    }

    // ---- clean-up of the imported templates --------------------------------------

    private void RemoveImported(RhinoDoc doc, List<RhinoPageView> pages, HashSet<Guid> layersBefore, StringBuilder report)
    {
        foreach (RhinoPageView page in pages)
        {
            string name = page.PageName;
            if (!RemovePage(doc, page))
                report.AppendLine("Note: the imported template layout '" + name + "' could not be removed - delete it by hand.");
        }

        // Layers that only came in with the imports and are now empty
        int purged = 0;
        if (layersBefore != null)
        {
            for (int pass = 0; pass < 10; pass++)   // children first, then their parents
            {
                bool any = false;
                foreach (Layer l in doc.Layers.Where(x => x != null && !x.IsDeleted && !layersBefore.Contains(x.Id)).ToList())
                {
                    if (l.Index == doc.Layers.CurrentLayerIndex) continue;
                    var kids = l.GetChildren();
                    if (kids != null && kids.Any(k => !k.IsDeleted)) continue;
                    if (doc.Objects.FindByLayer(l).Length > 0) continue;
                    if (doc.Layers.Delete(l.Index, true)) { purged++; any = true; }
                }
                if (!any) break;
            }
        }
        if (purged > 0) report.AppendLine("Removed " + purged + " empty layer(s) that came with the import.");
    }

    // Delete a layout and everything drawn on it
    private static bool RemovePage(RhinoDoc doc, RhinoPageView page)
    {
        Guid vpId = page.MainViewport.Id;
        var ids = new List<Guid>();
        foreach (RhinoObject o in doc.Objects)
            if (o.Attributes.ViewportId == vpId) ids.Add(o.Id);
        if (ids.Count > 0) doc.Objects.Delete(ids, true);

        page.Close();   // closing a page view deletes the layout
        return !doc.Views.GetPageViews().Any(v => v.MainViewport.Id == vpId);
    }

    // ---- detail copy ------------------------------------------------------------

    private static void CopyDetail(RhinoDoc doc, DetailViewObject sd, RhinoPageView page)
    {
        BoundingBox bb = sd.Geometry.GetBoundingBox(true);
        DefinedViewportProjection proj = sd.Viewport.IsPerspectiveProjection
            ? DefinedViewportProjection.Perspective
            : DefinedViewportProjection.Top;

        DetailViewObject nd = page.AddDetailView(sd.Attributes.Name ?? "",
            new Point2d(bb.Min.X, bb.Min.Y), new Point2d(bb.Max.X, bb.Max.Y), proj);
        if (nd == null) return;

        RhinoViewport sv = sd.Viewport, nv = nd.Viewport;

        // Whole view (camera, projection, frustum = zoom). Same detail size -> same scale.
        bool copied = nv.SetViewProjection(new ViewportInfo(sv), true);
        if (!copied)
        {
            nv.SetCameraLocations(sv.CameraTarget, sv.CameraLocation);
            nv.CameraUp = sv.CameraUp;
            // page length per model length -> SetScale(model length 1, page length ratio)
            nd.DetailGeometry.SetScale(1.0, doc.ModelUnitSystem, sd.DetailGeometry.PageToModelRatio, doc.PageUnitSystem);
        }
        nv.DisplayMode = sv.DisplayMode;

        nd.DetailGeometry.IsProjectionLocked = sd.DetailGeometry.IsProjectionLocked;
        nd.CommitViewportChanges();

        // All attributes of the template detail: object Name, layer, colour, user text ...
        // (the name given to AddDetailView is only the detail's title)
        ObjectAttributes a = sd.Attributes.Duplicate();
        a.ViewportId = page.MainViewport.Id;
        a.Space = ActiveSpace.PageSpace;
        doc.Objects.ModifyAttributes(nd.Id, a, true);
    }

    // ---- messages + metadata ------------------------------------------------------
    // Messages are kept and shown when the component refreshes after the Idle run

    private void Fail(ref object report, string msg)
    {
        report = msg; _lastReport = msg;
        _lastMessages.Add(new KeyValuePair<GH_RuntimeMessageLevel, string>(GH_RuntimeMessageLevel.Error, msg));
    }

    private void Warn(ref object report, string msg)
    {
        report = msg;
        _lastMessages.Add(new KeyValuePair<GH_RuntimeMessageLevel, string>(GH_RuntimeMessageLevel.Warning, msg));
    }

    private void SetMetadata()
    {
        if (Component == null || !PinsChanged()) return;

        Component.Name = "LayoutFromTemplate";
        Component.NickName = "LayoutFromTemplate";
        Component.Message = "LayoutFromTemplate v0.0.1";
        Component.Description =
            "Creates new layouts (Names, list or tree) from one or more template layouts - from this file, or picked " +
            "from another .3dm (TemplateFile), where templates are only borrowed and removed again. Rajeev Pulari, v0.0.1.";

        SetTip(Component.Params.Input, "Run", "Button or toggle. One click creates the layouts - they are made as soon as the button is released; names that already exist are skipped (and nothing is imported), so re-running is safe. Item access.");
        SetTip(Component.Params.Input, "Template", "Template layout(s) - names (case-insensitive) or numbers (1 = first layout). One template: all names use it. Several: template i -> name i (flat list) or -> branch i (tree); a shorter list reuses its last item. With TemplateFile: layouts of THAT file. List access.");
        SetTip(Component.Params.Input, "Names", "Names of the new layouts to create in this file - a list or a tree (tree access). Tree: branch i uses template i. Only these layouts are added; blank, repeated or existing names are skipped.");
        SetTip(Component.Params.Input, "TemplateFile", "Optional. Full path of the .3dm file holding the template layouts. Each template is imported once, copied, then removed. Empty = use layouts of this file. Item access.");
        SetTip(Component.Params.Output, "Report", "Templates used, then created (with its template) / skipped / failed per name.");
    }

    // Find the pin by its variable name (not index), so an extra "out" pin cannot shift names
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
    // </Custom additional code>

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