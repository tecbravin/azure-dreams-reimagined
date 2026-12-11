using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Original finale script: DUNGEON.BIN ~0x135E300 (BeldoRescueScript).
        // Preparation -> forward leap -> sword impact -> landing. Durations/arc below
        // are presentation tuning; the exact native finisher callback has not been identified.
        private const float SeraphimChargeSeconds = .8f, SeraphimLeapSeconds = .46f;
        private const float SeraphimSwingSeconds = .36f, SeraphimRecoverSeconds = .22f;

        private static Vector3 SeraphimLeapPosition(Vector3 start, Vector3 end, float progress)
        {
            progress = Mathf.Clamp01(progress);
            return Vector3.Lerp(start, end, progress) + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * .9f);
        }

        private IEnumerator BeldoSwordStrike(int generation)
        {
            int enemy = BeldoCreatureIndex();
            if (generation != _beldoGeneration || enemy < 0 || !_player) yield break;
            BeldoCloseWindow();
            var player = _player.transform;
            Vector3 start = player.position;
            Vector3 toward = CellPosition(_creatures[enemy].Cell) - start;
            toward.y = 0f;
            Vector3 direction = toward.sqrMagnitude > .001f ? toward.normalized : Vector3.forward;
            Vector2 facing = new(direction.x, direction.z);
            Vector3 landing = start + direction * Mathf.Min(.48f, Mathf.Max(0f, toward.magnitude - .35f));
            bool landed = false;
            try
            {
                // Hold the sword's anticipation cel; never use walking cels for the airborne pose.
                for (float elapsed = 0f; elapsed < SeraphimChargeSeconds; elapsed += Time.unscaledDeltaTime)
                {
                    if (generation != _beldoGeneration) yield break;
                    _kohSprite?.PresentAttack(facing, Mathf.Lerp(0f, .32f, elapsed / SeraphimChargeSeconds));
                    yield return null;
                }
                PlayRetailSound(RetailSfx.WeaponSwing);
                for (float elapsed = 0f; elapsed < SeraphimLeapSeconds; elapsed += Time.unscaledDeltaTime)
                {
                    if (generation != _beldoGeneration) yield break;
                    float progress = elapsed / SeraphimLeapSeconds;
                    player.position = SeraphimLeapPosition(start, landing, progress);
                    _kohSprite?.PresentAttack(facing, Mathf.Lerp(.32f, .65f, progress));
                    yield return null;
                }
                player.position = landing;
                for (float elapsed = 0f; elapsed < SeraphimSwingSeconds; elapsed += Time.unscaledDeltaTime)
                {
                    if (generation != _beldoGeneration) yield break;
                    float progress = elapsed / SeraphimSwingSeconds;
                    _kohSprite?.PresentAttack(facing, Mathf.Lerp(.65f, .99f, progress));
                    if (!landed && progress >= .2f)
                    {
                        landed = true;
                        LandBeldoRescueStrike(enemy);
                    }
                    yield return null;
                }
                if (!landed) LandBeldoRescueStrike(enemy);
                for (float elapsed = 0f; elapsed < SeraphimRecoverSeconds; elapsed += Time.unscaledDeltaTime)
                {
                    if (generation != _beldoGeneration) yield break;
                    _kohSprite?.PresentAttack(facing, .99f);
                    yield return null;
                }
            }
            finally
            {
                // Floor changes/reset may cancel the coroutine while Koh is airborne.
                // Never overwrite the position of a newer scene/player on cancellation.
                if (generation == _beldoGeneration && player)
                {
                    player.position = landing;
                    _kohSprite?.PresentAttack(facing, 1f);
                    _playerLocomotion?.Present(direction, 0f, false);
                }
            }
        }
    }
}
