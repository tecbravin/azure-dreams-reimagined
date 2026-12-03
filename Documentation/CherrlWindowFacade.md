# Cherrl house exterior window

The house keeps the same captured wall, window height and continuous awning as neighbouring houses. Only one window has an open centre. This applies to Classic and Redesigned.

The previous repair raised the opening to y1.58..2.79 and replaced the awning face, producing the tall black cutout reported by the owner. The current repair removes exactly six overlapping triangles (lower wall, glazing face and black backing) from a private mesh copy, preserving the two native awning triangles at x14..15,y2..3,z56.25.

Captured evidence is `Assets/AzureDreams/Models/Town/CapturedScenes/ad_model_town_min/Monsbaiya.obj`, especially faces121304/121305 and adjacent window faces. The native layout is wall y0..1, window y1..2, awning y2..3. The four frame strips reuse the normal window atlas tile `page_8_clut_29957`: U mirrored0.123047..0.00195313 over x14..15 and V0.126953..0.248047 over y1..2. The original wall tile uses `page_8_clut_29956`. No source OBJ, prefab, shared mesh or texture was modified.

The authored opening spans x14.08..14.92,y1.08..1.92 with dark backing z55.94. Frame/base wall z56.04 and side reveals provide depth without coplanar overlap. Eight quads replace the removed faces. These margin/depth values are remake geometry choices, not claimed native dimensions.

Cherrl's shared window anchor is(14.5,0.325,56.02), placing her head and Chappy inside the normal-sized window. Chappy's drop origin is(14.5,1.475,56.02). Existing quest flags/dialogue/drop arc remain unchanged. `TowerGameController.CherrlFacade.cs` owns geometry and anchors; `CherrlWindow.cs` uses them for the event.

Validation outside Play passed in both styles: six triangles removed, two native awning faces preserved, source meshes unchanged, eight nondegenerate quads, no duplicate triangles or coplanar overlap, matching anchor/drop position, unrelated-model guard and idempotence. `Validation/CherrlWindow/validation-result.json` records current results. `Multi.cs` rendered12views:3angles x2styles x2Cherrl banks. Front views and angled preview were visually inspected; Cherrl appears inside the open window. `After.cs`/`Multi.cs` read the shared anchor and clean up preview resources. A host left by the older preview fixture was explicitly removed without affecting gameplay.

Final compilation:0errors0warnings. Earlier Console check:0errors1pre-existing UAC0005warning in PipelineDisconnectedResponseTests.cs. No gameplay, saves or PlayerPrefs were controlled. Build/platform smoke test and full quest playback were not performed.
