namespace Vitreum.Identity;

public interface IVitreumSessionEndHandler
{
    Task SessionEndingAsync(
        Guid sessionId,
        VitreumPrincipal principal,
        CancellationToken cancellationToken = default);
}
