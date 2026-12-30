# Bullbull - Point

C# script components for **Rhino 8 Grasshopper**: point tools.

Back to the index: [`main`](https://github.com/pularirajeev77-bit/Bullbull/tree/main)

## How to use a script

1. In Grasshopper, place a **C# Script** component (Maths > Script).
2. Open its editor and replace everything with the contents of the `.cs` file.
3. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

**Access types:** **item** = one value at a time &middot; **list** = the whole list at once.

## Components

| Component | File | What it does |
|---|---|---|
| [CullDuplicatePoints](#cullduplicatepoints) | `CullDuplicatePoints.cs` | Removes duplicate points within a tolerance |
| [FarthestPair](#farthestpair) | `FarthestPair.cs` | Finds the two points that are farthest apart |
| [ClosestPair](#closestpair) | `ClosestPair.cs` | Finds the two points that are closest together |
| [SideSorter](#sidesorter) | `SideSorter.cs` | Sorts points into left and right of a curve |
| [PointOnCurve](#pointoncurve) | `PointOnCurve.cs` | Tests which points lie on curves, per branch |
| [RadialSort](#radialsort) | `RadialSort.cs` | Sorts points counter-clockwise around a plane |
| [WeightedSort](#weightedsort) | `WeightedSort.cs` | Sorts points by a weighted key of X, Y, Z |
| [SurfaceUVSort](#surfaceuvsort) | `SurfaceUVSort.cs` | Sorts points row by row by their UV on a surface |

---

## CullDuplicatePoints

**File:** `CullDuplicatePoints.cs` &middot; v0.0.1

Removes **duplicate points** from a list. Two points closer together than
`Tolerance` are treated as the same, and only the first is kept.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to de-duplicate |
| `Tolerance` | item | Two points closer than this count as one. 0 or less uses the model tolerance |

| Output | Meaning |
|---|---|
| `UniquePoints` | The points with duplicates removed |

**Good to know**
- This is a real **distance** test, so points a hair apart still merge. The
  original rounded each coordinate to 6 decimals and compared text, which
  missed near-duplicates that sat across a rounding boundary and ignored the
  model's units.
- The first point of each duplicate group is the one kept.
- Invalid points are dropped.
- No input gives an empty list.

---

## FarthestPair

**File:** `FarthestPair.cs` &middot; v0.0.1

Finds the **two points that are farthest apart** in a list, and the distance
between them - useful for the overall span or bounding size of a point set.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to search (need at least 2) |

| Output | Meaning |
|---|---|
| `PointA` | One end of the farthest pair |
| `PointB` | The other end |
| `MaxDistance` | Distance between `PointA` and `PointB` |

**Good to know**
- Fewer than 2 points returns unset points and a distance of 0.
- It compares every pair, so it is instant for normal lists but slows down on
  very large sets (a few thousand points and up).

---

## ClosestPair

**File:** `ClosestPair.cs` &middot; v0.0.1

Finds the **two points that are closest together** in a list, and the distance
between them - useful for spotting the tightest spacing or near-collisions.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to search (need at least 2) |

| Output | Meaning |
|---|---|
| `PointA` | One of the two closest points |
| `PointB` | The other |
| `MinDistance` | Distance between `PointA` and `PointB` |

**Good to know**
- Fewer than 2 points returns unset points and a distance of 0.
- It compares every pair, so it is instant for normal lists but slows down on
  very large sets (a few thousand points and up).

---

## SideSorter

**File:** `SideSorter.cs` &middot; v0.0.1

Splits a set of points into those on the **left** and **right** of a curve.
Each point is judged against the nearest spot on the curve, using a plane's
normal to define which way is up.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to sort |
| `Curve` | item | The dividing curve. Left/Right follow the curve's direction |
| `Plane` | item | Plane whose normal defines "up" for the test. Invalid = World XY |

| Output | Meaning |
|---|---|
| `LeftPoints` | Points on the left |
| `RightPoints` | Points on the right (points exactly on the curve go here) |
| `LeftIndices` | Original indices of the left points |
| `RightIndices` | Original indices of the right points |

**Good to know**
- "Left" and "Right" depend on the **curve's direction** - flip the curve to
  swap the two sides.
- The `Plane` normal sets which way is up; with World XY, left/right are as seen
  from above. Points sitting exactly on the curve go to `RightPoints`.
- Use `LeftIndices` / `RightIndices` to pull matching data from other lists.

---

## PointOnCurve

**File:** `PointOnCurve.cs` &middot; v0.0.1

For each **branch of curves**, tests which of the points lie **on** a curve
(within a tolerance). Handy for filtering points that sit on given edges.

| Input | Access | Meaning |
|---|---|---|
| `Curve` | tree | Curves to test against. Each branch is tested on its own |
| `Points` | list | The points to test (the same list is used for every branch) |
| `Tolerance` | item | A point counts as "on" if it is within this distance. 0 or less uses the model tolerance |

| Output | Meaning |
|---|---|
| `OnCurve` | Per branch: True/False for each point - is it on any curve in that branch? |
| `OnIndices` | Per branch: indices of the points that ARE on a curve |
| `OffIndices` | Per branch: indices of the points that are NOT on any curve |

**Good to know**
- The same point list is compared against every curve branch, so you get one
  set of results per branch (matching the curve tree's paths).
- A point is "on" if it lies within `Tolerance` of any curve in that branch.
- `OnIndices` / `OffIndices` are positions in the input `Points` list, for pulling
  matching data from other lists.

---

## RadialSort

**File:** `RadialSort.cs` &middot; v0.0.1

Sorts a list of points **counter-clockwise by angle** around a plane - useful
for ordering scattered points into a clean loop or fan.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to sort |
| `Plane` | item | Plane to sort around: origin = centre, X axis = angle 0, normal = CCW direction. Invalid = World XY |

| Output | Meaning |
|---|---|
| `SortedPoints` | The points ordered counter-clockwise, starting from the plane's X axis |

**Good to know**
- Angle is measured in the plane, so points are flattened onto it first - the
  height above/below the plane does not affect the order.
- Sorting starts at the plane's X axis and goes counter-clockwise (as seen
  looking down the plane's normal). Rotate the plane to change the start.
- A point exactly at the plane origin has no direction; it just sorts to angle 0.

---

## WeightedSort

**File:** `WeightedSort.cs` &middot; v0.0.1

Sorts points by a single **weighted key** built from their coordinates, so you
can bias the order toward one axis.

Key = `XMultiplier * X^2 + YMultiplier * Y^2 + ZMultiplier * Z^2`

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | The points to sort |
| `XMultiplier` | item | Weight on X (used as `XMultiplier * X^2`) |
| `YMultiplier` | item | Weight on Y (used as `YMultiplier * Y^2`) |
| `ZMultiplier` | item | Weight on Z (used as `ZMultiplier * Z^2`) |

| Output | Meaning |
|---|---|
| `SortedPoints` | The points ordered by key, smallest first |
| `Indices` | Original index of each sorted point |
| `Keys` | The key value of each point, in sorted order |

**Good to know**
- Each term is **squared**, so a coordinate's sign is lost: `x = -5` and
  `x = 5` weigh the same. This orders points by weighted distance from the
  origin, not along a signed direction.
- For a plain signed sort along a direction, sort by a dot product with that
  direction instead.
- `Indices` lets you reorder other lists the same way.

---

## SurfaceUVSort

**File:** `SurfaceUVSort.cs` &middot; v0.0.1

Sorts points **row by row using their UV position on a surface** - the natural
order for panel nodes, grid points or fixings on a curved facade. Points whose
primary parameter is within `Tolerance` form one row; rows run along the primary
axis and points inside each row along the other axis.

| Input | Access | Meaning |
|---|---|---|
| `Points` | list | Points on or near the surface |
| `Surface` | item | Target surface |
| `SortUFirst` | item | True = rows by U (then V), False = rows by V (then U) |
| `Tolerance` | item | Row grouping tolerance, **surface parameter units** (0 = 0.001) |

| Output | Meaning |
|---|---|
| `SortedPoints` | Points in sorted order |
| `UVParameters` | Their `(u, v)` on the surface |
| `OriginalIndices` | Index of each sorted point in the input |

**Good to know**
- **Row split fix:** the old version rounded parameters to a grid of `Tolerance`,
  so two points almost on the same row but either side of a rounding boundary
  (e.g. `u = 0.0049` and `0.0051`) landed in different rows. Rows are now built
  by gap: a new row starts only when the jump exceeds `Tolerance`.
- `Tolerance` is in the surface's **parameter** units, which depend on how the
  surface is parameterised (often its real size in model units, sometimes 0-1).
  Reparameterize the surface to 0-1 if you want a size-independent tolerance.
- Points that cannot be projected are reported in a warning (before they
  vanished silently, leaving `OriginalIndices` shorter than the input).
- Added the missing `using Grasshopper.Kernel;` (needed for the script base
  class); messages show on the component instead of `Print`; the message shows
  the row count.
- Renamed `Srf` -> `Surface`. Metadata and tooltips set once.
- Not compiled here (no Rhino) - test in Grasshopper.
