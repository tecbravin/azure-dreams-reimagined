# Ghosh in the restaurant

The ordinary meal encounter now includes all four recovered food reactions:

| Meal | Reaction |
| --- | --- |
| Rice, natto, tofu (20–40 G) | Insults the meal; Koh can offer a taste or complain to Patty. |
| Other meals below 300 G | Says the meal suits Koh; both original reply branches are available. |
| Special (300 G) | Approves of Koh ordering something decent. |
| Sushi (500 G) | Insults Koh's ability to appreciate its taste, then leaves angrily. |

English dialogue comes from the NTSC-U `TOWN.BIN` text: greeting at `0x56CE2D`, cheap response at `0x56CEBD–0x56D0E2`, intermediate response at `0x56D0EE–0x56D2CE`, Special at `0x56D337`, and sushi at `0x56D3A1`. Portuguese translations follow the same branches.

The table-sharing exchange at `0x56D519–0x56D624` is available when Ghosh is already present. Repeated meal orders can receive reactions while he remains in the restaurant; departure prevents another entrance until the next visit. The recovered text is verified; the exact native event-flag eligibility and meal-index comparisons have not been independently reconstructed.

The Ghosh theme begins when his restaurant actor appears and continues through his conversation, including intervening Patty lines. The Patty theme resumes when the conversation ends or is cancelled. Restaurant cleanup releases this music state.

After his story order of the Special, Ghosh walks to the vacant middle chair of the left table at `(13.5, 0, 12.6)`, facing +Z. Dar and Bet occupy the adjoining seats; Koh retains `(19.5, 0, 12.6)` at the right table. This reuses the seated resident sprite/depth presentation already used by other restaurant customers. The captured `Resources/Town/Interiors/Interior_0e_restaurant/geometry.json` confirms matching seat/back geometry at both tables.

Validation: Unity compilation, isolated preview-scene checks of actual dialogue for each meal group, music state boundaries, seated position/facing/depth, released input, and unchanged Koh position. Validation does not write save progress.
