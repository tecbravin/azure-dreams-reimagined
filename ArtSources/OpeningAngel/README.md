# Opening angel wingbeat

Generated with the built-in ImageGen tool. References: the original opening angel sheet (identity) and the redesigned Aunt portrait (linework and cel shading). `AngelWingbeat-grid.png` is the selected transparent 5x2 source grid.

Pack the selected source into the existing ten-frame horizontal runtime format:

```powershell
unity command script eval --caller plugin --skill unity-feature-implementation --project-path '<project>' -- --file '<project>/Tools/PackOpeningAngel.cs'
```

Runtime asset: `Assets/StreamingAssets/Media/Reimagined/Title/AngelOpeningFrames.png`. The existing prologue player loops ten frames at 9fps and supplies gentle hovering. The Classic asset remains at its original path. RebuildReimaginedMediaManifest indexes the replacement for all platforms.

## Horizontal frame registration

`Tools/measure_opening_angel_alignment.py` measures the blue iris bounds in each frame and writes `Resources/Reimagined/Title/AngelOpeningAlignment.json`. The source's eye anchor drifts 12.5 pixels across the cycle. Runtime presentation offsets align all ten anchors to frame zero at X=195 pixels, scaled with the displayed frame. Measuring the face avoids treating the moving wings or aura as the body center. The artwork and wing poses are preserved; Classic uses no correction. Metadata includes source dimensions/hash, and runtime rejects mismatched atlas dimensions. Rerun the measurement after repacking or replacing the artwork (review its ROI for a new design).

Validation: actual Unity runtime offset lookup and source eye measurements agree for all ten frames at 480p, 720p and 1080p; the corrected horizontal anchor is constant. Compilation passed.

## Generation prompt

Use case: stylized-concept. Production game animation sprite sheet, transparent background. Create a polished high quality 2D anime cherub angel for the opening of Azure Dreams Reimagined. Input image 1 is identity/design reference only: replace the low resolution 3D baby angel with hand drawn 2D art. Input image 2 is the project's visual style reference: clean expressive 1990s Japanese fantasy anime, crisp dark tapered outlines, elegant cel shading, rich but restrained highlights. Angel: cute small blond curly-haired cherub, gentle slightly sleepy expression, blue eyes, white cloth diaper fully covering hips, bare feet, small white feather wings. Full body hovering, three-quarter facing viewer slightly left, arms relaxed. NO halo or props. Output EXACTLY TEN equal animation cells arranged in a FIVE COLUMNS by TWO ROWS grid, reading left to right then next row. Every cell has the SAME character, SAME body/head position, SAME scale and SAME camera. Only feather wings move smoothly through ONE complete wingbeat: frame1 raised,2 descending,3 spread horizontal,4 lowered,5 lowest,6 beginning lift,7 horizontal lift,8 rising,9 almost raised,10 near frame1 for seamless repeat. Wings must articulate from shoulders, retain feather anatomy and be visibly different across the cycle. Keep body centered at exactly the same local position in each equal cell; feet baseline identical. All ten silhouettes entirely inside own cell with generous transparent padding. Both wings visible, no clipping, no overlap between cells. Genuine transparent alpha everywhere outside characters. No grid lines, no text, numbers, labels, background, shadows on ground, scenery or watermark. Finished usable sprite sheet, not a concept layout.

The selected iteration uses a white short-sleeved tunic with a pale-blue sash. Subsequent user direction adds a golden halo and surrounding heavenly light.

## Final edit prompt (built-in ImageGen)

Edit the supplied 5 columns by 2 rows ten-frame fantasy angel animation sprite sheet. Preserve the exact angel identity, face, blond hair, white tunic, pale blue sash, body pose, individual wing poses, cell layout and character scale. Add a delicate luminous GOLDEN HALO floating above the head in EVERY one of the ten cells, identical size, tilt and local position in all frames. Add a beautiful soft warm golden-white heavenly light surrounding each entire angel silhouette in every frame, a smooth delicate radial aura fading fully to transparent well before the cell edge. Clean up all isolated red/yellow/pink flecks and fuzzy white fringe, replace them with the intentional smooth pale-gold glow. Keep the dark clean anime outlines and detailed wings sharp inside the light. Make room for the complete halo inside the existing cell by uniformly scaling all ten characters down slightly if needed; absolutely no clipped halos or overlapping adjacent cells. Exactly ten consistent sprites, 5 columns 2 rows, all complete full body angels with halos. Transparent background outside the soft lights. No text, grid, borders, extra symbols or background scene. Production ready looping wingbeat sprite sheet.
