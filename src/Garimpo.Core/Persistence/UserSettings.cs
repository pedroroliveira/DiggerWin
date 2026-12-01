namespace Garimpo.Core.Persistence;

/// <summary>Preferências de áudio e apresentação gravadas entre sessões.</summary>
public sealed class UserSettings
{
    public const int MaxVolume = 10;
    public const int MinWindowScale = 1;
    public const int MaxWindowScale = 8;

    public bool AudioEnabled { get; set; } = true;

    /// <summary>0..10</summary>
    public int MusicVolume { get; set; } = 6;

    /// <summary>0..10</summary>
    public int SfxVolume { get; set; } = 8;

    public bool Fullscreen { get; set; }

    /// <summary>Escala inteira da janela (320×200 × escala).</summary>
    public int WindowScale { get; set; } = 3;

    public bool ShowFps { get; set; }

    /// <summary>Corrige valores fora da faixa (arquivo editado à mão ou corrompido).</summary>
    public UserSettings Sanitize()
    {
        MusicVolume = Math.Clamp(MusicVolume, 0, MaxVolume);
        SfxVolume = Math.Clamp(SfxVolume, 0, MaxVolume);
        WindowScale = Math.Clamp(WindowScale, MinWindowScale, MaxWindowScale);
        return this;
    }
}
