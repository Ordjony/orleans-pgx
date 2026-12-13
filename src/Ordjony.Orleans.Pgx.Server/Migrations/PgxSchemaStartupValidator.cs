using Orleans;
using Orleans.Runtime;

namespace Ordjony.Orleans.Pgx.Migrations;

internal sealed class PgxSchemaStartupValidator(IPgxOrleansMigrator migrator) : ILifecycleParticipant<ISiloLifecycle>
{
    public void Participate(ISiloLifecycle lifecycle) =>
        lifecycle.Subscribe(nameof(PgxSchemaStartupValidator), ServiceLifecycleStage.RuntimeInitialize, ValidateAsync);

    private async Task ValidateAsync(CancellationToken cancellationToken)
    {
        var pending = await migrator.GetPendingMigrationsAsync(cancellationToken);
        if (pending.Count > 0)
        {
            throw new PgxSchemaNotMigratedException(pending);
        }
    }
}
