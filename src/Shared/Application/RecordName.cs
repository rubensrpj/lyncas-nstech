namespace Nstech.Shared.Application;

public static class RecordName
{
    public static bool IsValid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 200 && !value.Any(char.IsControl);

    public static ValidationError Invalid() => new(new Dictionary<string, string[]>
        { ["name"] = ["Informe um nome com até 200 caracteres, sem caracteres de controle."] });
}
