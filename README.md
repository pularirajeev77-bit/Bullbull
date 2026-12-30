# Bullbull - SpaceFrame

C# script components for **Rhino 8 Grasshopper**: space-frame / node tools.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## How to use a script

1. In Grasshopper, place a **C# Script** component (Maths > Script).
2. Open its editor and replace everything with the contents of the `.cs` file.
3. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

Access types are listed per component below.

## Components

| Component | File | What it does |
|---|---|---|
| [SharedNodes](#sharednodes) | `SharedNodes.cs` | Groups curves by the nodes they start or end at |
| [NodeSize](#nodesize) | `NodeSize.cs` | Sizes a node from the smallest angle between its members |
| [HardwareLookup](#hardwarelookup) | `HardwareLookup.cs` | Looks up bolt/sleeve/cone/thread sizes for a pipe diameter from Excel |

**Reference file:** [`HardLook.xlsx`](HardLook.xlsx) - the hardware table HardwareLookup reads (see [HardwareLookup](#hardwarelookup)).

---

## SharedNodes

**File:** `SharedNodes.cs` &middot; v0.0.1

For each node point, collects every curve whose **start or end point** sits on it -
e.g. all members meeting at a space-frame joint. Points are matched by their
coordinates **rounded to 6 decimals**. Each output is a tree with **one branch per
node**, so branch `{i}` belongs to `Points[i]`.

| Input | Access | Meaning |
|---|---|---|
| `Curves` | list | Curves (frame members) to group |
| `Points` | list | Node points |

| Output | Meaning |
|---|---|
| `Lines` | Curves touching each node |
| `LineIndex` | Index in `Curves` of each of those curves |
| `EndPoints` | The matching curve end point, once per touching curve |
| `NodeIndex` | Index in `Points` of the node, once per touching curve |
| `UniquePoints` | The node point once per branch (duplicates removed) |

**Good to know**
- Matching is exact to 6 decimals: a curve end that differs from the node by more
  than rounding noise (or sits right on a rounding boundary) is not matched.
- Nodes with no curves get no items in their branch.
- A closed curve whose start and end are on the same node is listed twice at that node.
- If `Points` is empty the outputs stay empty.

---

## NodeSize

**File:** `NodeSize.cs` &middot; v0.0.1

Sizes a **space-frame node**. From the members meeting at one node it finds the
two that are closest together (smallest angle between them, measured towards each
member's midpoint) and works out how long/large the node must be so the members
clear each other:

`Length = Diameter / sin(Angle / 2) + Thickness`, then `Radius` = `Length` rounded **up** to a
multiple of `RoundTo`.

Feed it from SharedNodes: `Lines` -> `Lines` and `UniquePoint` -> `UniquePoint`.
`Lines` is list access and `UniquePoint` item access, so it runs once per node.

| Input | Access | Meaning |
|---|---|---|
| `Lines` | list | Members touching this node |
| `UniquePoint` | item | The node point |
| `Thickness` | item | Added wall thickness (0 or less uses 10) |
| `Diameter` | item | Member diameter to clear (0 or less uses 12) |
| `RoundTo` | item | Radius rounds up to a multiple of this (0 or less uses 1) |

| Output | Meaning |
|---|---|
| `Angle` | Smallest angle between two members, degrees |
| `Length` | Node length from the formula above |
| `Radius` | `Length` rounded up to `RoundTo` |
| `ReferencePoint` | The node point |

**Good to know**
- With fewer than two usable members the size outputs stay empty.
- Two overlapping members (angle 0) give `Length` and `Radius` of 0.

---

## HardwareLookup

**File:** `HardwareLookup.cs` &middot; v0.0.1

Reads a hardware table from an **Excel (.xlsx)** file and returns the bolt,
sleeve, cone and thread sizes for a given **pipe diameter**. It reads the file
directly (OLEDB), so Excel does not need to be open or even installed.

| Input | Access | Meaning |
|---|---|---|
| `ExcelPath` | item | Full path to the .xlsx table, e.g. your local copy of [`HardLook.xlsx`](HardLook.xlsx) |
| `PipeDiameter` | item | Pipe diameter to look up (rounded to a whole number) |

| Output | Meaning |
|---|---|
| `BoltDiameter` | Bolt diameter |
| `SleeveDiameter` | Sleeve diameter |
| `SleeveLength` | Sleeve length |
| `ConeDepth` | Cone depth |
| `ThreadLength` | Thread length |

### Reference file: `HardLook.xlsx`

[`HardLook.xlsx`](HardLook.xlsx) on this branch is the hardware table HardwareLookup
reads. Download it, keep it somewhere on your PC, and connect its full path to
`ExcelPath` (e.g. with a File Path parameter). Edit or extend the rows in Excel -
HardwareLookup picks up the changes the next time it runs.

`Sheet1` (all sizes in mm):

| PipeDiameter | BoltDiameter | SleeveDiameter | SleeveLength | ConeDepth | ThreadLength |
|---|---|---|---|---|---|
| 48 | 12 | 26 | 25 | 24 | 19 |
| 60 | 16 | 34 | 32 | 31 | 24 |
| 73 | 20 | 42 | 40 | 39 | 29 |
| 88 | 24 | 50 | 45 | 47 | 34 |
| 114 | 30 | 64 | 55 | 59 | 41 |
| 168 | 36 | 76 | 65 | 90 | 49 |
| 219 | 48 | 98 | 96 | 116 | 72 |

`PipeDiameter` is the tube outside diameter rounded to a whole number (e.g. a
48.3 tube matches the `48` row). A diameter not in the table returns `10` for every
output with a remark.

**Table layout** (if you make your own file) - first row holds these headers (any order):
`PipeDiameter, BoltDiameter, SleeveDiameter, SleeveLength, ConeDepth, ThreadLength`.
Uses `Sheet1`, or the first sheet if there is no `Sheet1`.

**Good to know**
- Needs the **Microsoft Access Database Engine (64-bit)** on the PC; without it
  you get a clear error. Rhino 8 loads the `System.Data.OleDb` package via the
  `#r "nuget: ..."` line at the top (first run needs internet).
- Not found / bad input -> every output is `10` and a message says why.
- Numbers are parsed from text safely (the old version could crash on values
  like `48.3` stored as text, and on comma-decimal PCs).
- Missing column names are reported by name.
- Not compiled here (no Rhino/Excel) - test in Grasshopper.
