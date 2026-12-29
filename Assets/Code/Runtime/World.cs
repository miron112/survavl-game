using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    Transform world, hero, hand, bowHand, gear;
    Camera cam;
    Light sun;
    readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();
    readonly Dictionary<Transform, Entity> lookup = new Dictionary<Transform, Entity>();
    Vector3[] seeds;
    int[] zones;
    float[] hills;
    float Half => game.rules.size / 2f;
    Vector3 V(float x, float z) => new Vector3(x, 0, z);
    Transform Group(string id, Transform parent, Vector3 at)
    {
        var t = new GameObject(id).transform;
        t.SetParent(parent, false);
        t.localPosition = at;
        return t;
    }

    Material Paint(int rgb)
    {
        if (!materials.TryGetValue(rgb, out var m))
        {
            var baseMat = Resources.Load<Material>("Materials/ForestMaterial");
            m = baseMat ? new Material(baseMat) : new Material(Shader.Find("Sprites/Default"));
            m.color = Tint(rgb);
            m.SetFloat("_Glossiness", 0);
            materials[rgb] = m;
        }

        return m;
    }

    Color Tint(int i, float a = 1) => new Color((i >> 16 & 255) / 255f, (i >> 8 & 255) / 255f, (i & 255) / 255f, a);
    Transform Part(Transform p, string id, int c, float x, float y, float z, float w, float h, float d, int type = 0, bool solid = false)
    {
        var g = GameObject.CreatePrimitive(type == 1 ? PrimitiveType.Sphere : type == 2 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        g.name = id;
        var t = g.transform;
        t.SetParent(p, false);
        t.localPosition = new Vector3(x, y, z);
        t.localScale = new Vector3(w, type == 2 ? h / 2 : h, d);
        g.GetComponent<Renderer>().sharedMaterial = Paint(c);
        if (!solid)
            g.GetComponent<Collider>().enabled = false;
        return t;
    }

    int Nearest(Vector3 p)
    {
        int index = 0;
        float best = float.MaxValue;
        p.y = 0;
        for (int i = 0; i < seeds.Length; i++)
        {
            float d = (seeds[i] - p).sqrMagnitude;
            if (d < best)
            {
                best = d;
                index = i;
            }
        }

        return index;
    }

    Vector3 pond = new Vector3(5, 0, 3);
    float Wet(Vector3 p) => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(5, 3));
    float Height(Vector3 p)
    {
        float r = V(p.x, p.z).magnitude;
        if (r < 10)
            return -Clamp01((3.45f - Wet(p)) * 1.6f) * 1.1f;
        return Clamp01((r - 10) / 5) * hills[Nearest(p)] * PerlinNoise(p.x * .12f + 80, p.z * .12f + 40);
    }

    Vector3 Ground(Vector3 p)
    {
        p.y = Height(p);
        return p;
    }

    void TerrainMesh()
    {
        int n = game.rules.size * 2;
        var vertices = new List<Vector3>();
        var indices = new List<int>[5];
        for (int k = 0; k < 5; k++)
            indices[k] = new List<int>();
        for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                var p = V(x * .5f - Half, z * .5f - Half);
                int i = vertices.Count;
                vertices.Add(Ground(p));
                if (x == 0 || z == 0)
                    continue;
                int zone = zones[Nearest(p)];
                indices[zone].AddRange(new[]{i - n - 2, i - 1, i, i - n - 2, i, i - n - 1});
            }

        var mesh = new Mesh{name = "VoronoiHills", subMeshCount = 5};
        mesh.SetVertices(vertices);
        for (int i = 0; i < 5; i++)
            mesh.SetTriangles(indices[i], i);
        mesh.RecalculateNormals();
        var g = Group("Meadow", world, Vector3.zero).gameObject;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterials = new[]{0x74bc51, 0x699e48, 0xb8c65c, 0x65b079, 0xc3a369}.Select(Paint).ToArray();
        g.AddComponent<MeshCollider>().sharedMesh = mesh;
        for (int s = -1; s <= 1; s += 2)
        {
            Part(world, "Boundary", 0x554539, Half * s, 1, 0, .4f, 5, Half * 2, 0, true);
            Part(world, "Boundary", 0x554539, 0, 1, Half * s, Half * 2, 5, .4f, 0, true);
        }
    }

    Entity Add(string id, string kind, Vector3 p, int amount = 1, int wear = 0, float angle = 0)
    {
        var e = new Entity{id = id, kind = kind, position = Ground(p), amount = amount, wear = wear, angle = angle, hp = animals.ContainsKey(id) ? animals[id][0] : 1};
        game.objects.Add(e);
        Model(e);
        return e;
    }

    void Remove(Entity e)
    {
        game.objects.Remove(e);
        lookup.Remove(e.model);
        Destroy(e.model.gameObject);
    }

    Dictionary<string, GameObject> library;
    readonly Dictionary<string, AnimationClip> motions = new Dictionary<string, AnimationClip>();
    readonly Dictionary<string, Sprite> tokens = new Dictionary<string, Sprite>();
    Transform actor;
    void LoadLibrary()
    {
        library = Resources.LoadAll<GameObject>("Models").ToDictionary(g => g.name);
        foreach (var group in new[]{"Character", "Animals"})
            foreach (var model in Resources.LoadAll<GameObject>("Models/" + group))
            {
                var clip = Resources.LoadAll<AnimationClip>("Models/" + group + "/" + model.name).FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (clip)
                    motions[model.name] = clip;
            }

        if (testing)
            Debug.Log("Motions " + string.Join(", ", motions.Keys));
    }

    // Sample the supplied rig in place. Movement stays under the map controller.
    void Animate(Transform model, string id, float time)
    {
        if (model && motions.TryGetValue(id, out var clip) && clip.legacy && clip.length > 0)
            clip.SampleAnimation(model.gameObject, Repeat(time, clip.length));
    }

    // Measure the actual imported mesh, independent of the source file's pivot and units.
    Transform Visual(Transform parent, string id, float size, bool height = false)
    {
        id = MaterialId(id);
        if (!library.TryGetValue(id, out var prefab))
            return Token(parent, id, size);
        var pivot = Group("Visual", parent, Vector3.zero);
        var model = Instantiate(prefab, pivot, false).transform;
        model.name = id;
        foreach (var animator in model.GetComponentsInChildren<Animator>())
            animator.enabled = false;
        foreach (var legacy in model.GetComponentsInChildren<Animation>())
        {
            legacy.Stop();
            legacy.enabled = false;
        }

        Animate(model, id, 0);
        var renderers = model.GetComponentsInChildren<Renderer>();
        Bounds bounds = new Bounds();
        bool started = false;
        foreach (var renderer in renderers)
        {
            if (id == "Pine" || id == "Pond" || id == "Boulder")
            {
                var mats = renderer.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (!mats[i])
                        continue;
                    var name = mats[i].name.ToLowerInvariant();
                    if (id == "Pond" && name.Contains("water"))
                        mats[i] = Paint(0x319dd1);
                    if (id == "Pine")
                        mats[i] = Paint(name.Contains("stem") || name.Contains("wood") ? 0x603e21 : 0x6a9637);
                    if (id == "Boulder")
                        mats[i] = Paint(0x939898);
                }

                renderer.sharedMaterials = mats;
            }

            var skin = renderer as SkinnedMeshRenderer;
            if (skin)
                skin.updateWhenOffscreen = true;
            // Skinned bounds already include bone scaling. Convert world extents only once.
            Bounds local = skin ? renderer.bounds : renderer.localBounds;
            var matrix = skin ? pivot.worldToLocalMatrix : pivot.worldToLocalMatrix * renderer.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = matrix.MultiplyPoint3x4(local.center + Vector3.Scale(local.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                if (!started)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    started = true;
                }
                else
                    bounds.Encapsulate(p);
            }
        }

        float extent = height ? bounds.size.y : Max(bounds.size.x, Max(bounds.size.y, bounds.size.z));
        model.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        pivot.localScale = Vector3.one * (size / Max(.0001f, extent));
        return pivot;
    }

    Transform Token(Transform parent, string id, float size)
    {
        var t = Group("Token", parent, Vector3.up * size * .5f);
        if (!art.TryGetValue(id, out var tex))
            tex = art["Rock"];
        if (!tokens.TryGetValue(id, out var icon))
        {
            icon = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * .5f, Max(tex.width, tex.height), 0, SpriteMeshType.FullRect);
            tokens[id] = icon;
        }

        var image = t.gameObject.AddComponent<SpriteRenderer>();
        image.sprite = icon;
        t.localScale = Vector3.one * size;
        t.localEulerAngles = Vector3.right * 45;
        return t;
    }

    void HitBox(Transform t, float width, float height, float depth)
    {
        var box = t.gameObject.AddComponent<BoxCollider>();
        box.size = new Vector3(width, height, depth);
        box.center = Vector3.up * (height * .5f);
    }

    void Model(Entity e)
    {
        var t = e.model = Group(e.id, world, e.position);
        lookup[t] = e;
        t.localEulerAngles = Vector3.up * e.angle;
        int b = zones[Nearest(e.position)];
        switch (e.kind)
        {
            case "Tree":
                string tree = b == 0 ? (e.position.x == -3 || e.position.z < 2 ? "Pine" : "Oak") : new[]{"Pine", "Pine", "Birch", "Oak", "Palm"}[b];
                Visual(t, tree, 4.2f + .5f * Sin(e.position.x), true);
                HitBox(t, 1.12f, 4, 1.12f);
                break;
            case "Rock":
                Visual(t, new[]{"Boulder", "MossStone", "Stone", "Rock", "Boulder"}[b], 1.65f);
                HitBox(t, 1.45f, .97f, 1.26f);
                break;
            case "Grass":
                Visual(t, "Grass", .91f);
                HitBox(t, .94f, .85f, .9f);
                break;
            case "Lake":
                t.position = pond - Vector3.up * .83f;
                var lake = Visual(t, "Pond", 7.2f);
                var r = lake.GetComponentsInChildren<Renderer>()[0].bounds.size;
                lake.localScale = Vector3.Scale(lake.localScale, new Vector3(7.1f / Max(.01f, r.x), .9f / Max(.01f, r.y), 7.1f / Max(.01f, r.z)));
                var water = t.gameObject.AddComponent<SphereCollider>();
                water.radius = 3.33f;
                water.center = Vector3.down * 2.52f;
                for (int i = 0; i < 4; i++)
                {
                    var fish = Token(t, "Fish", .53f);
                    fish.localPosition = V(Sin(i * 2) * 1.6f, Cos(i * 2) * 1.6f) + Vector3.up * .82f;
                    fish.localEulerAngles = new Vector3(90, i * 70, 0);
                }

                break;
            case "Animal":
            case "Dead":
                float size = e.id == "Rabbit" ? .68f : e.id == "Butterfly" || e.id == "Beehive" ? .56f : e.id == "Bear" || e.id == "Bison" ? 2.1f : 1.65f;
                Visual(t, e.id, size);
                if (e.kind == "Animal")
                    HitBox(t, size * .62f, size * .8f, size);
                else
                    t.localRotation = Quaternion.Euler(75, e.angle, 0);
                break;
            case "Build":
                Structure(t, e.id);
                break;
            default:
                Visual(t, e.id, .64f);
                HitBox(t, .82f, .91f, .82f);
                break;
        }
    }

    void Item(Transform parent, string id)
    {
        float size = id == "Spear" || id == "Rod" ? 1.8f : id == "Bow" ? 1.28f : id == "Rock" ? .39f : 1;
        var item = Visual(parent, id, size);
        if (id == "Arrow")
        {
            // The supplied shaft runs along the longest mesh axis. Align it with the flight axis.
            var shaft = item.GetComponentInChildren<MeshFilter>();
            var extents = shaft.sharedMesh.bounds.extents;
            var axis = extents.y > extents.x && extents.y > extents.z ? Vector3.up :
                extents.x > extents.z ? Vector3.right : Vector3.forward;
            var direction = parent.InverseTransformDirection(shaft.transform.TransformDirection(-axis));
            item.localRotation = Quaternion.FromToRotation(direction, Vector3.up);
            item.localPosition -= parent.InverseTransformPoint(shaft.transform.TransformPoint(shaft.sharedMesh.bounds.center));
        }
        else item.localPosition += Vector3.down * size * (id == "Bow" ? .5f : .29f);
    }

    void Structure(Transform t, string id)
    {
        string prefab = id == "AlchemyStation" ? "Station" : id;
        float size = id == "Tower" ? 4 : id == "Candle" ? .62f : id == "Trap" ? .95f : id == "Firepit" || id.Contains("Chest") ? 1.55f : 2.22f;
        Visual(t, prefab, size);
        if (id == "Firepit" || id == "Candle")
        {
            float y = id == "Candle" ? .68f : .69f;
            var flame = Token(t, "Fire", 1);
            flame.name = "Flame";
            flame.localPosition = Vector3.up * y;
            flame.GetComponent<SpriteRenderer>().color = Tint(0xff8416);
            var glow = Group("Glow", t, Vector3.up).gameObject.AddComponent<Light>();
            glow.color = Tint(0xff913c);
            glow.range = 8;
            glow.intensity = 2.1f;
        }

        HitBox(t, Min(size, 1.65f), Min(size, 1.5f), Min(size, 1.65f));
    }

    void Avatar()
    {
        hero = Group("Explorer", world, game.position);
        actor = Visual(hero, "Idle", 2.05f, true).GetChild(0);
        bowHand = actor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "hand.L");
        hand = actor.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "hand.R");
        if (!hand)
            hand = Group("Grip", hero, new Vector3(.44f, .92f, .1f));
        Equip();
    }

    BowString bowString;
    Transform heldObject;
    void Equip()
    {
        if (gear)
            Destroy(gear.gameObject);
        gear = Group("Outfit", hero, Vector3.zero);
        heldObject = null;
        bowString = null;
        if (Held != "")
        {
            heldObject = Group("Held", gear, Vector3.zero);
            Item(heldObject, Held);
            if (Held == "Bow")
            {
                bowString = heldObject.gameObject.AddComponent<BowString>();
                bowString.Prepare();
            }
            if (Held == "Torch")
            {
                var torch = Group("Light", heldObject, Vector3.up * .62f).gameObject.AddComponent<Light>();
                torch.color = Tint(0xff9a4c);
                torch.intensity = 3;
                torch.range = 10;
            }
        }

        void Wearable(int index, float size, float y, float z)
        {
            string id = S(index).id;
            if (id == "")
                return;
            var socket = Group(id, gear, new Vector3(0, y, z));
            Visual(socket, id, size);
        }

        Wearable(22, .88f, 1.76f, 0);
        Wearable(23, .65f, .62f, -.35f);
        Wearable(24, .66f, 0, 0);
        Wearable(25, .8f, .59f, 0);
        Wearable(26, .29f, .71f, .31f);
        SyncHand();
    }

    void SyncHand()
    {
        if (!heldObject)
            return;
        if (Held == "Bow" && bowHand && (Aiming || releaseTime > 0))
        {
            heldObject.position = bowHand.position + hero.forward * .07f;
            float draw = releaseTime > 0 ? Clamp01((releaseTime - .17f) / .07f) : progress / duration;
            bowString.Draw(hero.rotation, draw);
            if (nockedArrow)
                nockedArrow.position = bowString.Nock + hero.forward * (.5f - bowString.Pull);
            return;
        }
        if (bowString && bowString.Pull > 0) bowString.Draw(hero.rotation, 0);
        heldObject.position = hand.position + hero.forward * .09f;
        float angle = progress > 0 ? Sin(progress * 10) * 45 + 40 : 18;
        heldObject.rotation = hero.rotation * Quaternion.Euler(angle, 0, 0);
    }
}
