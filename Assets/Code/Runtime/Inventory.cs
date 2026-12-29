using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    Slot S(int index) => game.slots[index];
    string Held => S(21).id;
    int Capacity => S(23).id == "Backpack" ? 21 : 15;
    // Keep species in the save, but accept all variants in generic recipes.
    static string MaterialId(string id)
    {
        if (id.EndsWith("Meat")) return "Meat";
        if (id.EndsWith("Hide")) return "Skin";
        switch (id)
        {
            case "BearClaw": return "Claw";
            case "BearFat": return "Fat";
            case "WolfTeeth": return "Teeth";
            case "BoarTusk": return "Tusk";
            case "ButterflyWings": return "Wings";
            default: return id;
        }
    }

    static bool Matches(string id, string key) => id == key || MaterialId(id) == key;
    int Count(string key) => game.slots.Sum(slot => key == "Water" && slot.id == "Jug"
        ? slot.waterUnits : Matches(slot.id, key) ? slot.count : 0);
    int Uses(string id) => id == "Bow" ? 5 : id == "Club" ? 7 : id == "Spear" ? 10 : Socket(id) == 21 ? 16 : 0;
    int Socket(string key)
    {
        switch (key)
        {
            case "WinterHat":
            case "Hat":
            case "WoodHelmet":
                return 22;
            case "Backpack":
                return 23;
            case "Boots":
            case "WinterBoots":
                return 24;
            case "WoodArmor":
                return 25;
            case "Compass":
            case "Lure":
                return 26;
            case "Arrow":
            case "Rope":
            case "Trap":
                return -1;
            default:
                return recipes.TryGetValue(key, out var r) && r.section < 2 ? 21 : -1;
        }
    }

    bool Give(string key, int count = 1, int wear = 0, int waterUnits = 0)
    {
        int empty = -1;
        for (int i = 0; i < Capacity; i++)
        {
            if (S(i).id == key && Uses(key) == 0)
            {
                S(i).count += count;
                return true;
            }

            if (S(i).count == 0 && empty < 0)
                empty = i;
        }

        if (empty < 0)
            return false;
        game.slots[empty] = new Slot(key, count, wear > 0 ? wear : Uses(key)) { waterUnits = waterUnits };
        return true;
    }

    void Reward(string key, int count = 1)
    {
        if (!Give(key, count))
            Add(key, "Drop", game.position + Vector3.right * .8f, count);
        Note("+ " + count + "  " + T(key));
    }

    void Take(string key, int count = 1)
    {
        for (int i = 0; i < 27 && count > 0; i++)
            if (key == "Water" && S(i).id == "Jug")
            {
                int used = Min(count, S(i).waterUnits);
                S(i).waterUnits -= used;
                count -= used;
            }
            else if (Matches(S(i).id, key))
            {
                int n = Min(S(i).count, count);
                S(i).count -= n;
                count -= n;
                if (S(i).count == 0)
                    game.slots[i] = new Slot();
            }
    }

    void Wear()
    {
        if (S(21).wear > 0 && --S(21).wear == 0)
        {
            if (--S(21).count <= 0)
                game.slots[21] = new Slot();
            else
                S(21).wear = Uses(Held);
            Equip();
        }
    }

    bool Near(string id) => game.objects.Any(e => e.kind == "Build" && e.id == id && Flat(e.position, game.position) < 5);
    bool Has(Ingredient a) => a.item == "Fire" ? Near("Firepit") || Near("Furnace") : Count(a.item) >= a.count;
    bool Ready(Recipe r) => r.ingredients.All(Has);
    void Pay(Recipe r)
    {
        foreach (var a in r.ingredients)
            if (a.consume)
                Take(a.item, a.count);
    }

    Recipe building;
    Transform ghost;
    int rotation;
    bool fromBag;
    void Craft(Recipe r, bool carry = false)
    {
        if (!carry && !Ready(r))
        {
            Note(T("Missing ingredients"));
            return;
        }

        if (r.section == 3 || r.section == 4 || r.id == "Trap")
        {
            Cancel();
            StopBuild();
            building = r;
            fromBag = carry;
            section = -2;
            chosen = null;
            ghost = Group("Blueprint", world, game.position);
            Structure(ghost, r.id);
            foreach (var c in ghost.GetComponentsInChildren<Collider>())
                c.enabled = false;
            Note(T("Place or cancel"));
            return;
        }

        Pay(r);
        Reward(r.id, r.output);
        Sound(8);
    }

    void StopBuild()
    {
        if (ghost)
            Destroy(ghost.gameObject);
        building = null;
    }

    void Place(Vector3 point, bool click)
    {
        var p = Ground(V(Round(point.x), Round(point.z)));
        if (Pressed(7))
            rotation += 90;
        ghost.SetPositionAndRotation(p, Quaternion.Euler(0, rotation, 0));
        bool valid = Flat(p, game.position) > 1.65f && Wet(p) > 4.4f && !Blocked(p, 1.05f) && Abs(p.x) < Half - 1 && Abs(p.z) < Half - 1;
        foreach (var v in new[]{Vector3.left, Vector3.right, Vector3.forward, Vector3.back})
            valid &= Abs(Height(p + v) - p.y) < .22f;
        foreach (var e in game.objects)
            if (e.kind != "Lake" && Flat(p, e.position) < 1.1f)
                valid = false;
        foreach (var m in ghost.GetComponentsInChildren<Renderer>())
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_Color", valid ? Color.green : Color.red);
            m.SetPropertyBlock(block);
        }

        if (!click || !valid)
            return;
        if (fromBag ? Count(building.id) < 1 : !Ready(building))
        {
            Note(T("Missing ingredients"));
            return;
        }

        if (fromBag)
            Take(building.id);
        else
            Pay(building);
        Add(building.id, "Build", p, 1, 0, rotation);
        Sound(1);
        StopBuild();
    }

    bool Edible(string id) => id == "Water" || MaterialId(id) == "Meat" || id == "Fish" || id == "Honey" || id == "Carrot" || id == "Corn" || id == "Potato" || id == "Tomato" || recipes.TryGetValue(id, out var r) && r.section == 2;
    bool CanMove(int i) => i != 23 || !game.slots.Skip(15).Take(6).Any(a => a.count > 0);
    void Swap(int i, int j)
    {
        if (i == j || j < 0 || i < 0)
            return;
        Cancel();
        if (!CanMove(i) || !CanMove(j))
        {
            Note(T("Empty backpack"));
            return;
        }

        if (j >= 21 && Socket(S(i).id) != j || i >= 21 && S(j).count > 0 && Socket(S(j).id) != i)
        {
            Note(T("Wrong slot"));
            return;
        }

        if (i == 21 || j == 21) Cancel();
        var previous = S(i);
        game.slots[i] = S(j);
        game.slots[j] = previous;
        if (i >= 21 || j >= 21)
        {
            Equip();
            switchTime = .5f;
            Sound(6);
        }
    }

    void Drop(int i)
    {
        if (!CanMove(i))
        {
            Note(T("Empty backpack"));
            return;
        }

        Cancel();
        var s = S(i);
        if (s.count == 0)
            return;
        Add(s.id, "Drop", game.position + hero.forward, s.count, s.wear).waterUnits = s.waterUnits;
        game.slots[i] = new Slot();
        Equip();
    }

    void Use(int i)
    {
        var s = S(i);
        string key = s.id;
        if (key == "")
            return;
        if (key == "Jug" && s.waterUnits > 0)
        {
            s.waterUnits--;
            game.water = game.rules.thirst;
            Sound(2);
            Note(T("Drink"));
            return;
        }

        if (i >= 21)
        {
            int j = System.Array.FindIndex(game.slots, 0, Capacity, x => x.count == 0);
            if (j >= 0)
                Swap(i, j);
            else
                Note(T("Bag full"));
            return;
        }

        if (Socket(key) >= 0)
        {
            Swap(i, Socket(key));
            return;
        }

        if (Edible(key))
        {
            if (key == "Water")
                game.water = game.rules.thirst;
            else
            {
                bool cooked = recipes.ContainsKey(key);
                game.food = Min(game.rules.hunger, game.food + (cooked ? 45 : 20));
                if (cooked)
                    game.mind = Min(100, game.mind + 30);
                if (key == "HealingMixture")
                    game.health = Min(game.rules.health, game.health + 45);
            }

            Take(key);
            eatTime = .75f;
            Sound(2);
            var bite = Visual(gear, key, .27f);
            bite.localPosition = new Vector3(.1f, 1.42f, .39f);
            Destroy(bite.gameObject, .72f);
        }
        else if (recipes.TryGetValue(key, out var r) && (r.section == 3 || r.section == 4 || key == "Trap"))
            Craft(r, true);
        else
            Note(T(key));
    }
}
