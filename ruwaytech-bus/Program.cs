using RuwaytechBus.Configuration;
using RuwaytechBus.Messaging;
using RuwaytechBus.Processing;
using RuwaytechBus.Storage;

// Punto de entrada: solo crea las piezas, las conecta y arranca la escucha.
using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    shutdown.Cancel();
};

try
{
    var settings = BusSettingsLoader.Load();
    await using var store = await SqliteEventStore.OpenAsync(settings.StorePath, shutdown.Token);

    // Para guardar en tu propio sistema, reemplaza "store" por tu implementación
    // de IOrderEventStore e IRejectedMessageStore.
    var processor = new OrderMessageProcessor(store, store);
    var deliveryHandler = new OrderDeliveryHandler(processor, settings);
    var listener = new RabbitMqOrderListener(settings, deliveryHandler);

    Console.WriteLine(
        $"Ambiente {settings.EnvironmentName.ToUpperInvariant()} · {settings.Host}:{BusSettings.Port} · {settings.Queue}");
    await listener.RunAsync(shutdown.Token);
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
}
catch (Exception exception)
{
    Console.Error.WriteLine($"No se pudo iniciar: {exception.Message}");
    return 1;
}

Console.WriteLine("Aplicación detenida.");
return 0;
