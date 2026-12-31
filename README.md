# Bullbull - Utility

C# script components for **Rhino 8 Grasshopper**: general utilities.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## How to use a script

1. In Grasshopper, place a **C# Script** component (Maths → Script).
2. Open its editor and replace everything with the contents of the `.cs` file.
3. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

**Access types** used below:
**item** = one value at a time · **list** = the whole list at once.

## Components

| Component | File | What it does |
|---|---|---|
| [BullbullCalculation](#bullbullcalculation) | `BullbullCalculation.cs` | Weight, area and volume of solids (Breps) |
| [RemoveThroughHoles](#removethroughholes) | `RemoveThroughHoles.cs` | Removes through holes from Brep faces by size or index |
| [PartSize](#partsize) | `PartSize.cs` | Length, width and height of a box |
| [CreateFolder](#createfolder) | `CreateFolder.cs` | Creates a folder on disk when toggled on |
| [DeleteFiles](#deletefiles) | `DeleteFiles.cs` | Deletes files of one extension from a folder |
| [RhinoModelFolder](#rhinomodelfolder) | `RhinoModelFolder.cs` | Folder of the saved Rhino model and Grasshopper file path |
| [TimerCounter](#timercounter) | `TimerCounter.cs` | Counts up over time; loops, pauses and resets |
| [ReferenceCleanser](#referencecleanser) | `ReferenceCleanser.cs` | Clears all Rhino-referenced geometry from the Grasshopper file in one click |
| [ClusterInspector](#clusterinspector) | `ClusterInspector.cs` | Reads (and optionally overwrites) a named cluster's internal field |

---

## BullbullCalculation

**File:** `BullbullCalculation.cs` &middot; v0.0.1

For each solid (Brep), works out its **weight, surface area and volume** in
metric units. Useful for quick material take-offs and mass estimates.

| Input | Access | Meaning |
|---|---|---|
| `Breps` | list | The solids to measure |
| `Density` | item | Material density in **kg/m³** (e.g. steel ≈ 7850, concrete ≈ 2400) |
| `ModelUnits` | item | Your Rhino file's units: `mm`, `cm` or `m` |

| Output | Meaning |
|---|---|
| `Weight` | Weight in kilograms (volume in m³ × `Density`) |
| `Area` | Surface area in square metres (m²) |
| `Volume` | Volume in cubic metres (m³) |
| `VolumeRaw` | Volume in the model's own units, before conversion |

**Example:** a steel block, `Density = 7850`, `ModelUnits = mm` → `Weight` in kg,
`Area` in m², `Volume` in m³.

**Good to know**
- `ModelUnits` must be one of `mm`, `cm` or `m`. **Any other value gives 0**
  for area, volume and weight — so make sure it matches your Rhino file.
- Set `Density` to match the units you want: `kg/m³` gives kilograms.
- An invalid or open Brep gives `NaN` (not-a-number) for that item, so the
  outputs stay lined up with the input list.
- No input gives empty lists.

---

---

## RemoveThroughHoles

**File:** `RemoveThroughHoles.cs` &middot; v0.0.1

Removes **through holes** (holes bored all the way through) from Brep faces.
Pick which holes to remove: all of them, or only ones of a certain diameter,
perimeter length or index.

| Input | Access | Meaning |
|---|---|---|
| `Brep` | tree | The Breps to clean; the tree structure is kept |
| `AllHoles` | item | True to remove every through hole (ignores the three inputs below) |
| `TargetDiameters` | list | Remove through holes whose diameter matches one of these (within `Tolerance`). Diameter = loop length / pi |
| `TargetLengths` | list | Remove through holes whose perimeter length matches one of these (within `Tolerance`) |
| `HoleIndices` | list | Remove through holes by number (0 = first; `-1` = last), per Brep |
| `Tolerance` | item | Match/geometry tolerance. 0 or less uses the model tolerance |

| Output | Meaning |
|---|---|
| `Result` | The Breps with the matching through holes removed, same tree structure as the input |

**Example:** to remove every 20 mm through hole, feed `TargetDiameters = 20`
(with the file in mm). To remove all through holes, set `AllHoles = true`.

**Good to know**
- **Pockets count too.** A hole or pocket that opens on only one face is also
  removed when it matches, so check the result if the part has pockets.
- `HoleIndices`: each through hole has two numbers, one for each side.
- Diameter is worked out as perimeter / pi, so it is exact for round holes and
  only approximate for other shapes - match those by `TargetLengths` instead.
- The criteria add up: a hole is removed if it matches **any** of index,
  diameter or length.
- If no criteria are given, the Breps pass through unchanged with a warning.
- Empty or null input gives an empty result with a warning.

---

## PartSize

**File:** `PartSize.cs` &middot; v0.0.1

Measures the **length, width and height** of each box, in the model's units.
Handy for part lists and cut sheets.

| Input | Access | Meaning |
|---|---|---|
| `Box` | item | The box(es) to measure (item, list or tree) |
| `Round` | item | Rounding of the sizes: None (default, 2 decimals), Nearest, Floor or Ceiling. 0 to 3 also works |

| Output | Meaning |
|---|---|
| `Length` | The larger of the two base edges |
| `Width` | The smaller of the two base edges |
| `Height` | The box height (its Z size in the box's own frame) |

**Good to know**
- Length is always the longer base edge and Width the shorter, so the two never swap around between parts.
- All three values are rounded to 2 decimals, or to whole numbers when `Round` is Nearest, Floor or Ceiling.
- An invalid box gives `NaN` for that item, keeping the outputs lined up with the input.
- Height follows the box's own orientation, not world Z, so a tilted box still measures correctly.

---

## CreateFolder

**File:** `CreateFolder.cs` &middot; v0.0.1

Creates a **folder on disk** at `Path\Name`. It only writes when `Create` is
True, so you can wire it up and preview the path safely first.

| Input | Access | Meaning |
|---|---|---|
| `Path` | item | Base folder that will contain the new one (e.g. `C:\Jobs`) |
| `Name` | item | Name of the folder to create. May include sub-folders (`a\b` makes both) |
| `Create` | item | True = create it now. False = just show the path, write nothing |

| Output | Meaning |
|---|---|
| `FolderPath` | The full path (`Path` + `Name`), whether or not it was created |
| `Message` | Status: created, already exists, waiting for Create, or an error |

**Good to know**
- With `Create = False` nothing is written - `FolderPath` still shows where it
  would go, so you can check before committing.
- Missing parent folders are created automatically.
- A leading slash on `Name` is stripped, so the folder always lands inside
  `Path` (not at the drive root).
- If the folder already exists, it is left as-is and `Message` says so.
- Errors (bad path, no permission) appear in `Message` and as a warning on the component.

---

## DeleteFiles

**File:** `DeleteFiles.cs` &middot; v0.0.1

Deletes every file with a chosen extension from a folder. **Permanent - the
files do not go to the Recycle Bin.** It only runs when `Button` is True, so
wire it up first and check the folder before triggering.

| Input | Access | Meaning |
|---|---|---|
| `FolderPath` | item | Folder to delete files from (this folder only, not sub-folders) |
| `FileExtension` | item | Extension to match, e.g. `.bak` or `txt` |
| `Button` | item | Set True (use a Button) to delete now |

| Output | Meaning |
|---|---|
| `Deleted` | Names of the files deleted (and any that failed, with the reason) |
| `Message` | Summary of what happened |

**Good to know**
- **Deletion is permanent.** There is no undo and nothing goes to the Recycle
  Bin, so double-check `FolderPath` and `FileExtension` before pressing the button.
- Only exact-extension matches are deleted: `.bak` will not also catch `.bak2`
  (this guards against a Windows wildcard quirk where `*.xls` also matches `.xlsx`).
- Only the named folder is touched, not its sub-folders.
- Files in use are skipped and listed with their error in `Deleted`.
- With `Button = False` nothing is deleted.

---

## RhinoModelFolder

**File:** `RhinoModelFolder.cs` &middot; v0.0.1

Gets the **folder of the saved Rhino model** and the **full path of the saved
Grasshopper file** - handy for saving exports next to the current file.

| Input | Access | Meaning |
|---|---|---|
| `Get` | item | Set True to read the paths. False = idle |

| Output | Meaning |
|---|---|
| `RhinoPath` | Folder that contains the saved `.3dm` file |
| `GrasshopperPath` | Full path of the saved Grasshopper file (`.gh` / `.ghx`) |

**Good to know**
- Both work only **after the files are saved**. If the Rhino model or the
  Grasshopper file has never been saved, that output says so and the component
  shows a warning.
- `RhinoPath` is the folder; `GrasshopperPath` is the full file path (including the file name).
- `GrasshopperPath` reads this component's own document, so it is correct even if
  another Grasshopper window is in focus.

---

## TimerCounter

**File:** `TimerCounter.cs` &middot; v0.0.1

A **timed counter**: counts up from `Start` to `End`, one step every `Delay`
milliseconds. Good for driving animations, step-throughs or slideshows.

| Input | Access | Meaning |
|---|---|---|
| `Start` | item | First count value |
| `End` | item | Last count value (must be greater than `Start`) |
| `Delay` | item | Milliseconds per step. 0 or less uses 100 |
| `Loop` | item | True = jump back to `Start` after `End` instead of stopping |
| `Run` | item | True = count; False = pause (keeps the current value) |
| `Reset` | item | True = set the count back to `Start` and stop |

| Output | Meaning |
|---|---|
| `Value` | Current count value |
| `Percent` | Progress from `Start` to `End`, 0-100 % |

**Good to know**
- **Each component keeps its own state**, so you can run several timers at once
  without them interfering (the original shared one counter across all of them).
- Counts **up only**: `End` must be greater than `Start`. If not, it just
  returns `Start` at 100 %.
- While `Run` is True the component re-runs itself continuously, which uses some
  CPU - switch `Run` off when you don't need it.
- Pausing keeps the current value; `Reset` returns it to `Start`.

---

## ReferenceCleanser

**File:** `ReferenceCleanser.cs` &middot; v0.0.1

Clears every **Rhino-referenced geometry** ("Set one / Set multiple ...") from the parameters
of the current Grasshopper file in one click - e.g. before sending the file to someone, or to
re-reference everything on a new Rhino model.

| Input | Access | Meaning |
|---|---|---|
| `Run` | item | Connect a **Button** - cleans once per press |

| Output | Meaning |
|---|---|
| `Status` | Summary of the last clean |
| `ClearedParameters` | `Component > Parameter (count)` for every parameter that was cleared |
| `SkippedMixed` | Parameters holding **both** referenced and internalised data - left untouched |

**What is kept**
- **Wired** inputs (anything with a wire coming in) - their data is live, not stored.
- **Internalised** geometry and non-geometry data (numbers, text, ...).
- Parameters with **mixed** referenced + internalised data - listed in `SkippedMixed` so you
  can clear them by hand.

**Good to know**
- One **Ctrl+Z** restores what was cleared.
- Searches standalone parameters and component inputs on the canvas; parameters **inside
  clusters** are not searched.

**Fixes**
- **Cleared inputs did not refresh:** parameters were expired while this component was still
  solving, which Grasshopper does not allow. The clean now runs just before the next solution,
  where expiring is allowed, and the component refreshes itself after.
- **Ran repeatedly:** with a Toggle it cleaned on every solve while True; now once per press.
- **Data reading:** stored data was read via reflection as an `IEnumerable`, which Grasshopper's
  data trees aren't reliably; now read through `IGH_Structure`.
- **Lost internalised data:** a parameter with both referenced and internalised items was
  wiped completely; now skipped and reported.
- **No undo:** an undo record is now made per cleared parameter.
- Identity set once; tooltips; new `ClearedParameters` and `SkippedMixed` outputs.
- Not compiled here (no Rhino) - test on a copy of the file.


---

## ClusterInspector

**File:** `ClusterInspector.cs` &middot; v0.0.1

Finds a **GH_Cluster** on the canvas by its NickName and, by reflection, reads
its first internal (non-public) field - a 16-byte value - as Base64. With
`Overwrite` On, that field is replaced with a fixed built-in value. Used to
inspect, and optionally patch, the internal GUID field of locked clusters.

| Input | Access | Meaning |
|---|---|---|
| `Overwrite` | item | False = read only (default). True = replace the cluster's first internal field with the fixed value |
| `ClusterName` | item | NickName of the target cluster on the canvas |

| Output | Meaning |
|---|---|
| `Log` | Status and result lines: the field name, its Base64 value before, and (when overwritten) after |

**Good to know**
- **Read-only by default.** `Overwrite = True` changes the cluster's internal
  field, so leave it Off unless you mean to patch.
- The field targeted is `fields[0]` of GH_Cluster's non-public fields. .NET does
  **not** guarantee field order, so across Grasshopper builds this may not be the
  intended field - the `Log` prints the field name so you can check.
- A cluster password is not a real security feature in Grasshopper.
- Empty `ClusterName`, a cluster that is not found, or an object that is not a
  cluster gives a warning on the component and a message in `Log`.
- Not compiled here (no Rhino) - test on a copy of the file.
