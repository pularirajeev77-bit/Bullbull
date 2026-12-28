# Bullbull - Annotation

C# script components for **Rhino 8 Grasshopper** that create and manage annotations:
dimensions, text, leaders, tags and labels.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## Components

| Component | Nickname | What it does |
|---|---|---|
| [AutoDimension](#autodimension) | `AutoDim` | Automatically dimensions curves, lines, polylines and arcs without overlaps |
| [SectionMark](#sectionmark) | `SecMark` | Plan section mark: section line, two arrow flags and a label on a plane, plus its clip plane |
| [DetailMark](#detailmark) | `DetMark` | Detail mark: circle, tail with arrow flag and label on a plane, plus a clip plane |
| [EdgeLeaders](#edgeleaders) | `EdgeLeaders` | Measures from centre marks square to panel edges, lays the lines onto the panels, cuts the edges into pieces and labels every length with leaders |

## How to use
1. Drop a **C# Script** component on the Grasshopper canvas.
2. Open it, paste the `.cs` file from this branch and close the editor.
3. The component name, nickname and the tooltips set themselves on the first run.
   The input/output **nicknames** are the variable names in the code - set them by hand
   exactly as listed for each component below (they are not renamed by the script).

---

## AutoDimension

**File:** `AutoDimension.cs`

Dimensions one or more drawings automatically: the length of every segment, angles at
the corners (inside angle on closed shapes), corner position chains along the sides,
overall width and height, arc radii, hole diameters, a single leader for holes of the
same size, and a tag for every named hole. Each dimension is placed so its text does not
sit on a line, on another text, or on another dimension line, and a final clean-up slides
any text that still clashes to the nearest free spot. Curves are joined only for
measuring - the model curves are not changed. A thing that is already dimensioned is not
dimensioned again.

| Input | Nickname to set | Access | Meaning |
|---|---|---|---|
| Curves | `Curves` | tree | Curves, lines, polylines or arcs to dimension. **One branch = one drawing**; a later branch keeps clear of the dimensions of earlier ones. Closed circles are treated as holes |
| Bake | `Bake` | item | `True` writes the dimensions into the Rhino model (one Ctrl+Z undoes it). `False` (default) only previews them |

| Output | Nickname to set | Meaning |
|---|---|---|
| Dimensions | `Dimensions` | The annotation objects (dimensions, text, leaders), one branch per drawing |
| Report | `Report` | A text summary per drawing: what was added, any overlaps left, what was already dimensioned |

**Layers** (created when baking): `Drawing::Dimension` (lengths, angles), `Drawing::Text`
(notes, corner letters), `Drawing::Marks` (radii, hole diameters and counts),
`Drawing::Tag` (name leaders).

**Notes**
- Text size and spacing come from the *current* Rhino dimension style, scaled once for the
  whole drawing so every dimension has the same size.
- Right angles (90° / 270°) are not dimensioned.
- Separate loose lines must meet exactly (within the model tolerance) to be joined into
  one outline - otherwise each line is measured on its own.
- The Report line says how many texts could not be placed fully clear; check those by eye.

---

## DetailMark

**File:** `DetailMark.cs` &middot; Component name: *DetailMark* &middot; v1.2

Draws a detail mark in the style of the SectionMark family: a circle standing perpendicular
to the detail plane (circle normal = plane X, the view direction), a tail leaving the circle
edge along plane -Y, an arrow flag at the tail end pointing along plane X, and a label just
beyond the flag. `FlipMark` sends tail, flag and label to the other side. It also outputs a
clip plane built from the detail plane.

| Input | Access | Meaning |
|---|---|---|
| `DetailPlane` | item | Placement of the mark. X = view direction, the tail runs along -Y. Invalid = World XY |
| `Radius` | item | Circle radius, default 1. Tail length = Radius x 1.333 |
| `MarkScale` | item | Size of the arrow flag (flag = 1 x MarkScale), default 1 |
| `TextHeight` | item | Label text height, default 1 |
| `LabelText` | item | Label text, default `DET-1` |
| `FlipMark` | item | True = tail, flag and label on the plane +Y side. Default false |

| Output | Access | Meaning |
|---|---|---|
| `Mark` | list | The circle and the tail polyline with its flag |
| `Label` | item | Label as a text entity (bakeable) |
| `ClipPlane` | item | Origin = plane origin, X = -Y, Y = -Z of the detail plane |

**Notes**
- The label uses the current Rhino dimension style (font), with `TextHeight` as its height.
- Proportions of tail, flag inset and text gap are constants at the top of the methods
  (`TailRatio`, `FlagBack`, `TextGap`) - edit them there.
- Not compiled here (no Rhino) - test in Grasshopper.

**Changelog**
- **v1.2** (2026-11-12) - Metadata and tooltips set once; no crash without an active document;
  invalid sizes fall back to the defaults.
- **v1.1** - First version.

---

## SectionMark

**File:** `SectionMark.cs` &middot; Component name: *SectionMark* &middot; v2.2

Draws a **plan section mark** flat on a plane: the section line along the plane's Y axis, two
arrow flags facing the plane's X axis, and a label at the near end (lower world Y), always
placed outside the line. Pairs with [DetailMark](#detailmark), which uses the same flags and label style.

| Input | Access | Meaning |
|---|---|---|
| `SectionPlane` | item | Where the mark goes (required, World XY if invalid). Line along Y, arrows face X |
| `MarkScale` | item | 2D scale of the mark (default 1 = line length 10) |
| `TextHeight` | item | Label text height (default 1) |
| `LabelText` | item | Label (default `SEC-A`) |
| `FlipMark` | item | True = label at the other end of the line |

| Output | Access | Meaning |
|---|---|---|
| `Mark` | list | Section line + 2 arrow flags (curves) |
| `Label` | item | The label as a text entity (bakeable) |
| `ClipPlane` | item | Clip plane from the section plane: origin O, X = -Y, Y = -Z |

**Notes**
- The label uses the current Rhino dimension style (font), with `TextHeight` as its height.
- Proportions are constants in the code (`BaseLength`, `BaseArrow`, `FlagBack`, `TextGap`).
- Not compiled here (no Rhino) - test in Grasshopper.

**Changelog**
- **v2.2** (2026-11-12) - Moved here from the temp repo. Metadata set once; no crash without an
  active document; invalid sizes fall back to the defaults.
- **v2.1** - Last version in temp (`Drafting/SectionMark.cs`).

---

## EdgeLeaders

**File:** `EdgeLeaders.cs` &middot; Component name: *Edge Lines + Leaders* &middot; v3.2

Measures from centre marks to panel edges. From each mark, one line runs square (in plan) to each
side it can see square-on, is laid onto the panel surface and stops exactly at the edge point in 3D.
The edges are then cut at every measurement, corner and joint into pieces, and every length is labelled
with a leader in the current dimension style. Two bake buttons write the results: one for the lines,
curves and their leaders, one for the edge pieces and their leaders. Press both after changing the marks.

| Input | Access | Meaning |
|---|---|---|
| `CentreMarks` | list | Centre marks: points, cross lines or plugs, as geometry or Rhino object ids |
| `Panels` | list | Panels: Breps, surfaces or extrusions, as geometry or ids. Holes are filled before projecting |
| `Edges` | list | Edges to measure to: curves, as geometry or ids. Joined, then split at corners and joints |
| `BakeLeaders` | item (button) | Bakes straight lines, measured curves and their leaders. Replaces the old ones unless `KeepLeaders` is on |
| `BakePieceLeaders` | item (button) | Bakes the edge pieces and their leaders. With `KeepLeaders` on, only the pieces of the edges given now are replaced |
| `UseLineLength` | item (toggle) | On: curve leaders show the straight LINE length. Off (default): the CURVE length along the surface |
| `KeepLeaders` | item (toggle) | On: keeps everything baked before and adds the new ones. Pieces are cut at all kept curves. Off (default): both buttons replace everything they baked before |
| `LeaderLength` | item (number) | Distance from the edge to each leader's text, in model units. Empty = 14.4 x text height. Leaders are only ever lengthened to stay clear |

| Output | Access | Meaning |
|---|---|---|
| `Lines` | list | Straight lines from each mark to its edge point (+50 past the edge) |
| `LineLengths` | list | 3D length of each straight line |
| `Curves` | list | Measured curves on the panel surface, mark to edge |
| `CurveLengths` | list | Length of each measured curve along the surface |
| `Leaders` | list | Leaders of the measured curves (preview copy) |
| `FilledPanels` | list | The panels with their holes filled |
| `Pieces` | list | The edges cut at every measurement, corner and joint |
| `PieceLengths` | list | Length of each edge piece |
| `PieceLeaders` | list | Leaders of the edge pieces (preview copy) |

**Layers** (created when baking): `Annotation::Lines`, `Annotation::Curves`, `Annotation::LineLeader`
(or `Annotation::CurveLeader` when `UseLineLength` is off), `Annotation::Mark` (one point per centre mark),
`Annotation::Pieces`, `Annotation::PieceLeader`.

**Notes**
- Press `BakeLeaders` and `BakePieceLeaders` together so all leaders come from the same layout. With
  `KeepLeaders` on, press `BakeLeaders` first, then `BakePieceLeaders`.
- Piece leaders show a live `CurveLength` field, so they update when the piece changes.
- Leaders use the current Rhino dimension style (linked, no overrides); size and spacing scale with its text height.
- Leaders are kept off the panels in plan and clear of each other and of all measured curves. A leader that
  still clashes or sits over a panel is counted in the report line; check those by eye.
- Not compiled here (no Rhino) - test in Grasshopper.

**Changelog**
- **v3.2** (2026-12-28) - Added to this branch. Metadata and tooltips set on the first run.
