using System.Data.Common;
using DocMind.Application.Tenancy;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DocMind.Infrastructure.Persistence;

/// <summary>
/// Antes de cada comando SQL, define a variável de sessão <c>app.tenant_id</c>
/// no Postgres, que é consumida pelas políticas de Row Level Security
/// (AUTZ-02 / AUTZ-03). Requisições sem tenant autenticado não tocam em dados
/// de tenant — o interceptor mantém a sessão limpa.
///
/// Uso de <c>SET LOCAL</c> garante escopo apenas da transação corrente; para
/// comandos fora de transação, <c>set_config(..., false)</c> atua no escopo da
/// sessão e é limpo ao devolver o connection ao pool.
/// </summary>
internal sealed class TenantSessionInterceptor : DbCommandInterceptor
{
    private readonly ICurrentTenant _currentTenant;

    public TenantSessionInterceptor(ICurrentTenant currentTenant)
    {
        _currentTenant = currentTenant;
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        await SetTenantAsync(command.Connection, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        await SetTenantAsync(command.Connection, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default
    )
    {
        await SetTenantAsync(command.Connection, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private async Task SetTenantAsync(DbConnection? connection, CancellationToken ct)
    {
        if (connection is null)
        {
            return;
        }

        var tenant = _currentTenant.TenantId;
        await using var cmd = connection.CreateCommand();
        cmd.CommandText =
            tenant is null
                // false = afeta apenas a sessão; limpa ao retornar o conn ao pool
                ? "SELECT set_config('app.tenant_id', '', false)"
                : "SELECT set_config('app.tenant_id', @tenant, false)";

        if (tenant is not null)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = "@tenant";
            p.Value = tenant.Value.Value.ToString();
            cmd.Parameters.Add(p);
        }

        await cmd.ExecuteScalarAsync(ct).ConfigureAwait(false);
    }
}
