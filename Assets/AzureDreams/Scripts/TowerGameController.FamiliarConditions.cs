using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // UI/Hud/FamiliarConditions, left to right from the top. Each bit is one atlas cell.
        private enum ConditionIcon
        {
            Sleep, Confusion, Blind, Paralysis, Poison, Bind, Haste, Slow,
            Curse, Anger, Frog, Ally, Brainwash, MpDrain, FireWard, WaterWard,
            WindWard, Anorexia, Guard, Cover, Exhausted, MpWard, DoubleMp, Berserk,
            Jinx, Drain, Curl, Evasion
        }

        private Texture2D _familiarConditions;

        private uint FamiliarConditionMask(ActorRecord actor)
        {
            uint mask = 0;
            void Include(ConditionIcon icon) => mask |= 1u << (int)icon;
            for (int i = 0; i < 4; i++)
            {
                switch (actor.StatusId(i))
                {
                    case StatusId.SLEEP: Include(ConditionIcon.Sleep); break;
                    case StatusId.CONFUSION: Include(ConditionIcon.Confusion); break;
                    case StatusId.BLIND: Include(ConditionIcon.Blind); break;
                    case StatusId.PARALYSIS: Include(ConditionIcon.Paralysis); break;
                    case StatusId.POISON: Include(ConditionIcon.Poison); break;
                    case StatusId.MAGIC_BIND: Include(ConditionIcon.Bind); break;
                    case StatusId.CURSE: Include(ConditionIcon.Curse); break;
                    case StatusId.ANGER: Include(ConditionIcon.Anger); break;
                    case StatusId.FROG: Include(ConditionIcon.Frog); break;
                    case StatusId.PLAYER_SIDE: Include(ConditionIcon.Ally); break;
                    case StatusId.BRAINWASH: Include(ConditionIcon.Brainwash); break;
                    case StatusId.MP_DRAIN: Include(ConditionIcon.MpDrain); break;
                    case StatusId.FIRE_PROTECT: Include(ConditionIcon.FireWard); break;
                    case StatusId.WATER_PROTECT: Include(ConditionIcon.WaterWard); break;
                    case StatusId.WIND_PROTECT: Include(ConditionIcon.WindWard); break;
                    case StatusId.ANOREXIA: Include(ConditionIcon.Anorexia); break;
                    case StatusId.DAMAGE_GUARD: Include(ConditionIcon.Guard); break;
                }
            }
            // Includes innate Quick, overridden by an explicit slow.
            int speed = MovementSpeedTurns(actor);
            if (speed != 0) Include(speed > 0 ? ConditionIcon.Haste : ConditionIcon.Slow);
            if (MonsterExhausted(actor)) Include(ConditionIcon.Exhausted);
            if (_coveringActors.ContainsKey(actor)) Include(ConditionIcon.Cover);
            if (_mpProtection.ContainsKey(actor)) Include(ConditionIcon.MpWard);
            if (_doubleMpCost.ContainsKey(actor)) Include(ConditionIcon.DoubleMp);
            if (_berserkActors.ContainsKey(actor)) Include(ConditionIcon.Berserk);
            if (_jinxedActors.ContainsKey(actor)) Include(ConditionIcon.Jinx);
            if (_drainedActors.ContainsKey(actor)) Include(ConditionIcon.Drain);
            if (_curledActors.ContainsKey(actor)) Include(ConditionIcon.Curl);
            if (_boingEvasion.ContainsKey(actor)) Include(ConditionIcon.Evasion);
            return mask;
        }

        private void DrawFamiliarConditions(Rect portrait, ActorRecord actor)
        {
            uint mask = FamiliarConditionMask(actor);
            if (mask == 0) return;
            if (!_familiarConditions) _familiarConditions = AssetMode.Load<Texture2D>("UI/Hud/FamiliarConditions");
            if (!_familiarConditions) return;

            int count = 0;
            for (uint bits = mask; bits != 0; bits &= bits - 1) count++;
            int columns = count <= 6 ? 3 : 4;
            float size = Mathf.Floor(portrait.width / columns);
            int slot = 0;
            for (int cell = 0; mask != 0; cell++, mask >>= 1)
            {
                if ((mask & 1) == 0) continue;
                var rect = new Rect(portrait.x + slot % columns * size,
                    portrait.yMax - (1 + slot / columns) * size, size, size);
                var uv = new Rect(cell % 8 / 8f, (3 - cell / 8) / 4f, 1f / 8, 1f / 4);
                GUI.DrawTextureWithTexCoords(rect, _familiarConditions, uv);
                slot++;
            }
        }
    }
}
