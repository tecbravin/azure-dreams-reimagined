# Fountain, approach and plaza HD

The city fountain's source mesh is `Resources/Town/Retail/Construction/fountain.bytes`. Its twenty material sections include the basin/column, blue and ivory plaza paving, yellow/ivory accents, perimeter masonry, approach/channel surfaces and surrounding paving transitions. The HD repaint follows those exact native UV tiles and colours. Geometry, collision, wading heights and construction progression are unchanged.

Imagegen produced two 4×4 reference grids. Twenty-seven of the thirty-one motifs were installed; four pure-grass motifs remain native. `Tools/prepare_fountain_plaza_hd.py` reads the actual triangle UVs. `Tools/install_fountain_plaza_hd.py` merges the new detail into existing exterior atlases, retaining previous HD artwork outside the selected islands and restoring the exact native alpha masks. The existing exterior installer reapplies this approved refinement when rebuilt. Native filenames are ambiguous between captures, so the catalog continues to map actual texture identities and SHA-256-backed resources. Shared UV motifs also refine corresponding masonry/paving elsewhere in the city.

This refinement affects 154 identity-matched atlases, 292 source aliases and 487 patches. The combined exterior catalog now has 328 native bindings and 176 HD atlases. The asset mode loader only applies these replacements in Redesigned. Classic uses its native textures and original property blocks.

## Water atlas registration

`TownWater.shader` locates its three animated water tiles in a native 256×256 atlas (x128..224, y96..128; cells32). HD art uses a 1024×1024 atlas with identical normalized UVs. `_AuthoredAtlasSize` lets the shader retain the original logical tile coordinates and flow speed while sampling HD pixels; default zero retains the original texture-size calculation. `TownExteriorArtView` supplies the native width only in its HD override block. HD uses direct texture filtering rather than interpolating four widely spaced native texel samples. Both URP and Built-in shader paths were updated.

The pre-existing production fountain configuration sets `_Crystal` to 1 for the basin and 2 for the jet in both modes; it also sets the jet flow to24 and its centre to (63.5,71.5), y1.25..3.38. This patch preserves those settings and the existing parabolic jet. It does not change global post-processing/refraction settings. The upgraded house's pond shares these native water atlas motifs and receives the matching detail; the separately built indoor pool is outside the exterior adapter.

`BuildingExteriorArtCatalog.OnValidate` clears its lookup when the Editor importer edits entries, so newly installed identities do not retain an old cached mapping. There is no per-frame work in the adapter.

## Evidence and reproduction

- Source grids, full imagegen outputs, exact prompt, provenance paths and backup HD atlases: `ArtExperiments/FountainPlazaHD`.
- `offline-result.json`: all 292 native source hashes unchanged, exact alpha, and previous HD pixels outside all 487 patches unchanged. The combined exterior checker also passes all 328 sources/176 atlases/5418 patches.
- Rebuild: run the fountain preparation tool, generate the source grids with imagegen, run its installer, then `Validation/BuildingExteriorsHD/Import.cs` in the Unity Editor outside Play. Use Pillow/NumPy for Python tools. Unity owns the imported metadata.
- `Validation/BuildingExteriorsHD/Validate.cs`: combined catalog/import validation and four mode swaps passed, preserving shared materials and indexed/global door blocks.
- `uv-inventory.json` records the independent geometry audit. The low incline in the undeveloped town capture lies underneath the fountain construction lot and is not treated as the completed plaza's access. The fountain mesh itself supplies the approach and perimeter UVs used here.

## Final Editor evidence — 2026-12-01

The actual twenty-section fountain mesh passed eight GPU views (plaza, basin/jet, access from two angles), four timed-flow views and four style swaps. Geometry and UV hashes stayed unchanged; the native fountain.bytes SHA-256 remains 325a504becce2ee14a8eb0c22dbfff207ebcd44825a5e91f6a67db2a2215a8a2. More than 58,000 pixels changed between water times .2 and1.1 seconds in each mode. The access between the planters and its lower channel are visible in the final comparison. Reports and images are in Validation/FountainHD.

Additional user refinement: the parabolic falling-water curtain now multiplies its final alpha by .45 (55% less opacity), only when the HD atlas override is active and _Crystal>1.5. This occurs after AzureWaterStyled, so foam/refraction cannot overwrite the requested transparency. Both shader pipelines implement it; basin opacity and Classic are unchanged. The fountain GPU checks passed again after this edit.

Final live Editor evidence: outside Play, not compiling, scriptCompilationFailed=false, TownWater ShaderHasError=false, Console ground truth zero errors and one pre-existing warning. A recompile CLI request timed out earlier; the subsequent live state and successful fixture execution establish the final compiled state. No gameplay, save writes or WebGL build were performed.

A concurrent project memory pass sets the176 exterior WebGL overrides to DXT5. All176 were confirmed retained; the exterior importer now reproduces DXT5 for WebGL and RGBA32 for Standalone instead of reverting that optimization. Standalone GPU previews do not validate WebGL compression artefacts. Graphify updated to30,763 nodes; twelve large JSON inventories retained prior AST records after extraction warnings. CODE_INDEX regenerated.
