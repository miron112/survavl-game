using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest : MonoBehaviour
{
    IRepository files = new JsonRepository();
    Settings config;
    Session game;
    Dictionary<string, Recipe> recipes;
    Dictionary<string, string> words;
    string screen = "Menu", notice = "", tip = "";
    float until, elapsed;
    bool testing, muted, ui;
    int section = -2, drag = -1;
    Recipe chosen;
    Vector2 mouse;
    AudioSource effects;
    AudioClip[] cues = new AudioClip[9];
    float Hour => game.hour % 24;
    bool Night => Hour < 6 || Hour >= 20;
    bool Russian => config.language == "ru";
    string T(string key)
    {
        if (recipes.TryGetValue(key, out var r))
            return Russian ? r.russian : r.english;
        return Russian && words.TryGetValue(key, out var value) ? value : key;
    }

    void Note(string s)
    {
        notice = s;
        until = Time.time + 2.2f;
    }

    void Save()
    {
        try
        {
            // Replace the previous session only after serialization succeeds.
            files.Write(testing ? "TestSave" : "SaveGame", game);
            elapsed = 0;
            Note(T("Saved"));
        }
        catch (System.Exception ex)
        {
            Note(T("Save failed"));
            Debug.LogError(ex);
        }
    }

    void Load()
    {
        string name = testing ? "TestSave" : "SaveGame";
        if (!files.Exists(name))
        {
            Note(T("No save"));
            return;
        }

        try
        {
            var data = files.Read<Session>(name);
            if (data?.rules == null || data.slots.Length != 27)
                throw new System.Exception();
            game = data;
            Generate(false);
            Note(T("Loaded"));
        }
        catch (System.Exception)
        {
            Note(T("Invalid save"));
        }
    }

    void Start()
    {
        testing = System.Environment.GetCommandLineArgs().Contains("-forestTest");
        Application.targetFrameRate = 60;
        Application.runInBackground = testing;
        config = files.Read<Settings>("Settings");
        recipes = files.Read<Catalog>("Recipes").items.ToDictionary(r => r.id);
        words = files.Read<DictionaryData>("Translations").phrases.ToDictionary(p => p.en, p => p.ru);
        cam = Group("FollowCamera", transform, Vector3.zero).gameObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.fieldOfView = 49;
        cam.gameObject.AddComponent<AudioListener>();
        sun = Group("Sun", transform, Vector3.zero).gameObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .63f;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        effects = gameObject.AddComponent<AudioSource>();
        string[] names = {"Menu", "Build", "Pickup", "Defeat", "Swing", "Harvest", "Equip", "Shoot", "Craft"};
        for (int i = 0; i < names.Length; i++)
            cues[i] = Resources.Load<AudioClip>("Audio/" + names[i]);
        LoadLibrary();
        InitCanvas();
        ConnectScreens();
        Generate(true, true);
        if (!testing)
            Resolution();
        else
            StartCoroutine(CheckGame());
    }

    void Resolution()
    {
        Screen.SetResolution(config.width, config.width * 9 / 16, config.width >= Display.main.systemWidth ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
    }

    void Sound(int i)
    {
        if (!muted)
            effects.PlayOneShot(cues[i], config.effects * .01f);
    }

    KeyCode Code(int i) => System.Enum.TryParse<KeyCode>(config.keys[i], true, out var key) ? key : KeyCode.None;
    int Key(int i) => Input.GetKey(Code(i)) ? 1 : 0;
    bool Pressed(int i) => Input.GetKeyDown(Code(i));
    void Death()
    {
        screen = "Dead";
        Sound(3);
        Cancel();
        hero.localEulerAngles = Vector3.right * 85;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        mouse = new Vector2((Input.mousePosition.x - Screen.width * .5f) / scale + 960, (Screen.height * .5f - Input.mousePosition.y) / scale + 540);
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (screen == "Play")
            {
                if (building != null)
                    StopBuild();
                else if (context != null || contextSlot >= 0 || section != -2 || chest != null)
                {
                    context = null;
                    contextSlot = -1;
                    section = -2;
                    chest = null;
                }
                else
                    screen = "Pause";
            }
            else if (screen == "Pause")
                screen = "Play";
            else if (screen == "Options" || screen == "Map")
            {
                screen = "Menu";
                binding = -1;
            }
        }

        if ((screen == "Play" || screen == "Pause") && Input.GetKeyDown(KeyCode.F10))
        {
            Save();
            Generate(true, true);
            return;
        }

        if (Input.GetKeyDown(KeyCode.F11) && screen == "Play")
            Death();
        string before = screen;
        Draw();
        if (before != screen)
            return;
        if (screen == "Play")
        {
            if (Pressed(6))
            {
                section = section == -2 ? -1 : -2;
                chosen = null;
            }

            if (WorldInput && Pressed(8))
                focus = game.objects.Where(e => e.kind == "Animal").OrderBy(e => Flat(game.position, e.position)).FirstOrDefault();
            if (WorldInput && Input.GetKeyDown(KeyCode.Space))
                foreach (var e in game.objects.Where(e => e.kind == "Drop" && Flat(e.position, game.position) < 2).ToArray())
                    Resolve(e);
            game.yaw += (Key(5) - Key(4)) * dt * 100;
            if (!ui)
                game.zoom = Clamp(game.zoom - Input.mouseScrollDelta.y * .012f * config.sensitivity, 6, 30);
            if (WorldInput && !testing)
                Pointer();
            else if (!WorldInput && !testing && Aiming)
                Cancel();
            Move(dt);
            Wildlife(dt);
            Survival(dt);
            cancelTime -= dt;
            flash -= dt;
            damageTime -= dt;
        }

        if (screen != "Pause" && screen != "Dead")
            CameraStep();
        if (screen == "Menu")
            Wildlife(0);
    }

    bool WorldInput => !ui && drag < 0;
    void Pointer()
    {
        bool left = Input.GetMouseButtonDown(0), right = Input.GetMouseButtonDown(1);
        if (right && building != null)
        {
            StopBuild();
            return;
        }

        if (!Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out var hit, 150))
            return;
        if (building != null)
        {
            Place(hit.point, left);
            return;
        }

        var t = hit.transform;
        while (t && t.parent != world)
            t = t.parent;
        Entity e = null;
        if (t)
            lookup.TryGetValue(t, out e);
        if (e != null && e.kind != "Dead")
            worldTip = T(e.id) + (e.amount > 1 ? " × " + e.amount : "");
        if (Input.GetMouseButton(0) && Input.GetMouseButton(1))
        {
            Cancel();
            destination = hit.point;
            return;
        }

        if (!left && !right)
            return;
        context = null;
        contextSlot = -1;
        chest = null;
        if (e != null && e.kind != "Dead")
        {
            if (right && e.kind == "Animal" && (Held == "Bow" || Held == "Spear" || Held == "Sling"))
                Select(e, Held == "Spear" ? "Throw" : Held == "Bow" ? "Aim" : "Attack");
            else if (right && e.kind == "Lake" && Held == "Rod")
                Select(e, "Fish");
            else if (right)
            {
                context = e;
                menuAt = mouse;
            }
            else
                Select(e);
        }
        else
        {
            Cancel();
            if (left && Held == "Shovel" && Flat(hit.point, game.position) < 3)
            {
                Reward(Random.value > .82f ? "Gold" : "Metal");
                Wear();
                Sound(5);
            }
            else if (left && Held == "WateringCan" && Count("Water") > 0 && !Blocked(hit.point, .25f))
            {
                Take("Water");
                Add("Grass", "Grass", hit.point);
                Wear();
            }
            else if (left)
                destination = hit.point;
        }
    }

    void Survival(float dt)
    {
        var g = game;
        var r = g.rules;
        float h = dt * 24 / Max(1, r.daySeconds);
        int day = FloorToInt(g.hour / 24);
        g.hour += h;
        g.food = Max(0, g.food - r.foodRate * h);
        g.water = Max(0, g.water - r.waterRate * h);
        bool fire = Near("Firepit");
        g.mind = Clamp(g.mind + (fire || Near("Statue") ? 5 : Night ? -3 : -1) * h, 0, 100);
        g.heat = Clamp(g.heat + (fire ? 25 : Night && S(22).id != "WinterHat" && S(24).id != "WinterBoots" ? -9 : 5) * h, 0, 100);
        g.health -= h * ((g.food <= 0 ? r.foodLoss : 0) + (g.water <= 0 ? r.waterLoss : 0) + (g.mind <= 0 ? 2 : 0) + (g.heat <= 0 ? 2 : 0));
        if (day != FloorToInt(g.hour / 24))
            foreach (var s in g.slots)
                if (Edible(s.id) && s.id != "Water" && --s.count == 0)
                    s.id = "";
        if (g.health <= 0)
        {
            g.health = 0;
            Death();
            return;
        }

        elapsed += dt;
        if (elapsed >= 30)
            Save();
    }
}
