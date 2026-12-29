using System;

// Views return user intent. Each controller only receives the operations its screen needs.
public interface IGameScreen { void Tick(); }
public enum MenuChoice { None, Play, Load, Options, Exit }
public enum PauseChoice { None, Sound, Save, Load, Map, Resume }
public enum DefeatChoice { None, Load, Restart }
public enum FormChoice { None, Back, Apply }

public sealed class MenuScreen : IGameScreen
{
    readonly Func<MenuChoice> draw;
    readonly Action openMap, load, options, quit;
    public MenuScreen(Func<MenuChoice> draw, Action openMap, Action load, Action options, Action quit)
    {
        this.draw = draw;
        this.openMap = openMap;
        this.load = load;
        this.options = options;
        this.quit = quit;
    }

    public void Tick()
    {
        switch (draw())
        {
            case MenuChoice.Play: openMap(); break;
            case MenuChoice.Load: load(); break;
            case MenuChoice.Options: options(); break;
            case MenuChoice.Exit: quit(); break;
        }
    }
}

public sealed class PauseScreen : IGameScreen
{
    readonly Func<PauseChoice> draw;
    readonly Action sound, save, load, openMap, resume;
    public PauseScreen(Func<PauseChoice> draw, Action sound, Action save, Action load, Action openMap, Action resume)
    {
        this.draw = draw;
        this.sound = sound;
        this.save = save;
        this.load = load;
        this.openMap = openMap;
        this.resume = resume;
    }

    public void Tick()
    {
        switch (draw())
        {
            case PauseChoice.Sound: sound(); break;
            case PauseChoice.Save: save(); break;
            case PauseChoice.Load: load(); break;
            case PauseChoice.Map: openMap(); break;
            case PauseChoice.Resume: resume(); break;
        }
    }
}

public sealed class DefeatScreen : IGameScreen
{
    readonly Func<DefeatChoice> draw;
    readonly Action load, restart;
    public DefeatScreen(Func<DefeatChoice> draw, Action load, Action restart)
    {
        this.draw = draw;
        this.load = load;
        this.restart = restart;
    }

    public void Tick()
    {
        switch (draw())
        {
            case DefeatChoice.Load: load(); break;
            case DefeatChoice.Restart: restart(); break;
        }
    }
}

// Both forms edit a draft. Leaving a form without Apply must discard changes.
public abstract class SettingsForm : IGameScreen
{
    readonly Func<Settings, FormChoice> draw;
    readonly Action back;
    readonly Action<Settings> commit;
    Settings draft;

    protected SettingsForm(Func<Settings, FormChoice> draw, Action back, Action<Settings> commit)
    {
        this.draw = draw;
        this.back = back;
        this.commit = commit;
    }

    public void Open(Settings current) => draft = current.Copy();
    public void Tick()
    {
        switch (draw(draft))
        {
            case FormChoice.Back: back(); break;
            case FormChoice.Apply:
                commit(draft);
                AfterApply();
                break;
        }
    }
    protected abstract void AfterApply();
}

public sealed class SettingsScreen : SettingsForm
{
    readonly Action applyDisplay, close;
    public SettingsScreen(Func<Settings, FormChoice> draw, Action close, Action<Settings> commit, Action applyDisplay)
        : base(draw, close, commit)
    {
        this.close = close;
        this.applyDisplay = applyDisplay;
    }

    protected override void AfterApply()
    {
        applyDisplay();
        close();
    }
}

public sealed class MapScreen : SettingsForm
{
    readonly Action generate;
    public MapScreen(Func<Settings, FormChoice> draw, Action close, Action<Settings> commit, Action generate)
        : base(draw, close, commit) => this.generate = generate;

    protected override void AfterApply() => generate();
}
