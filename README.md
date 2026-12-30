# Bullbull - Shape

C# script components for **Rhino 8 Grasshopper**: shape / joinery tools.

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
| `SlottedAdd` | Notched AddBreps, 1:1 with the input |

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
| `SplitSrf` | object | list | Split surfaces: surfaces, polysurfaces, breps, extrusions, SubDs or meshes, open or closed |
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
