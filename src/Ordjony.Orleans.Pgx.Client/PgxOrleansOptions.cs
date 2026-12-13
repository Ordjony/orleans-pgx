using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Ordjony.Orleans.Pgx;

/// <summary>
/// Connection settings shared by every Ordjony.Orleans.Pgx module.
/// </summary>
public sealed class PgxOrleansOptions
{
    [Required(ErrorMessage = "Ordjony.Orleans.Pgx has no connection: set PgxOrleansOptions.ConnectionString or pass an NpgsqlDataSource.")]
    public string? ConnectionString { get; set; }

    public Action<NpgsqlDataSourceBuilder>? ConfigureDataSource { get; set; }
}

[OptionsValidator]
internal sealed partial class PgxOrleansOptionsValidator : IValidateOptions<PgxOrleansOptions>;
