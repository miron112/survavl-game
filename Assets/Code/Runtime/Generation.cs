using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    int stage, limit;
    float nextStep;
    readonly Dictionary<string, int[]> animals = new Dictionary<string, int[]>{{"Rabbit", new[]{10, 0, 2, 15, 20, 1, 2, 1}}, {"Butterfly", new[]{1, 0, 0, 0, 0, 0, 0, 0}}, {"Beehive", new[]{5, 0, 1, 20, 10, 1, 2, 0}}, {"Deer", new[]{30, 1, 5, 20, 15, 3, 5, 2}}, {"Bison", new[]{60, 3, 12, 25, 20, 6, 8, 4}}, {"Horse", new[]{45, 2, 8, 20, 15, 4, 4, 3}}, {"Bear", new[]{100, 5, 20, 30, 20, 8, 12, 5}}, {"Boar", new[]{55, 3, 15, 25, 12, 4, 6, 3}}, {"Wolf", new[]{40, 2, 8, 25, 10, 2, 4, 3}}};
    void Generate(bool fresh, bool menu = false, bool immediate = false)
    {
        if (world)
        {
            var meadow = world.Find("Meadow");
            if (meadow)
                Destroy(meadow.GetComponent<MeshFilter>().sharedMesh);
            world.gameObject.SetActive(false);
            Destroy(world.gameObject);
        }

        world = Group("Wilderness", transform, Vector3.zero);
        lookup.Clear();
        Cancel();
        focus = null;
        contextSlot = -1;
        damageTime = flash = cancelTime = releaseTime = aimZoom = switchTime = eatTime = 0;
        context = null;
        chest = null;
        drag = -1;
        section = -2;
        chosen = null;
        destination = null;
        building = null;
        ghost = null;
        elapsed = 0;
        if (fresh)
            game = new Session{seed = menu ? 111 : System.Environment.TickCount, rules = JsonUtility.FromJson<Settings>(JsonUtility.ToJson(config)), health = config.health, food = config.hunger, water = config.thirst};
        var r = game.rules;
        Random.InitState(game.seed);
        seeds = new Vector3[r.points];
        zones = new int[r.points];
        hills = new float[r.points];
        // Keep the central cell free of predators and large slopes.
        for (int i = 1; i < r.points; i++)
        {
            Vector3 p = Vector3.zero;
            for (int j = 0; j < 40; j++)
            {
                p = V(Random.Range(-Half, Half), Random.Range(-Half, Half));
                if (p.magnitude > Min(20, Half * .85f) && seeds.All(q => (q - p).magnitude > 2))
                    break;
            }

            seeds[i] = p;
            zones[i] = 1 + (i - 1) % r.biomes;
            for (int j = Random.Range(2, 6); j > 0; j--)
                hills[i] = Max(hills[i], Random.value * (zones[i] * .36f));
        }

        TerrainMesh();
        if (fresh)
        {
            Add("Water", "Lake", pond);
            foreach (var p in new[]{V(-7, 1), V(-8, 5), V(-6, 7), V(-3, 9), V(1, 10), V(5, 9), V(9, 4), V(8, -2), V(-9, -3), V(9, -6), V(-9, -7)})
                Add("Pine", "Tree", p);
            Add("Pine", "Tree", V(-3, 2));
            Add("Boulder", "Rock", V(2, -2));
            Add("Grass", "Grass", V(-2, -2));
            for (int i = 0; i < r.points; i++)
                for (int j = 0; j < r.attempts; j++)
                {
                    var p = seeds[i] + V(Random.Range(-11f, 11f), Random.Range(-11f, 11f));
                    if (p.magnitude < 11 || Abs(p.x) > Half - 1 || Abs(p.z) > Half - 1 || Nearest(p) != i || Blocked(p, 1))
                        continue;
                    int k = Random.Range(0, 6);
                    Add(k < 3 ? "Pine" : k == 3 ? "Boulder" : "Grass", k < 3 ? "Tree" : k == 3 ? "Rock" : "Grass", p);
                }

            int n = 0;
            foreach (var id in new[]{"Axe", "Pickaxe", "Rod", "Jug", "Bow", "Arrow", "Spear", "Club", "Backpack", "Wood", "Rock", "Grass", "Carrot", "Meat", "Skin"})
                Give(id, n++ < 5 ? 1 : id == "Arrow" ? 15 : n <= 9 ? 1 : 10);
            n = 0;
            foreach (var id in new[]{"Wood", "Rock", "Grass", "Bread", "Metal", "Gold", "Corn", "Wheat", "Rice", "Coconut", "Potato", "Tomato", "Herbs", "Skin", "Fish", "Rope", "Water", "Torch", "Hammer", "Shovel", "Boots", "Hat", "WoodArmor", "Sling", "WinterHat", "WinterBoots", "WoodHelmet", "Compass", "Trap", "Lure", "WateringCan", "Backpack", "Club", "Bow", "Rod", "Jug", "Pickaxe", "Axe", "Spear", "Arrow"})
            {
                float x = n % 10 - 4.5f, z = n < 20 ? (-6 - n / 10) : (7 + n / 10 - 2);
                Add(id, "Drop", V(x, z), n < 17 ? 6 : 1);
                n++;
            }

            n = 0;
            foreach (var id in animals.Keys)
            {
                bool danger = n >= 6;
                float a = n * PI / 3;
                Add(id, "Animal", danger ? V(-Half + 5 + (n - 6) * 4, Half - 5) : V(-5.6f + n * 1.42f, 5 + Sin(a)));
                for (int k = 0; k < 2; k++)
                {
                    Vector3 p = V(Random.Range(-Half + 2, Half - 2), Random.Range(-Half + 2, Half - 2));
                    if (Nearest(p) != 0 && p.magnitude > 12)
                        Add(id, "Animal", p);
                }

                n++;
            }

            if (menu)
            {
                Add("Firepit", "Build", V(0, -2));
                foreach (var e in game.objects)
                    if (e.kind == "Drop")
                        e.model.gameObject.SetActive(false);
            }
        }
        else
            foreach (var e in game.objects)
                Model(e);
        // Decorations are seeded separately so loading preserves the same ground cover.
        Random.InitState(game.seed);
        for (int i = 0; i < 165; i++)
        {
            var p = V(Random.Range(-15f, 15f), Random.Range(-15f, 15f));
            if (p.magnitude < 3 || Wet(p) < 3.7f)
                continue;
            var cluster = Group("GroundCover", world, Ground(p));
            Visual(cluster, i % 7 == 0 ? "Flower" : i % 3 == 0 ? "Bush" : "Fern", i % 3 == 0 ? .86f : .54f);
        }

        Avatar();
        hero.rotation = Quaternion.Euler(0, 180, 0);
        stage = 0;
        limit = r.points * 2 + 5;
        nextStep = 0;
        screen = menu ? "Menu" : fresh && !immediate && r.steps ? "Generation" : "Play";
        if (screen == "Play" && fresh)
        {
            Save();
            until = 0;
        }

        if (screen == "Generation")
            world.gameObject.SetActive(false);
        CameraStep();
    }

    bool Obstacle(Entity e) => e.kind == "Tree" || e.kind == "Rock" || e.kind == "Build";
    float Radius(Entity e) => e.kind == "Tree" ? .45f : e.kind == "Rock" ? .77f : .94f;
    bool Blocked(Vector3 p, float pad, Entity skip = null)
    {
        if (Abs(p.x) > Half - .55f || Abs(p.z) > Half - .55f)
            return true;
        foreach (var e in game.objects)
            if (e != skip && Obstacle(e) && Flat(p, e.position) < Radius(e) + pad)
                return true;
        return false;
    }

    float Flat(Vector3 a, Vector3 b) => V(a.x - b.x, a.z - b.z).magnitude;
    void CameraStep()
    {
        bool menu = screen == "Menu" || screen == "Options" || screen == "Map";
        aimZoom = MoveTowards(aimZoom, Aiming ? 1 : 0, Time.deltaTime * 4);
        cam.fieldOfView = Lerp(49, 42, aimZoom);
        var center = menu ? V(-2, 1) : hero.position + Vector3.up * .7f;
        var rot = Quaternion.Euler(menu ? 23 : 46, menu ? 22 + Sin(Time.time * .12f) * 12 : game.yaw, 0);
        cam.transform.SetPositionAndRotation(center - rot * Vector3.forward * (menu ? 10 : game.zoom), rot);
        float daylight = menu ? 1 : Clamp01(Min(Hour - 5, 21 - Hour) * .75f);
        sun.intensity = .09f + daylight * .85f;
        sun.transform.rotation = Quaternion.Euler(43, menu ? -40 : Hour * 8, 0);
        RenderSettings.ambientLight = Color.Lerp(Tint(0x353853), Tint(0x8c928e), daylight);
        cam.backgroundColor = RenderSettings.fogColor = Color.Lerp(Tint(0x182446), Tint(menu ? 0xf9cd89 : 0xaddffa), daylight);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = menu ? 10 : 22;
        RenderSettings.fogEndDistance = menu ? 32 : 55;
    }
}
