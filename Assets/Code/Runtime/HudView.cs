using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    string[] sections = {"Tools", "Weapons", "Food", "Constructions", "Props", "Wearables"};
    void Icon(string id, float x, float y, float size)
    {
        id = MaterialId(id);
        if (art.ContainsKey(id))
        {
            Art("Slot", x, y, size, size);
            Art(id, x + size * .09f, y + size * .09f, size * .82f, size * .82f);
        }
        else
            Label(T(id), x, y, size, size, 18, 0x522913);
    }

    Vector2 Above(Vector3 p)
    {
        var v = cam.WorldToScreenPoint(p);
        return new Vector2((v.x - Screen.width * .5f) / scale + 960, (Screen.height * .5f - v.y) / scale + 540);
    }

    void Hud()
    {
        var g = game;
        bool active = screen == "Play";
        if (flash > 0)
            Box(0, 0, 1920, 1080, 0xff0000, flash);
        if (damageTime > 0)
        {
            var pos = Above(damagePos + Vector3.up * 2);
            Label(damage, pos.x - 70, pos.y - 100 + damageTime * 100, 140, 56, 40, 0xff3f29);
        }

        if (focus != null && focus.model && focus.hp > 0)
        {
            var p = Above(focus.position + Vector3.up * 2);
            Label(T(focus.id) + " " + focus.hp, p.x - 112, p.y - 40, 224, 40, 24);
        }

        if (cancelTime > 0)
        {
            var point = Above(cancelPosition + Vector3.up * 2);
            Box(Clamp(point.x - 165, 0, 1590), Clamp(point.y - 60, 120, 880), 330, 48, 0xe82f24, Clamp01(cancelTime * 7));
        }
        if (progress > 0 && target != null)
        {
            var p = Above(target.position + Vector3.up * 2);
            float x = Clamp(p.x - 165, 0, 1590), y = Clamp(p.y - 60, 120, 880);
            Box(x, y, 330, 48, 0x2d3123);
            Box(x, y, 330 * Clamp01(progress / duration), 48, 0x439a35);
            Hit(x, y, 330, 48);
            Icon(Aiming ? "Bow" : "Axe", x + 5, y + 5, 38);
            Label(T(Aiming && progress >= duration && action == "Aim" ? "Release" : "Working..."), x + 43, y, 279, 48, 24);
        }

        if (active && Held != "" && Uses(Held) > 0)
        {
            var p = Above(hero.position + Vector3.up * 2.35f);
            float fraction = S(21).wear / (float)Uses(Held);
            Hit(p.x - 51, p.y, 102, 12);
            Box(p.x - 51, p.y, 102, 12, 0x241d19);
            Box(p.x - 49, p.y + 2, 98 * fraction, 8, fraction > .8f ? 0x84e644 : fraction >= .4f ? 0xffdc37 : 0xeb3621);
        }

        Hit(155, 26, 138, 138);
        Art("Clock", 155, 26, 138, 138);
        Label(T("Day") + " " + (1 + FloorToInt(g.hour / 24)), 176, 55, 98, 34, 21);
        Label(FloorToInt(Hour) + ":" + FloorToInt(Hour % 1 * 60).ToString("00"), 176, 86, 98, 34, 21);
        float[] values = {g.health, g.mind, g.food, g.water}, maxima = {g.rules.health, 100, g.rules.hunger, g.rules.thirst};
        int[] colors = {0xb21432, 0xdd8a12, 0x6da110, 0x147cc9};
        string[] labels = {"Health", "Mind", "Hunger", "Thirst"};
        for (int i = 0; i < 4; i++)
        {
            int x = 1210 + 285 * (i % 2), y = 30 + (i / 2) * 63;
            Art("Track", x + 22, y, 252, 58);
            Art(new[]{"LifeFill", "MindFill", "FoodFill", "WaterFill"}[i], x + 28, y + 7, 239 * Clamp01(values[i] / maxima[i]), 44);
            Art(new[]{"LifeBadge", "GoldBadge", "FoodBadge", "WaterBadge"}[i], x - 2, y - 3, 65, 65);
            Art(new[]{"Heart", "Smile", "Apple", "WaterMark"}[i], x + 10, y + 9, 41, 41);
            Label(CeilToInt(values[i]).ToString(), x + 64, y + 5, 190, 47, 24);
            if (Hit(x, y, 277, 59))
                tip = T(labels[i]);
        }

        if (g.heat < 50) Hit(1540, 152, 220, 38);
        if (S(26).id == "Compass") Hit(100, 178, 250, 42);
        if (g.heat < 50)
            Label(T("Warmth") + " " + (int)g.heat, 1540, 152, 220, 38, 22);
        if (S(26).id == "Compass")
            Label(T("North") + " " + (int)Repeat(360 - g.yaw, 360) + "°", 100, 178, 250, 42, 24);
        if (Button("II", 1821, 27, 64, 61, "Pause", 0x47473f) && active)
            screen = "Pause";
        Art("Panel", 335, 979, 1250, 95);
        Art("Panel", 1646, 890, 251, 181);
        if (active)
        {
            Hit(335, 979, 1250, 95);
            Hit(1646, 890, 251, 181);
        }

        int hover = -1;
        for (int i = 0; i < 27; i++)
        {
            if (i >= Capacity && i < 21)
                continue;
            int x = i < 21 ? 351 + (i % 15) * 82 : 1656 + (i - 21) % 3 * 79;
            int y = i < 15 ? 990 : i < 21 ? 907 : 902 + (i - 21) / 3 * 80;
            var s = S(i);
            Art("Slot", x, y, 72, 72);
            if (s.count > 0)
            {
                Icon(s.id, x + 1, y + 1, 70);
                if (s.waterUnits > 0)
                    Art("WaterMark", x + 43, y + 40, 29, 29);
                if (s.count > 1)
                {
                    Box(x + 32, y + 45, 40, 27, 0x422516, .82f);
                    Label(s.count.ToString(), x + 32, y + 45, 40, 27, 19);
                }
            }
            else if (i >= 21)
                Art(new[]{"HandSlot", "HatSlot", "BagSlot", "FeetSlot", "BodySlot", "BeltSlot"}[i - 21], x + 10, y + 10, 52, 52, 0x884a27);
            if (active && Hit(x - 4, y - 4, 80, 80))
            {
                hover = i;
                Box(x, y, 72, 72, 0xffffff, .2f);
                tip = s.count > 0 ? T(s.id) + (s.waterUnits > 0 ? " • " + T("Drink") : "") : i < 21 ? T("Inventory") : T(new[]{"Hand", "Head", "Backpack", "Feet", "Body", "Accessory"}[i - 21]);
                if (Input.GetMouseButtonDown(0) && s.count > 0)
                {
                    drag = i;
                    context = null;
                    contextSlot = -1;
                }

                if (Input.GetMouseButtonDown(1) && s.count > 0)
                {
                    contextSlot = i;
                    menuAt = mouse;
                    context = null;
                }
            }
        }

        if (!active)
            return;
        if (building != null)
            Label(T("Place or cancel"), 500, 846, 920, 42, 24);
        if (Hit(18, 954, 112, 112))
        {
            tip = T("Craft") + "  [" + config.keys[6] + "]";
            if (Input.GetMouseButtonDown(0))
            {
                section = section == -2 ? -1 : -2;
                chosen = null;
            }
        }

        Art("GoldBadge", 18, 954, 112, 112);
        Art("Anvil", 36, 972, 76, 76);
        if (section != -2)
            CraftPanel();
        if (context != null || contextSlot >= 0)
            ContextPanel();
        if (chest != null)
        {
            Panel(550, 360, 820, 265);
            Label(T(chest.id), 560, 374, 800, 48);
            for (int i = 0; i < chest.storage.Count; i++)
            {
                var s = chest.storage[i];
                if (Button(T(s.id) + " ×" + s.count, 574 + i % 4 * 195, 443 + i / 4 * 70, 179, 55, "", 0x965321, 19) && Give(s.id, s.count, s.wear, s.waterUnits))
                {
                    chest.storage.RemoveAt(i);
                    break;
                }
            }

            Label(T("Drag to store"), 570, 579, 780, 36, 22);
        }

        if (drag >= 0)
        {
            if (Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0))
            {
                if (hover == drag)
                    Use(drag);
                else if (hover >= 0)
                    Swap(drag, hover);
                else if (chest != null && Hit(550, 360, 820, 265) && chest.storage.Count < 8 && CanMove(drag))
                {
                    chest.storage.Add(S(drag));
                    game.slots[drag] = new Slot();
                    Equip();
                }
                else if (!ui)
                {
                    if (Edible(S(drag).id))
                        Use(drag);
                    else
                        Drop(drag);
                }

                drag = -1;
                ui = true;
            }
            else
                Icon(S(drag).id, mouse.x - 35, mouse.y - 35, 70);
        }
    }

    void CraftPanel()
    {
        Panel(24, 194, 101, 713, 0x9a4716);
        for (int i = 0; i < 6; i++)
        {
            int y = 208 + i * 87;
            Art("Slot", 34, y, 81, 81);
            Art(sections[i], 42, y + 8, 65, 65, 0x853c15);
            if (i == section)
                Box(34, y, 81, 81, 0xffda73, .34f);
            if (Hit(34, y, 81, 81))
            {
                tip = T(sections[i]);
                if (Input.GetMouseButtonDown(0))
                {
                    section = section == i ? -1 : i;
                    chosen = null;
                }
            }
        }

        if (section < 0)
            return;
        Panel(144, 210, 212, 693, 0xa7521a);
        Label(T(sections[section]), 149, 222, 202, 45, 24);
        int n = 0;
        foreach (var r in recipes.Values.Where(r => r.section == section))
        {
            int x = 160 + n % 2 * 94, y = 279 + n / 2 * 87;
            n++;
            Box(x - 4, y - 4, 87, 87, chosen == r ? 0xffe684 : 0x78350b);
            Icon(r.id, x, y, 79);
            if (Hit(x, y, 79, 79))
            {
                tip = T(r.id);
                if (Input.GetMouseButtonDown(0))
                    chosen = chosen == r ? null : r;
            }
        }

        var item = chosen;
        if (item == null)
            return;
        Panel(374, 210, 516, 402, 0xad541c);
        Icon(item.id, 397, 236, 117);
        Label(T(item.id), 526, 237, 346, 56, 33);
        Label(Russian ? item.descriptionRu : item.descriptionEn, 524, 294, 350, 68, 22);
        n = 0;
        foreach (var a in item.ingredients)
        {
            int x = 393 + n++ * 122;
            Box(x, 380, 108, 93, Has(a) ? 0xfad495 : 0xe75d43);
            Icon(a.item, x + 14, 385, 77);
            Label(T(a.item) + (a.consume ? " ×" + a.count : " *"), x - 2, 473, 113, 42, 18);
        }

        if (item.ingredients.Any(a => !a.consume) && item.section != 3)
            Label(T("* Required"), 392, 529, 231, 53, 18);
        if (Button("Craft", 653, 527, 208, 60, "", Ready(item) ? 0x477938 : 0x763715))
            Craft(item);
        if ((item.section == 3 || item.id == "WoodChest") && Button("Keep in bag", 392, 529, 231, 53, "", 0x76431e, 20) && Ready(item))
        {
            Pay(item);
            Reward(item.id);
        }
    }

    void ContextPanel()
    {
        float x = Clamp(menuAt.x - 130, 0, 1650), y = Clamp(menuAt.y - 288, 0, 710);
        Entity e = context;
        int slot = contextSlot;
        string[] actions = slot >= 0 ? new[]{"Use", "Drop", "Inspect"} : e.kind == "Lake" ? new[]{"Drink", "Fill", "Fish", "Swim", "Inspect"} : e.kind == "Animal" ? new[]{"Attack", "Approach", "Inspect"} : e.id == "Firepit" ? new[]{"Warm up", "Cook", "Inspect"} : new[]{"Use", "Approach", "Inspect"};
        Panel(x, y, 265, 54 + actions.Length * 49, 0x402c1b);
        Label(T(slot >= 0 ? S(slot).id : e.id), x, y + 3, 265, 43, 24);
        for (int i = 0; i < actions.Length; i++)
            if (Button(actions[i] == "Fish" ? "Catch fish" : actions[i], x + 10, y + 47 + i * 49, 245, 40, "", 0x81502b, 22))
            {
                context = null;
                contextSlot = -1;
                if (slot >= 0)
                {
                    if (i == 0)
                        Use(slot);
                    else if (i == 1)
                        Drop(slot);
                    else
                        Note(T(S(slot).id));
                }
                else
                    Select(e, actions[i] == "Use" ? "" : actions[i]);
            }
    }
}
