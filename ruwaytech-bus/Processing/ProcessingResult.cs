namespace RuwaytechBus.Processing;

public enum ProcessingOutcome
{
    Recorded,
    Duplicate,
    Rejected,
}

/// <param name="Description">Texto para el registro de la aplicación.</param>
public sealed record ProcessingResult(ProcessingOutcome Outcome, string Description);
