namespace BudgetManager.Models.Data
{
    /// <summary>
    /// Configuración central de la base de datos SQL Server.
    /// </summary>
    public static class DatabaseConfig
    {
        /// <summary>
        /// Cadena de conexión predeterminada para SQL Server LocalDB.
        /// </summary>
        public static string ConnectionString { get; set; } = @"Server=.\SQLEXPRESS;Database=BudgetManagerDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }
}
