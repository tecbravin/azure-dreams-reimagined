# Visitante do arcade HD

See ArtExperiments/VisitorHD/FullSheet-v1/README.md for art and source evidence. SetupArcade attaches ArcadeVisitorArtView to arcade_visitor in both arcade rooms. It loads Town/Residents/ArcadeVisitor through AssetMode.Load only for Reimagined, retains the prefab model and restores renderer and humanoid states on Classic/disable. Locomotion follows the HD bank while selected. Original NPC ID, transform, interactions and colliders are retained.

21 poses, native nikotiti idle/walk sequences and timing. New owner-requested cat-ear cap and cheerful expression; no sword. No changes to the nikotiti assets used by Nico dad. Validation/VisitorHD/Validate.cs checks the isolated inactive prefab without Play/PlayerPrefs.

Validation passed: 296 weighted frame selections, four mode swaps, 21 frames/12 clips/four directions, RGBA32+mips, pivots/locomotion/idempotence and original renderer restoration. Offline 21 alpha/bounds and native clip/hash preservation passed. Compile zero errors; Console zero errors with one unrelated pre-existing UAC0005 warning in PipelineDisconnectedResponseTests.cs. Isolated inactive prefab only; no gameplay/Play/saves.
