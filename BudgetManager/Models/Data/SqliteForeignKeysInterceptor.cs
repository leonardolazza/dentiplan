using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BudgetManager.Models.Data
{
    /// <summary>
    /// ID-027: SQLite NO habilita foreign_keys por defecto y EF Core no lo hace.
    /// Sin este pragma, DeleteBehavior.Restrict/Cascade del modelo no se aplican a nivel motor.
    /// Se ejecuta en cada conexion abierta (ConnectionOpened).
    /// </summary>
    public sealed class SqliteForeignKeysInterceptor : DbConnectionInterceptor
    {
        private const string Pragma = "PRAGMA foreign_keys = ON;";

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = Pragma;
            cmd.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = Pragma;
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
