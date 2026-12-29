using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using static UnityEngine.Mathf;
using Random = UnityEngine.Random;

public partial class Forest
{
    Entity target, context, chest, focus;
    Vector3? destination;
    float duration, progress, switchTime, eatTime, flash, damageTime;
    string action, damage;
    Vector3 damagePos;
    Vector2 menuAt;
    int contextSlot = -1;
    float releaseTime, cancelTime, aimZoom;
    Vector3 cancelPosition;
    Transform nockedArrow;
    bool Aiming => target != null && target.kind == "Animal" && Held == "Bow";
    void Cancel()
    {
        if (target != null && progress > 0 && progress < duration)
        {
            cancelTime = .16f;
            cancelPosition = target.position;
        }
        if (nockedArrow) Destroy(nockedArrow.gameObject);
        nockedArrow = null;
        target = null;
        progress = 0;
        destination = null;
        action = "";
    }

    void Select(Entity e, string verb = "")
    {
        Cancel();
        context = null;
        contextSlot = -1;
        if (e == null)
            return;
        if (verb == "Inspect")
        {
            Note(T(e.id) + (e.kind == "Animal" ? "   " + e.hp + " " + T("Health") : ""));
            return;
        }

        if (verb == "Approach")
        {
            destination = e.position;
            return;
        }

        if (e.kind == "Lake" && verb == "Swim")
        {
            destination = pond;
            return;
        }

        if (e.kind == "Tree" && Held != "Axe")
        {
            Note(T("Equip axe"));
            return;
        }

        if (e.kind == "Rock" && Held != "Pickaxe")
        {
            Note(T("Equip pickaxe"));
            return;
        }

        if (e.kind == "Lake" && verb == "")
            verb = Held == "Rod" ? "Fish" : Held == "Jug" ? "Fill" : "Drink";
        if (verb == "Fill" && Held != "Jug" || verb == "Fish" && Held != "Rod")
        {
            Note(T("Wrong slot"));
            return;
        }

        if (e.kind == "Animal" && (Held == "Bow" && Count("Arrow") == 0 || Held == "Sling" && Count("Rock") == 0))
        {
            Note(T("No ammo"));
            return;
        }

        target = e;
        action = verb;
        duration = e.kind == "Drop" ? .05f : e.kind == "Animal" ? .5f : e.kind == "Tree" || e.kind == "Rock" ? 3 : verb == "Fish" ? 2.5f : 1;
    }

    void Resolve(Entity e)
    {
        switch (e.kind)
        {
            case "Drop":
                if (Give(e.id, e.amount, e.wear, e.waterUnits))
                {
                    Note("+ " + T(e.id));
                    Remove(e);
                    Sound(2);
                }
                else
                    Note(T("Bag full"));
                break;
            case "Grass":
                Reward("Grass", 3);
                Remove(e);
                break;
            case "Rock":
            case "Tree":
                if (Held != (e.kind == "Tree" ? "Axe" : "Pickaxe"))
                    break;
                Add(e.kind == "Tree" ? "Wood" : "Rock", "Drop", e.position, 4);
                Wear();
                Remove(e);
                Sound(5);
                break;
            case "Lake":
                if (action == "Fish" && Held == "Rod")
                {
                    int fish = Random.Range(1, 4);
                    Reward("Fish", fish);
                    if (fish > 1)
                        Reward("Scales", fish - 1);
                    Wear();
                }
                else if (action == "Fill" && Held == "Jug")
                {
                    S(21).waterUnits = 1;
                    Note(T("Jug") + " • " + T("Water"));
                    Sound(2);
                }
                else
                    game.water = game.rules.thirst;
                break;
            case "Animal":
                Attack(e);
                break;
            case "Build":
                if (Held == "Hammer" && e.storage.Count == 0)
                {
                    Reward(e.id);
                    Remove(e);
                    Wear();
                    break;
                }

                if (e.id == "Trap" && e.amount == 0 && Count("Carrot") > 0)
                {
                    Take("Carrot");
                    e.amount = 1;
                    Note(T("Ready"));
                }
                else if (e.id.Contains("Chest"))
                    chest = e;
                else if (e.id == "Firepit" || e.id == "Furnace")
                {
                    game.heat = 100;
                    if (action == "Cook")
                    {
                        section = 2;
                        chosen = null;
                    }
                }
                else if (e.id == "Hut" || e.id == "Cabin" || e.id == "Shelter")
                {
                    game.mind = 100;
                    game.health = Min(game.rules.health, game.health + 20);
                }
                else
                    Note(T(e.id));
                break;
        }
    }

    bool Ranged => Held == "Bow" || Held == "Sling" || Held == "Spear" && action == "Throw";
    void Attack(Entity e)
    {
        string weapon = Held;
        int hit = weapon == "Spear" ? 18 : weapon == "Club" ? 12 : weapon == "Bow" ? 15 : weapon == "Sling" ? 9 : 6;
        if (Ranged)
        {
            string ammo = weapon == "Bow" ? "Arrow" : weapon == "Sling" ? "Rock" : "Spear";
            if (Count(ammo) == 0)
            {
                Note(T("No ammo"));
                return;
            }

            if (ammo != "Spear")
                Take(ammo);
            if (weapon == "Bow") releaseTime = .24f;
            StartCoroutine(Flight(e, hit, ammo));
        }
        else
            Hurt(e, hit);
        Wear();
        Sound(weapon == "Bow" ? 7 : 4);
    }

    System.Collections.IEnumerator Flight(Entity e, int hit, string ammo)
    {
        // Lock the ray at release. The projectile cannot turn after a moving target.
        var start = ammo == "Arrow" && bowHand ? bowHand.position : hand.position;
        var end = e.model.position + Vector3.up * (e.id == "Rabbit" ? .33f : .68f);
        var projectile = Group("Projectile", world, start);
        Item(projectile, ammo);
        projectile.up = (end - start).normalized;
        float seconds = Clamp(Vector3.Distance(start, end) / 35f, .12f, .42f);
        float elapsedFlight = 0;
        while (elapsedFlight < seconds || screen == "Pause")
        {
            if (!projectile || !e.model || (screen != "Play" && screen != "Pause"))
            {
                if (projectile) Destroy(projectile.gameObject);
                yield break;
            }
            if (screen == "Play")
            {
                elapsedFlight += Time.deltaTime;
                projectile.position = Vector3.Lerp(start, end, elapsedFlight / seconds);
            }
            yield return null;
        }
        if (!projectile) yield break;
        if (!e.model || screen != "Play" || e.hp <= 0 || Flat(end, e.model.position) > .85f)
        {
            Destroy(projectile.gameObject);
            yield break;
        }
        if (ammo == "Spear") projectile.up = Vector3.up;
        projectile.SetParent(e.model, true);
        Destroy(projectile.gameObject, 1.3f);
        Hurt(e, hit);
    }

    System.Collections.IEnumerator ImpactFlash(Entity victim)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_Color", Color.red);
        var parts = victim.model.GetComponentsInChildren<Renderer>();
        foreach (var part in parts) part.SetPropertyBlock(block);
        yield return new WaitForSeconds(.16f);
        foreach (var part in parts) if (part) part.SetPropertyBlock(null);
    }

    void Hurt(Entity e, int hit)
    {
        if (e.hp <= 0)
            return;
        var stats = animals[e.id];
        int loss = Max(1, hit - stats[1]);
        e.hp -= loss;
        e.hit = .3f;
        e.flee = 10;
        Damage(e.position, loss);
        if (e.hp > 0)
            return;
        var p = e.position;
        var id = e.id;
        StartCoroutine(ImpactFlash(e));
        e.kind = "Dead";
        e.model.localRotation = Quaternion.Euler(75, e.angle, 0);
        foreach (var c in e.model.GetComponentsInChildren<Collider>())
            c.enabled = false;
        void Loot(string key, int n)
        {
            if (n > 0)
                Add(key, "Drop", p + V(Random.Range(-.9f, .9f), Random.Range(-.9f, .9f)), n);
        }

        if (id == "Butterfly")
        {
            if (Random.value < .3f)
                Loot("ButterflyWings", 1);
            return;
        }

        Loot(id == "Beehive" ? "Honey" : id + "Meat", Random.Range(stats[5], stats[6] + 1));
        Loot(id + "Hide", stats[7]);
        switch (id)
        {
            case "Beehive":
                Loot("Wax", 1);
                break;
            case "Deer":
                Loot("Antler", 1);
                break;
            case "Bison":
                Loot("Horn", Random.Range(1, 3));
                break;
            case "Horse":
                Loot("Mane", 1);
                break;
            case "Bear":
                Loot("BearClaw", 2);
                Loot("BearFat", 1);
                break;
            case "Wolf":
                Loot("WolfTeeth", 1);
                break;
            case "Boar":
                Loot("BoarTusk", Random.Range(1, 3));
                break;
        }
    }

    void Damage(Vector3 p, int n)
    {
        damagePos = p;
        damage = "-" + n;
        damageTime = 1;
    }

    bool Predator(string id) => id == "Bear" || id == "Wolf" || id == "Boar";
    void Wildlife(float dt)
    {
        foreach (var e in game.objects)
        {
            var t = e.model;
            if (e.id == "Firepit" || e.id == "Candle")
            {
                var fire = t.Find("Flame");
                if (fire)
                {
                    fire.rotation = cam.transform.rotation;
                    fire.localScale = Vector3.one * (e.id == "Candle" ? .21f : .86f + .12f * Sin(Time.time * 11));
                }
            }

            if (e.kind == "Build" && e.id == "Trap" && e.amount > 0 && dt > 0)
            {
                var rabbit = game.objects.Find(a => a.id == "Rabbit" && a.kind == "Animal" && Flat(e.position, a.position) < 1.6f);
                if (rabbit != null)
                {
                    e.amount = 0;
                    Hurt(rabbit, 30);
                    return;
                }
            }

            if (e.kind != "Animal")
                continue;
            var stats = animals[e.id];
            float distance = Flat(game.position, e.position);
            if (distance > 32)
                continue;
            bool hostile = Predator(e.id);
            e.cooldown -= dt;
            e.hit -= dt;
            e.turn -= dt;
            var dir = V(game.position.x - e.position.x, game.position.z - e.position.z).normalized;
            if (e.turn <= 0)
            {
                e.turn = Random.Range(1f, 4f);
                e.direction = Random.value < .35f ? Vector3.zero : V(Random.value - .5f, Random.value - .5f).normalized;
            }

            Vector3 velocity = e.direction * .63f;
            if (hostile && distance < 11 && Nearest(game.position) != 0)
                velocity = dir * 2.6f;
            if (!hostile && S(26).id == "Lure" && distance < 9)
                velocity = dir;
            if (!hostile && e.flee > 0)
            {
                velocity = -dir * 3;
                e.flee -= Night ? 0 : dt * 3;
            }

            if (distance < stats[3] * .1f && (hostile || e.flee > 0) && e.cooldown <= 0)
            {
                int n = Max(1, RoundToInt(stats[2] * (Night ? .5f : 1) * (S(25).count > 0 ? .6f : 1) * (S(22).id == "WoodHelmet" ? .85f : 1)));
                game.health -= n;
                flash = .3f;
                Damage(game.position, n);
                e.cooldown = stats[4] * .1f;
                Sound(4);
            }

            if (Night || distance < 1 && hostile)
                velocity = Vector3.zero;
            Vector3 p = e.position + velocity * dt;
            if (!Blocked(p, .22f) && Wet(p) > 3.4f && (!hostile || Nearest(p) != 0) && !(e.flee <= 0 && Nearest(e.position) == 0 && p.magnitude > 10))
                e.position = Ground(p);
            else
                e.turn = 0;
            if (velocity.sqrMagnitude > .01f)
                t.forward = velocity.normalized;
            float lunge = Max(0, e.cooldown - stats[4] * .1f + .32f);
            t.position = e.position + dir * (lunge * 1.6f - Max(0, e.hit));
            if (t.childCount > 0 && t.GetChild(0).childCount > 0 && velocity.sqrMagnitude > .001f)
                Animate(t.GetChild(0).GetChild(0), e.id, Time.time);
            if (e.hit > -.12f)
            {
                var block = new MaterialPropertyBlock();
                if (e.hit > 0)
                    block.SetColor("_Color", Color.red);
                foreach (var renderer in t.GetComponentsInChildren<Renderer>())
                    renderer.SetPropertyBlock(block);
            }
        }
    }

    // A held right button retains full draw. A left click fires automatically at full draw.
    void AdvanceAction(float dt, bool holdAim, bool repeatFire)
    {
        if (target == null || releaseTime > 0) return;
        progress = Min(duration, progress + dt);
        if (progress < duration || (Aiming && action == "Aim" && holdAim)) return;
        var victim = target;
        bool repeat = Aiming && repeatFire;
        Resolve(victim);
        Cancel();
        if (repeat && Held == "Bow" && Count("Arrow") > 0 && victim.hp > 0)
            Select(victim);
    }

    void PoseArcher()
    {
        bool releasing = releaseTime > 0;
        var clip = motions[releasing ? "Shoot" : "BowAim"];
        float phase = releasing ? 1 - releaseTime / .24f : progress / duration;
        clip.SampleAnimation(actor.gameObject, Clamp01(phase) * clip.length);
        if (releasing) return;
        if (!nockedArrow)
        {
            nockedArrow = Group("NockedArrow", world, hand.position);
            Item(nockedArrow, "Arrow");
        }
        nockedArrow.position = hand.position + hero.forward * .35f;
        nockedArrow.up = hero.forward;
    }

    void Move(float dt)
    {
        releaseTime = Max(0, releaseTime - dt);
        var input = V(Key(3) - Key(2), Key(0) - Key(1));
        var g = game;
        if (input.sqrMagnitude > 0)
        {
            Cancel();
            input = Quaternion.Euler(0, g.yaw, 0) * input;
        }

        if (target != null)
        {
            if (!target.model || target.kind == "Dead")
            {
                Cancel();
                return;
            }

            var e = target;
            float range = e.kind == "Lake" ? 4.3f : e.kind == "Animal" ? (Ranged ? (Held == "Bow" ? 25 : 20) : Held == "Spear" ? 3 : 2) : 1.85f;
            if (Flat(e.position, g.position) > range)
            {
                if (Aiming && progress > 0) Cancel();
                else destination = e.position;
            }
            else
            {
                destination = null;
                var d = e.position - g.position;
                d.y = 0;
                if (d.sqrMagnitude > .01f)
                    hero.forward = d;
                AdvanceAction(dt, testing ? testHolding : Input.GetMouseButton(1), !testing && Input.GetMouseButton(0));
            }
        }

        if (destination.HasValue)
        {
            input = destination.Value - g.position;
            input.y = 0;
            if (input.magnitude < .15f)
            {
                destination = null;
                input = Vector3.zero;
            }
        }

        bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        float speed = (run ? 8 : 4) * (g.water <= 0 || g.food <= 0 || g.mind <= 0 ? .5f : 1) * (S(24).id == "Boots" ? 1.25f : 1);
        bool walk = input.sqrMagnitude > .001f;
        if (walk)
        {
            var step = input.normalized * Min(.3f, dt * speed);
            hero.forward = input.normalized;
            // Slide along obstacles instead of crossing solid trunks and walls.
            foreach (float a in new[]{0, 38, -38, 75, -75, 94, -94})
            {
                var p = g.position + Quaternion.Euler(0, a, 0) * step;
                if (!Blocked(p, .3f))
                {
                    g.position = Ground(p);
                    break;
                }
            }
        }

        float stride = walk ? Sin(Time.time * (run ? 16 : 9)) * 32 : 0;
        bool swim = Wet(g.position) < 3;
        hero.position = g.position + Vector3.up * (swim ? .1f + .08f * Sin(Time.time * 5) : .025f * Sin(Time.time * 3));
        string motion = swim ? "Swim" : walk ? (run ? "Run" : "Walk") : eatTime > 0 || switchTime > 0 ? "Take" : "Idle";
        if (progress > 0)
            motion = Held == "Bow" ? "Shoot" : Held == "Rod" ? "Fishing" : Held == "Axe" || Held == "Pickaxe" ? "Chop" : Held == "Club" || Held == "Spear" ? "Swing" : "Crafting";
        if (releaseTime > 0 || Aiming && progress > 0)
            PoseArcher();
        else
            Animate(actor, motion, progress > 0 ? progress : Time.time);
        SyncHand();
        eatTime -= dt;
        switchTime -= dt;
    }
}
