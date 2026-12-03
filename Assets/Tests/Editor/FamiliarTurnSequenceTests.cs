using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using AzureDreams.Core;
using AzureDreamsReimagined;
using NUnit.Framework;
using UnityEngine;

public sealed class FamiliarTurnSequenceTests
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Call(TowerGameController c, string name, params object[] args) => typeof(TowerGameController).GetMethod(name, Flags).Invoke(c, args);
    static FieldInfo Field(string name) => typeof(TowerGameController).GetField(name, Flags);
    static void Check(bool pass, string message) { if (!pass) throw new InvalidOperationException(message); }

    [Test]
    public void DecisionsUseKohDestinationAndRestoreMovementSnapshot()
    {
        var root = new GameObject("Familiar decision test"); root.SetActive(false);
        var familiar = new GameObject("Familiar");
        try
        {
            var c = root.AddComponent<TowerGameController>();
            var type = typeof(TowerGameController);
            Field("_area").SetValue(c, Enum.Parse(type.GetNestedType("Area", BindingFlags.NonPublic), "Tower"));
            Field("_familiar").SetValue(c, familiar);
            Field("_familiarWaiting").SetValue(c, true);
            var actor = (ActorRecord)Field("_familiarActor").GetValue(c);
            Field("_familiarCell").SetValue(c, Vector2Int.zero);
            var pending = (IDictionary)Field("_pendingFamiliarCommands").GetValue(c);
            var orderType = type.GetNestedType("ManualOrder", BindingFlags.NonPublic);
            var tupleType = pending.GetType().GetGenericArguments()[1];
            object WaitOrder() => Activator.CreateInstance(tupleType, Enum.Parse(orderType, "Wait"), Vector2Int.up);
            var old = new Vector2Int(7, 0);
            Field("_playerCell").SetValue(c, old);
            var koh = (ActorRecord)Field("_playerActor").GetValue(c);
            koh.TileX = 7;
            pending[actor] = WaitOrder();
            Call(c, "PlanFamiliarTurn", actor, familiar, Vector2Int.zero, new Vector2Int(2,0), null, null, true);
            Check(pending.Contains(actor), "Approaching Koh must restore contact before checking the manual command");
            Check((Vector2Int)Field("_playerCell").GetValue(c) == old && koh.TileX == 7, "Planning changed the movement snapshot");
            Field("_playerCell").SetValue(c, new Vector2Int(2,0)); koh.TileX = 2;
            pending[actor] = WaitOrder();
            Call(c, "PlanFamiliarTurn", actor, familiar, Vector2Int.zero, old, null, null, true);
            Check(!pending.Contains(actor), "Moving out of range must lose contact before the familiar acts");
        }
        finally { UnityEngine.Object.DestroyImmediate(familiar); UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void DiagonalStepsCountAsOneTileForContact()
    {
        var root = new GameObject("Diagonal contact test"); root.SetActive(false);
        var familiar = new GameObject("Familiar");
        try
        {
            var c = root.AddComponent<TowerGameController>();
            var type = typeof(TowerGameController);
            Field("_area").SetValue(c, Enum.Parse(type.GetNestedType("Area", BindingFlags.NonPublic), "Tower"));
            Field("_useGeneratedTowerFloors").SetValue(c, false);
            Field("_floor").SetValue(c, 1);
            Field("_familiar").SetValue(c, familiar);
            var actor = (ActorRecord)Field("_familiarActor").GetValue(c);
            Field("_familiarCell").SetValue(c, new Vector2Int(3, 3));
            bool Lost(int koh) { Field("_playerCell").SetValue(c, new Vector2Int(koh, koh)); return (bool)Call(c, "IsFamiliarLost", actor); }
            Check(!Lost(4), "A diagonal neighbour is in contact");
            Check(!Lost(8), "Five diagonal tiles keep contact");
            Check(Lost(9), "Six tiles outside a shared room lose contact");
            Check(Lost(6), "Contact returns only below three tiles");
            Check(!Lost(5), "Two diagonal tiles restore contact");
        }
        finally { UnityEngine.Object.DestroyImmediate(familiar); UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void FamiliarPhaseStartsAfterKohPhase()
    {
        var root = new GameObject("Turn timing test"); root.SetActive(false);
        try
        {
            var c = root.AddComponent<TowerGameController>();
            Field("_familiarActsAfterKoh").SetValue(c, true);
            Check((float)Call(c, "FamiliarPresentationProgress", .1f, .2f) == 0f, "Familiar moved before Koh finished");
            Check(Mathf.Abs((float)Call(c, "FamiliarPresentationProgress", .3f, .2f) - .5f) < .001f, "Familiar phase did not progress after Koh");
            Check((float)Call(c, "FamiliarPresentationProgress", .4f, .2f) == 1f, "Familiar phase did not complete");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void ManualOrdersSelectRedThenBlueAndAllowDiagonalMovementOntoARevealedTrap()
    {
        var root = new GameObject("Manual familiar commands");
        root.SetActive(false);
        var redView = new GameObject("Red familiar");
        redView.transform.SetParent(root.transform);
        var blueView = new GameObject("Blue familiar");
        blueView.transform.SetParent(root.transform);
        try
        {
            var controller = root.AddComponent<TowerGameController>();
            var type = typeof(TowerGameController);
            Field("_area").SetValue(controller, Enum.Parse(type.GetNestedType("Area", BindingFlags.NonPublic), "Tower"));
            Field("_useGeneratedTowerFloors").SetValue(controller, false);
            Field("_floor").SetValue(controller, 1);
            var kohCell = new Vector2Int(4, 4);
            Field("_playerCell").SetValue(controller, kohCell);
            string Menu() => Field("_inventoryMenu").GetValue(controller).ToString();
            int Collar() => (int)Field("_commandCollar").GetValue(controller);
            void Select(int row) => Call(controller, "SelectInventoryMenuRow", row);
            var pending = (IDictionary)Field("_pendingFamiliarCommands").GetValue(controller);
            Call(controller, "OpenInventoryRoot");
            Select(1);
            Assert.That(Menu(), Is.EqualTo("Main"), "Comandar must be unavailable without active familiars.");

            var red = new ActorRecord { Hp = 20 };
            var blue = new ActorRecord { Hp = 20 };
            var redCell = new Vector2Int(5, 4);
            var blueCell = new Vector2Int(3, 4);
            Field("_familiarActor").SetValue(controller, red);
            Field("_familiar").SetValue(controller, redView);
            Field("_familiarCell").SetValue(controller, redCell);
            var allyType = type.GetNestedType("ThrownEggAlly", BindingFlags.NonPublic);
            var ally = Activator.CreateInstance(allyType, nonPublic: true);
            allyType.GetField("Actor").SetValue(ally, blue);
            allyType.GetField("View").SetValue(ally, blueView);
            allyType.GetField("Cell").SetValue(ally, blueCell);
            Field("_blueCollarAlly").SetValue(controller, ally);
            ((IList)Field("_thrownEggs").GetValue(controller)).Add(ally);
            Assert.That(Menu(), Is.EqualTo("Main"));
            Select(1);
            Assert.That(Collar(), Is.EqualTo(1));
            Select(4); // Wait for red.
            Assert.That(Collar(), Is.EqualTo(2));
            Assert.That(pending.Count, Is.Zero);
            Call(controller, "BackInventoryMenu");
            Assert.That(Collar(), Is.EqualTo(1));

            var diagonal = new Vector2Int(1, 1);
            var trapCell = redCell + diagonal;
            var trap = new TowerTrapState();
            typeof(TowerTrapState).GetMethod("Reveal", Flags).Invoke(trap, null);
            ((Dictionary<Vector2Int, TowerTrapState>)Field("_demoTraps").GetValue(controller))[trapCell] = trap;
            Field("_towerFacing").SetValue(controller, diagonal);
            Select(3); // Move for red.
            Assert.That(Menu(), Is.EqualTo("Direction"));
            Assert.That(Field("_commandDirection").GetValue(controller), Is.EqualTo(diagonal));
            Call(controller, "ConfirmManualOrder");
            Assert.That(Collar(), Is.EqualTo(2));
            Select(4); // Wait for blue.
            Assert.That(Menu(), Is.EqualTo("Closed"));
            Assert.That(pending.Count, Is.EqualTo(2));
            Assert.That(pending.Contains(blue), Is.True);

            var planned = ((Vector2Int Step, int Attack))Call(controller, "PlanFamiliarTurn", red, redView, redCell,
                kohCell, null, blueCell, true);
            Assert.That(planned.Step, Is.EqualTo(diagonal));
            Assert.That(Call(controller, "FamiliarOrderCellOpen", red, trapCell, kohCell, null, blueCell, true), Is.False);
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void FamiliarApproachesBlockedFormationAndPrioritizesCombatAtContact()
    {
        var root = new GameObject("Familiar AI test");
        root.SetActive(false);
        var view = new GameObject("Familiar");
        view.transform.SetParent(root.transform);
        try
        {
            var controller = root.AddComponent<TowerGameController>();
            var type = typeof(TowerGameController);
            Field("_area").SetValue(controller, Enum.Parse(type.GetNestedType("Area", BindingFlags.NonPublic), "Tower"));
            Field("_useGeneratedTowerFloors").SetValue(controller, false);
            Field("_floor").SetValue(controller, 1);
            var koh = new Vector2Int(5, 5);
            Field("_playerCell").SetValue(controller, koh);
            var actor = new ActorRecord { Hp = 15, MaxHp = 25, MaxMp = 50, MpRaw = 50 * 256 };
            Field("_familiarActor").SetValue(controller, actor);
            Field("_familiar").SetValue(controller, view);
            var aiType = type.GetNestedType("FamiliarAi", BindingFlags.NonPublic);
            void SetAi(string mode) => Call(controller, "SetFamiliarAi", actor, Enum.Parse(aiType, mode));
            (Vector2Int Step, int Attack) Plan(Vector2Int from)
            {
                Field("_familiarCell").SetValue(controller, from);
                return ((Vector2Int, int))Call(controller, "PlanFamiliarTurn", actor, view, from, koh, null, null, true);
            }

            SetAi("Follow");
            var offset = (Vector2Int)Call(controller, "FamiliarFormationTargetOffset", actor);
            Assert.That(Plan(koh + offset * 2).Step, Is.EqualTo(-offset));

            var walls = (HashSet<Vector2Int>)Field("_walls").GetValue(controller);
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    if (x != 0 || y != 0) walls.Add(koh + new Vector2Int(x, y));
            var distant = new Vector2Int(8, 8);
            var approach = Plan(distant);
            Assert.That(((distant + approach.Step) - koh).sqrMagnitude, Is.LessThan((distant - koh).sqrMagnitude));
            walls.Clear();

            var from = new Vector2Int(7, 5);
            var creatureType = type.GetNestedType("CreatureState", BindingFlags.NonPublic);
            var enemy = Activator.CreateInstance(creatureType);
            creatureType.GetField("Actor").SetValue(enemy, new ActorRecord { Hp = 20 });
            creatureType.GetField("Health").SetValue(enemy, 20);
            creatureType.GetField("Cell").SetValue(enemy, from + new Vector2Int(1, 1));
            ((IList)Field("_creatures").GetValue(controller)).Add(enemy);

            Assert.That(Plan(from).Attack, Is.EqualTo(-1), "Follow me never attacks.");
            SetAi("Wait");
            Assert.That(Plan(from), Is.EqualTo((Vector2Int.zero, 0)), "Stand-by strikes a diagonal neighbour.");
            SetAi("Direct");
            Assert.That(Plan(from), Is.EqualTo((Vector2Int.zero, 0)), "Attack directly strikes a diagonal neighbour.");

            SetAi("Support");
            actor.SetRaw(8, 25); // Healing takes the first slot.
            actor.SetRaw(11, 1); // Breath takes the second slot.
            var cues = (IList)Field("_spellCues").GetValue(controller);
            Assert.That(Plan(from).Attack, Is.EqualTo(-1), "Back up with magic does not strike.");
            Assert.That(cues.Count, Is.Zero, "Nobody is hurt enough to be healed.");
            Field("_familiarHealth").SetValue(controller, 10);
            actor.Hp = 10;
            Assert.That(Plan(from), Is.EqualTo((Vector2Int.zero, -1)));
            Assert.That(cues.Count, Is.EqualTo(1), "A badly hurt familiar heals itself.");
            Field("_familiarHealth").SetValue(controller, 25);
            actor.Hp = 25;

            SetAi("Wait");
            walls.Add(from + Vector2Int.right);
            Assert.That(Plan(from).Attack, Is.EqualTo(-1), "A wall beside the diagonal blocks the strike.");
            walls.Clear();

            enemy = Activator.CreateInstance(creatureType);
            creatureType.GetField("Actor").SetValue(enemy, new ActorRecord { Hp = 20 });
            creatureType.GetField("Health").SetValue(enemy, 20);
            creatureType.GetField("Cell").SetValue(enemy, from + new Vector2Int(2, 2));
            ((IList)Field("_creatures").GetValue(controller))[0] = enemy;
            SetAi("Direct");
            Assert.That(Plan(from), Is.EqualTo((Vector2Int.one, -1)), "A diagonal enemy is approached diagonally.");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void MixRequiresAnAvailableSpellIncludingSecondaryLearnedSlots()
    {
        var root = new GameObject("Mix eligibility test"); root.SetActive(false);
        try
        {
            var c = root.AddComponent<TowerGameController>();
            var actor = new ActorRecord { Species = 255, MpRaw = 25600 };
            Check((int)Call(c, "FamiliarMixSpell", actor) == 0, "Spell-less familiar enabled Mix Magic");
            Assert.That(Call(c, "TryCastMixMagic", actor, null, Vector2Int.zero), Is.False);
            Check(!(bool)Field("_kohMixingThisTurn").GetValue(c) && actor.MpRaw == 25600, "Invalid Mix spent MP or changed Koh's action");
            actor.SetRaw(11, 7);
            Check((int)Call(c, "FamiliarMixSpell", actor) == 7, "Secondary learned spell unavailable for Mix");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }
}
