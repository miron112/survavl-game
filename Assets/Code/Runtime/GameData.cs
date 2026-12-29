using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class Settings
{
    public Settings Copy()
    {
        var draft = (Settings)MemberwiseClone();
        draft.keys = (string[])keys.Clone();
        return draft;
    }
    public string language;
    public string[] keys;
    public int width, effects, music, sensitivity, points, size, biomes, attempts, health, hunger, thirst, foodLoss, waterLoss, foodRate, waterRate, daySeconds;
    public bool steps;
}

[Serializable]
public class Ingredient
{
    public string item;
    public int count;
    public bool consume;
}

[Serializable]
public class Recipe
{
    public string id, english, russian, descriptionEn, descriptionRu;
    public int section, output;
    public Ingredient[] ingredients;
}

[Serializable]
public class Catalog
{
    public Recipe[] items;
}

[Serializable]
public class Phrase
{
    public string en, ru;
}

[Serializable]
public class DictionaryData
{
    public Phrase[] phrases;
}

[Serializable]
public class Slot
{
    public string id = "";
    public int count, wear, waterUnits;
    public Slot(string key = "", int n = 0, int uses = 0)
    {
        id = key;
        count = n;
        wear = uses;
    }
}

[Serializable]
public class Entity
{
    public string id, kind;
    public Vector3 position;
    public int hp, amount, wear, waterUnits;
    public float angle;
    public List<Slot> storage = new List<Slot>();
    [NonSerialized]
    public Transform model;
    [NonSerialized]
    public float cooldown, turn, hit, flee;
    [NonSerialized]
    public Vector3 direction;
}

[Serializable]
public class Session
{
    public int seed;
    public Settings rules;
    public Vector3 position;
    public float hour = 6, health, food, water, mind = 50, heat = 75, yaw, zoom = 13;
    public Slot[] slots = new Slot[27];
    public List<Entity> objects = new List<Entity>();
    public Session()
    {
        for (int i = 0; i < slots.Length; i++)
            slots[i] = new Slot();
    }
}

public interface IRepository
{
    T Read<T>(string file);
    void Write<T>(string file, T value);
    bool Exists(string file);
}

public class JsonRepository : IRepository
{
    string PathOf(string name) => Path.Combine(Application.streamingAssetsPath, "Data", name + ".json");
    public bool Exists(string name) => File.Exists(PathOf(name));
    public T Read<T>(string name) => JsonUtility.FromJson<T>(File.ReadAllText(PathOf(name)));
    public void Write<T>(string name, T value)
    {
        string path = PathOf(name);
        File.WriteAllText(path + ".tmp", JsonUtility.ToJson(value, true));
        if (File.Exists(path))
            File.Replace(path + ".tmp", path, null);
        else
            File.Move(path + ".tmp", path);
    }
}
