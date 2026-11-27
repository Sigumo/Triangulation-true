# AGENTS.md

Rules for humans and AI agents working in this repository. Read this before changing
anything. If architecture or contracts change, update this file in the same iteration.

## 1. Project purpose

Desktop app that:

1. loads an image and scales its longest side to 256 px, preserving the aspect ratio;
2. recursively splits the image into rectangles by brightness contrast;
3. collects vertices (corners, brightness extremes, split-line pixels);
4. builds **two** triangulations: the historical farthest-point heuristic and a real
   Delaunay triangulation;
5. paints both triangulations with a barycentric gradient;
6. saves either result as PNG/JPEG/BMP.

The original WinForms sources live in `legacy/` only as a behaviour reference. New code
belongs in `src/`.

## 2. Repository map and dependency direction

```text
src/Triangulation.Core        - image buffers, subdivision, both triangulators, rendering
src/Triangulation.Desktop     - Avalonia 12 MVVM app, dialogs, SkiaSharp image IO
tests/Triangulation.Core.Tests    - core unit/invariant tests
tests/Triangulation.Desktop.Tests - end-to-end ViewModel tests with fake services
legacy/Triangulation.WinForms - old WinForms code, NOT built, NOT in the solution
docs/                         - documentation images
```

Dependencies are strictly `Desktop -> Core`; tests may reference both. `Core` must not
reference Avalonia, SkiaSharp, `System.Drawing`, file IO, dialogs, `Application`, or
`Environment.Exit`. It must build and test without a display.

`Desktop` is the only place for UI framework, windows, dialogs, and `PixelImage` to
`Bitmap` conversion.

`legacy/` is read-only except for `legacy/README.md`. Do not add it to
`Triangulation.slnx`, do not build it, do not "fix" it.

## 3. Stack

- .NET 11 (`net11.0`), latest C#, nullable, implicit usings, warnings as errors.
- Avalonia 12.2 + Fluent2; CommunityToolkit.Mvvm 8.4 (partial properties and relay commands).
- SkiaSharp 3.119 only in Desktop for image loading/saving.
- xUnit 2.9.3, `Microsoft.NET.Test.Sdk`.
- Central Package Management (`Directory.Packages.props`); never put versions in `*.csproj`.
- Solution file is `Triangulation.slnx`; SDK is pinned by `global.json`.

## 4. Commands

Run from the repository root:

```bash
dotnet restore Triangulation.slnx
dotnet build Triangulation.slnx
dotnet test Triangulation.slnx
dotnet format Triangulation.slnx --verify-no-changes
dotnet run --project src/Triangulation.Desktop
```

If the environment cannot write to `~/.dotnet`/`~/.nuget`, use local caches:

```bash
export DOTNET_CLI_HOME="$PWD/.dotnet-home"
export NUGET_PACKAGES="$PWD/.nuget-packages"
```

Those directories are git-ignored. Never commit `bin/`, `obj/`, `.dotnet-home/`,
`.nuget-packages/`, `.scratch/`, `TestResults/`, or `*.user`.

Before ending an iteration: build without warnings, run all tests, and run
`dotnet format ... --verify-no-changes`. If UI changed, verify the full workflow and
update `docs/ui.png`.

## 5. Git policy

- **Commit after each completed iteration** with a meaningful, self-contained message.
- Do **not** push unless explicitly asked.
- Do not rewrite history or force-push.
- One commit = one logical change; keep docs/tests in the same commit as behaviour.
- Do not commit secrets, build caches, or unrelated binaries. `docs/*.png`,
  `Assets/*.png`, and `Assets/*.ico` are allowed.

## 6. Algorithm contracts

These are behavior contracts; change them only deliberately, with tests and docs.

### Subdivision

- Brightness is exactly `(11 * B + 30 * R + 59 * G) / 100` with **integer division**.
- Split vertically first, then horizontally; left before right, top before bottom.
- Threshold range is **1..256**. Zero is rejected to avoid splitting to zero-sized cells.
- Split-line vertices are added only when both relevant dimensions are ≤ 2 (legacy quirk,
  preserved on purpose).
- Extremes of flat rectangles use real min/max coordinates. The legacy `(0, 0)` bug must
  not return.
- Near-duplicate removal uses Chebyshev distance < 2 and keeps the first vertex. Do not
  reintroduce in-place list mutation.
- Selection processing: pixels outside the selection become white; vertices outside are
  dropped; border trimming follows `trimTopOrLeft` / `trimBottomOrRight`.

### Legacy triangulation

- `FarthestPointTriangulator` is a faithful port of the historical greedy "farthest
  angle" heuristic. It is **not** Delaunay: it has no empty-circumcircle guarantee, can
  produce crossing/overlapping triangles, can exceed planar edge/triangle limits, and can
  stop early with a sparse mesh.
- Preserve it as a comparison baseline. Do not silently replace it with Delaunay, and do
  not describe it as a correct Delaunay triangulator.

### Real Delaunay

- `DelaunayTriangulator` implements Bowyer–Watson with exact `Int128` in-circle/orientation
  predicates. Duplicate positions are ignored; all-collinear input produces no triangles.
- Every triangle must satisfy the empty-circumcircle property. For general-position input
  every point must be used. Preserve determinism (index sorting, no hash-order output).
- Any change to predicates, super-triangle construction, or cavity handling needs tests
  for random points, square grids, collinear sets, duplicates, determinism, and cancellation.

### Rendering

- Edge lines use the deterministic Bresenham rasterizer.
- Painting uses barycentric interpolation of vertex colours; it approximates the legacy
  GDI+ `PathGradientBrush` and is intentionally done in Core for cross-platform output.
- Do not move painting into Avalonia drawing primitives without visual regression tests.

## 7. Code rules

- File-scoped namespaces; one primary public type per file (small related helpers may share it); records/readonly structs for values.
- `CancellationToken` in long loops (subdivision, triangulation, painting, decode).
- Async all the way: no `.Result`, `.Wait()`, `Thread.Sleep`, or blocking UI calls.
- Never use `GC.Collect()`.
- No mutable static/domain state. `PixelImage` is mutable but treated as an input snapshot
  once handed to the pipeline; never mutate it from the UI thread during background work.
- Public core APIs validate arguments and throw specific exceptions.
- Keep the build warning-free; do not suppress analyzers without a comment.
- MVVM: state and commands live in `MainViewModel`; code-behind only handles view concerns
  (pointer coordinates, overlay wiring, window events).
- No `System.Drawing` anywhere, including Desktop.
- UI strings are Russian; code identifiers and comments are English.
- All preview conversions go through `IBitmapFactory`; do not call `BitmapConverter`
  directly from the ViewModel.
- Keep template/UI text consistent with the actual algorithm (legacy vs Delaunay).

## 8. UI contracts

- Longest side of the working image is 256 px; the other side follows the source aspect ratio (16:9 -> 256 x 144). Preview cards are fixed-size and letterbox non-square images, laid out in a 4 x 2 grid.
- Cards: original, fragment, subdivision mesh, points, legacy triangulation, Delaunay
  triangulation, legacy painting, Delaunay painting.
- The same **Triangulate** action computes both triangulations; the same **Paint** action
  paints both. Separate Save buttons export the Delaunay and legacy results.
- Fragment selection is drag-based; `SelectionOverlay` and `ImageGeometry` use the same
  letterboxed image rectangle for drawing and pointer mapping; the fragment preview updates
  on pointer release.
- Brightness threshold is `NumericUpDown` 1..256, default 100. Its tooltip/description must
  state the range and the speed/detail tradeoff.
- Long operations run in `Task.Run`; `IsBusy` disables commands and parameters and shows
  the status-bar progress. Show errors via `IUserNotifier`, not `MessageBox`.
- File dialogs only through `IFileDialogService`.

## 9. Tests

- New core behavior goes to `tests/Triangulation.Core.Tests`.
- ViewModel scenarios go to `tests/Triangulation.Desktop.Tests` using fake
  `IFileDialogService`, `IBitmapFactory`, and `IUserNotifier`; no display required.
- Required pipeline invariants: vertex colours match source coordinates; vertices stay
  inside the selection; edge/triangle indices are valid; repeated runs are deterministic;
  cancellation is observed; non-square input preserves its aspect ratio and dimensions
  through the codec, view-model, subdivision and rendering.
- Delaunay tests must cover empty circumcircles, full point usage, planar grid counts,
  collinear sets, duplicates, and determinism.
- Do not weaken assertions to make a broken test pass; fix the cause.
- Keep `README.md` test counts and algorithm explanation current.

## 10. Definition of done

- [ ] `dotnet build Triangulation.slnx` has 0 warnings/errors.
- [ ] `dotnet test Triangulation.slnx` is green.
- [ ] `dotnet format Triangulation.slnx --verify-no-changes` passes.
- [ ] Full UI workflow checked (or a documented reason why not).
- [ ] README/AGENTS/docs updated when behavior, UI, or commands changed.
- [ ] `legacy/` untouched.
- [ ] Meaningful commit created; nothing pushed.
- [ ] `git status` clean.
