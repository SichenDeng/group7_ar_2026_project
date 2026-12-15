# Validation report

Validated on December 14, 2026 with Unity 6000.6.6f1.

## Automated results

| Suite | Result | Evidence generated locally |
| --- | --- | --- |
| Edit Mode | 238 / 238 passed; 0 failed; 0 skipped | `/tmp/arfunctionlab-integrated-editmode-fixed.xml` |
| Play Mode | 6 / 6 passed; 0 failed; 0 skipped | `/tmp/arfunctionlab-integrated-playmode-fixed.xml` |
| Quest Android build | Succeeded | `/tmp/arfunctionlab-integrated-quest-build-fixed.log` |

The Quest test APK is `Builds/Quest/ARFunctionLabTest.apk` (34 MB). Its SHA-256 checksum is:

```text
9aabd3f49a1c1c6e8a0f527b910ddad66041ab6fa95d592841c96bd77efdba89
```

## Equation coverage

The tests parse, evaluate, sample, and validate generated mesh geometry rather than only checking that a formula was accepted. Generated vertices must satisfy the source equation within tolerance; vertices and normals must be finite; triangles must have nonzero area; and no triangle may bridge a detected asymptote.

Coverage includes:

- all three explicit orientations: `z = f(x,y)`, `y = f(x,z)`, and `x = f(y,z)`;
- linear, polynomial, saddle, parameterized, absolute-value, and oscillating surfaces;
- `sin`, `cos`, `tan`, `asin`, `acos`, and `atan`;
- `exp`, `ln`, `log10`, arbitrary-base `log`, square roots, indexed roots, and fractional powers;
- rational functions and off-grid asymptotes;
- restricted domains, invalid samples, fast-growing output clipping, and non-finite-value rejection;
- cross-sections on X, Y, and Z, including edge intersections and curves split at poles;
- LaTeX conversion for handwriting input, including fractions, roots, powers, functions, absolute values, and constants.

The main cross-family geometry matrix is in `Assets/_Project/Tests/EditMode/EquationFamilyRenderingTests.cs`. Supporting parser, surface, cross-section, coordinate, and runtime tests are in `Assets/_Project/Tests/EditMode` and `Assets/_Project/Tests/PlayMode`.

## Visual/runtime checks

Representative surfaces were also inspected in Unity Play Mode:

- wave surfaces in all three output orientations;
- reciprocal surfaces with separate sheets at the pole;
- square-root dome/restricted-domain surfaces;
- the merged classroom, graph UI, output-axis selector, and handwriting panel.

The visual pass found two issues that automated coverage initially missed:

1. Corrupted multiplication and minus symbols in the equation display. The display now uses encoding-safe Unicode escapes.
2. A missing `CanvasRenderer` on the handwriting ink graphic. The renderer was added, and a Play Mode regression test now opens the panel and draws a stroke.

The final Play Mode run had a clean error count. Physical Quest interaction still needs a short headset smoke test for controller/hand feel, tracking stability, and real-device UI scale; successful Android compilation alone cannot prove those hardware qualities.
