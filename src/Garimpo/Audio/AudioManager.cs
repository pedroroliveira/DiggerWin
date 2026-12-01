using Garimpo.Core.Persistence;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;

namespace Garimpo.Audio;

public enum Sfx
{
    Dig,
    Emerald,
    Streak,
    Gold,
    BagWobble,
    BagFall,
    BagLand,
    BagBreak,
    Shot,
    ShotHit,
    MonsterSpawn,
    MonsterDie,
    MonsterEat,
    MonsterMorph,
    PlayerDie,
    Cherry,
    BonusWarn,
    BonusEnd,
    ExtraLife,
    LevelStart,
    LevelComplete,
    GameOver,
    MenuMove,
    MenuSelect,
    Pause,
}

public enum MusicTrack
{
    None,
    Main,
    Bonus,
}

/// <summary>
/// Efeitos e música carregados pelo pipeline de conteúdo. Se o dispositivo de áudio não existir
/// ou falhar a qualquer momento, o áudio é desativado silenciosamente e o jogo continua.
/// </summary>
public sealed class AudioManager : IDisposable
{
    private static readonly string[] SfxFiles =
    {
        "dig", "emerald", "streak", "gold", "bag_wobble", "bag_fall", "bag_land", "bag_break",
        "shot", "shot_hit", "monster_spawn", "monster_die", "monster_eat", "monster_morph",
        "player_die", "cherry", "bonus_warn", "bonus_end", "extra_life", "level_start",
        "level_complete", "game_over", "menu_move", "menu_select", "pause",
    };

    /// <summary>Intervalo mínimo entre repetições do mesmo efeito (evita "metralhadora" de sons).</summary>
    private static readonly float[] MinInterval = BuildIntervals();

    private readonly SoundEffect?[] _sfx = new SoundEffect?[SfxFiles.Length];
    private readonly float[] _lastPlayed = new float[SfxFiles.Length];
    private SoundEffectInstance? _main;
    private SoundEffectInstance? _bonus;
    private MusicTrack _track;
    private bool _enabled = true;
    private bool _musicPaused;
    private bool _focusPaused;
    private float _musicVolume = 0.6f;
    private float _sfxVolume = 0.8f;
    private float _clock;

    public bool Available { get; private set; }

    public string Status { get; private set; } = "não carregado";

    public bool Enabled => _enabled;

    public void Load(ContentManager content)
    {
        try
        {
            for (int i = 0; i < SfxFiles.Length; i++)
            {
                _sfx[i] = content.Load<SoundEffect>("Sounds/" + SfxFiles[i]);
            }

            _main = content.Load<SoundEffect>("Sounds/music_main").CreateInstance();
            _main.IsLooped = true;
            _bonus = content.Load<SoundEffect>("Sounds/music_bonus").CreateInstance();
            _bonus.IsLooped = true;
            Available = true;
            Status = "ok";
        }
        catch (Exception ex) when (ex is NoAudioHardwareException or ContentLoadException or InstancePlayLimitException
                                       or InvalidOperationException or System.Runtime.InteropServices.COMException
                                       or SharpDX.SharpDXException or IOException)
        {
            Disable("indisponível: " + ex.GetType().Name + " - " + ex.Message);
        }
    }

    public void MarkUnavailable(string reason) => Disable(reason);

    public void Apply(UserSettings settings)
    {
        _enabled = settings.AudioEnabled;
        _musicVolume = settings.MusicVolume / (float)UserSettings.MaxVolume;
        _sfxVolume = settings.SfxVolume / (float)UserSettings.MaxVolume;
        RefreshMusic();
    }

    public void Update(float dt) => _clock += dt;

    public void Play(Sfx sfx, float volume = 1f, float pitch = 0f)
    {
        if (!Available || !_enabled || _sfxVolume <= 0f)
        {
            return;
        }

        int i = (int)sfx;
        if (_clock - _lastPlayed[i] < MinInterval[i])
        {
            return;
        }

        _lastPlayed[i] = _clock;
        try
        {
            _sfx[i]?.Play(Math.Clamp(volume * _sfxVolume, 0f, 1f), Math.Clamp(pitch, -1f, 1f), 0f);
        }
        catch (Exception ex) when (IsAudioFailure(ex))
        {
            Disable("falha durante a reprodução: " + ex.GetType().Name);
        }
    }

    public void SetMusic(MusicTrack track)
    {
        if (track == _track)
        {
            return;
        }

        _track = track;
        RefreshMusic(restart: true);
    }

    /// <summary>Pausa/retoma a música (pausa do jogo).</summary>
    public void PauseMusic(bool paused)
    {
        if (_musicPaused == paused)
        {
            return;
        }

        _musicPaused = paused;
        RefreshMusic();
    }

    /// <summary>Silencia a música enquanto a janela não tem foco.</summary>
    public void SetFocus(bool focused)
    {
        _focusPaused = !focused;
        RefreshMusic();
    }

    public void Dispose()
    {
        Guard(() =>
        {
            _main?.Dispose();
            _bonus?.Dispose();
        });
        _main = null;
        _bonus = null;
    }

    private void RefreshMusic(bool restart = false)
    {
        if (!Available)
        {
            return;
        }

        Guard(() =>
        {
            bool shouldPlay = _enabled && !_musicPaused && !_focusPaused && _musicVolume > 0f;
            UpdateInstance(_main, _track == MusicTrack.Main && shouldPlay, restart);
            UpdateInstance(_bonus, _track == MusicTrack.Bonus && shouldPlay, restart);
        });
    }

    private void UpdateInstance(SoundEffectInstance? inst, bool play, bool restart)
    {
        if (inst is null)
        {
            return;
        }

        inst.Volume = Math.Clamp(_musicVolume * 0.7f, 0f, 1f);
        if (!play)
        {
            if (inst.State == SoundState.Playing)
            {
                bool keepPosition = _track != MusicTrack.None && (_musicPaused || _focusPaused);
                if (keepPosition)
                {
                    inst.Pause();
                }
                else
                {
                    inst.Stop();
                }
            }

            return;
        }

        if (restart && inst.State != SoundState.Stopped)
        {
            inst.Stop();
        }

        if (inst.State == SoundState.Paused)
        {
            inst.Resume();
        }
        else if (inst.State == SoundState.Stopped)
        {
            inst.Play();
        }
    }

    private void Guard(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex) when (IsAudioFailure(ex))
        {
            Disable("falha durante a reprodução: " + ex.GetType().Name);
        }
    }

    private static bool IsAudioFailure(Exception ex) =>
        ex is NoAudioHardwareException or InstancePlayLimitException or InvalidOperationException
            or System.Runtime.InteropServices.COMException or SharpDX.SharpDXException or ObjectDisposedException;

    private void Disable(string reason)
    {
        Available = false;
        Status = reason;
    }

    private static float[] BuildIntervals()
    {
        var a = new float[SfxFiles.Length];
        Array.Fill(a, 0.03f);
        a[(int)Sfx.Dig] = 0.09f;
        a[(int)Sfx.Emerald] = 0.05f;
        a[(int)Sfx.BagWobble] = 0.25f;
        a[(int)Sfx.MonsterSpawn] = 0.2f;
        return a;
    }
}
