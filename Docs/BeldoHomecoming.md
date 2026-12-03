# Beldo homecoming

After Beldo's victory rewards are transferred by the existing tower-return flow,
the ordinary wake-up scene is replaced with a rainy homecoming. The scene first
shows Koh's house in the rain, then the waiting guests inside, Koh walking in,
and a reunion with dialogue in English and Portuguese. The credits movie then
plays full-screen before returning control in the house. Interact or the on-screen
continue prompt advances the dialogue. Gameplay and menus remain blocked during
the sequence.

The cast is Wreath, Weedy, Nico, Fur, Selfi, Patty, Vivian, Mia, Cherrl, Ghosh,
Jorda, Aunt, Grandpa and Kewne. Existing character prefabs and resident sprite
banks are reused. The dialogue is adapted for this implementation rather than
claimed to be a recovered retail script. All seven heroines attend regardless
of romance progress; their quest states are not changed.

The three home upgrades use their actual floor and furniture data. The cast
stays in the living area, away from the bedroom and perimeter walls, with an
aisle reserved for Koh's entrance. Ordinary home residents are hidden during
the scene and restored at its end. The rain ambience respects SFX volume and
is removed with the temporary cast on completion or controller disable.

`tower.beldo_defeated` with no `tower.beldo_homecoming_seen` marks a pending
scene. New victories start it immediately. Loading an existing town save with
Beldo defeated resumes it from the beginning without granting the rewards
again. Completion sets `tower.beldo_homecoming_seen` and saves the ordinary
home state after the credits finish or are skipped. Interrupted sequences remain pending. The original Beldo duel,
Kewne rescue strike and victory rewards are unchanged.

Validation: Unity compilation succeeded. Six EditMode tests passed: all 14
actors fit each of the three authored homes on unobstructed ground with a clear
arrival aisle, and dialogue waits for fades before entering the arrival and
closing transitions; the saved victory/seen states gate resumption correctly,
and cleanup restores hidden residents and Koh. Preview renders were inspected. A full live playthrough
from combat victory to the saved reunion completion has not been run.

## Credits playback

`TowerGameController.BeldoCredits.cs` plays the bundled
`StreamingAssets/Media/Ending/Credits.mp4` with the existing cinematic audio
routing, music-volume preference and aspect-preserving video presentation.
Hold Cancel (Q by default) for two seconds or click **Skip credits** to finish.
A Cancel press held while entering the credits must be released first. Gameplay
remains blocked while preparing and playing. Completion, skipping, preparation
timeout and decoder errors all release the video/texture and return through the
same homecoming completion path. Controller disable also stops playback.

The recovered `STAFROLL.STR` contains XA audio only. `Tools/build_credits_video.py`
builds a 640x480 H.264/AAC movie from that original audio, the recovered credits
text, and the original Koh/Kewne animation and seven heroine portraits. Layout
and timing are a reconstruction, not a frame-accurate recording of the retail
staff roll. The movie lasts 252.267 seconds. Run the script with `--ffmpeg` and
`--ffprobe` paths to rebuild it; Python needs no additional packages.

For this credits addition, media encoding, representative frames and static
integration were checked. Three focused credits tests were added to the existing
homecoming suite. They have not been run: the connected Editor is unavailable,
and a batch test launch exited with `No valid Unity Editor license found` before
compilation. The earlier six-test result above predates this addition.
