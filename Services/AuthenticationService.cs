using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace AppPrediosDemo.Services
{
    public class AuthenticationService
    {
        public static bool ValidateCredentials(string usuario, string contraseña)
        {
            string? connectionString = ConnectionStringService.GetConnectionString();
            
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new Exception("No se pudo obtener la cadena de conexión a la base de datos.");
            }

            try
            {
                using (SqlConnection connection = new SqlConnection(connectionString))
                {
                    connection.Open();

                    string query = @"
                        SELECT COUNT(*) as ValidUser
                        FROM ViabilidadJuridica.dbo.Usuarios
                        WHERE LoginUsuario = @Usuario
                          AND PasswordUsuario = @Contraseña
                          AND Activo = 1
                          AND FechaInicioVigencia <= GETDATE()
                          AND (FechaFinVigencia IS NULL OR FechaFinVigencia >= GETDATE())";

                    using (SqlCommand command = new SqlCommand(query, connection))
                    {
                        command.Parameters.AddWithValue("@Usuario", usuario ?? string.Empty);
                        command.Parameters.AddWithValue("@Contraseña", contraseña ?? string.Empty);

                        object? result = command.ExecuteScalar();
                        
                        if (result != null && int.TryParse(result.ToString(), out int count))
                        {
                            return count > 0;
                        }

                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al validar credenciales: {ex.Message}", ex);
            }
        }
    }
}
