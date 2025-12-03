using System;
using System.Diagnostics;
using System.IO;
using System.Configuration;

namespace AppPrediosDemo.Services
{
    public static class ConnectionStringService
    {
        private const string ConnectionStringFileName = "connectionstring.txt";

        /// <summary>
        /// Registra un error en el log de la aplicación
        /// </summary>
        private static void LogError(string metodo, string contexto, Exception ex)
        {
            try
            {
                var path = Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory,
                    "errores.log");

                var mensaje = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {metodo} - {contexto}: {ex.GetType().Name}: {ex.Message}\r\n" +
                             $"StackTrace: {ex.StackTrace}\r\n" +
                             $"---\r\n";

                File.AppendAllText(path, mensaje);
                Debug.WriteLine($"ERROR [{metodo}]: {contexto} - {ex.Message}");
            }
            catch
            {
                // Si falla el logging, no lanzar excepción
                Debug.WriteLine($"ERROR CRÍTICO: No se pudo escribir en el log. Método: {metodo}");
            }
        }

        public static string? GetConnectionString()
        {
            string? connectionString = null;

            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConnectionStringFileName);
            
            if (File.Exists(filePath))
            {
                try
                {
                    connectionString = File.ReadAllText(filePath).Trim();
                    if (!string.IsNullOrWhiteSpace(connectionString))
                        return connectionString;
                }
                catch (UnauthorizedAccessException ex)
                {
                    LogError(nameof(GetConnectionString), "Error de permisos al leer archivo connectionstring.txt", ex);
                    // Continuar para intentar leer de App.config
                }
                catch (IOException ex)
                {
                    LogError(nameof(GetConnectionString), "Error de E/S al leer archivo connectionstring.txt", ex);
                    // Continuar para intentar leer de App.config
                }
                catch (Exception ex)
                {
                    LogError(nameof(GetConnectionString), "Error inesperado al leer archivo connectionstring.txt", ex);
                    // Continuar para intentar leer de App.config
                }
            }

            try
            {
                var cs = ConfigurationManager.ConnectionStrings["ViabilidadJuridica"]?.ConnectionString;
                if (!string.IsNullOrWhiteSpace(cs))
                    return cs;
            }
            catch (ConfigurationErrorsException ex)
            {
                LogError(nameof(GetConnectionString), "Error al leer configuración de App.config", ex);
                // Retornar null si no se puede leer
            }
            catch (Exception ex)
            {
                LogError(nameof(GetConnectionString), "Error inesperado al leer App.config", ex);
                // Retornar null si no se puede leer
            }

            return null;
        }

        public static void SaveConnectionString(string connectionString)
        {
            try
            {
                string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ConnectionStringFileName);
                File.WriteAllText(filePath, connectionString);
            }
            catch (UnauthorizedAccessException ex)
            {
                LogError(nameof(SaveConnectionString), "Error de permisos al guardar connectionstring.txt", ex);
                throw new InvalidOperationException("No se tienen permisos para guardar el archivo de configuración.", ex);
            }
            catch (IOException ex)
            {
                LogError(nameof(SaveConnectionString), "Error de E/S al guardar connectionstring.txt", ex);
                throw new InvalidOperationException("Error al escribir el archivo de configuración.", ex);
            }
            catch (Exception ex)
            {
                LogError(nameof(SaveConnectionString), "Error inesperado al guardar connectionstring.txt", ex);
                throw;
            }
        }

        public static bool TestConnection(string? connectionString = null)
        {
            try
            {
                using var ctx = new Models.ViabilidadContext();
                return ctx.Database.CanConnect();
            }
            catch (Exception ex)
            {
                LogError(nameof(TestConnection), "Error al probar conexión a base de datos", ex);
                return false;
            }
        }
    }
}

