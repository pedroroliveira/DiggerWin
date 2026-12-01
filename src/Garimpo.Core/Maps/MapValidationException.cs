namespace Garimpo.Core.Maps;

/// <summary>Um ou mais erros encontrados ao ler/validar arquivos de mapa.</summary>
public sealed class MapValidationException : Exception
{
    public MapValidationException(IReadOnlyList<string> errors)
        : base(BuildMessage(errors))
    {
        Errors = errors;
    }

    public IReadOnlyList<string> Errors { get; }

    private static string BuildMessage(IReadOnlyList<string> errors) =>
        "Mapa inválido:" + Environment.NewLine + string.Join(Environment.NewLine, errors.Select(e => " - " + e));
}
