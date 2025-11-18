using System.Windows;
using System.Windows.Input;
using AppPrediosDemo.Services;

namespace AppPrediosDemo.Views
{
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private void IniciarSesion_Click(object sender, RoutedEventArgs e)
        {
            ValidarCredenciales();
        }

        private void TextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
                ValidarCredenciales();
                e.Handled = true;
            }
        }

        private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Return)
            {
                ValidarCredenciales();
                e.Handled = true;
            }
        }

        private void ValidarCredenciales()
        {
            string usuario = UsuarioTextBox.Text.Trim();
            string contraseña = ContraseñaPasswordBox.Password;

            // Validar que los campos no estén vacíos
            if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(contraseña))
            {
                MostrarError("Por favor ingresa usuario y contraseña.");
                return;
            }

            try
            {
                // Validar credenciales contra la base de datos
                if (AuthenticationService.ValidateCredentials(usuario, contraseña))
                {
                    // Credenciales válidas, abrir la ventana principal
                    MainWindow mainWindow = new MainWindow();
                    mainWindow.Show();
                    
                    // Cierra la ventana de login
                    this.Close();
                }
                else
                {
                    // Credenciales inválidas
                    MostrarError("Usuario o contraseña incorrectos o usuario sin vigencia activa");
                    LimpiarCampos();
                }
            }
            catch (Exception ex)
            {
                MostrarError($"Error al validar credenciales: {ex.Message}");
            }
        }

        private void MostrarError(string mensaje)
        {
            ErrorMessage.Text = mensaje;
            ErrorMessage.Visibility = Visibility.Visible;
        }

        private void LimpiarCampos()
        {
            ContraseñaPasswordBox.Clear();
            UsuarioTextBox.Focus();
        }
    }
}
