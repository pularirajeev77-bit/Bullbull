# Bullbull

85 C# script components for **Rhino 8 and 9 Grasshopper**, all at version 0.0.1.

**Where is the code?** This page (`main`) is only the index. Each topic has its own
branch with its codes and a full guide. Click a branch or a code below to open it.

## Branches

| Branch | Topic | Codes |
|---|---|---|
| [`Annotation`](https://github.com/pularirajeev77-bit/Bullbull/tree/Annotation) | Dimensions, marks and leaders | 4 |
| [`Curves`](https://github.com/pularirajeev77-bit/Bullbull/tree/Curves) | Divide, sort, chamfer and blend curves | 8 |
| [`Display`](https://github.com/pularirajeev77-bit/Bullbull/tree/Display) | Surface analysis and live sections | 4 |
| [`Grid`](https://github.com/pularirajeev77-bit/Bullbull/tree/Grid) | Grids inside a boundary | 2 |
| [`Intersect`](https://github.com/pularirajeev77-bit/Bullbull/tree/Intersect) | Filter curves by plane and direction | 3 |
| [`Layers`](https://github.com/pularirajeev77-bit/Bullbull/tree/Layers) | Layers, detail views and named views | 7 |
| [`Layout`](https://github.com/pularirajeev77-bit/Bullbull/tree/Layout) | Layouts from a template | 1 |
| [`Model`](https://github.com/pularirajeev77-bit/Bullbull/tree/Model) | Bake and export (DWG, DXF, AI) | 5 |
| [`Plane`](https://github.com/pularirajeev77-bit/Bullbull/tree/Plane) | Planes | 1 |
| [`Point`](https://github.com/pularirajeev77-bit/Bullbull/tree/Point) | Sort and filter points | 8 |
| [`Shape`](https://github.com/pularirajeev77-bit/Bullbull/tree/Shape) | Interlocking notches, recesses and GRP moulds | 3 |
| [`SpaceFrame`](https://github.com/pularirajeev77-bit/Bullbull/tree/SpaceFrame) | Space-frame nodes and hardware | 3 |
| [`SubD`](https://github.com/pularirajeev77-bit/Bullbull/tree/SubD) | SubD edges | 1 |
| [`Surface`](https://github.com/pularirajeev77-bit/Bullbull/tree/Surface) | Edit and analyse surfaces | 7 |
| [`Text`](https://github.com/pularirajeev77-bit/Bullbull/tree/Text) | Text and naming | 11 |
| [`TitleBlock`](https://github.com/pularirajeev77-bit/Bullbull/tree/TitleBlock) | Title block text on layouts | 4 |
| [`Tree`](https://github.com/pularirajeev77-bit/Bullbull/tree/Tree) | Data trees | 3 |
| [`Utility`](https://github.com/pularirajeev77-bit/Bullbull/tree/Utility) | Files, timers, weights and part sizes | 9 |
| [`Vector`](https://github.com/pularirajeev77-bit/Bullbull/tree/Vector) | Vectors and frames | 1 |

## All codes

### Annotation

| Code | Version | What it does |
|---|---|---|
| [AutoDimension](https://github.com/pularirajeev77-bit/Bullbull/blob/Annotation/AutoDimension.cs) | 0.0.1 | Automatically dimensions curves, lines, polylines and arcs without overlaps |
| [DetailMark](https://github.com/pularirajeev77-bit/Bullbull/blob/Annotation/DetailMark.cs) | 0.0.1 | Detail mark: circle, tail with arrow flag and label on a plane, plus a clip plane |
| [EdgeLeaders](https://github.com/pularirajeev77-bit/Bullbull/blob/Annotation/EdgeLeaders.cs) | 0.0.1 | Measures from centre marks square to panel edges, lays the lines onto the panels, cuts the edges into pieces and labels every length with leaders |
| [SectionMark](https://github.com/pularirajeev77-bit/Bullbull/blob/Annotation/SectionMark.cs) | 0.0.1 | Plan section mark: section line, two arrow flags and a label on a plane, plus its clip plane |

### Curves

| Code | Version | What it does |
|---|---|---|
| [AdaptiveDivide](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/AdaptiveDivide.cs) | 0.0.1 | Divides a curve with more points where it bends more |
| [CenterDivide](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/CenterDivide.cs) | 0.0.1 | Divides curves symmetrically from their middle - works on lists, lists of lists and trees |
| [CurveBlendG4](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/CurveBlendG4.cs) | 0.0.1 | Blend curve between two curve ends, G0-G4 per side with bulge control |
| [CurveClassifier](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/CurveClassifier.cs) | 0.0.1 | Sorts curves by type: line, polyline, arc, circle, ellipse … |
| [InternalAngleDomain](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/InternalAngleDomain.cs) | 0.0.1 | Finds polyline corners whose angle is within a range |
| [PointVectorLength](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/PointVectorLength.cs) | 0.0.1 | Lines from a point, a direction and a length |
| [PolylinePlus](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/PolylinePlus.cs) | 0.0.1 | Polyline through points, with chosen stretches as arcs |
| [VariableChamfer](https://github.com/pularirajeev77-bit/Bullbull/blob/Curves/VariableChamfer.cs) | 0.0.1 | Chamfers chosen polyline corners, each with its own distance |

### Display

| Code | Version | What it does |
|---|---|---|
| [BrushedGoldEmap](https://github.com/pularirajeev77-bit/Bullbull/blob/Display/BrushedGoldEmap.cs) | 0.0.1 | Brushed-gold reflection map on geometry |
| [CurveDetails](https://github.com/pularirajeev77-bit/Bullbull/blob/Display/CurveDetails.cs) | 0.0.1 | Reports a curve's length, domain, type and more |
| [DynamicSectionSplit](https://github.com/pularirajeev77-bit/Bullbull/blob/Display/DynamicSectionSplit.cs) | 0.0.1 | Live section: slide/rotate a cutting plane, get section curves and the kept side |
| [ZebraAnalysis](https://github.com/pularirajeev77-bit/Bullbull/blob/Display/ZebraAnalysis.cs) | 0.0.1 | Zebra-stripe surface analysis in the viewport |

### Grid

| Code | Version | What it does |
|---|---|---|
| [CurveIntersectGrid](https://github.com/pularirajeev77-bit/Bullbull/blob/Grid/CurveIntersectGrid.cs) | 0.0.1 | Intersects curves in two directions into an ordered point grid (like PanelingTools ptIntersect), with a gap tolerance |
| [GridInBoundary](https://github.com/pularirajeev77-bit/Bullbull/blob/Grid/GridInBoundary.cs) | 0.0.1 | U/V grid of lines inside a closed boundary, with repeating spacing lists, plus grid nodes |

### Intersect

| Code | Version | What it does |
|---|---|---|
| [CoplanarCurveFilter](https://github.com/pularirajeev77-bit/Bullbull/blob/Intersect/CoplanarCurveFilter.cs) | 0.0.1 | Splits curves into those lying in a plane and the rest, with indices |
| [CurveDirectionFilter](https://github.com/pularirajeev77-bit/Bullbull/blob/Intersect/CurveDirectionFilter.cs) | 0.0.1 | Splits curves by how well their direction matches a vector |
| [CurvePlaneIntersect](https://github.com/pularirajeev77-bit/Bullbull/blob/Intersect/CurvePlaneIntersect.cs) | 0.0.1 | Splits curves into those that hit a plane and those that don't, with indices |

### Layers

| Code | Version | What it does |
|---|---|---|
| [ChangeLayer](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/ChangeLayer.cs) | 0.0.1 | Moves objects from one layer to another |
| [CurrentLayer](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/CurrentLayer.cs) | 0.0.1 | Sets the current layer, creating it if needed |
| [DetailLayerManager](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/DetailLayerManager.cs) | 0.0.1 | Shows/hides layers inside layout details (v0.0.1) |
| [DetailViewNameEditor](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/DetailViewNameEditor.cs) | 0.0.1 | Lists layout details in reading order and renames them |
| [LayerBranchStyle](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/LayerBranchStyle.cs) | 0.0.1 | Creates and styles layer trees (colour + linetype) |
| [NamedViewsCreator](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/NamedViewsCreator.cs) | 0.0.1 | Zooms to objects and saves a Named View (or clears all) |
| [ToggleDetailLocks](https://github.com/pularirajeev77-bit/Bullbull/blob/Layers/ToggleDetailLocks.cs) | 0.0.1 | Locks / unlocks all detail views on layouts with one button |

### Layout

| Code | Version | What it does |
|---|---|---|
| [LayoutFromTemplate](https://github.com/pularirajeev77-bit/Bullbull/blob/Layout/LayoutFromTemplate.cs) | 0.0.1 | Creates new layouts (list or tree of names) from one or more template layouts - in this file or picked from another Rhino file |

### Model

| Code | Version | What it does |
|---|---|---|
| [AIExport](https://github.com/pularirajeev77-bit/Bullbull/blob/Model/AIExport.cs) | 0.0.1 | Exports a geometry tree to Adobe Illustrator (.ai), one file per branch, 1:1, keeping Rhino colors |
| [BakePro](https://github.com/pularirajeev77-bit/Bullbull/blob/Model/BakePro.cs) | 0.0.1 | Bakes geometry with name, layer, colour, print width, isocurves and grouping |
| [CadExport](https://github.com/pularirajeev77-bit/Bullbull/blob/Model/CadExport.cs) | 0.0.1 | Exports points, curves and text to a DWG/DXF file on one layer |
| [CncExport](https://github.com/pularirajeev77-bit/Bullbull/blob/Model/CncExport.cs) | 0.0.1 | Exports one DWG/DXF per panel with per-layer colours and linetypes |
| [SolidExport](https://github.com/pularirajeev77-bit/Bullbull/blob/Model/SolidExport.cs) | 0.0.1 | Exports one DWG/DXF per branch with breps as ACIS solids ("2018 Solid" scheme) |

### Plane

| Code | Version | What it does |
|---|---|---|
| [DynamicPlaneGenerator](https://github.com/pularirajeev77-bit/Bullbull/blob/Plane/DynamicPlaneGenerator.cs) | 0.0.1 | Planes at points that face the camera |

### Point

| Code | Version | What it does |
|---|---|---|
| [ClosestPair](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/ClosestPair.cs) | 0.0.1 | Finds the two points that are closest together |
| [CullDuplicatePoints](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/CullDuplicatePoints.cs) | 0.0.1 | Removes duplicate points within a tolerance |
| [FarthestPair](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/FarthestPair.cs) | 0.0.1 | Finds the two points that are farthest apart |
| [PointOnCurve](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/PointOnCurve.cs) | 0.0.1 | Tests which points lie on curves, per branch |
| [RadialSort](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/RadialSort.cs) | 0.0.1 | Sorts points counter-clockwise around a plane |
| [SideSorter](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/SideSorter.cs) | 0.0.1 | Sorts points into left and right of a curve |
| [SurfaceUVSort](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/SurfaceUVSort.cs) | 0.0.1 | Sorts points row by row by their UV on a surface |
| [WeightedSort](https://github.com/pularirajeev77-bit/Bullbull/blob/Point/WeightedSort.cs) | 0.0.1 | Sorts points by a weighted key of X, Y, Z |

### Shape

| Code | Version | What it does |
|---|---|---|
| [HybridInterlockNotcher](https://github.com/pularirajeev77-bit/Bullbull/blob/Shape/HybridInterlockNotcher.cs) | 0.0.1 | 3D interlocking (egg-crate / lap) notches between crossing members, any orientation, solids or surfaces |
| [SplitRecess](https://github.com/pularirajeev77-bit/Bullbull/blob/Shape/SplitRecess.cs) | 0.0.1 | Cuts a recess (width x depth, straight or sloped walls) into a surface or solid along every line where split surfaces cross it |
| [GrpMould](https://github.com/pularirajeev77-bit/Bullbull/blob/Shape/GrpMould.cs) | 0.0.1 | GRP (fibreglass) female mould for hand lay-up from a product shape: foam plug, split dams, mould pieces with bolted flanges, GRP part and pull directions |

### SpaceFrame

| Code | Version | What it does |
|---|---|---|
| [HardwareLookup](https://github.com/pularirajeev77-bit/Bullbull/blob/SpaceFrame/HardwareLookup.cs) | 0.0.1 | Looks up bolt/sleeve/cone/thread sizes for a pipe diameter from Excel |
| [NodeSize](https://github.com/pularirajeev77-bit/Bullbull/blob/SpaceFrame/NodeSize.cs) | 0.0.1 | Sizes a node from the smallest angle between its members |
| [SharedNodes](https://github.com/pularirajeev77-bit/Bullbull/blob/SpaceFrame/SharedNodes.cs) | 0.0.1 | Groups curves by the nodes they start or end at |

### SubD

| Code | Version | What it does |
|---|---|---|
| [SubDEdgeCrease](https://github.com/pularirajeev77-bit/Bullbull/blob/SubD/SubDEdgeCrease.cs) | 0.0.1 | Creases or smooths chosen SubD edges by edge index |

### Surface

| Code | Version | What it does |
|---|---|---|
| [BlendEdgeAnalyzer](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/BlendEdgeAnalyzer.cs) | 0.0.1 | Blend surface between two brep edges (G0-G2) + its CVs, weights, Greville |
| [DraftedThicken](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/DraftedThicken.cs) | 0.0.1 | Thickens a surface/polysurface/closed brep along its normals with a draft angle |
| [EdgeAnalyzer](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/EdgeAnalyzer.cs) | 0.0.1 | Sorts a Brep's edges: outer, inner, naked, interior, non-manifold |
| [MoveUvnMatch](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/MoveUvnMatch.cs) | 0.0.1 | Moves surface CVs along U/V/Normal, or shrink-wraps the surface onto a target |
| [SmoothGeo](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/SmoothGeo.cs) | 0.0.1 | Smooths meshes, curves and surfaces (Rhino Smooth) with axis / coordinate control |
| [SurfaceExtender](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/SurfaceExtender.cs) | 0.0.1 | Extends surfaces by a distance on each side (N/E/S/W) |
| [SyncKnotVectors](https://github.com/pularirajeev77-bit/Bullbull/blob/Surface/SyncKnotVectors.cs) | 0.0.1 | Copies a surface's knot vectors onto a structurally identical surface |

### Text

| Code | Version | What it does |
|---|---|---|
| [FindReplaceText](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/FindReplaceText.cs) | 0.0.1 | Replaces several words in text at once |
| [FormatRealNumbers](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/FormatRealNumbers.cs) | 0.0.1 | Number -> text with exactly 14 decimals (exact value, no e-notation) |
| [GetNumbers](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/GetNumbers.cs) | 0.0.1 | Pulls the numbers out of text |
| [GetText](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/GetText.cs) | 0.0.1 | Keeps only the letters of text |
| [LeaderPoints](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/LeaderPoints.cs) | 0.0.1 | Leader line with a landing leg, from a plane |
| [MultiToSingleLineText](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/MultiToSingleLineText.cs) | 0.0.1 | Joins a list of lines into one text |
| [NameFormat](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/NameFormat.cs) | 0.0.1 | Sequential names like `B001, B002, B003` |
| [PlaneTextConverter](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/PlaneTextConverter.cs) | 0.0.1 | Plane → text, and text → plane |
| [SearchText](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/SearchText.cs) | 0.0.1 | True/false: does the text contain any of the words? |
| [SingleToMultiLineText](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/SingleToMultiLineText.cs) | 0.0.1 | Splits text into separate lines |
| [UniversalCompareFilter](https://github.com/pularirajeev77-bit/Bullbull/blob/Text/UniversalCompareFilter.cs) | 0.0.1 | Filter objects by a property (Key / Operator / Value), combine with And / Or / Not |

### TitleBlock

| Code | Version | What it does |
|---|---|---|
| [BlockAttEditor](https://github.com/pularirajeev77-bit/Bullbull/blob/TitleBlock/BlockAttEditor.cs) | 0.0.1 | Writes attribute text (key/value) back onto the title block on each layout |
| [BlockAttExtract](https://github.com/pularirajeev77-bit/Bullbull/blob/TitleBlock/BlockAttExtract.cs) | 0.0.1 | Reads a title block's attribute text (key/value) from each layout |
| [SearchBlock](https://github.com/pularirajeev77-bit/Bullbull/blob/TitleBlock/SearchBlock.cs) | 0.0.1 | Finds block names containing a search text |
| [TitleBlockKeySearch](https://github.com/pularirajeev77-bit/Bullbull/blob/TitleBlock/TitleBlockKeySearch.cs) | 0.0.1 | Flags which title-block keys contain any of the search keys |

### Tree

| Code | Version | What it does |
|---|---|---|
| [CreateTree](https://github.com/pularirajeev77-bit/Bullbull/blob/Tree/CreateTree.cs) | 0.0.1 | Sorts a flat list into branches by index (like Elefront Create Tree) |
| [TreeSwap](https://github.com/pularirajeev77-bit/Bullbull/blob/Tree/TreeSwap.cs) | 0.0.1 | Swaps the first two path indices ({A;B} -> {B;A}) |
| [TreeSwapPrefix](https://github.com/pularirajeev77-bit/Bullbull/blob/Tree/TreeSwapPrefix.cs) | 0.0.1 | Swaps indices for 2+ names, prefixes {0} for 1 name |

### Utility

| Code | Version | What it does |
|---|---|---|
| [BullbullCalculation](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/BullbullCalculation.cs) | 0.0.1 | Weight, area and volume of solids (Breps) |
| [ClusterInspector](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/ClusterInspector.cs) | 0.0.1 | Reads (and optionally overwrites) a named cluster's internal field |
| [CreateFolder](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/CreateFolder.cs) | 0.0.1 | Creates a folder on disk when toggled on |
| [DeleteFiles](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/DeleteFiles.cs) | 0.0.1 | Deletes files of one extension from a folder |
| [PartSize](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/PartSize.cs) | 0.0.1 | Length, width and height of a box |
| [ReferenceCleanser](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/ReferenceCleanser.cs) | 0.0.1 | Clears all Rhino-referenced geometry from the Grasshopper file in one click |
| [RemoveThroughHoles](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/RemoveThroughHoles.cs) | 0.0.1 | Removes through holes from Brep faces by size or index |
| [RhinoModelFolder](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/RhinoModelFolder.cs) | 0.0.1 | Folder of the saved Rhino model and Grasshopper file path |
| [TimerCounter](https://github.com/pularirajeev77-bit/Bullbull/blob/Utility/TimerCounter.cs) | 0.0.1 | Counts up over time; loops, pauses and resets |

### Vector

| Code | Version | What it does |
|---|---|---|
| [BisectFrame](https://github.com/pularirajeev77-bit/Bullbull/blob/Vector/BisectFrame.cs) | 0.0.1 | Point, bisector vector and plane at every polyline vertex |

## How to use a script

1. Click a code above, then copy it with the **Copy raw file** button.
2. In Grasshopper, place a **C# Script** component (Maths > Script).
3. Open its editor, replace everything with the copied code and close the editor.
4. The component takes its inputs and outputs from the `RunScript(...)` line.
   If they don't appear, add them by hand with the exact same names.

## Versions

Every code starts at 0.0.1. Each later change to a code raises its own number by one
(0.0.2, 0.0.3 and so on), in the code, in its branch guide and in the tables above.
The commit history of each file shows what changed.

## Naming

Branches, files, components, inputs and outputs all use PascalCase, for example
`InternalAngleDomain`.
