# Bullbull - Mould

C# script components for **Rhino 8 Grasshopper**: mould, recess and joinery tools.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## How to use a script

1. In Grasshopper, place a **C# Script** component (Maths > Script).
2. Open its editor and replace everything with the contents of the `.cs` file.
3. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

## Components

| Component | File | What it does |
|---|---|---|
| [HybridInterlockNotcher](#hybridinterlocknotcher) | `HybridInterlockNotcher.cs` | 3D interlocking (egg-crate / lap) notches between crossing members, any orientation, solids or surfaces |
| [SplitRecess](#splitrecess) | `SplitRecess.cs` | Cuts a recess (width x depth, straight or sloped walls) into a surface or solid along every line where split surfaces cross it |
| [GrpMould](#grpmould) | `GrpMould.cs` | GRP (fibreglass) female mould for hand lay-up from a product shape: foam plug, split dams, mould pieces with bolted flanges, GRP part and pull directions |
| [EdgeLeaders](#edgeleaders) | `EdgeLeaders.cs` | Measures from centre marks square to panel edges, lays the lines onto the panels, cuts the edges into pieces and labels every length with leaders |

---

## HybridInterlockNotcher

**File:** `HybridInterlockNotcher.cs` &middot; v0.0.1

Cuts **interlocking notches** wherever Base and Cutter members cross - egg-crate ribs,
waffle structures, half-lap beams - in **any orientation**, on **closed solids or open
surfaces**. An optional third set (AddBreps) running through the same joint gets an
H-notch so three members lock together.

| Input | Access | Meaning |
|---|---|---|
| `BaseBreps` | list | Primary members. Keep the **positive** side of each joint axis (slot opens from below) |
| `CutterBreps` | list | Crossing members. Keep the **negative** side (slot opens from above) |
| `AddBreps` | list | Optional third members - get a two-sided **H-notch**, web centred on the joint |
| `Gap` | item | Clearance **along** the joint axis between mating parts. 0 = flush |
| `AddGap` | item | Web height left on AddBreps, centred on the joint. 0 = cut clean through |
| `Tolerance` | item | Extra slot **width** (in-plane clearance). 0 = 10 x model tolerance |
| `Bake` | item | Connect a **Button** - replaces referenced inputs in Rhino, or adds new objects for internal geometry |

| Output | Meaning |
|---|---|
| `SlottedBases` | Notched BaseBreps, 1:1 with the input |
| `SlottedCutters` | Notched CutterBreps, 1:1 with the input |
| `SlottedAdds` | Notched AddBreps, 1:1 with the input |

Set all three Brep inputs to **List Access** (they are `List<Brep>` in `RunScript`). The
component warns if it is looping item by item. The message shows the number of joints cut.

### How a joint is cut

Along the joint axis (0 = middle of the intersection line):

| Joint | Base keeps | AddBrep keeps | Cutter keeps |
|---|---|---|---|
| Base + Cutter | z > +Gap/2 | - | z < -Gap/2 |
| Base + Add + Cutter | z > +(AddGap/2 + Gap) | -AddGap/2 < z < +AddGap/2 | z < -(AddGap/2 + Gap) |
| Add + one member | same H-notch, measured on that pair alone | | |

**Joint axis** (per joint, first one that isn't degenerate):

1. plate x plate: `normalA x normalB` - the line the two planes share
2. plate x beam: `normalPlate x axisBeam`
3. beam x beam: `axisA x axisB`
4. the principal axis of the intersection itself
5. world Z

Members are measured by principal-axis analysis of their vertices and edge points
(plate = thinnest extent <= 0.35 x middle extent). The axis gets a fixed sign (biased to
+Z, then +Y, then +X) so Base and Cutter always end up on opposite sides. Every joint is
measured on the **uncut** input, so earlier cuts never shift later joints.

### Good to know

- **Attributes:** names, colours, layer and user text of referenced inputs are kept on the
  outputs; Rhino 8 Model Objects are passed back as Model Objects.
- **Bake** replaces referenced objects **in place** (same id, attributes kept). After the
  replace Grasshopper re-solves on the already-notched geometry; with `Gap > 0` nothing is
  cut again, with `Gap = 0` the preview may show a second thin cut - the baked result is right.
- If a cut cuts a member into pieces (e.g. `AddGap = 0`), only the **largest piece** is kept.
- Two or more AddBreps on the same intersection line share the web and will clash - warned.
- Boolean fallbacks: a slightly enlarged slot box for solids, split-and-sort for open surfaces.

### Changelog

**v0.0.1** (2026-10-03)
- **Wrong input attributes with null items:** the input lookup skipped nulls (`AllData(true)`),
  so after a null every later member got the name/colour/bake id of the *next* input. Nulls
  are now kept so indices line up; the input pins are found by name.
- **Name/Colour/Layer wiped:** when a referenced object had user text, that user text was
  copied *after* Name/Colour/LayerIndex and replaced them. Order fixed.
- **Seat shift on retry:** the boolean retry scaled the slot box by 1.001. Slot boxes run
  2 x member reach + 10 long, so this moved the slot floor (the `Gap` face) by up to a
  millimetre or more. The retry now grows the box by ~2 x model tolerance only.
- **Silent failed cuts:** when every boolean attempt failed the member was left uncut with no
  message; failed cuts are now counted and warned.
- **Bake user text:** the internal Name/Color/LayerIndex helper keys are no longer written into
  the Rhino object's user text on bake.
- Tolerance 0 warning corrected (slots still get 10 x model tolerance, not flush).
- Metadata set once; description and tooltips on every input/output; joint count in the message.
- Not compiled here (no Rhino) - test in Grasshopper.

---

## SplitRecess

**File:** `SplitRecess.cs` &middot; v0.0.1

Cuts a **recess** along every line where a split surface crosses the product: `Width` wide
(half on each side of the split surface) and `Depth` deep, against the product's surface
normal. Works on **surfaces, polysurfaces, closed solids and extrusions**.

> **Caution:** `Bake` **replaces the Rhino object** that `Product` references and stores the
> shape before the recess and the split surfaces on it. One Ctrl+Z in Rhino undoes it.
> Feed **one product at a time**: the Rhino object is always looked up from the first item of
> `Product`, so with several products Bake would write every result onto the first object.

| Input | Type | Access | Meaning |
|---|---|---|---|
| `Product` | object | item | Surface, open or closed polysurface, or extrusion to recess |
| `SplitSurfaces` | object | list | Split surfaces: surfaces, polysurfaces, breps, extrusions, SubDs or meshes, open or closed |
| `Width` | object | item | Recess width at the floor, mm. Default 50 |
| `Depth` | object | item | Recess depth, mm. Default 3 |
| `WallAngle` | object | item | Wall angle from the surface normal, 0 to 80 degrees. 0 = straight walls. Default 0 |
| `Bake` | object | item | Connect a **Button** - replaces the referenced Rhino object with the result |

| Output | Type | Meaning |
|---|---|---|
| `Recessed` | object | The product with the recesses |
| `RecessParts` | object | The material cut away (solid), or the recess floor and wall pieces (surface), to check |

### Good to know

- With sloped walls the opening at the surface is `Width + 2 x Depth x tan(WallAngle)`.
- **Closed solid:** the recess is cut inward and a flat base stays whole. Sloped walls need flat
  product faces and flat, open split surfaces; otherwise the walls come out straight, with a warning.
- **Open surface:** the recess is pressed in against the normal. Use `Dir` in Rhino to flip the side.
- **Baking again** rebuilds from the shape before any recess, using the stored split surfaces plus
  the new ones, so recesses never stack.
- Problems show as a warning on the component; results show as a remark.

### Changelog

**v0.0.1** (2026-12-30)
- First numbered version. The work noted earlier as 0.0.2 and 0.0.3 (sloped walls on solids, any
  type of split surface, faces shrunk to their own outline) is included here.
- `Print()` messages now show as component warnings and remarks; name, description and tooltips added.
- Compiled against the Rhino 8 libraries; not yet run in Rhino - test in Grasshopper.

---

## GrpMould

**File:** `GrpMould.cs` &middot; v0.0.1

Makes a **GRP (fibreglass) female mould** for hand lay-up from the product shape, with an
automatic number of pieces, plus the **foam plug** to machine. Sizes are in mm whatever the
model units are.

> **Caution:** `Bake` **deletes every object on the six `GRP Mould` sublayers** (`01 Foam Block`
> to `06 Pull Directions`), including anything you drew or moved there yourself, then adds the
> new results. One Ctrl+Z in Rhino undoes it. Use a **Button**, not a toggle, and feed **one
> product at a time**: with several, each bake replaces the one before it.

| Input | Type | Access | Meaning |
|---|---|---|---|
| `Product` | object | item | The product (plug shape): closed solid, surface, open polysurface, extrusion, mesh, SubD or block. Its flat base is the open side of the mould. One product at a time. |
| `SplitBreps` | object | list | Optional: planes, surfaces, polysurfaces, breps, meshes or SubDs that cross the mould and reach past it. The mould is cut on all of them and MouldType is not used. |
| `MouldType` | object | item | Number of mould pieces: 0 = Auto (the fewest that release), 1 to 4 = that many. Default 0. |
| `PartThickness` | object | item | GRP part laminate thickness in mm. Must be above 0. Default 6. |
| `MouldThickness` | object | item | Mould laminate thickness in mm. Must be above 0. Default 2 x PartThickness. |
| `FlangeWidth` | object | item | Width of the rim and split flanges in mm. 0 = no flanges. Default 100. |
| `BoltHoleDiameter` | object | item | Diameter of the split-flange bolt holes in mm. 0 = no holes. Default 11, for M10. |
| `BoltSpacing` | object | item | Bolt pitch along a split in mm. Default 150. |
| `FoamBaseThickness` | object | item | Thickness of the foam board under the plug in mm. 0 = no board and, for a product with a flat base, no plug or block either. Default 50. |
| `MinDraftAngle` | object | item | Draft in degrees a mould face needs to release. Default 2. |
| `Bake` | object | item | Connect a Button. On press: DELETES everything on the six GRP Mould sublayers in Rhino and adds the new results there (one Ctrl+Z in Rhino undoes it). |

| Output | Type | Meaning |
|---|---|---|
| `FoamBlock` | object | The foam stock to machine the plug from, 10 mm larger than the plug. Brep. |
| `FoamPlug` | object | The foam plug to machine, on its base board. Brep. |
| `SplitDams` | object | The boards the split flanges are laid up against, or the parting board of a 2-piece closed mould. List of breps. |
| `MouldPieces` | object | All mould pieces with their flanges and bolt holes. List of breps. |
| `MouldPieceA` | object | Mould piece 1. Brep. |
| `MouldPieceB` | object | Mould piece 2. Empty for a 1-piece mould. Brep. |
| `GrpPart` | object | The finished GRP part; two or more shells when the product is closed all round. List of breps. |
| `PieceCount` | object | Number of mould pieces. Integer. |
| `PullDirections` | object | The direction each mould piece is pulled off, 300 mm long. List of lines. |

### Good to know

- **Auto pieces:** the draft is measured for 1 to 4 pieces and the fewest that reach
  `MinDraftAngle` are used. If none does, the best one is made and a warning is shown.
- **Closed all round** (sphere, egg, torus): one mould in 2 pieces with a bolted joint flange.
- **SplitBreps** cut the mould on all given surfaces at once; each must reach past the mould.
- **After SplitRecess:** the mould face follows the recess, while the back and flanges follow
  the shape stored by SplitRecess when it was baked.
- The product may be **turned** onto another flat face to release better. The mould then stays
  in the turned position; a remark says so.
- Problems show as a warning on the component; results show as a remark.

### Changelog

**v0.0.1** (2026-12-30)
- First numbered version.
- Output `GRPPart` is named `GrpPart` (PascalCase).
- `Print()` messages now show as component warnings and remarks; name, description and tooltips added.
- Compiled against the Rhino 8 libraries; not yet run in Rhino - test in Grasshopper.

---

## EdgeLeaders

**File:** `EdgeLeaders.cs` &middot; v0.0.1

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
- **v0.0.1** (2026-12-28) - Added to this branch. Metadata and tooltips set on the first run.
