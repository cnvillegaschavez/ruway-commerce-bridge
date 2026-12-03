using Microsoft.Extensions.Configuration;

namespace RuwaytechBus.Configuration;

/// <summary>
/// Construye la configuración. Cada valor se toma, en este orden, de la variable de entorno,
/// de appsettings.Local.json o de appsettings.json. Si falta, se pide por consola.
/// </summary>
public static class BusSettingsLoader
{
    private const string QueuePrefix = "orders.";

    public static BusSettings Load()
    {
        var file = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Local.json", optional: true)
            .Build()
            .GetSection("Bus");

        var environmentName =
            (ReadOptional("RUWAYTECH_BUS_ENV", file["Environment"]) ?? "qa").ToLowerInvariant();
        var host = ResolveHost(environmentName);

        var queue = ReadOptional("RUWAYTECH_BUS_QUEUE", file["Queue"])
            ?? Prompt("RUWAYTECH_BUS_QUEUE", "Cola exacta (por ejemplo, orders.codigo-empresa)");
        if (!queue.StartsWith(QueuePrefix, StringComparison.Ordinal) || queue.Length == QueuePrefix.Length)
        {
            throw new InvalidOperationException("La cola debe tener el formato orders.<código-de-empresa>.");
        }

        var username = ReadOptional("RUWAYTECH_BUS_USERNAME", file["Username"])
            ?? Prompt("RUWAYTECH_BUS_USERNAME", "Usuario entregado por TI");
        var password = ReadPassword("RUWAYTECH_BUS_PASSWORD", file["Password"]);
        var storePath = ReadOptional("RUWAYTECH_BUS_STORE_PATH", file["StorePath"]) ?? DefaultStorePath();

        return new BusSettings(environmentName, host, queue, username, password, storePath);
    }

    private static string ResolveHost(string environmentName) => environmentName switch
    {
        "qa" => "172.16.11.50",
        "prod" => "172.16.11.51",
        _ => throw new InvalidOperationException("RUWAYTECH_BUS_ENV debe ser 'qa' o 'prod'.")
    };

    private static string DefaultStorePath()
    {
        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            localData = AppContext.BaseDirectory;
        }

        return Path.Combine(localData, "RuwaytechBus", "received-events.db");
    }

    private static string? ReadOptional(string variableName, string? fileValue)
    {
        var value = Environment.GetEnvironmentVariable(variableName);
        if (string.IsNullOrWhiteSpace(value))
        {
            value = fileValue;
        }

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string Prompt(string variableName, string prompt)
    {
        EnsureInteractive(variableName);
        Console.Write($"{prompt}: ");
        var value = Console.ReadLine()?.Trim();

        return string.IsNullOrEmpty(value)
            ? throw new InvalidOperationException($"El valor de {variableName} es obligatorio.")
            : value;
    }

    private static string ReadPassword(string variableName, string? fileValue)
    {
        // La contraseña no se recorta: los espacios pueden ser parte de ella.
        var password = Environment.GetEnvironmentVariable(variableName);
        if (string.IsNullOrEmpty(password))
        {
            password = fileValue;
        }

        if (!string.IsNullOrEmpty(password))
        {
            return password;
        }

        EnsureInteractive(variableName);
        Console.Write("Contraseña entregada por TI (no se mostrará): ");
        password = ReadHiddenLine();

        return password.Length == 0
            ? throw new InvalidOperationException("La contraseña es obligatoria.")
            : password;
    }

    private static void EnsureInteractive(string variableName)
    {
        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException($"Define {variableName} antes de ejecutar la aplicación.");
        }
    }

    private static string ReadHiddenLine()
    {
        var value = new System.Text.StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0)
                {
                    value.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }
    }
}
