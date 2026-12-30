# Bullbull - Model

C# script components for **Rhino 8 Grasshopper** that bake, export and prepare
model geometry. The former Creation branch is part of this branch.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## Components

| Component | File | What it does |
|---|---|---|
| [BakePro](#bakepro) | `BakePro.cs` | Bakes geometry with name, layer, colour, print width, isocurves and grouping |
| [CadExport](#cadexport) | `CadExport.cs` | Exports points, curves and text to a DWG/DXF file on one layer |
| [SolidExport](#solidexport) | `SolidExport.cs` | Exports one DWG/DXF per branch with breps as ACIS solids ("2018 Solid" scheme) |
| [CncExport](#cncexport) | `CncExport.cs` | Exports one DWG/DXF per panel with per-layer colours and linetypes |
| [AIExport](#aiexport) | `AIExport.cs` | Exports a geometry tree to Adobe Illustrator (.ai), one file per branch, 1:1, keeping Rhino colors |

## How to use a script

1. In Grasshopper, place a **C# Script** component (Maths > Script).
2. Open its editor and replace everything with the contents of the `.cs` file.
3. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

---

## BakePro

**File:** `BakePro.cs` &middot; v0.0.1

Bakes Grasshopper geometry into the Rhino document with attributes set per
object. Each attribute list **cycles**, so a single value applies to everything
and a list gives one value per object.

| Input | Access | Meaning |
|---|---|---|
| `Geometry` | list | Geometry to bake (curves, breps, meshes, points, lines, circles, arcs, rectangles, boxes, spheres) |
| `Names` | list | Object names (optional) |
| `Layers` | list | Layer per object, nested with `Parent::Child`; created if missing (optional) |
| `Colors` | list | Object colour, set "by object" (optional) |
| `PrintWidths` | list | Print width in mm, set "by object" (optional) |
| `WireDensity` | list | Isocurve density (-1 hides, 0 edges only, 1 default) (optional) |
| `Bake` | item | Bakes once each time it goes False -> True (use a **Button**) |
| `Group` | item | True = group everything baked in that press |

| Output | Meaning |
|---|---|
| `ObjectIds` | IDs of the objects baked by the last press |

**Good to know**
- **Bakes once per press.** The old version baked again on *every* recompute while
  `activate` was True, piling up duplicates (and empty groups) whenever anything
  upstream changed.
- `pWidths` and `wiresEach` were inputs but never used - they now set print width
  and isocurve density.
- Nested layers (`A::B::C`) now work; before, `Layer.IsValidName` rejected the
  `::` and the layer was silently skipped. Missing layers are created black.
- Each press is one **Undo** step (Ctrl+Z removes the whole bake) and the
  viewport redraws.
- Objects inside nested lists now report their IDs too; unsupported types are
  skipped with a warning.
- Inputs/outputs renamed from `objs, names, layers, colors, pWidths, wiresEach,
  activate, groupListTgthr` / `resultID`.
- Not compiled here (no Rhino) - test in Grasshopper.

---

## CadExport

**File:** `CadExport.cs` &middot; v0.0.1

Writes points, curves and text straight from Grasshopper to a **DWG or DXF**
file, all on one layer. The objects are baked only for a moment, exported, then
deleted again - nothing is left in your Rhino model.

| Input | Access | Meaning |
|---|---|---|
| `Export` | item | Exports once each time it goes False -> True (use a **Button**) |
| `FileType` | item | `DWG` or `DXF` |
| `Folder` | item | Existing folder to save into |
| `FileName` | item | File name without extension (existing file is overwritten) |
| `LayerName` | item | Layer for the objects, nested `Parent::Child` OK (empty = `CadExport`) |
| `LayerColor` | item | Layer colour (empty = black) |
| `Points` | list | Points to export |
| `Curves` | list | Curves, lines, polylines, arcs, circles... |
| `TextPoints` | list | Insertion point of each text (text is centred on it) |
| `Texts` | list | Text strings, paired with `TextPoints` by index |
| `TextSize` | item | Text height (0 or less = no text) |

| Output | Meaning |
|---|---|
| `Result` | Status of the last export |

**Good to know**
- **Exports once per press.** The old version re-exported (bake + export +
  delete) on every recompute while `export` was True.
- Temporary objects are **always** deleted, even if the export fails (before, an
  error left them in the model), and your previous selection is restored.
- An existing file is deleted first - Rhino's "replace?" prompt would otherwise
  break the scripted export. Success is confirmed by checking the file exists.
- The layer is made visible and unlocked so its objects can be selected for
  export (a hidden/locked layer exported nothing).
- Accepts wrapped Grasshopper data: lines, polylines, arcs etc. now export as
  curves (the old `is Curve` check skipped them); unconvertible items are counted
  in a warning. Colour accepts colour, text (`255,0,0`) or names.
- Text uses Rhino 8's `TextEntity.Create` with centre/middle alignment (the old
  `Justification` property is obsolete). Mismatched `Texts` / `TextPoints` counts
  give a warning.
- Empty `LayerName` or `FileName` no longer crashes; `.dwg`/`.dxf` typed into
  `FileName` is stripped.
- Inputs/outputs renamed from `export, exportType, filePath, fileName,
  layerName, layerColor, points, curves, textLocs, texts, textSize` / `result`.
- Export options use Rhino's current DWG/DXF export scheme.
- Not compiled here (no Rhino) - test in Grasshopper.

---

## SolidExport

**File:** `SolidExport.cs` &middot; v0.0.1

Exports **one DWG/DXF file per tree branch**: branch `i` of `Solids`, `Points`
and `Annotations` goes into the file named by branch `i` of `FileNames`. It
forces Rhino's **"2018 Solid"** export scheme so breps arrive in AutoCAD as ACIS
solids instead of wireframe. Objects are baked only for the export and removed
again.

| Input | Access | Meaning |
|---|---|---|
| `Export` | item | Exports once each time it goes False -> True (use a **Button**) |
| `FileType` | item | `DWG` or `DXF` (empty = DWG) |
| `FileNames` | tree | One name per branch (first item, no extension) |
| `Folder` | item | Existing folder to save into |
| `Solids` | tree | Breps per file; open planar holes are capped |
| `Points` | tree | Points per file (same layer as the solids) |
| `Annotations` | tree | Text, leaders, dimensions, curves per file |
| `AnnotationLayers` | list | Annotation layer per file, cycles (empty = `Annotations`) |
| `AnnotationColors` | list | Annotation colour per file, cycles (empty = black) |
| `LayerNames` | list | Solid/point layer per file, cycles, `Parent::Child` OK (empty = `Solid_Geometry`) |
| `LayerColors` | list | Solid/point colour per file, cycles (empty = black) |

| Output | Meaning |
|---|---|
| `ExportedFiles` | Paths of the files written by the last press |

**Good to know**
- Needs an export scheme called **`2018 Solid`** in Rhino's DWG/DXF export
  options (create it once in the Export dialog). The name is the `SCHEME`
  constant in the script if yours differs.
- **Exports once per press** - the old version re-exported every file on every
  recompute while `export` was True.
- Temporary objects are **always** removed, even when a file fails; your
  selection is restored.
- Existing files are overwritten (deleted first, since Rhino's "replace?" prompt
  would break the command). A file only counts as exported if it exists
  afterwards - before, a failed export could still be reported as success.
- Layers are made visible/unlocked (hidden/locked layers exported nothing);
  nested layers and empty layer names now work.
- Annotations of any type are baked (dimensions and hatches were skipped before);
  objects are added with their layer/colour directly instead of edited afterwards.
- Messages now show on the component (the old `Print` output was easy to miss);
  open breps are counted in a warning per file.
- Inputs/outputs renamed from `export, exportType, fileNames, outputFolder, breps,
  points, annotations, annoLayers, annoColors, layerNames, layerColors` /
  `outputFiles`.
- Not compiled here (no Rhino) - test in Grasshopper.

---

## CncExport

**File:** `CncExport.cs` &middot; v0.0.1

Exports **one DWG/DXF file per panel** for CNC / cutting, with each group of
curves on its own layer, colour and **linetype** (e.g. cut = Continuous,
engrave = Dashed). Objects are baked only for the export and removed again.

**Tree layout**
- `FileNames` - one branch per panel: `{0}, {1}, {2} ...` (first item = file name).
- `Curves`, `Points`, `Annotations` - `{panel; k}`: sub-branch `k` of a panel
  goes on `LayerNames[k]` with `LayerColors[k]` and `Linetypes[k]`.

| Input | Access | Meaning |
|---|---|---|
| `Export` | item | Exports once each time it goes False -> True (use a **Button**) |
| `FileType` | item | `DWG` or `DXF` (empty = DWG) |
| `FileNames` | tree | One name per panel branch (no extension) |
| `Folder` | item | Existing folder to save into |
| `Curves` | tree | Curves as `{panel; k}` |
| `Points` | tree | Points as `{panel; k}` |
| `Annotations` | tree | Text, leaders, dimensions, curves as `{panel; k}` |
| `AnnotationLayers` | list | Annotation layer per sub-branch, cycles (empty = `Annotations`) |
| `AnnotationColors` | list | Annotation colour per sub-branch, cycles (empty = black) |
| `LayerNames` | list | Layer per sub-branch, cycles, `Parent::Child` OK (empty = `Layer_k`) |
| `LayerColors` | list | Colour per sub-branch, cycles (empty = black) |
| `Linetypes` | list | Linetype per sub-branch, cycles (`Continuous`, `Dashed`, `Hidden`, `Center`...) |

| Output | Meaning |
|---|---|
| `ExportedFiles` | Paths of the files written by the last press |

**Good to know**
- **Exports once per press** - the old version re-exported every panel on every
  recompute while `export` was True.
- A file is only listed if it really exists afterwards (before, every panel was
  reported as exported even when the command failed).
- The panel number is the first index of each `FileNames` path, so culled or
  re-ordered name branches still pick up the right `{panel; k}` geometry.
- `Continuous` is Rhino's built-in default linetype; the old lookup of a
  "Continuous" linetype usually failed and left an invalid index. Unknown
  linetype names now fall back to the layer's linetype with one warning each.
- Temporary objects are always removed (even on error); the folder and file type
  are checked; a missing `Curves` input no longer crashes; layers are made
  visible/unlocked and nested layers work; existing files are overwritten.
- Annotations accept any Rhino annotation type (hatches, all dimension types).
- Inputs/outputs renamed from `export, exportType, fileNames, outputFolder,
  curves, points, annotations, annoLayers, annoColors, layerNames, layerColors,
  lineTypes` / `outputFiles`.
- Uses Rhino's current DWG/DXF export scheme.
- Not compiled here (no Rhino) - test in Grasshopper.

---

## AIExport

**File:** `AIExport.cs` &middot; v0.0.1

Exports geometry and annotations to **Adobe Illustrator (.ai)**, **one file per branch**, at 1:1 in
model units. Colors come from the `Colors` input, otherwise from the Rhino object, then its layer,
then black. The export runs when the button is **released**, after Grasshopper has finished solving,
so the button never freezes.

| Input | Access | Meaning |
|---|---|---|
| `Geometries` | tree | Curves, Breps, meshes, SubDs, points, hatches, text, leaders, dimensions. **Each branch = one .ai file** |
| `Colors` | list | Optional color per object inside a branch (item i -> color i, last one repeats). Overrides Rhino colors |
| `FilePath` | item | Output folder (a file path is accepted - its folder is used). Empty = folder of the saved Rhino file |
| `FileNames` | list | One name per branch, in branch order; `.ai` is added. Missing names = first name (or `Export`) + branch path, e.g. `Plan_0_1.ai` |
| `Export` | item | Button - exports once on release |
| `MoveToOrigin` | item | True = each file's bounding-box lower-left corner goes to world 0,0 |

| Output | Access | Meaning |
|---|---|---|
| `Success` | list | One true/false per branch |
| `Log` | item | Summary plus one line per branch (objects, color source, units, file) |

**Color priority:** `Colors` input -> Rhino object color -> Rhino layer color -> black. Referenced
Rhino geometry is matched by its object ID; plain copies are matched by shape and position.

**Good to know**
- Files with the same name are overwritten. A file open in Illustrator can't be overwritten - close it first.
- Invalid characters in names become `_`; two branches with the same name get `_1`, `_2`.
- The objects are baked temporarily (one undo record), exported with `PreserveUnits=Yes`, `AIScale=1`
  and deleted again. The Top view is used for the export and the previous view restored after.
- Not compiled here (no Rhino) - test in Grasshopper.

**Changelog**
- **v0.0.1** (2026-11-18) - First release in Bullbull: one .ai file per branch, 1:1 with 0,0 kept,
  Rhino or input colors, export on button release (no freeze), tooltips on every pin, active view
  restored, temporary objects in one undo record.
