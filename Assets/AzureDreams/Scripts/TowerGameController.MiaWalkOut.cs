using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// When Mia says she has to go in her early meetings ("Well, I must be going." / "Well, I've got to go." /
    /// "Well, I've got to get going."), she walks to the room's exit and disappears there (user request).
    /// </summary>
    public sealed partial class TowerGameController
    {
        // After her glasses come back she leaves through the door and stays away until Koh returns from the tower
        // (the day advances there: FinishManagedTowerRun), user request.
        private const string MiaGoneDayKey = StoryPrefix + "mia.goneDay";
        private bool MiaGoneToday => TownSaveVariables.GetInt(MiaGoneDayKey, -1) == StoryDay;

        private void MiaLeaveUntilTower(NPCController mia)
        {
            TownSaveVariables.SetInt(MiaGoneDayKey, StoryDay);
            PersistTownProgress();
            MiaWalkOut(mia);
        }

        private void MiaWalkOut(NPCController mia)
        {
            if (mia && _interior) StartCoroutine(MiaWalkOutRoutine(mia));
        }

        private IEnumerator MiaWalkOutRoutine(NPCController mia)
        {
            // Let the dialogue window close first.
            while (mia && _storySpeaker) yield return null;
            if (!mia || !_interior) yield break;
            var door = RetailTownActorPosition(HomeEntry(_interior), 0f);
            yield return WalkWakeUpVisitor(mia, door);
            if (!mia) yield break;
            _npcCells.Remove(new Vector2Int(Mathf.RoundToInt(mia.transform.position.x), Mathf.RoundToInt(mia.transform.position.z)));
            mia.gameObject.SetActive(false);
        }
    }
}
