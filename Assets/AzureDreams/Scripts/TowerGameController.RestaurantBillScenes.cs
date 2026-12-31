using System;
using System.Collections;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private void PrepareRestaurantBillMovement()
        {
            CloseStoryPrompt(false);
            ResetRestaurantMeal();
            _restaurantMealAnimating = true;
        }

        private IEnumerator PlayRestaurantBillEscape()
        {
            PrepareRestaurantBillMovement();
            try
            {
                if (!_player || !_interior) yield break;
                var door = HomeEntry(_interior);
                // Leave the chair through the central aisle, then run to the exit.
                var position = _player.transform.position;
                yield return MoveRestaurantBillKoh(new Vector3(18f, position.y, position.z), true);
                yield return MoveRestaurantBillKoh(new Vector3(18f, position.y, door.z - 1f), true);
                yield return MoveRestaurantBillKoh(new Vector3(door.x, position.y, door.z - 1f), true);
                yield return MoveRestaurantBillKoh(new Vector3(door.x, position.y, door.z), true);
                // Keep the unpaid-meal flag: escaping does not settle the bill.
                yield return LeaveInterior();
            }
            finally { _restaurantMealAnimating = false; }
        }

        // Captured restaurant divider occupies x26..27 except z10.75..12.25.
        // Pass its center at z11.5, with .30 actor-radius clearance; never cut
        // from the dining aisle straight through the upper wall at z15.5.
        private Vector3[] RestaurantDishDoorRoute(Vector3 origin)
        {
            var koppe = FindStoryActor("coppe");
            var chef = koppe ? koppe.transform.position : new Vector3(31f, 0f, 12f);
            return new[]
            {
                new Vector3(18f, origin.y, origin.z),
                new Vector3(18f, origin.y, 15.5f),
                new Vector3(24.5f, origin.y, 15.5f),
                new Vector3(24.5f, origin.y, 11.5f),
                new Vector3(27.5f, origin.y, 11.5f),
                // Stand beside Coppe, outside the worktop x29..32,z13..14.
                new Vector3(chef.x - 1f, origin.y, chef.z)
            };
        }

        private IEnumerator PlayRestaurantDishEscort(NPCController patty, Action after)
        {
            PrepareRestaurantBillMovement();
            var originalPosition = patty ? patty.transform.position : Vector3.zero;
            var originalFacing = patty ? patty.transform.forward : Vector3.forward;
            try
            {
                if (!_player) yield break;
                var route = RestaurantDishDoorRoute(_player.transform.position);
                for (int i = 0; i < route.Length; i++)
                    yield return EscortRestaurantLeg(patty, route[i], i == route.Length - 1
                        ? new Vector3(29f, route[i].y, 11.5f) : (Vector3?)null);
                // The captured worktop is north (+Z) of this standing point.
                _townFacing = Vector2.up;
                _kohSprite?.SetFacing(_townFacing);
                _playerLocomotion?.Present(Vector3.forward, 0f, false);
            }
            finally { _restaurantMealAnimating = false; }
            // Speak only after both have reached the kitchen. Closing this page
            // starts Patty's return; the washing dialogue waits for that return.
            if (patty)
                _storyRequiresConfirm = PattyTalk(patty, 1, "Father. He hasn't got enough money to pay.",
                    "Pai, ele não tem dinheiro para pagar.", () =>
                        StartCoroutine(PlayRestaurantPattyReturn(patty, originalPosition, originalFacing, after)));
            else after?.Invoke();
        }

        private IEnumerator PlayRestaurantPattyReturn(NPCController patty, Vector3 origin, Vector3 facing, Action after)
        {
            CloseStoryPrompt(false);
            _restaurantMealAnimating = true;
            bool wasEnabled = patty && patty.enabled;
            try
            {
                if (patty)
                {
                    var route = RestaurantDishDoorRoute(origin);
                    for (int i = route.Length - 2; i >= 0; i--)
                    {
                        var target = RetailTownActorPosition(route[i] + Vector3.right * .65f, 0f);
                        yield return PlayStoryWalk(patty, target,
                            Mathf.Max(.25f, Vector3.Distance(patty.transform.position, target) / 3f));
                    }
                    // Restore the exact captured starting point, including height.
                    yield return PlayStoryWalk(patty, origin,
                        Mathf.Max(.25f, Vector3.Distance(patty.transform.position, origin) / 3f));
                    patty.transform.rotation = Quaternion.LookRotation(facing);
                    patty.GetComponent<ActorLocomotionView>()?.Present(facing, 0f, false);
                }
            }
            finally
            {
                if (patty) patty.enabled = wasEnabled;
                _restaurantMealAnimating = false;
            }
            after?.Invoke();
        }

        private IEnumerator EscortRestaurantLeg(NPCController patty, Vector3 target, Vector3? pattyTarget = null)
        {
            // Patty leads by half a step; Koh follows the same unobstructed aisle.
            var destination = RetailTownActorPosition(pattyTarget ?? target + Vector3.right * .65f, 0f);
            bool pattyEnabled = patty && patty.enabled;
            var leader = patty ? PlayStoryWalk(patty, destination,
                Mathf.Max(.25f, Vector3.Distance(patty.transform.position, destination) / 3f)) : null;
            var follower = MoveRestaurantBillKoh(target, false);
            try
            {
                bool leading = leader != null, following = true;
                while (leading || following)
                {
                    if (leading) leading = leader.MoveNext();
                    if (following) following = follower.MoveNext();
                    if (leading || following) yield return null;
                }
            }
            finally
            {
                (leader as IDisposable)?.Dispose();
                (follower as IDisposable)?.Dispose();
                if (patty) patty.enabled = pattyEnabled;
            }
        }

        // The restaurant floor is flat at 0; a hole or wall sample in the height grid keeps that floor.
        private Vector3 RestaurantFloorPosition(Vector3 point)
        {
            float ground = RetailTownActorPosition(point, 0f).y;
            point.y = (ground is > -.5f and < 1f ? ground : 0f) + TownActorFootOffset;
            return point;
        }

        private IEnumerator MoveRestaurantBillKoh(Vector3 target, bool running)
        {
            if (!_player) yield break;
            // Route points carry the seated (lowered) chair height; stand Koh on the real floor instead,
            // or his boots sink into it while Patty leads him to the kitchen (owner report, 2026-12-17).
            target = RestaurantFloorPosition(target);
            var origin = _player.transform.position;
            var direction = target - origin;
            direction.y = 0f;
            var speed = Mathf.Max(.1f, _townMoveSpeed * (running ? 1.8f : 1f));
            var duration = direction.magnitude / speed;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                _player.transform.position = RestaurantFloorPosition(Vector3.Lerp(origin, target, EaseCutsceneWalk(elapsed / duration)));
                _townFacing = new Vector2(direction.x, direction.z).normalized;
                _kohSprite?.SetFacing(_townFacing);
                _playerLocomotion?.Present(direction, elapsed * speed, true, running);
                yield return null;
            }
            _player.transform.position = target;
            _playerCell = new Vector2Int(Mathf.RoundToInt(target.x), Mathf.RoundToInt(target.z));
            _playerLocomotion?.Present(direction, 0f, false);
        }
    }
}
