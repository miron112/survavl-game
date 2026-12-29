using UnityEngine.UI;
using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    string worldTip = "";
    Transform canvasLayer;
    float scale => Min(Screen.width / 1920f, Screen.height / 1080f);
    Material fallback;
    Font font, heading, digits;
    int cursor, binding = -1;
    class Cell
    {
        public RectTransform rect;
        public RawImage image;
        public Text text;
    }

    List<Cell> pool = new List<Cell>();
    Dictionary<string, Texture2D> art = new Dictionary<string, Texture2D>();
    Texture2D map;
    void InitCanvas()
    {
        var c = new GameObject("ForestCanvas", typeof(Canvas)).GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasLayer = new GameObject("Screens", typeof(RectTransform)).transform;
        canvasLayer.SetParent(c.transform, false);
        fallback = Resources.Load<Material>("Materials/CanvasMaterial");
        heading = Resources.Load<Font>("Fonts/CarterOne");
        digits = Resources.Load<Font>("Fonts/SquadaOne");
        font = Resources.Load<Font>("Fonts/ExoMedium");
        foreach (var t in Resources.LoadAll<Texture2D>("Cards"))
            art[t.name] = t;
    }

    // Reuse Canvas elements as the open panels change.
    Cell Next(float x, float y, float w, float h, bool label)
    {
        if (cursor == pool.Count)
        {
            var r = new GameObject("Widget" + cursor, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(canvasLayer, false);
            var a = new GameObject("Artwork", typeof(RawImage)).GetComponent<RawImage>();
            var b = new GameObject("Caption", typeof(Text)).GetComponent<Text>();
            foreach (var t in new[]{a.rectTransform, b.rectTransform})
            {
                t.SetParent(r, false);
                t.anchorMin = Vector2.zero;
                t.anchorMax = Vector2.one;
                t.offsetMin = t.offsetMax = Vector2.zero;
            }

            if (fallback)
            {
                a.material = fallback;
                b.material = fallback;
            }

            b.alignment = TextAnchor.MiddleCenter;
            b.font = font;
            b.fontStyle = FontStyle.Bold;
            b.resizeTextForBestFit = true;
            b.resizeTextMinSize = 10;
            pool.Add(new Cell{rect = r, image = a, text = b});
        }

        var cell = pool[cursor++];
        var rect = cell.rect;
        rect.gameObject.SetActive(true);
        rect.anchoredPosition = new Vector2(x + w / 2 - 960, 540 - y - h / 2);
        rect.sizeDelta = new Vector2(w, h);
        cell.image.enabled = !label;
        cell.text.enabled = label;
        return cell;
    }

    void Box(float x, float y, float w, float h, int color, float alpha = 1)
    {
        if (w <= 0 || h <= 0)
            return;
        var a = Next(x, y, w, h, false).image;
        a.texture = Texture2D.whiteTexture;
        a.color = Tint(color, alpha);
        a.uvRect = new Rect(0, 0, 1, 1);
    }

    void Art(string name, float x, float y, float w, float h, int color = 0xffffff)
    {
        if (w <= 0 || h <= 0)
            return;
        var image = Next(x, y, w, h, false).image;
        image.texture = art[name];
        image.color = Tint(color);
        image.uvRect = new Rect(0, 0, 1, 1);
    }

    void Label(string value, float x, float y, float w, float h, int size = 28, int color = 0xfff6df)
    {
        var b = Next(x, y, w, h, true).text;
        b.resizeTextMaxSize = b.fontSize = size;
        b.font = value.Length > 0 && value.All(char.IsDigit) ? digits : !Russian && size >= 28 && value.All(ch => ch < 128) ? heading : font;
        b.fontStyle = b.font == font ? FontStyle.Bold : FontStyle.Normal;
        b.text = value;
        b.color = Tint(color);
    }

    bool Hit(float x, float y, float w, float h)
    {
        if (!new Rect(x, y, w, h).Contains(mouse))
            return false;
        ui = true;
        return true;
    }

    bool Button(string key, float x, float y, float w, float h, string hint = "", int baseColor = 0x34518b, int size = 30)
    {
        bool hover = Hit(x, y, w, h);
        if (hover && hint != "")
            tip = T(hint);
        if (key == "II")
            Art("PauseButton", x, y, w, h);
        else
        {
            if (baseColor == 0x34518b)
                Art("BlueButton", x - 18, y - 9, w + 36, h + 18);
            else if (baseColor == 0xb85a22 || baseColor == 0xb25c27 || key == "Craft")
                Art("CraftButton", x, y, w, h, baseColor == 0x763715 ? 0x9b827a : 0xffffff);
            else
            {
                Box(x - 2, y - 2, w + 4, h + 7, 0x151b21, .88f);
                Box(x, y, w, h, baseColor);
                Box(x, y, w, 3, 0xffffff, .2f);
            }

            Label(T(key), x + 6, y + 1, w - 12, h - 2, size);
        }

        if (hover)
            Box(x, y, w, h, 0xffffff, .16f);
        if (!hover || !Input.GetMouseButtonDown(0))
            return false;
        Sound(0);
        return true;
    }

    void Panel(float x, float y, float w, float h, int color = 0x293832)
    {
        Hit(x, y, w, h);
        if (color == 0x9a4716 || color == 0xa7521a || color == 0xad541c)
        {
            Art("Board", x, y, w, h);
            return;
        }

        Box(x - 6, y - 6, w + 12, h + 15, 0x201a17, .85f);
        Box(x, y, w, h, color);
        Box(x, y, w, 5, 0xf1b757);
    }

    void Draw()
    {
        canvasLayer.localScale = Vector3.one * scale;
        cursor = 0;
        ui = false;
        tip = worldTip;
        worldTip = "";
        string frameScreen = screen;
        if (screen == "Play" || screen == "Pause" || screen == "Dead")
            Hud();
        else if (screen == "Generation")
            Diagram();
        if (screens.TryGetValue(frameScreen, out var current))
            current.Tick();

        if (Time.time < until && screen != "Generation")
        {
            Box(605, 155, 710, 54, 0x18251e, .9f);
            Label(notice, 610, 155, 700, 54, 24);
        }

        if (tip != "" && drag < 0)
        {
            float x = Clamp(mouse.x + 18, 5, 1530), y = Clamp(mouse.y - 61, 4, 1010);
            Box(x, y, 380, 52, 0x1b251e, .97f);
            Label(tip, x + 6, y, 368, 52, 23);
        }

        for (int i = cursor; i < pool.Count; i++)
            if (pool[i].rect.gameObject.activeSelf)
                pool[i].rect.gameObject.SetActive(false);
    }

    readonly Dictionary<string, IGameScreen> screens = new Dictionary<string, IGameScreen>();
    SettingsScreen options;
    MapScreen mapForm;

    void ConnectScreens()
    {
        void Close() { binding = -1; screen = "Menu"; }
        void Commit(Settings draft)
        {
            files.Write("Settings", draft);
            config = draft;
        }
        options = new SettingsScreen(draft => Options(draft, false), Close, Commit, Resolution);
        mapForm = new MapScreen(draft => Options(draft, true), Close, Commit, () => Generate(true));
        screens["Map"] = mapForm;
        screens["Options"] = options;
        screens["Menu"] = new MenuScreen(Menu, OpenMap, Load, OpenOptions, Application.Quit);
        screens["Pause"] = new PauseScreen(PauseView, ToggleAudio, Save, Load, OpenMap, () => screen = "Play");
        screens["Dead"] = new DefeatScreen(DefeatView, Load, Restart);
    }

    void ToggleAudio() => effects.mute = muted = !muted;
    void OpenOptions() { options.Open(config); screen = "Options"; }
    void OpenMap() { StopBuild(); mapForm.Open(config); screen = "Map"; }
    void Restart() => Generate(true, false, true);

    MenuChoice Menu()
    {
        Box(-1200, -800, 4400, 2700, 0x13221c, .18f);
        Box(-1100, -800, 1790, 2700, 0x112922, .89f);
        Box(686, -800, 5, 2700, 0xe7ab51);
        Label(T("WILDERNESS"), 72, 180, 550, 110, 74);
        Label(T("Forest survival"), 85, 291, 520, 55, 31, 0xeabc76);
        Box(222, 376, 245, 4, 0xdfa953);
        string[] names = {"Play", "Load", "Settings", "Exit"}, hints = {"Create a world", "Continue from save", "Change controls and sound", "Close game"};
        for (int i = 0; i < 4; i++)
            if (Button(names[i], 133, 455 + i * 106, 424, 77, hints[i], i == 0 ? 0xb85a22 : 0x38584a, 35))
                return (MenuChoice)(i + 1);
        return MenuChoice.None;
    }

    int Slider(string name, int value, int low, int high, int row)
    {
        int y = 196 + row * 58;
        Label(T(name), 420, y, 500, 44, 25);
        Box(946, y + 17, 400, 11, 0x18241b);
        if (Hit(933, y, 430, 45) && Input.GetMouseButton(0))
            value = RoundToInt(Lerp(low, high, (mouse.x - 946) / 400));
        float width = 400 * InverseLerp(low, high, value);
        Box(946, y + 17, width, 11, 0xeda649);
        Box(938 + width, y + 6, 17, 33, 0xffdda1);
        Label(value.ToString(), 1366, y, 114, 44, 25);
        return value;
    }

    FormChoice Options(Settings c, bool setup)
    {
        Box(-1100, -800, 4300, 2700, 0x16231f, .68f);
        Panel(360, 57, 1200, 963);
        Label(T(setup ? "World settings" : "Settings"), 460, 78, 1000, 90, 54);
        if (setup)
        {
            c.points = Slider("Voronoi points", c.points, 5, 36, 0);
            c.size = Slider("Map size", c.size, 48, 120, 1);
            c.biomes = Slider("Biomes", c.biomes, 1, 4, 2);
            c.attempts = Slider("Placement attempts", c.attempts, 3, 36, 3);
            c.health = Slider("Health", c.health, 10, 250, 4);
            c.hunger = Slider("Hunger", c.hunger, 10, 250, 5);
            c.thirst = Slider("Thirst", c.thirst, 10, 250, 6);
            c.foodLoss = Slider("Starvation damage", c.foodLoss, 1, 24, 7);
            c.waterLoss = Slider("Dehydration damage", c.waterLoss, 1, 24, 8);
            c.foodRate = Slider("Hunger per hour", c.foodRate, 1, 30, 9);
            c.waterRate = Slider("Thirst per hour", c.waterRate, 1, 30, 10);
            if (Button((c.steps ? "[X]   " : "[   ]   ") + T("Show generation"), 630, 843, 660, 49, "", 0x46654e, 24))
                c.steps = !c.steps;
        }
        else
        {
            c.effects = Slider("Effects", c.effects, 0, 100, 0);
            Label(T("No music supplied"), 450, 254, 980, 44, 23, 0xeabc76);
            c.sensitivity = Slider("Sensitivity", c.sensitivity, 25, 200, 2);
            Label(T("Resolution"), 450, 390, 420, 59);
            if (Button(c.width + " × " + c.width * 9 / 16, 920, 390, 480, 56, "", 0x496756))
            {
                int[] modes = {1280, 1600, 1920, 2560, 3840};
                c.width = modes[(System.Array.IndexOf(modes, c.width) + 1) % 5];

            }

            Label(T("Language"), 450, 470, 420, 59);
            if (Button(c.language == "ru" ? "Русский" : "English", 920, 470, 480, 56, "", 0x496756))
                c.language = c.language == "ru" ? "en" : "ru";
            string[] actions = {"Forward", "Back", "Left", "Right", "Turn left", "Turn right", "Craft", "Rotate", "Target"};
            Label(T("Controls"), 460, 555, 1000, 55, 32, 0xffc778);
            for (int i = 0; i < 9; i++)
                if (Button(T(actions[i]) + "   " + (binding == i ? "…" : c.keys[i]), 435 + i % 3 * 355, 638 + i / 3 * 80, 338, 59, "", 0x406050, 22))
                    binding = i;
            if (binding >= 0)
                for (int j = 97; j <= 122; j++)
                    if (Input.GetKeyDown((KeyCode)j))
                    {
                        string code = ((KeyCode)j).ToString();
                        int old = System.Array.IndexOf(c.keys, code);
                        if (old >= 0)
                            c.keys[old] = c.keys[binding];
                        c.keys[binding] = code;
                        binding = -1;
                        break;
                    }
        }

        if (Button("Return", 486, 920, 419, 66, "", 0x395348))
            return FormChoice.Back;
        if (Button(setup ? "Play" : "Apply", 1014, 920, 419, 66, "", 0xb25c27))
            return FormChoice.Apply;
        return FormChoice.None;
    }

    bool OverlayButton(string title, int y, string hint)
        => Button(title, 846, y, 228, 61, hint, 0x34518b, 34);

    PauseChoice PauseView()
    {
        Box(-1100, -800, 4300, 2700, 0x000000, .25f);
        Label(T("PAUSED"), 350, 263, 1220, 112, 76);
        Label(T("Audio"), 783, 408, 200, 80, 46);
        Art(muted ? "AudioOff" : "AudioOn", 1021, 415, 90, 68);
        if (Hit(783, 405, 340, 88))
        {
            tip = T("Toggle sound");
            if (Input.GetMouseButtonDown(0))
                return PauseChoice.Sound;
        }
        if (OverlayButton("Save", 561, "Save progress")) return PauseChoice.Save;
        if (OverlayButton("Load last", 648, "Continue from save")) return PauseChoice.Load;
        if (OverlayButton("New game", 735, "Create a world")) return PauseChoice.Map;
        if (Hit(1821, 27, 64, 61))
        {
            tip = T("Resume");
            if (Input.GetMouseButtonDown(0)) return PauseChoice.Resume;
        }
        return PauseChoice.None;
    }

    DefeatChoice DefeatView()
    {
        Box(-1100, -800, 4300, 2700, 0x000000, .88f);
        Label(T("YOU DID NOT SURVIVE"), 245, 354, 1430, 116, 77);
        if (OverlayButton("Load last", 612, "Continue from save")) return DefeatChoice.Load;
        if (OverlayButton("New game", 699, "Create a world")) return DefeatChoice.Restart;
        return DefeatChoice.None;
    }

    void Diagram()
    {
        int n = seeds.Length;
        if (Time.time >= nextStep)
        {
            nextStep = Time.time + .09f;
            if (stage++ >= limit)
            {
                world.gameObject.SetActive(true);
                screen = "Play";
                Save();
                until = 0;
                return;
            }

            if (!map)
                map = new Texture2D(128, 128);
            for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    int i = Nearest(V((x / 64f - 1) * Half, (y / 64f - 1) * Half));
                    int c = i >= stage ? 0x22302c : i >= stage - n ? 0x706352 + i * 0x030403 : new[]{0xb2d861, 0x528944, 0xd3b449, 0x519785, 0xbf915a}[zones[i]];
                    map.SetPixel(x, y, Tint(c));
                }

            map.Apply();
        }

        Box(-1100, -800, 4300, 2700, 0x1d3028);
        art["Diagram"] = map;
        Art("Diagram", 620, 170, 680, 680);
        Label(T(stage <= n ? "Voronoi points" : stage <= n * 2 ? "Biomes" : new[]{"Terrain", "Walls", "Forest", "Explorer", "Animals"}[Clamp(stage - n * 2 - 1, 0, 4)]), 410, 55, 1100, 85, 42);
        Box(620, 890, 680, 22, 0x14241a);
        Box(620, 890, 680f * stage / limit, 22, 0xfbc56b);
        if (Button("Skip", 820, 947, 280, 60))
            stage = limit;
    }
}
