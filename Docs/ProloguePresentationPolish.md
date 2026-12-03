# Prologue presentation fixes

The opening angel's source sheet has nonzero glow alpha at cell edges (up to 147/255 at the top), so its rectangular aura cut was present in the asset rather than an Editor-only artifact. The existing artwork is preserved. A cached GPU pass using `Resources/Shaders/OpeningAngelAura` feathers translucent light near each of the ten frame boundaries while preserving opaque body, feather and halo pixels. Classic bypasses the pass. The render target is restored after the blit, reused across frames, rebuilt after a source change/device loss, and released with the angel presentation.

The sky's former 36 rectangles are replaced by a bilinear 512-sample gradient. Procedural cloud resolution rises from 128 to 512 pixels. Both textures are generated once per angel presentation and released on exit.

The naming row uses explicit font metrics, vertically centered text, padding and a minimum 42px height (45px with the current font). The right-aligned Confirm button measures its translated text and reserves at least 140px of width; the input remains separate. Both text styles are cached.

During prologue Aunt lines, Reimagined requests `Portraits/Dialogue/Aunt_variant2_frame0.png`; Classic uses the original portrait route. Outside the prologue the Aunt portrait selection is unchanged.

Validation: Unity compilation passed. An isolated Editor GUI fixture drew the actual prologue with the project font: input row 45px, font line 27px, Confirmar width 129.55px inside the expanded button. GPU readback verified all four edges of all ten frames have alpha zero and 308,999 opaque artwork pixels stay opaque. The cached pass preserves the active render target, clouds are 512px/bilinear, and the requested Aunt overlay resolves to the existing file. No save progress was changed. ImageGen padding experiments were rejected after alpha inspection; they were not installed.
