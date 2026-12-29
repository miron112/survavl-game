using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    bool testHolding;
    System.Collections.IEnumerator CheckGame()
    {
        yield return new WaitForSeconds(.65f);
        var playerHeight = actor.GetComponentInChildren<Renderer>().bounds.size.y;
        Debug.Log("Height " + playerHeight + " hand " + hand.position);
        if (playerHeight < 1.2f || playerHeight > 3 || Vector3.Distance(hand.position, hero.position) > 2.5f)
            Debug.LogError("Invalid hero scale");
        else
            Debug.Log("PASS Hero scale");
        if (motions.Values.Count(c => c.legacy) >= 19)
            Debug.Log("PASS Clips");
        if (recipes.Keys.All(k => art.ContainsKey(k)) && cues.All(c => c != null) && font.HasCharacter('Я'))
            Debug.Log("PASS Appendix assets");
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Menu.png"));
        yield return new WaitForSeconds(.6f);
        if (System.Environment.GetCommandLineArgs().Contains("-verifyLoad"))
        {
            Load();
            yield return new WaitForSeconds(.5f);
            if (screen != "Play" || !Near("Firepit") || Count("Arrow") != 14)
                throw new System.Exception("Restart load");
            Debug.Log("PASS Restart load");
            Application.Quit();
            yield break;
        }

        OpenOptions();
        yield return new WaitForSeconds(.35f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Options.png"));
        yield return new WaitForSeconds(.3f);
        OpenMap();
        yield return new WaitForSeconds(.35f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Map.png"));
        yield return new WaitForSeconds(.35f);
        Generate(true);
        // Hidden windows can render thousands of frames before the diagram timer advances.
        float timeout = Time.realtimeSinceStartup + 20;
        while (screen == "Generation" && Time.realtimeSinceStartup < timeout)
            yield return null;
        if (screen != "Play")
            throw new System.Exception("Generation");
        Debug.Log("PASS Generation");
        yield return new WaitForSeconds(.8f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Play.png"));
        yield return new WaitForSeconds(.55f);
        section = 0;
        chosen = recipes["Axe"];
        yield return new WaitForSeconds(.4f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Craft.png"));
        yield return new WaitForSeconds(.6f);
        void Check(bool success, string task)
        {
            if (!success)
                throw new System.Exception(task);
            Debug.Log("PASS " + task);
        }

        Check(screens.Count == 5 && screens.Values.Distinct().Count() == 5, "Five controllers");
        bool applied = false, closed = false;
        var draftTest = new SettingsScreen(draft => { draft.keys[0] = "X"; return FormChoice.Back; },
            () => closed = true, draft => applied = true, () => applied = true);
        var originalKey = config.keys[0];
        draftTest.Open(config);
        draftTest.Tick();
        Check(!applied && closed && config.keys[0] == originalKey, "Settings cancel");
        bool started = false;
        var mapTest = new MapScreen(draft => FormChoice.Apply, () => {}, draft => applied = true, () => started = applied);
        mapTest.Open(config);
        mapTest.Tick();
        Check(started, "Map commit before start");
        ui = true;
        Check(!WorldInput, "UI blocks world");
        ui = false;
        drag = 1;
        Check(!WorldInput, "Drag blocks world");
        drag = -1;
        ToggleAudio();
        Check(effects.mute && muted, "Immediate mute");
        ToggleAudio();
        Check(recipes.Count == 52, "Catalog");
        Swap(0, 21);
        Check(Held == "Axe", "Equip");
        section = -2;
        chosen = null;
        yield return new WaitForSeconds(.7f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Equipped.png"));
        yield return new WaitForSeconds(.3f);
        int wood = Count("Wood");
        Craft(recipes["Rope"]);
        Check(Count("Rope") == 1 && Held == "Axe", "Reusable tool");
        var tree = game.objects.First(e => e.kind == "Tree");
        Select(tree);
        Check(target == tree, "Tree selected");
        AdvanceAction(.6f, false, false);
        Cancel();
        Check(cancelTime > 0 && game.objects.Contains(tree) && Count("Wood") == wood, "Cancel feedback without yield");
        Select(tree);
        Resolve(tree);
        Cancel();
        Check(!game.objects.Contains(tree), "Harvest");
        Resolve(game.objects.Last(e => e.id == "Wood"));
        Check(Count("Wood") == wood + 4, "Pickup");
        Swap(8, 23);
        Check(Capacity == 21, "Backpack");
        Craft(recipes["Firepit"]);
        Place(V(2, -2), true);
        Check(building != null && !Near("Firepit"), "Occupied site");
        Place(V(0, -2), true);
        Check(Near("Firepit"), "Fire");
        Craft(recipes["Skewer"]);
        Check(Count("Skewer") == 1, "Cooking");
        Save();
        int count = game.objects.Count;
        Load();
        Check(game.objects.Count == count && Near("Firepit") && Held == "Axe", "Load");
        Swap(4, 21);
        var rabbit = game.objects.First(e => e.id == "Rabbit");
        Check(motions.ContainsKey("BowAim") && motions.ContainsKey("Shoot") && bowHand, "Bow rig");
        Select(rabbit, "Aim");
        AdvanceAction(.25f, true, false);
        Check(progress == .25f && Count("Arrow") == 15, "Half draw");
        AdvanceAction(.45f, true, false);
        PoseArcher();
        Check(nockedArrow && progress == .5f && Count("Arrow") == 15, "Full draw held");
        hero.forward = V(rabbit.position.x - game.position.x, rabbit.position.z - game.position.z).normalized;
        SyncHand();
        Check(bowString && bowString.Pull > .3f, "Bowstring full tension");
        testHolding = true;
        yield return new WaitForSeconds(.3f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Aim.png"));
        yield return new WaitForSeconds(.3f);
        Check(aimZoom > .9f && Count("Arrow") == 15 && Aiming, "Aim camera and hold");
        testHolding = false;
        AdvanceAction(.01f, false, false);
        Check(releaseTime > 0 && !Aiming && Count("Arrow") == 14 && rabbit.hp == 10, "Release before impact");
        yield return new WaitForSeconds(.65f);
        Check(bowString.Pull == 0, "Bowstring reset");
        Check(rabbit.hp <= 0 && Count("Arrow") == 14, "Bow");
        Check(game.objects.Any(item => item.id == "RabbitHide") && game.objects.Any(item => item.id == "RabbitMeat"), "Species loot");
        int skins = Count("Skin");
        Resolve(game.objects.First(item => item.id == "RabbitHide"));
        Check(Count("Skin") == skins + 1, "Species crafting ingredient");
        var lake = game.objects.First(e => e.kind == "Lake");
        Swap(2, 21);
        Select(lake);
        Resolve(lake);
        Cancel();
        Check(Count("Fish") > 0, "Fishing");
        Swap(3, 21);
        Select(lake);
        Resolve(lake);
        Cancel();
        Check(Count("Water") > 0, "Water collection");
        game.water = 10;
        Check(S(21).waterUnits == 1 && !game.slots.Any(slot => slot.id == "Water"), "Water inside jug");
        Save();
        Load();
        Check(S(21).waterUnits == 1, "Jug reload");
        Use(21);
        Check(S(21).waterUnits == 0 && Held == "Jug", "Empty jug retained");
        Check(game.water == game.rules.thirst, "Drink");
        var rock = game.objects.First(e => e.kind == "Rock");
        Select(rock);
        Check(target == null, "Wrong tool");
        Swap(1, 21);
        Select(rock);
        Resolve(rock);
        Cancel();
        Check(!game.objects.Contains(rock), "Mining");
        Check(Blocked(V(0, -2), .3f), "Collision");
        var food = game.food;
        game.hour = 20;
        Survival(1);
        Check(game.food < food && Night, "Night and hunger");
        elapsed = 29.99f;
        Survival(.02f);
        Check(elapsed == 0 && files.Read<Session>("TestSave").hour == game.hour, "Autosave");
        screen = "Pause";
        float clock = game.hour;
        yield return new WaitForSeconds(.4f);
        Check(game.hour == clock, "Pause");
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Pause.png"));
        yield return new WaitForSeconds(.4f);
        screen = "Play";
        game.health = 0;
        yield return new WaitForSeconds(.4f);
        Check(screen == "Dead", "Defeat");
        ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Defeat.png"));
        yield return new WaitForSeconds(.4f);
        var savedSession = files.Read<Session>("TestSave");
        var previousGame = game;
        var defeatTest = new DefeatScreen(() => DefeatChoice.Restart, Load, Restart);
        defeatTest.Tick();
        Check(screen == "Play" && game != previousGame && game.health == config.health && Count("Arrow") == 15, "Immediate restart");
        Check(!Near("Firepit"), "New world reset");
        // Restore the autosave fixture for the second process.
        files.Write("TestSave", savedSession);
        Debug.Log("FOREST TEST COMPLETE");
        Application.Quit();
    }
}

