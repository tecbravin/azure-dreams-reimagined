# Arcade

The amusement center has two connected rooms: Hit the Mole
(`Interior_09_arcade_1`) and Takopoo batting (`Interior_2a_arcade_2`). Talk to
the attendant to hear instructions and start. Both activities have countdown,
score, misses, saved last/best records, replay, cancellation and player restoration.
The room prefabs contain attendant, Bet, visitor, boy and girl references.

Pen waits in Tonka's carpenter shop while the arcade is unbuilt. After three
building improvements his staged request unlocks retail flag 4809. The choice
labels explicitly direct Koh to arrange the 3,000 G project with Tonka.
Paying Tonka queues construction; the existing Tower-trip progression completes it.

The arcade creatures use extracted original sprites and native animation ticks:
Soilclaw has 10 frames/3 clips; Takopoo has 9 frames/2 clips. `AssetMode.Load`
allows redesigned overlays. Generated models remain a missing-resource fallback.
`ArcadeOriginalSpriteView` owns its Sprite objects and caches the camera.

Takopoo volleys read the original two schedules, ten rounds each. Source:
TOWN.BIN descriptor 0x800D4740, disc LBA 0x1B31, minigame overlay at 0x80020000,
table 0x80026F80 (800 bytes). Each 40-byte round has its interval and three
12-byte records containing initial velocity, acceleration and firing delay.
Native fixed-point motion is scaled to the playable lane. Projectiles time out
after eight seconds to ensure a missed reversing shot cannot stall results.
The 30 ink objects and shared material are prepared before play and reused.

Reproduce extraction with `Tools/extract_bowling_pins.py` (Pillow) and
`Tools/extract_arcade_timing.py` (standard library), using the local retail disc
and captured scene VRAM. Manifests retain source hashes, palette/UV data and timing.

Validation in an isolated Unity preview scene covered both countdowns, target
spawning, mole scoring, perfect ink returns and Takopoo hits, projectile reuse,
replay, cleanup and restoration of Koh. No save data was written by these tests.
Pen's plan flag, project mapping and authored interior NPC references were checked.
