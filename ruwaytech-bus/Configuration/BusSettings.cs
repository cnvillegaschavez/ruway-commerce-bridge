namespace RuwaytechBus.Configuration;

/// <summary>Datos necesarios para conectarse al bus y guardar lo recibido.</summary>
public sealed record BusSettings(
    string EnvironmentName,
    string Host,
    string Queue,
    string Username,
    string Password,
    string StorePath)
{
    public const int Port = 5672;
    public const string VirtualHost = "ecommerce";

    /// <summary>Quita las credenciales de un texto antes de mostrarlo.</summary>
    public string Redact(string text)
    {
        foreach (var secret in new[] { Password, Username })
        {
            if (!string.IsNullOrEmpty(secret))
            {
                text = text.Replace(secret, "[oculto]", StringComparison.Ordinal);
            }
        }

        return text;
    }

    // Evita que la contraseña aparezca si alguien imprime la configuración.
    public override string ToString() => $"{EnvironmentName} · {Host}:{Port} · {Queue}";
}
