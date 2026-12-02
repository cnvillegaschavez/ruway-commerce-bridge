using System.Text;

namespace RuwaytechBus;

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

    public static BusSettings Load()
    {
        var environmentName = Environment.GetEnvironmentVariable("RUWAYTECH_BUS_ENV")?
            .Trim()
            .ToLowerInvariant();
        environmentName = string.IsNullOrWhiteSpace(environmentName) ? "qa" : environmentName;

        var host = environmentName switch
        {
            "qa" => "172.16.11.50",
            "prod" => "172.16.11.51",
            _ => throw new InvalidOperationException(
                "RUWAYTECH_BUS_ENV debe ser 'qa' o 'prod'.")
        };

        var queue = ReadRequiredValue(
            "RUWAYTECH_BUS_QUEUE",
            "Cola exacta (por ejemplo, orders.codigo-empresa)");
        if (!queue.StartsWith("orders.", StringComparison.Ordinal) || queue.Length <= "orders.".Length)
        {
            throw new InvalidOperationException(
                "La cola debe tener el formato orders.<código-de-empresa>.");
        }

        var username = ReadRequiredValue("RUWAYTECH_BUS_USERNAME", "Usuario entregado por TI");
        var password = ReadPassword();

        var localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localData))
        {
            localData = AppContext.BaseDirectory;
        }

        var defaultStorePath = Path.Combine(localData, "RuwaytechBus", "received-events.db");
        var storePath = Environment.GetEnvironmentVariable("RUWAYTECH_BUS_STORE_PATH");
        storePath = string.IsNullOrWhiteSpace(storePath) ? defaultStorePath : storePath.Trim();

        return new BusSettings(environmentName, host, queue, username, password, storePath);
    }

    private static string ReadRequiredValue(string variableName, string prompt)
    {
        var value = Environment.GetEnvironmentVariable(variableName);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value.Trim();
        }

        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException(
                $"Define {variableName} antes de ejecutar la aplicación.");
        }

        Console.Write($"{prompt}: ");
        value = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException($"El valor de {variableName} es obligatorio.");
        }

        return value.Trim();
    }

    private static string ReadPassword()
    {
        var password = Environment.GetEnvironmentVariable("RUWAYTECH_BUS_PASSWORD");
        if (!string.IsNullOrEmpty(password))
        {
            return password;
        }

        if (Console.IsInputRedirected)
        {
            throw new InvalidOperationException(
                "Define RUWAYTECH_BUS_PASSWORD o ejecuta la aplicación en una consola interactiva.");
        }

        Console.Write("Contraseña entregada por TI (no se mostrará): ");
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                break;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0)
                {
                    value.Length--;
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                value.Append(key.KeyChar);
            }
        }

        if (value.Length == 0)
        {
            throw new InvalidOperationException("La contraseña es obligatoria.");
        }

        return value.ToString();
    }
}