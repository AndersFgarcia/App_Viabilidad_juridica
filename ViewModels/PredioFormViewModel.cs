using AppPrediosDemo.Infrastructure;
using AppPrediosDemo.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;


namespace AppPrediosDemo.ViewModels
{
    public sealed class CatalogOption
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public override string ToString() => Nombre;
    }

    public enum ModoFormulario
    {
        Ninguno,   // solo lectura, campos deshabilitados
        Nuevo,     // creando registro, campos habilitados, Guardar ejecuta INSERT
        Edicion    // editando uno existente, campos habilitados, Guardar ejecuta UPDATE
    }

    public sealed record ItemCatalogo(int Codigo, string Nombre);

    public sealed record PredioListado(
        long IdRegistroProceso,          // interno, para cargar el registro
        string IdPostulacion,            // este es el ID que verás en la grilla
        string FMI,
        string? NumeroExpediente,
        string? FuenteProceso,            // Nombre de FuenteProceso
        string? ViabilidadNombre,        // Viabilidad desde ConceptoFinal
        string? CausalNoViabilidadNombre, // CausalNoViabilidad desde ConceptoFinal
        string? AbogadoSustanciador,
        string? AbogadoRevisor,
        DateTime? FechaAsignacionReparto,
        DateTime? FechaEntregaARevisor,
        DateTime? FechaInforme            // Fecha del informe jurídico
    );

    /// <summary>
    /// Excepción lanzada cuando se intenta guardar un registro con un ID que ya existe.
    /// </summary>
    public class DuplicadoIdPostulacionException : Exception
    {
        public DuplicadoIdPostulacionException(string message) : base(message) { }
    }

    public class PredioFormViewModel : ViewModelBase, INotifyDataErrorInfo
    {
        private bool _causalNoViabilidadEnabled = false;
        public bool CausalNoViabilidadEnabled
        {
            get => _causalNoViabilidadEnabled;
            set => Set(ref _causalNoViabilidadEnabled, value);
        }
        // ===== Estado =====
        private Predio? _prevPredio;
        private Predio _predioActual = new();

        private long? _idRegistroActual; // ID del registro que se edita.

        public Predio PredioActual
        {
            get => _predioActual;
            set
            {
                if (Set(ref _predioActual, value))
                {
                    if (_prevPredio is INotifyPropertyChanged oldObs)
                        oldObs.PropertyChanged -= OnPredioChanged;

                    if (_predioActual is INotifyPropertyChanged newObs)
                        newObs.PropertyChanged += OnPredioChanged;

                    _prevPredio = _predioActual;

                    ValidateAll();
                    GuardarCommand.RaiseCanExecuteChanged();
                    UpdateDebug();
                }
            }
        }

        private ModoFormulario _modo = ModoFormulario.Ninguno;
        public ModoFormulario Modo
        {
            get => _modo;
            private set
            {
                if (Set(ref _modo, value))
                {
                    OnPropertyChanged(nameof(PuedeEditarCampos));
                    GuardarCommand.RaiseCanExecuteChanged();
                }
            }
        }

        // Para bindings de IsEnabled / IsReadOnly
        public bool PuedeEditarCampos =>
            Modo == ModoFormulario.Nuevo || Modo == ModoFormulario.Edicion;

        // Habilitar campo Identificación solo si hay tipo de documento seleccionado
        public bool PuedeEditarIdentificacion =>
            PuedeEditarCampos && PredioActual?.IdTipoDocumento.HasValue == true;

        // Mostrar el prefijo del tipo de documento seleccionado (solo informativo)
        public string PrefijoTipoDocumentoSeleccionado
        {
            get
            {
                if (PredioActual is null || !PredioActual.IdTipoDocumento.HasValue)
                    return "";
                
                var tipoDoc = TiposDocumento.FirstOrDefault(t => t.IdTipoDocumento == PredioActual.IdTipoDocumento.Value);
                if (tipoDoc is null || string.IsNullOrWhiteSpace(tipoDoc.PrefijoTipoDocumento))
                    return "";
                
                return $"({tipoDoc.PrefijoTipoDocumento.Trim()})";
            }
        }

        private static string K(string prop) => prop;

        // ===== Logging =====
        /// <summary>
        /// Obtiene la ruta completa del archivo de log de errores
        /// </summary>
        public static string GetRutaArchivoLog()
        {
            return System.IO.Path.Combine(
                AppDomain.CurrentDomain.BaseDirectory,
                "errores.log");
        }

        /// <summary>
        /// Registra un error en el log de la aplicación
        /// </summary>
        private static void LogError(string metodo, string contexto, Exception ex)
        {
            try
            {
                var path = GetRutaArchivoLog();

                var mensaje = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {metodo} - {contexto}: {ex.GetType().Name}: {ex.Message}\r\n" +
                             $"StackTrace: {ex.StackTrace}\r\n" +
                             $"---\r\n";

                System.IO.File.AppendAllText(path, mensaje);
                
                // También escribir en Debug para desarrollo
                Debug.WriteLine($"ERROR [{metodo}]: {contexto} - {ex.Message}");
            }
            catch
            {
                // Si falla el logging, no lanzar excepción para no romper la aplicación
                Debug.WriteLine($"ERROR CRÍTICO: No se pudo escribir en el log. Método: {metodo}, Error: {ex.Message}");
            }
        }

        // Sub-VM
        public MedidasProcesalesViewModel Medidas { get; } = new();

        // ===== Busy =====
        private bool _isBusy;
        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (Set(ref _isBusy, value))
                    GuardarCommand.RaiseCanExecuteChanged();
            }
        }

        // ===== Catálogos =====
        public ObservableCollection<CatalogOption> TipoProcesos { get; } = new();
        public ObservableCollection<CatalogOption> FuentesProceso { get; } = new();
        public ObservableCollection<CatalogOption> EtapasProcesales { get; } = new();

        // Catálogos para ConceptoFinal
        public ObservableCollection<TipoViabilidad> TiposViabilidad { get; private set; } = new();
        public ObservableCollection<TipoNoViabilidad> TiposNoViabilidad { get; private set; } = new();
        
        // Colección filtrada de TiposNoViabilidad (sin opción vacía cuando es obligatorio)
        public IEnumerable<TipoNoViabilidad> TiposNoViabilidadFiltrados
        {
            get
            {
                if (CausalNoViabilidadEnabled)
                {
                    // Cuando es obligatorio, excluir la opción vacía (Id = 0)
                    return TiposNoViabilidad.Where(t => t.IdTipoNoViabilidad != 0);
                }
                else
                {
                    // Cuando no es obligatorio, mostrar todas las opciones incluyendo la vacía
                    return TiposNoViabilidad;
                }
            }
        }

        // Catálogo TipoDocumento
        public ObservableCollection<TipoDocumento> TiposDocumento { get; private set; } = new();

        // ===== Cascada ubicación =====
        public ObservableCollection<ItemCatalogo> Departamentos { get; } = new();
        public ObservableCollection<ItemCatalogo> Municipios { get; } = new();

        private ItemCatalogo? _selectedDepartamento;
        public ItemCatalogo? SelectedDepartamento
        {
            get => _selectedDepartamento;
            set
            {
                if (Set(ref _selectedDepartamento, value))
                {
                    PredioActual.Departamento = value?.Nombre;
                    SelectedMunicipio = null;
                    IdLocalizacionSeleccionada = null;
                    _ = CargarMunicipiosAsync(value);
                    ValidateLocalizacion();
                    GuardarCommand.RaiseCanExecuteChanged();
                    OnPropertyChanged(nameof(DebugInfo));
                }
            }
        }

        private ItemCatalogo? _selectedMunicipio;
        public ItemCatalogo? SelectedMunicipio
        {
            get => _selectedMunicipio;
            set
            {
                if (Set(ref _selectedMunicipio, value))
                {
                    PredioActual.Municipio = value?.Nombre;
                    IdLocalizacionSeleccionada = null;
                    _ = ResolverIdLocalizacionAsync(SelectedDepartamento, value);
                    ValidateLocalizacion();
                    GuardarCommand.RaiseCanExecuteChanged();
                    OnPropertyChanged(nameof(DebugInfo));
                }
            }
        }

        private int? _idLocalizacionSeleccionada;
        public int? IdLocalizacionSeleccionada
        {
            get => _idLocalizacionSeleccionada;
            private set
            {
                if (Set(ref _idLocalizacionSeleccionada, value))
                {
                    GuardarCommand.RaiseCanExecuteChanged();
                    OnPropertyChanged(nameof(DebugInfo));
                }
            }
        }

        // ===== Listas varias =====
        public ObservableCollection<string> OpcionesViabilidad { get; } =
            new() { "Sin definir", "Pendiente", "Viable", "Viabilidad parcial", "No viable" };

        // Catálogos ConceptoFinal
        public ObservableCollection<CatalogOption> TiposInforme { get; } = new();
        public ObservableCollection<CatalogOption> TiposEstadoRevision { get; } = new();

        public ObservableCollection<string> OpcionesEntregaCarpeta { get; } =
            new() { "", "SI", "NO", "PENDIENTE" };

        // ===== Buscador =====
        public ObservableCollection<PredioListado> ResultadosBusqueda { get; } = new();

        private PredioListado? _resultadoSeleccionado;
        public PredioListado? ResultadoSeleccionado
        {
            get => _resultadoSeleccionado;
            set
            {
                if (Set(ref _resultadoSeleccionado, value) && value is not null)
                    _ = CargarPredioDesdeRegistroAsync(value.IdRegistroProceso);
            }
        }

        public string? FiltroId { get => _filtroId; set { Set(ref _filtroId, value); } }
        public string? FiltroFmi { get => _filtroFmi; set { Set(ref _filtroFmi, value); } }
        public string? FiltroExpediente { get => _filtroExpediente; set { Set(ref _filtroExpediente, value); } }
        private string? _filtroId, _filtroFmi, _filtroExpediente;

        private DateTime? _filtroFechaInforme;
        public DateTime? FiltroFechaInforme
        {
            get => _filtroFechaInforme;
            set => Set(ref _filtroFechaInforme, value);
        }

        // ===== Paginación =====
        private const int TamañoPagina = 10; // 10 registros por página
        private int _paginaActual = 1;
        private int _totalRegistros = 0;
        private int _totalPaginas = 0;

        public int PaginaActual
        {
            get => _paginaActual;
            private set
            {
                if (Set(ref _paginaActual, value))
                {
                    OnPropertyChanged(nameof(InfoPaginacion));
                    OnPropertyChanged(nameof(PuedeIrAnterior));
                    OnPropertyChanged(nameof(PuedeIrSiguiente));
                    PaginaAnteriorCommand.RaiseCanExecuteChanged();
                    PaginaSiguienteCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public int TotalRegistros
        {
            get => _totalRegistros;
            private set
            {
                if (Set(ref _totalRegistros, value))
                {
                    _totalPaginas = (int)Math.Ceiling((double)value / TamañoPagina);
                    if (_totalPaginas == 0) _totalPaginas = 1;
                    OnPropertyChanged(nameof(TotalPaginas));
                    OnPropertyChanged(nameof(InfoPaginacion));
                    OnPropertyChanged(nameof(PuedeIrAnterior));
                    OnPropertyChanged(nameof(PuedeIrSiguiente));
                    PaginaAnteriorCommand.RaiseCanExecuteChanged();
                    PaginaSiguienteCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public int TotalPaginas
        {
            get => _totalPaginas;
            private set => Set(ref _totalPaginas, value);
        }

        public string InfoPaginacion => $"Página {PaginaActual} de {TotalPaginas} ({TotalRegistros} registros)";

        public bool PuedeIrAnterior => PaginaActual > 1;
        public bool PuedeIrSiguiente => PaginaActual < TotalPaginas;

        // ===== Comandos =====
        public RelayCommand NuevoCommand { get; }
        public AsyncRelayCommand GuardarCommand { get; }
        public RelayCommand CancelarCommand { get; }
        public AsyncRelayCommand BuscarRegistrosCommand { get; }
        public RelayCommand LimpiarFiltrosCommand { get; }
        public AsyncRelayCommand PaginaAnteriorCommand { get; }
        public AsyncRelayCommand PaginaSiguienteCommand { get; }
        public RelayCommand AbrirReportesCommand { get; }

        // ===== Debug =====
        private string _debugInfo = "";
        public string DebugInfo
        {
            get => _debugInfo;
            private set => Set(ref _debugInfo, value);
        }
        
        private void UpdateDebug()
        {
            var errores = _errors.Count > 0 
                ? string.Join(", ", _errors.Keys) 
                : "ninguno";
            
            DebugInfo =
                $"HasErrors= {HasErrors} ({errores})  |  IdLoc= {(IdLocalizacionSeleccionada?.ToString() ?? "-")}  |  " +
                $"Fuente= {PredioActual.IdFuenteProceso?.ToString() ?? "-"}  |  " +
                $"Tipo= {PredioActual.IdTipoProceso?.ToString() ?? "-"}  |  " +
                $"Etapa= {PredioActual.IdEtapaProcesal?.ToString() ?? "-"}";
        }
        // ===== ctor =====
        public PredioFormViewModel()
        {
            NuevoCommand = new RelayCommand(Nuevo, () => true);
            GuardarCommand = new AsyncRelayCommand(GuardarAsync, PuedeGuardar);
            CancelarCommand = new RelayCommand(Cancelar, () => true);
            BuscarRegistrosCommand = new AsyncRelayCommand(async () => await BuscarAsync(), () => true);
            LimpiarFiltrosCommand = new RelayCommand(LimpiarFiltros, () => true);
            PaginaAnteriorCommand = new AsyncRelayCommand(async () => await IrAPagina(PaginaActual - 1), () => PuedeIrAnterior);
            PaginaSiguienteCommand = new AsyncRelayCommand(async () => await IrAPagina(PaginaActual + 1), () => PuedeIrSiguiente);
            AbrirReportesCommand = new RelayCommand(AbrirReportes, () => true);
            PredioActual = new Predio();

            Modo = ModoFormulario.Ninguno;

            ErrorsChanged += (_, __) => { GuardarCommand.RaiseCanExecuteChanged(); UpdateDebug(); };
            UpdateDebug();

        }
        
        // Llamar desde MainWindow.Loaded
        public async Task InitializeAsync()
        {
            await LoadAsync();
            ValidateAll();
            GuardarCommand.RaiseCanExecuteChanged();
            UpdateDebug();

        }

        // ===== Guardar: requisitos mínimos =====
        private bool PuedeGuardar()
        {
            // Si no estamos en Nuevo o Edición, no se puede guardar
            if (Modo == ModoFormulario.Ninguno)
                return false;

            // CLAVE: si hay cualquier error de validación (borde rojo), NO guardar
            if (HasErrors)
                return false;

            // Requisitos mínimos de negocio
            bool requisitosBasicos =
                // Identificación
                !string.IsNullOrWhiteSpace(PredioActual.ID) &&
                !string.IsNullOrWhiteSpace(PredioActual.FMI) &&

                // Localización
                IdLocalizacionSeleccionada.HasValue &&

                // Área calculada obligatoria
                PredioActual.AreaCalculada.HasValue &&

                // Asignación y revisión obligatorios
                !string.IsNullOrWhiteSpace(PredioActual.AbogadoSustanciadorAsignado) &&
                !string.IsNullOrWhiteSpace(PredioActual.AbogadoRevisorAsignado) &&
                PredioActual.FechaAsignacionReparto.HasValue;

            // NOTA: No validamos Causal de No Viabilidad aquí para permitir que el botón se habilite
            // y así poder mostrar la alerta en GuardarAsync. La validación se hace en GuardarAsync.
            // Esto permite que registros existentes puedan mostrar alertas claras.

            return requisitosBasicos;
        }



        private async Task LoadAsync()
        {
            try
            {
                await CargarCatalogosAsync();
                await CargarDepartamentosAsync();
            }
            catch (SqlException sqlEx)
            {
                string mensaje = "No se pudo conectar a la base de datos.\n\n" +
                               "Verifique:\n" +
                               "1. Que el servidor SQL Server esté accesible\n" +
                               "2. Que la cadena de conexión sea correcta\n" +
                               "3. Que tenga permisos de acceso\n\n" +
                               "Puede configurar la conexión editando el archivo 'connectionstring.txt' en el directorio de la aplicación.\n\n" +
                               $"Error: {sqlEx.Message}";
                MessageBox.Show(mensaje, "Error de Conexión", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (System.Net.Sockets.SocketException)
            {
                string mensaje = "No se pudo conectar al servidor de base de datos.\n\n" +
                               "Verifique que:\n" +
                               "- El servidor esté en ejecución\n" +
                               "- La red esté disponible\n" +
                               "- La dirección del servidor sea correcta\n\n" +
                               "Puede configurar la conexión editando el archivo 'connectionstring.txt' en el directorio de la aplicación.";
                MessageBox.Show(mensaje, "Error de Conexión", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("cadena de conexión"))
            {
                string mensaje = "No se encontró la cadena de conexión.\n\n" +
                               "Cree un archivo 'connectionstring.txt' en el directorio de la aplicación con la siguiente línea:\n\n" +
                               "Server=nombre_servidor;Database=ViabilidadJuridica;User Id=usuario;Password=contraseña;Encrypt=False;TrustServerCertificate=True";
                MessageBox.Show(mensaje, "Configuración Requerida", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                string mensaje = "Error al inicializar la aplicación:\n\n" + ex.Message;
                MessageBox.Show(mensaje, "Error de Inicialización", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ===== Carga Catálogos =====
        private async Task CargarCatalogosAsync()
        {
            await CargarTipoProcesosAsync();
            await CargarFuentesProcesoAsync();
            await CargarEtapasProcesalesAsync();

            await CargarTiposInformeAsync();
            await CargarTiposEstadoRevisionAsync();

            await CargarTiposViabilidadAsync();
            await CargarTiposNoViabilidadAsync();

            await CargarTiposDocumentoAsync();
        }

        private static void Rellenar<T>(ObservableCollection<T> target, IEnumerable<T> data)
        {
            target.Clear();
            foreach (var x in data) target.Add(x);
        }

        // Método auxiliar para agregar opción vacía a colecciones de CatalogOption
        private static void AgregarOpcionVacia(ObservableCollection<CatalogOption> target)
        {
            // Insertar al inicio un elemento con Id = 0 y Nombre vacío para representar "sin selección"
            target.Insert(0, new CatalogOption { Id = 0, Nombre = "" });
        }

        private async Task CargarTipoProcesosAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoProcesos
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoProceso)
                    .Select(x => new CatalogOption { Id = x.IdTipoProceso, Nombre = x.NombreTipoProceso })
                    .ToListAsync();
                Rellenar(TipoProcesos, data);
                AgregarOpcionVacia(TipoProcesos);
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTipoProcesosAsync), "Error al cargar catálogo de tipo proceso", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de proceso.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTipoProcesosAsync), "Error al cargar catálogo de tipo proceso", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de proceso.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarFuentesProcesoAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.FuenteProcesos
                    .AsNoTracking()
                    .OrderBy(x => x.NombreFuenteProceso)
                    .Select(x => new CatalogOption { Id = x.IdFuenteProceso, Nombre = x.NombreFuenteProceso })
                    .ToListAsync();
                Rellenar(FuentesProceso, data);
                AgregarOpcionVacia(FuentesProceso);
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarFuentesProcesoAsync), "Error al cargar catálogo de fuentes de proceso", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de fuentes de proceso.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarFuentesProcesoAsync), "Error al cargar catálogo de fuentes de proceso", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de fuentes de proceso.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarEtapasProcesalesAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.EtapaProcesals
                    .AsNoTracking()
                    .OrderBy(x => x.NombreEtapaProcesal)
                    .Select(x => new CatalogOption { Id = x.IdEtapaProcesal, Nombre = x.NombreEtapaProcesal })
                    .ToListAsync();
                Rellenar(EtapasProcesales, data);
                AgregarOpcionVacia(EtapasProcesales);
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarEtapasProcesalesAsync), "Error al cargar catálogo de etapas procesales", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de etapas procesales.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarEtapasProcesalesAsync), "Error al cargar catálogo de etapas procesales", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de etapas procesales.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // ===== Localización =====
        private async Task CargarDepartamentosAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var raw = await ctx.Localizacions
                    .AsNoTracking()
                    .Select(x => new { x.CodigoDepartamento, x.NombreDepartamento })
                    .Distinct()
                    .OrderBy(x => x.NombreDepartamento)
                    .ToListAsync();

                Departamentos.Clear();
                foreach (var r in raw)
                    Departamentos.Add(new ItemCatalogo(r.CodigoDepartamento, r.NombreDepartamento));

                Municipios.Clear();
                SelectedMunicipio = null;
                IdLocalizacionSeleccionada = null;
                ValidateLocalizacion();
                UpdateDebug();
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarDepartamentosAsync), "Error al cargar catálogo de departamentos", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de departamentos.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarDepartamentosAsync), "Error al cargar catálogo de departamentos", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de departamentos.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarMunicipiosAsync(ItemCatalogo? departamento)
        {
            try
            {
                Municipios.Clear();
                SelectedMunicipio = null;
                IdLocalizacionSeleccionada = null;

                if (departamento is null) { ValidateLocalizacion(); UpdateDebug(); return; }

                using var ctx = new ViabilidadContext();
                var raw = await ctx.Localizacions
                    .AsNoTracking()
                    .Where(x => x.CodigoDepartamento == departamento.Codigo)
                    .Select(x => new { x.CodigoMunicipio, x.NombreMunicipio })
                    .Distinct()
                    .OrderBy(x => x.NombreMunicipio)
                    .ToListAsync();

                foreach (var r in raw)
                    Municipios.Add(new ItemCatalogo(r.CodigoMunicipio, r.NombreMunicipio));

                ValidateLocalizacion();
                UpdateDebug();
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarMunicipiosAsync), $"Error al cargar municipios para departamento {departamento?.Nombre ?? "N/A"}", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de municipios.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarMunicipiosAsync), $"Error al cargar municipios para departamento {departamento?.Nombre ?? "N/A"}", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de municipios.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        private async Task ResolverIdLocalizacionAsync(ItemCatalogo? departamento, ItemCatalogo? municipio)
        {
            try
            {
                IdLocalizacionSeleccionada = null;

                if (departamento is null || municipio is null)
                {
                    ValidateLocalizacion();
                    UpdateDebug();
                    return;
                }

                using var ctx = new ViabilidadContext();
                var loc = await ctx.Localizacions
                    .AsNoTracking()
                    .Where(x => x.CodigoDepartamento == departamento.Codigo &&
                                x.CodigoMunicipio == municipio.Codigo)
                    .OrderBy(x => x.IdLocalizacion)
                    .FirstOrDefaultAsync();

                if (loc is null)
                {
                    MessageBox.Show(
                        "No se encontró una localización con el departamento y municipio seleccionados. " +
                        "Verifique que la información exista en el catálogo.",
                        "Localización no encontrada",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    ValidateLocalizacion();
                    return;
                }

                IdLocalizacionSeleccionada = loc.IdLocalizacion;
                PredioActual.Departamento = loc.NombreDepartamento;
                PredioActual.Municipio = loc.NombreMunicipio;
                ValidateLocalizacion();
                UpdateDebug();
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(ResolverIdLocalizacionAsync), 
                    $"Error al resolver localización para {departamento?.Nombre ?? "N/A"} - {municipio?.Nombre ?? "N/A"}", 
                    sqlEx);
                MessageBox.Show(
                    "No se pudo resolver la localización seleccionada.\n\n" +
                    "Verifique que el departamento y municipio sean correctos.\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al resolver localización",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(ResolverIdLocalizacionAsync), 
                    $"Error al resolver localización para {departamento?.Nombre ?? "N/A"} - {municipio?.Nombre ?? "N/A"}", 
                    ex);
                MessageBox.Show(
                    "Ocurrió un error al resolver la localización.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al resolver localización",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarTiposInformeAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoInformes
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoInforme)
                    .Select(x => new CatalogOption { Id = x.IdTipoInforme, Nombre = x.NombreTipoInforme })
                    .ToListAsync();

                TiposInforme.Clear();
                AgregarOpcionVacia(TiposInforme);
                foreach (var item in data) TiposInforme.Add(item);
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTiposInformeAsync), "Error al cargar catálogo de tipos de informe", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de informe.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTiposInformeAsync), "Error al cargar catálogo de tipos de informe", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de informe.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarTiposEstadoRevisionAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoEstadoRevisions
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoEstadoRevision)
                    .Select(x => new CatalogOption { Id = x.IdTipoEstadoRevision, Nombre = x.NombreTipoEstadoRevision })
                    .ToListAsync();

                TiposEstadoRevision.Clear();
                AgregarOpcionVacia(TiposEstadoRevision);
                foreach (var item in data) TiposEstadoRevision.Add(item);
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTiposEstadoRevisionAsync), "Error al cargar catálogo de tipos de estado de revisión", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de estado de revisión.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTiposEstadoRevisionAsync), "Error al cargar catálogo de tipos de estado de revisión", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de estado de revisión.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // ===== Nuevos métodos de carga de catálogos =====
        private async Task CargarTiposViabilidadAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoViabilidad
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoViabilidad)
                    .ToListAsync();
                TiposViabilidad = new ObservableCollection<TipoViabilidad>();
                // Agregar opción vacía al inicio (Id = 0 representa "sin selección")
                TiposViabilidad.Add(new TipoViabilidad { IdTipoViabilidad = 0, NombreTipoViabilidad = "" });
                foreach (var item in data) TiposViabilidad.Add(item);
                OnPropertyChanged(nameof(TiposViabilidad));
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTiposViabilidadAsync), "Error al cargar catálogo de tipos de viabilidad", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de viabilidad.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTiposViabilidadAsync), "Error al cargar catálogo de tipos de viabilidad", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de viabilidad.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarTiposNoViabilidadAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoNoViabilidad
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoNoViabilidad)
                    .ToListAsync();
                TiposNoViabilidad = new ObservableCollection<TipoNoViabilidad>();
                // Agregar opción vacía al inicio (Id = 0 representa "sin selección")
                TiposNoViabilidad.Add(new TipoNoViabilidad { IdTipoNoViabilidad = 0, NombreTipoNoViabilidad = "" });
                foreach (var item in data) TiposNoViabilidad.Add(item);
                OnPropertyChanged(nameof(TiposNoViabilidad));
                // Notificar también la colección filtrada para que se actualice el ComboBox
                OnPropertyChanged(nameof(TiposNoViabilidadFiltrados));
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTiposNoViabilidadAsync), "Error al cargar catálogo de tipos de no viabilidad", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de no viabilidad.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTiposNoViabilidadAsync), "Error al cargar catálogo de tipos de no viabilidad", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de no viabilidad.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private async Task CargarTiposDocumentoAsync()
        {
            try
            {
                using var ctx = new ViabilidadContext();
                var data = await ctx.TipoDocumentos
                    .AsNoTracking()
                    .OrderBy(x => x.NombreTipoDocumento)
                    .ToListAsync();
                TiposDocumento = new ObservableCollection<TipoDocumento>();
                // Agregar opción vacía al inicio (Id = 0 representa "sin selección")
                TiposDocumento.Add(new TipoDocumento { IdTipoDocumento = 0, NombreTipoDocumento = "" });
                foreach (var item in data) TiposDocumento.Add(item);
                OnPropertyChanged(nameof(TiposDocumento));
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarTiposDocumentoAsync), "Error al cargar catálogo de tipos de documento", sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el catálogo de tipos de documento.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarTiposDocumentoAsync), "Error al cargar catálogo de tipos de documento", ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el catálogo de tipos de documento.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar catálogo",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        // ===== Validación =====
        private readonly Dictionary<string, List<string>> _errors = new();
        public bool HasErrors => _errors.Count > 0;
        public event EventHandler<DataErrorsChangedEventArgs>? ErrorsChanged;
        public IEnumerable GetErrors(string? propertyName)
            => string.IsNullOrEmpty(propertyName) ? Array.Empty<string>() :
               _errors.TryGetValue(propertyName, out var list) ? list : Array.Empty<string>();

        private void AddError(string prop, string message)
        {
            if (!_errors.TryGetValue(prop, out var list)) { list = new List<string>(); _errors[prop] = list; }
            if (!list.Contains(message)) list.Add(message);
            ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(prop));
        }

        private void ClearErrors(string prop)
        {
            if (_errors.Remove(prop))
                ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(prop));
        }

        private void ValidateLocalizacion()
        {
            const string key = nameof(IdLocalizacionSeleccionada);
            ClearErrors(key);
            if (SelectedDepartamento is null)
                AddError(key, "Seleccione un departamento.");
            else if (SelectedMunicipio is null)
                AddError(key, "Seleccione un municipio.");
            else if (!IdLocalizacionSeleccionada.HasValue)
                AddError(key, "No se pudo resolver la localización para los datos seleccionados.");
            GuardarCommand.RaiseCanExecuteChanged();
        }

        public void ValidateAll()
        {
            // ===== RegistroProceso =====
            // ID y FMI (obligatorios)
            ValidateRequiredMaxLen(K(nameof(PredioActual.ID)), PredioActual.ID, FieldLengths.IdPostulacion);
            ValidateRequiredMaxLen(K(nameof(PredioActual.FMI)), PredioActual.FMI, FieldLengths.FMI);
            
            // Campos opcionales de RegistroProceso
            ValidateOptionalMaxLen(K(nameof(PredioActual.NoExpediente)), PredioActual.NoExpediente, FieldLengths.NumeroExpediente);
            ValidateOptionalMaxLen(K(nameof(PredioActual.Dependencia)), PredioActual.Dependencia, FieldLengths.Dependencia);
            ValidateOptionalMaxLen(K(nameof(PredioActual.RadicadoOrfeo)), PredioActual.RadicadoOrfeo, FieldLengths.RadicadoOrfeo);

            // ===== EstudioTerreno =====
            // Campos opcionales de EstudioTerreno
            ValidateOptionalMaxLen(K(nameof(PredioActual.CirculoRegistral)), PredioActual.CirculoRegistral, FieldLengths.CirculoRegistral);
            ValidateOptionalMaxLen(K(nameof(PredioActual.PersonaTitular)), PredioActual.PersonaTitular, FieldLengths.TipoPersonaTitular);
            ValidateOptionalMaxLen(K(nameof(PredioActual.NombrePropietarios)), PredioActual.NombrePropietarios, FieldLengths.NombrePropietario);
            ValidateOptionalMaxLen(K(nameof(PredioActual.ApellidoPropietario)), PredioActual.ApellidoPropietario, FieldLengths.ApellidoPropietario);
            ValidateOptionalMaxLen(K(nameof(PredioActual.AnalisisNaturalezaUltimaTradicion)), PredioActual.AnalisisNaturalezaUltimaTradicion, FieldLengths.NaturalezaJuridica);
            ValidateOptionalMaxLen(K(nameof(PredioActual.TituloOriginario)), PredioActual.TituloOriginario, FieldLengths.AcreditacionPropiedad);

            // Identificación del titular (validación de coherencia tipo-número)
            ValidateIdentificacionSegunPrefijo();

            // Áreas:
            // - Registral: opcional, pero no negativa
            // - Calculada: obligatoria
            ValidateDecimalOptional(K(nameof(PredioActual.AreaRegistral)), PredioActual.AreaRegistral);
            ValidateDecimalReq(K(nameof(PredioActual.AreaCalculada)), PredioActual.AreaCalculada);

            // Catálogos de proceso: ya no obligatorios por regla de negocio nueva
            // (si quieres seguir exigiéndolos, vuelve a activar estas líneas)
            //ValidateCatalogo(K(nameof(PredioActual.IdFuenteProceso)), PredioActual.IdFuenteProceso);
            //ValidateCatalogo(K(nameof(PredioActual.IdTipoProceso)), PredioActual.IdTipoProceso);
            //ValidateCatalogo(K(nameof(PredioActual.IdEtapaProcesal)), PredioActual.IdEtapaProcesal);

            // Localización
            ValidateLocalizacion();

            // ===== ConceptoFinal =====
            // Asignación y revisión: nuevos obligatorios
            ValidateRequiredMaxLen(K(nameof(PredioActual.AbogadoSustanciadorAsignado)), PredioActual.AbogadoSustanciadorAsignado, FieldLengths.AbogadoSustanciadorAsignado);
            ValidateRequiredMaxLen(K(nameof(PredioActual.AbogadoRevisorAsignado)), PredioActual.AbogadoRevisorAsignado, FieldLengths.AbogadoRevisorAsignado);
            ValidateDateReq(K(nameof(PredioActual.FechaAsignacionReparto)), PredioActual.FechaAsignacionReparto);

            // Campos opcionales de ConceptoFinal
            ValidateOptionalMaxLen(K(nameof(PredioActual.EntregoCarpetaSoportes)), PredioActual.EntregoCarpetaSoportes, FieldLengths.EntregoCarpetaSoportes);
            ValidateOptionalMaxLen(K(nameof(PredioActual.EstadoAprobacionCoordinadora)), PredioActual.EstadoAprobacionCoordinadora, FieldLengths.EstadoAprobacionCoordinadora);

            ValidateNumeroReparto();

            // Validación de Causal de No Viabilidad cuando se selecciona "No viable"
            ValidateCausalNoViabilidad();

            // Nota: ConceptoActualDeViabilidadJuridica, InsumosPendientes, ObservacionesRevisor 
            // son varchar(MAX) en BD, por lo que no tienen límite práctico de longitud lógica.

            UpdateDebug();
        }


        private void ValidateRequiredMaxLen(string key, string? value, int maxLen)
        {
            ClearErrors(key);
            if (string.IsNullOrWhiteSpace(value)) { AddError(key, "Campo obligatorio."); return; }
            if (value.Length > maxLen) AddError(key, $"Longitud máxima {maxLen} caracteres.");
        }

        /// <summary>
        /// Valida la longitud máxima de un campo opcional (no obligatorio).
        /// Si el campo está vacío, no genera error. Si tiene valor y excede la longitud máxima, genera error.
        /// </summary>
        private void ValidateOptionalMaxLen(string key, string? value, int maxLen)
        {
            ClearErrors(key);
            if (string.IsNullOrWhiteSpace(value)) return; // Campo opcional, vacío es válido
            if (value.Length > maxLen) AddError(key, $"Longitud máxima {maxLen} caracteres.");
        }

        private void ValidateRegex(string key, string? value, string pattern, string msg)
        {
            ClearErrors(key);

            if (string.IsNullOrWhiteSpace(value))
                return;

            if (!System.Text.RegularExpressions.Regex.IsMatch(value, pattern))
                AddError(key, msg);
        }

        private void ValidateCatalogo(string key, int? value)
        {
            ClearErrors(key);
            if (!value.HasValue || value.Value <= 0) AddError(key, "Seleccione una opción.");
        }

        private void ValidateDecimalReq(string key, decimal? value)
        {
            ClearErrors(key);
            if (value is null) { AddError(key, "Campo obligatorio."); return; }
            if (value < 0) AddError(key, "El valor no puede ser negativo.");
        }
        private void ValidateDecimalOptional(string key, decimal? value)
        {
            ClearErrors(key);
            if (value < 0)
                AddError(key, "El valor no puede ser negativo.");
        }

        private void ValidateRequiredString(string key, string? value)
        {
            ClearErrors(key);
            if (string.IsNullOrWhiteSpace(value))
                AddError(key, "Campo obligatorio.");
        }

        /// <summary>
        /// Valida que un campo obligatorio tenga valor y no exceda la longitud máxima.
        /// </summary>
        private void ValidateRequiredStringMaxLen(string key, string? value, int maxLen)
        {
            ClearErrors(key);
            if (string.IsNullOrWhiteSpace(value))
            {
                AddError(key, "Campo obligatorio.");
                return;
            }
            if (value.Length > maxLen)
                AddError(key, $"Longitud máxima {maxLen} caracteres.");
        }

        private void ValidateDateReq(string key, DateTime? value)
        {
            ClearErrors(key);
            if (!value.HasValue)
                AddError(key, "Campo obligatorio.");
        }
        private void ValidateNumeroReparto()
        {
            string key = K(nameof(PredioActual.NumeroReparto)); // "NumeroReparto"
            ClearErrors(key);

            var v = PredioActual.NumeroReparto;

            // Vacío es válido (campo opcional)
            if (string.IsNullOrWhiteSpace(v))
                return;

            if (!int.TryParse(v, out _))
                AddError(key, "# Reparto debe ser un número entero.");
        }

        private void ValidateCausalNoViabilidad()
        {
            string key = K(nameof(PredioActual.IdTipoNoViabilidad));
            ClearErrors(key);

            // Verificar si se seleccionó "No viable" en Viabilidad
            var tipoViabilidad = TiposViabilidad.FirstOrDefault(v => v.IdTipoViabilidad == PredioActual.IdTipoViabilidad);
            bool esNoViable = tipoViabilidad != null && 
                             tipoViabilidad.NombreTipoViabilidad?.Trim().ToUpper() == "NO VIABLE";

            if (esNoViable)
            {
                // Si es "No viable", la Causal de No Viabilidad es obligatoria
                if (!PredioActual.IdTipoNoViabilidad.HasValue || PredioActual.IdTipoNoViabilidad.Value == 0)
                {
                    AddError(key, "Debe seleccionar una Causal de No Viabilidad cuando la Viabilidad es 'No viable'.");
                }
            }
        }

        private void ValidateIdentificacionSegunPrefijo()
        {
            string keyNumero = K(nameof(PredioActual.NumeroIdentificacion));
            string keyTipo = K(nameof(PredioActual.IdTipoDocumento));
            
            ClearErrors(keyNumero);
            ClearErrors(keyTipo);

            bool tieneNumero = !string.IsNullOrWhiteSpace(PredioActual.NumeroIdentificacion);
            bool tieneTipo = PredioActual.IdTipoDocumento.HasValue && PredioActual.IdTipoDocumento.Value != 0;

            // REGLA: Si uno tiene valor, el otro es obligatorio
            if (tieneTipo && !tieneNumero)
            {
                AddError(keyNumero, "Ingrese el número de identificación.");
                return;
            }

            if (tieneNumero && !tieneTipo)
            {
                AddError(keyTipo, "Seleccione el tipo de documento.");
                AddError(keyNumero, "Primero debe seleccionar el tipo de documento.");
                return;
            }

            // Si ambos están vacíos, es válido (campos opcionales como conjunto)
            if (!tieneNumero && !tieneTipo)
                return;

            // A partir de aquí, ambos tienen valor, validar formato del número
            // El campo Identificacion en BD es bigint, por lo tanto SOLO ACEPTA NÚMEROS
            // El prefijo del catálogo es solo informativo, NO se guarda en la identificación
            if (!System.Text.RegularExpressions.Regex.IsMatch(
                PredioActual.NumeroIdentificacion!,
                @"^\d+$"))
            {
                AddError(keyNumero, "Ingrese solo números.");
            }
        }
        
        private bool ValidarCamposCriticosAntesDeGuardar()
        {
            // La validación de identificación ya se hace en ValidateIdentificacionSegunPrefijo()
            // que se ejecuta automáticamente. Si HasErrors es false, significa que pasó todas
            // las validaciones incluyendo la de identificación.

            // Solo validamos # Reparto aquí (campo numérico especial)
            if (!string.IsNullOrWhiteSpace(PredioActual.NumeroReparto) &&
                !int.TryParse(PredioActual.NumeroReparto, out _))
            {
                MessageBox.Show("# Reparto debe ser un número entero.", "Validación");
                return false;
            }

            return true;
        }


        // ===== Comandos =====
        private Predio _backup = new();
        private void Nuevo()
        {

            PredioActual = new Predio();
            SelectedDepartamento = null;
            SelectedMunicipio = null;
            Municipios.Clear();
            IdLocalizacionSeleccionada = null;
            ResultadosBusqueda.Clear();
            ResultadoSeleccionado = null;
            LimpiarDatosFormulario();    // deja todo en blanco
            Modo = ModoFormulario.Nuevo; // habilita campos

            ValidateAll();
            GuardarCommand.RaiseCanExecuteChanged();
            UpdateDebug();

        }
        private void LimpiarDatosFormulario()
        {
            // 1) Modelo principal: limpia Identificación, Ubicación, Concepto, Asignación, etc.
            PredioActual = new Predio();

            // 2) Cascada de localización (combo de depto/muni)
            SelectedDepartamento = null;
            SelectedMunicipio = null;
            Municipios.Clear();
            IdLocalizacionSeleccionada = null;

            // 3) Medidas procesales (Gravámenes y afectaciones)
            //    Esto deja todos los combos/caixas de esa pestaña en blanco.
            Medidas.LoadFrom(Enumerable.Empty<MedidaProcesal>());

            // 4) Búsqueda / registro actual
            _idRegistroActual = null;
            ResultadoSeleccionado = null;

            // 5) Validación y debug
            _errors.Clear();
            ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(string.Empty));

            ValidateAll();
            GuardarCommand.RaiseCanExecuteChanged();
            UpdateDebug();
        }
        // Limpia TODOS los datos de la pantalla y deja el formulario en solo lectura
        private void ResetDespuesDeGuardar()
        {
            // Modelo principal
            PredioActual = new Predio();

            // Id del registro en edición
            _idRegistroActual = null;

            // Localización y combos en cascada
            SelectedDepartamento = null;
            SelectedMunicipio = null;
            Municipios.Clear();
            IdLocalizacionSeleccionada = null;

            // Medidas procesales (pestaña Gravámenes y afectaciones)
            Medidas.Limpiar();   // método nuevo que vas a crear en el VM de medidas

            // Conceptos / fechas / etc. también quedan en blanco porque PredioActual es nuevo

            // Estado del formulario
            Modo = ModoFormulario.Ninguno;

            // Recalcular validaciones y estado del botón Guardar
            ValidateAll();
            GuardarCommand.RaiseCanExecuteChanged();
            UpdateDebug();
        }

        private async Task GuardarAsync()
        {
            ValidateAll();

            // Bloqueo duro para identificación y # Reparto
            if (!ValidarCamposCriticosAntesDeGuardar())
                return;

            // Validación específica de Causal de No Viabilidad (siempre validar, incluso si el botón está deshabilitado)
            var tipoViabilidad = TiposViabilidad.FirstOrDefault(v => v.IdTipoViabilidad == PredioActual.IdTipoViabilidad);
            bool esNoViable = tipoViabilidad != null && 
                             tipoViabilidad.NombreTipoViabilidad?.Trim().ToUpper() == "NO VIABLE";
            
            if (esNoViable)
            {
                bool causalValida = PredioActual.IdTipoNoViabilidad.HasValue && 
                                   PredioActual.IdTipoNoViabilidad.Value != 0;
                
                if (!causalValida)
                {
                    MessageBox.Show(
                        "Debe seleccionar una Causal de No Viabilidad cuando la Viabilidad es 'No viable'.\n\n" +
                        "Este campo es obligatorio para registros con viabilidad 'No viable'.",
                        "Validación requerida",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }
            }

            // Validación específica de Tipo Documento / Número Identificación
            bool tieneTipoDoc = PredioActual.IdTipoDocumento.HasValue && PredioActual.IdTipoDocumento.Value != 0;
            bool tieneNumero = !string.IsNullOrWhiteSpace(PredioActual.NumeroIdentificacion);
            
            if (tieneTipoDoc && !tieneNumero)
            {
                MessageBox.Show(
                    "Debe ingresar el número de identificación cuando se selecciona un tipo de documento.",
                    "Validación requerida",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }
            
            if (tieneNumero && !tieneTipoDoc)
            {
                MessageBox.Show(
                    "Debe seleccionar el tipo de documento cuando se ingresa un número de identificación.",
                    "Validación requerida",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            if (HasErrors || IdLocalizacionSeleccionada is null)
            {
                MessageBox.Show("Revise los datos obligatorios antes de guardar.");
                return;
            }

            // Validar longitudes de medidas procesales
            var erroresMedidas = Medidas.ValidateLengths();
            if (erroresMedidas.Count > 0)
            {
                var mensaje = "Los siguientes campos de medidas procesales exceden la longitud máxima permitida:\n\n" +
                             string.Join("\n", erroresMedidas) +
                             "\n\nPor favor, corrija estos campos antes de guardar.";
                MessageBox.Show(mensaje, "Validación de longitud", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (Modo == ModoFormulario.Ninguno)
            {
                MessageBox.Show("El formulario no está en modo de Edición o Creación.");
                return;
            }

            try
            {
                IsBusy = true;

                if (Modo == ModoFormulario.Nuevo)
                {
                    await GuardarNuevoAsync();   // INSERT
                    MessageBox.Show("Registro creado correctamente.");
                    ResetDespuesDeGuardar();
                }
                else if (Modo == ModoFormulario.Edicion)
                {
                    await ActualizarAsync();     // UPDATE
                    MessageBox.Show("Registro actualizado correctamente.");
                    ResetDespuesDeGuardar();
                }
            }
            catch (DuplicadoIdPostulacionException dupEx)
            {
                // Error de duplicado detectado por validación previa
                LogError(nameof(GuardarAsync), 
                    $"Intento de guardar registro con ID duplicado (Modo: {Modo})", 
                    dupEx);
                
                MessageBox.Show(
                    dupEx.Message,
                    "ID duplicado",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                // NO mostrar mensaje de éxito, NO limpiar formulario
            }
            catch (DbUpdateException dbEx)
            {
                var innerEx = dbEx.GetBaseException();
                LogError(nameof(GuardarAsync), 
                    $"Error de base de datos al guardar (Modo: {Modo})", 
                    dbEx);
                
                // Mensaje específico según el tipo de error
                string mensajeUsuario = innerEx is SqlException sqlInnerEx
                    ? sqlInnerEx.Number switch
                    {
                        2627 => "Ya existe otro registro con el ID ingresado. No se guardaron los cambios.",
                        547 => "No se puede guardar porque hay datos relacionados que no permiten esta operación.",
                        1205 => "La operación fue interrumpida por otro usuario. Intente nuevamente.",
                        _ => "Error al guardar en la base de datos. Verifique los datos e intente nuevamente."
                    }
                    : "Error al guardar en la base de datos. Verifique los datos e intente nuevamente.";
                
                MessageBox.Show(
                    mensajeUsuario,
                    "Error al guardar",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                // NO mostrar mensaje de éxito, NO limpiar formulario
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(GuardarAsync), 
                    $"Error SQL al guardar (Modo: {Modo})", 
                    sqlEx);
                MessageBox.Show(
                    "Error de conexión con la base de datos.\n\n" +
                    "Verifique que el servidor esté disponible.\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error de conexión",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                LogError(nameof(GuardarAsync), 
                    $"Error no controlado al guardar (Modo: {Modo})", 
                    ex);
                MessageBox.Show(
                    "Ocurrió un error inesperado al guardar.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al guardar",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// Valida si ya existe un registro con el mismo IdPostulacion.
        /// </summary>
        /// <param name="idPostulacion">El ID a validar (PredioActual.ID)</param>
        /// <param name="idRegistroActual">Opcional: ID del registro actual en modo edición (para excluirlo de la validación)</param>
        /// <returns>true si existe un duplicado, false si no existe</returns>
        private async Task<bool> ValidarDuplicadoIdPostulacionAsync(string idPostulacion, long? idRegistroActual = null)
        {
            if (string.IsNullOrWhiteSpace(idPostulacion))
                return false; // Si está vacío, no hay duplicado que validar

            try
            {
                await using var ctx = new ViabilidadContext();
                
                var query = ctx.RegistroProcesos
                    .AsNoTracking()
                    .Where(rp => rp.IdPostulacion == idPostulacion);

                // En modo edición, excluir el registro actual
                if (idRegistroActual.HasValue)
                {
                    query = query.Where(rp => rp.IdRegistroProceso != idRegistroActual.Value);
                }

                bool existeDuplicado = await query.AnyAsync();
                return existeDuplicado;
            }
            catch (Exception ex)
            {
                LogError(nameof(ValidarDuplicadoIdPostulacionAsync), 
                    $"Error al validar duplicado de IdPostulacion: {idPostulacion}", 
                    ex);
                // En caso de error, permitir continuar (no bloquear por error de conexión)
                return false;
            }
        }

        private async Task GuardarNuevoAsync()
        {
            IsBusy = true;
            try
            {
                // Validar duplicados antes de crear el registro
                if (await ValidarDuplicadoIdPostulacionAsync(PredioActual.ID!))
                {
                    throw new DuplicadoIdPostulacionException(
                        "Ya existe otro registro con el ID ingresado. No se guardaron los cambios.");
                }

                var medidas = Medidas.ToEntities(0);

                await using var ctx = new ViabilidadContext();
                await using var tx = await ctx.Database.BeginTransactionAsync();

                // ===== RegistroProceso =====
                var rp = new RegistroProceso
                {
                    IdPostulacion = PredioActual.ID!,
                    FMI = PredioActual.FMI!,
                    NumeroExpediente = PredioActual.NoExpediente,

                    // OPCIONALES: sin .Value
                    IdFuenteProceso = PredioActual.IdFuenteProceso,
                    IdTipoProceso = PredioActual.IdTipoProceso,
                    IdEtapaProcesal = PredioActual.IdEtapaProcesal,

                    RadicadoOrfeo = PredioActual.RadicadoOrfeo,
                    Dependencia = PredioActual.Dependencia
                };
                ctx.RegistroProcesos.Add(rp);
                await ctx.SaveChangesAsync();

                // ===== EstudioTerreno =====
                var et = new EstudioTerreno
                {
                    IdRegistroProceso = rp.IdRegistroProceso,
                    IdLocalizacion = IdLocalizacionSeleccionada!.Value,
                    AreaRegistral = PredioActual.AreaRegistral,        // opcional
                    AreaCalculada = PredioActual.AreaCalculada!.Value, // obligatoria

                    CirculoRegistral = PredioActual.CirculoRegistral,
                    TipoPersonaTitular = PredioActual.PersonaTitular,
                    NombrePropietario = PredioActual.NombrePropietarios,
                    ApellidoPropietario = PredioActual.ApellidoPropietario,
                    Identificacion = string.IsNullOrWhiteSpace(PredioActual.NumeroIdentificacion)
                        ? (long?)null
                        : long.Parse(new string(PredioActual.NumeroIdentificacion.Where(char.IsDigit).ToArray())),
                    IdTipoDocumento = PredioActual.IdTipoDocumento,
                    NaturalezaJuridica = PredioActual.AnalisisNaturalezaUltimaTradicion,
                    AcreditacionPropiedad = PredioActual.TituloOriginario
                };

                ctx.EstudioTerrenos.Add(et);
                await ctx.SaveChangesAsync();

                // ===== Medidas =====
                foreach (var m in medidas)
                {
                    m.IdEstudioTerreno = et.IdEstudioTerreno;
                    ctx.MedidaProcesals.Add(m);
                }
                await ctx.SaveChangesAsync();

                // ===== Concepto previo (si aplica) =====
                if (PredioActual.CuentaConInformeJuridicoPrevio)
                {
                    var cp = new ConceptosPrevio
                    {
                        IdRegistroProceso = rp.IdRegistroProceso,
                        FechaInforme = PredioActual.FechaInformePrevioReportada,
                        Concepto = PredioActual.ConceptoAntiguo
                    };
                    ctx.ConceptosPrevios.Add(cp);
                    await ctx.SaveChangesAsync();
                }

                int? nroReparto = null;
                if (!string.IsNullOrWhiteSpace(PredioActual.NumeroReparto))
                {
                    if (!int.TryParse(PredioActual.NumeroReparto, out var tmp))
                    {
                        MessageBox.Show("El # Reparto debe ser un número entero.", "Validación");
                        await tx.RollbackAsync();
                        return;
                    }
                    nroReparto = tmp;
                }

                // Buscar ConceptoFinal (siempre será null al guardar nuevo, pero usamos la lógica de upsert)
                var cf = await ctx.ConceptoFinals
                    .FirstOrDefaultAsync(c => c.IdRegistroProceso == rp.IdRegistroProceso);

                if (cf is null)
                {
                    cf = new ConceptoFinal { IdRegistroProceso = rp.IdRegistroProceso };
                    ctx.ConceptoFinals.Add(cf);
                }

                // Asignar todos los campos del Concepto Final
                cf.ConceptoActualDeViabilidadJuridica = PredioActual.AnalisisJuridicoFinal;
                cf.FechaInforme = PredioActual.FechaInforme;
                // NOTA: El campo Viabilidad es [NotMapped] y no se guarda en BD, se usa IdTipoViabilidad
                cf.IdTipoInforme = PredioActual.IdTipoInforme.HasValue
                    ? (byte?)PredioActual.IdTipoInforme.Value
                    : null;
                // NOTA: CausalNoViabilidad también es [NotMapped], se usa IdTipoNoViabilidad
                cf.InsumosPendientes = PredioActual.InsumosPendientes;

                // Asignar los nuevos campos de catálogo (estos son los que realmente se guardan)
                cf.IdTipoViabilidad = PredioActual.IdTipoViabilidad;
                cf.IdTipoNoViabilidad = PredioActual.IdTipoNoViabilidad;

                // Reparto/Revisión
                cf.FechaEntregaARevisor = PredioActual.FechaEntregaARevisor;
                cf.AbogadoSustanciadorAsignado = PredioActual.AbogadoSustanciadorAsignado;
                cf.AbogadoRevisorAsignado = PredioActual.AbogadoRevisorAsignado;
                cf.NroReparto = nroReparto;
                cf.FechaAsignacionReparto = PredioActual.FechaAsignacionReparto;
                cf.FechaPlazoEntregaARevisor = PredioActual.FechaPlazoEntregaARevisor;

                // Cierre/Coordinación
                cf.IdTipoEstadoRevision = PredioActual.IdTipoEstadoRevision.HasValue
                    ? (byte?)PredioActual.IdTipoEstadoRevision.Value
                    : null;
                cf.ObservacionesRevisor = PredioActual.ObservacionesRevisor;
                cf.EntregoCarpetaSoportes = string.IsNullOrWhiteSpace(PredioActual.EntregoCarpetaSoportes)
                    ? null
                    : PredioActual.EntregoCarpetaSoportes;
                cf.FechaEnvioACoordinacion = PredioActual.FechaEnvioACoordinacion;
                cf.EstadoAprobacionCoordinadora = PredioActual.EstadoAprobacionCoordinadora;
                cf.FechaRemisionSoportesAGestoraDocumental = PredioActual.FechaRemisionSoportesGestoraDocumental;
                cf.FechaRemisionInformeAGestoraDocumental = PredioActual.FechaRemisionInformeGestoraDocumental;
                cf.FechaCargueInformeJuridicoExpOrfeo = PredioActual.FechaCargueInformeJuridicoEnExpteOrfeo;
                cf.FechaDeCargueDocsYSoportesExpOrfeo = PredioActual.FechaCargueDocumentosYSoportesEnExpdteOrfeo;
                cf.FechaGestionEtapaSit = PredioActual.FechaGestionEtapaSIT;

                await ctx.SaveChangesAsync(); // Guardar el ConceptoFinal
            
                await tx.CommitAsync();

            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task ActualizarAsync()
        {
            if (!_idRegistroActual.HasValue)
            {
                MessageBox.Show("No hay un registro cargado para actualizar.");
                return;
            }

            IsBusy = true;
            try
            {
                var id = _idRegistroActual.Value;
                var medidas = Medidas.ToEntities(0);

                await using var ctx = new ViabilidadContext();
                await using var tx = await ctx.Database.BeginTransactionAsync();

                // ===== RegistroProceso =====
                var rp = await ctx.RegistroProcesos
                    .FirstOrDefaultAsync(x => x.IdRegistroProceso == id);

                if (rp is null)
                {
                    MessageBox.Show("No se encontró el registro a actualizar.");
                    await tx.RollbackAsync();
                    return;
                }

                // Validar duplicados antes de actualizar (excluyendo el registro actual)
                if (await ValidarDuplicadoIdPostulacionAsync(PredioActual.ID!, id))
                {
                    await tx.RollbackAsync();
                    throw new DuplicadoIdPostulacionException(
                        "Ya existe otro registro con el ID ingresado. No se guardaron los cambios.");
                }

                rp.IdPostulacion = PredioActual.ID!;
                rp.FMI = PredioActual.FMI!;
                rp.NumeroExpediente = PredioActual.NoExpediente;

                // OPCIONALES: sin .Value
                rp.IdFuenteProceso = PredioActual.IdFuenteProceso;
                rp.IdTipoProceso = PredioActual.IdTipoProceso;
                rp.IdEtapaProcesal = PredioActual.IdEtapaProcesal;

                rp.RadicadoOrfeo = PredioActual.RadicadoOrfeo;
                rp.Dependencia = PredioActual.Dependencia;


                await ctx.SaveChangesAsync();

                // ===== EstudioTerreno =====
                var et = await ctx.EstudioTerrenos
                    .Where(x => x.IdRegistroProceso == id)
                    .OrderByDescending(x => x.IdEstudioTerreno)
                    .FirstOrDefaultAsync();

                if (et is null)
                {
                    et = new EstudioTerreno { IdRegistroProceso = id };
                    ctx.EstudioTerrenos.Add(et);
                    await ctx.SaveChangesAsync();
                }

                et.IdLocalizacion = IdLocalizacionSeleccionada!.Value;
                et.AreaRegistral = PredioActual.AreaRegistral;        // opcional, sin .Value
                et.AreaCalculada = PredioActual.AreaCalculada!.Value; // obligatoria

                et.CirculoRegistral = PredioActual.CirculoRegistral;
                et.TipoPersonaTitular = PredioActual.PersonaTitular;
                et.NombrePropietario = PredioActual.NombrePropietarios;
                et.ApellidoPropietario = PredioActual.ApellidoPropietario;
                et.Identificacion = string.IsNullOrWhiteSpace(PredioActual.NumeroIdentificacion)
                    ? (long?)null
                    : long.Parse(new string(PredioActual.NumeroIdentificacion.Where(char.IsDigit).ToArray()));
                et.IdTipoDocumento = PredioActual.IdTipoDocumento;
                et.NaturalezaJuridica = PredioActual.AnalisisNaturalezaUltimaTradicion;
                et.AcreditacionPropiedad = PredioActual.TituloOriginario;


                await ctx.SaveChangesAsync();

                // ===== Medidas (reemplazar todas) =====
                var existentes = ctx.MedidaProcesals
                    .Where(m => m.IdEstudioTerreno == et.IdEstudioTerreno);
                ctx.MedidaProcesals.RemoveRange(existentes);
                await ctx.SaveChangesAsync();

                foreach (var m in medidas)
                {
                    m.IdEstudioTerreno = et.IdEstudioTerreno;
                    ctx.MedidaProcesals.Add(m);
                }
                await ctx.SaveChangesAsync();

                // ===== Concepto PREVIO =====
                var cp = await ctx.ConceptosPrevios
                    .FirstOrDefaultAsync(x => x.IdRegistroProceso == id);

                if (PredioActual.CuentaConInformeJuridicoPrevio)
                {
                    if (cp is null)
                    {
                        cp = new ConceptosPrevio { IdRegistroProceso = id };
                        ctx.ConceptosPrevios.Add(cp);
                    }

                    cp.FechaInforme = PredioActual.FechaInformePrevioReportada;
                    cp.Concepto = PredioActual.ConceptoAntiguo;
                }
                else if (cp is not null)
                {
                    ctx.ConceptosPrevios.Remove(cp);
                }

                await ctx.SaveChangesAsync();

                // ===== Concepto FINAL =====
                // Siempre buscar el ConceptoFinal existente (si existe, actualizarlo; si no, crearlo solo si hay datos)
                var cf = await ctx.ConceptoFinals
                    .FirstOrDefaultAsync(c => c.IdRegistroProceso == id);

                // Determinar si hay datos para ConceptoFinal (incluyendo campos de asignación que son obligatorios)
                bool tieneDatosConceptoFinal =
                    !string.IsNullOrWhiteSpace(PredioActual.AnalisisJuridicoFinal) ||
                    PredioActual.FechaInforme.HasValue ||
                    PredioActual.IdTipoViabilidad.HasValue ||
                    PredioActual.IdTipoNoViabilidad.HasValue ||
                    PredioActual.IdTipoInforme.HasValue ||
                    !string.IsNullOrWhiteSpace(PredioActual.InsumosPendientes) ||
                    PredioActual.FechaEntregaARevisor.HasValue ||
                    PredioActual.IdTipoEstadoRevision.HasValue ||
                    !string.IsNullOrWhiteSpace(PredioActual.ObservacionesRevisor) ||
                    !string.IsNullOrWhiteSpace(PredioActual.EntregoCarpetaSoportes) ||
                    PredioActual.FechaEnvioACoordinacion.HasValue ||
                    !string.IsNullOrWhiteSpace(PredioActual.EstadoAprobacionCoordinadora) ||
                    PredioActual.FechaRemisionSoportesGestoraDocumental.HasValue ||
                    PredioActual.FechaRemisionInformeGestoraDocumental.HasValue ||
                    PredioActual.FechaCargueInformeJuridicoEnExpteOrfeo.HasValue ||
                    PredioActual.FechaCargueDocumentosYSoportesEnExpdteOrfeo.HasValue ||
                    PredioActual.FechaGestionEtapaSIT.HasValue ||
                    // Campos de asignación (obligatorios, siempre tienen valor)
                    !string.IsNullOrWhiteSpace(PredioActual.AbogadoSustanciadorAsignado) ||
                    !string.IsNullOrWhiteSpace(PredioActual.AbogadoRevisorAsignado) ||
                    PredioActual.FechaAsignacionReparto.HasValue ||
                    !string.IsNullOrWhiteSpace(PredioActual.NumeroReparto) ||
                    PredioActual.FechaPlazoEntregaARevisor.HasValue;

                // Si existe ConceptoFinal, SIEMPRE actualizarlo (no eliminarlo)
                // Si no existe pero hay datos, crearlo
                if (cf is not null || tieneDatosConceptoFinal)
                {
                    int? nroReparto = null;
                    if (!string.IsNullOrWhiteSpace(PredioActual.NumeroReparto))
                    {
                        if (!int.TryParse(PredioActual.NumeroReparto, out var tmp))
                        {
                            MessageBox.Show("El # Reparto debe ser un número entero.", "Validación");
                            await tx.RollbackAsync();
                            return;
                        }
                        nroReparto = tmp;
                    }

                    if (cf is null)
                    {
                        cf = new ConceptoFinal { IdRegistroProceso = id };
                        ctx.ConceptoFinals.Add(cf);
                    }

                    // Actualizar TODOS los campos del ConceptoFinal (no dejar ninguno sin actualizar)
                    cf.ConceptoActualDeViabilidadJuridica = PredioActual.AnalisisJuridicoFinal;
                    cf.FechaInforme = PredioActual.FechaInforme;
                    // NOTA: El campo Viabilidad es [NotMapped] y no se guarda en BD, se usa IdTipoViabilidad
                    cf.IdTipoInforme = PredioActual.IdTipoInforme.HasValue
                        ? (byte?)PredioActual.IdTipoInforme.Value
                        : null;
                    // NOTA: CausalNoViabilidad también es [NotMapped], se usa IdTipoNoViabilidad
                    cf.InsumosPendientes = PredioActual.InsumosPendientes;

                    // Asignar los nuevos campos de catálogo (estos son los que realmente se guardan)
                    cf.IdTipoViabilidad = PredioActual.IdTipoViabilidad;
                    cf.IdTipoNoViabilidad = PredioActual.IdTipoNoViabilidad;

                    // Campos de asignación (obligatorios)
                    cf.FechaEntregaARevisor = PredioActual.FechaEntregaARevisor;
                    cf.AbogadoSustanciadorAsignado = PredioActual.AbogadoSustanciadorAsignado;
                    cf.AbogadoRevisorAsignado = PredioActual.AbogadoRevisorAsignado;
                    cf.NroReparto = nroReparto;
                    cf.FechaAsignacionReparto = PredioActual.FechaAsignacionReparto;
                    cf.FechaPlazoEntregaARevisor = PredioActual.FechaPlazoEntregaARevisor;

                    // Campos de revisión y coordinación
                    cf.IdTipoEstadoRevision = PredioActual.IdTipoEstadoRevision.HasValue
                        ? (byte?)PredioActual.IdTipoEstadoRevision.Value
                        : null;
                    cf.ObservacionesRevisor = PredioActual.ObservacionesRevisor;

                    cf.EntregoCarpetaSoportes = string.IsNullOrWhiteSpace(PredioActual.EntregoCarpetaSoportes)
                        ? null
                        : PredioActual.EntregoCarpetaSoportes;

                    cf.FechaEnvioACoordinacion = PredioActual.FechaEnvioACoordinacion;
                    cf.EstadoAprobacionCoordinadora = PredioActual.EstadoAprobacionCoordinadora;
                    cf.FechaRemisionSoportesAGestoraDocumental = PredioActual.FechaRemisionSoportesGestoraDocumental;
                    cf.FechaRemisionInformeAGestoraDocumental = PredioActual.FechaRemisionInformeGestoraDocumental;
                    cf.FechaCargueInformeJuridicoExpOrfeo = PredioActual.FechaCargueInformeJuridicoEnExpteOrfeo;
                    cf.FechaDeCargueDocsYSoportesExpOrfeo = PredioActual.FechaCargueDocumentosYSoportesEnExpdteOrfeo;
                    cf.FechaGestionEtapaSit = PredioActual.FechaGestionEtapaSIT;
                }
                // NOTA: Ya no eliminamos ConceptoFinal si no tiene datos, solo lo actualizamos vacío
                // Esto previene la pérdida de datos si el usuario borra campos temporalmente

                await ctx.SaveChangesAsync();
                await tx.CommitAsync();

            }
            finally
            {
                IsBusy = false;
            }
        }
        
        private void Cancelar()
        {
            PredioActual = _backup;
            Modo = ModoFormulario.Ninguno;
        }

        private void AbrirReportes()
        {
            try
            {
                var url = "http://172.23.92.97/reports/report/Reportes_ViabilidadJuridica/Rpt_Procesosrdl";
                var processInfo = new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true,
                    Verb = "open"
                };
                Process.Start(processInfo);
            }
            catch (Exception ex)
            {
                LogError(nameof(AbrirReportes), "Error al abrir el reporte", ex);
                MessageBox.Show(
                    $"Error al abrir el reporte: {ex.Message}\n\n" +
                    "Verifique que el navegador predeterminado esté configurado correctamente.",
                    "Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ===== Buscar y cargar =====
        private async Task BuscarAsync()
        {
            // Resetear a la primera página cuando se hace una nueva búsqueda
            PaginaActual = 1;
            await CargarPaginaAsync();
        }

        private async Task CargarPaginaAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(FiltroId) &&
                    string.IsNullOrWhiteSpace(FiltroFmi) &&
                    string.IsNullOrWhiteSpace(FiltroExpediente) &&
                    !FiltroFechaInforme.HasValue)
                {
                    MessageBox.Show("Ingrese al menos un filtro.");
                    return;
                }

                IsBusy = true;

                using var ctx = new ViabilidadContext();
                
                // Construir la consulta base con filtros
                var q = ctx.RegistroProcesos.AsNoTracking().AsQueryable();

                if (!string.IsNullOrWhiteSpace(FiltroId))
                    q = q.Where(x => x.IdPostulacion.StartsWith(FiltroId));
                if (!string.IsNullOrWhiteSpace(FiltroFmi))
                    q = q.Where(x => x.FMI.StartsWith(FiltroFmi));
                if (!string.IsNullOrWhiteSpace(FiltroExpediente))
                    q = q.Where(x => x.NumeroExpediente != null && x.NumeroExpediente.StartsWith(FiltroExpediente));
                
                // Filtro por Fecha Informe (desde ConceptoFinal)
                if (FiltroFechaInforme.HasValue)
                {
                    var fechaFiltro = FiltroFechaInforme.Value.Date;
                    q = q.Where(x => x.ConceptoFinals.Any(cf => 
                        cf.FechaInforme.HasValue && 
                        cf.FechaInforme.Value.Date == fechaFiltro));
                }

                // Contar el total de registros (consulta eficiente, solo cuenta)
                TotalRegistros = await q.CountAsync();

                if (TotalRegistros == 0)
                {
                    ResultadosBusqueda.Clear();
                    MessageBox.Show("Sin resultados.");
                    return;
                }

                // Asegurar que la página actual sea válida
                if (PaginaActual > TotalPaginas)
                    PaginaActual = TotalPaginas;
                if (PaginaActual < 1)
                    PaginaActual = 1;

                // Calcular el skip basado en la página actual
                int skip = (PaginaActual - 1) * TamañoPagina;

                // Cargar solo los registros de la página actual (consulta eficiente con Skip/Take)
                // Incluir propiedades de navegación necesarias para ConceptoFinal
                var data = await q
                    .Include(x => x.ConceptoFinals)
                        .ThenInclude(cf => cf.IdTipoViabilidadNavigation)
                    .Include(x => x.ConceptoFinals)
                        .ThenInclude(cf => cf.IdTipoNoViabilidadNavigation)
                    .Include(x => x.IdFuenteProcesoNavigation)
                    .OrderByDescending(x => x.IdRegistroProceso)
                    .Skip(skip)
                    .Take(TamañoPagina)
                    .Select(x => new PredioListado(
                        x.IdRegistroProceso,
                        x.IdPostulacion,  // ID que se mostrará

                        x.FMI,
                        x.NumeroExpediente,
                        
                        // Fuente: nombre desde FuenteProceso
                        x.IdFuenteProcesoNavigation != null 
                            ? x.IdFuenteProcesoNavigation.NombreFuenteProceso 
                            : null,
                        
                        // Viabilidad jurídica: desde ConceptoFinal usando la relación de navegación
                        x.ConceptoFinals
                            .Where(cf => cf.IdTipoViabilidadNavigation != null)
                            .Select(cf => cf.IdTipoViabilidadNavigation!.NombreTipoViabilidad)
                            .FirstOrDefault(),
                        
                        // Causal no viabilidad: desde ConceptoFinal usando la relación de navegación
                        x.ConceptoFinals
                            .Where(cf => cf.IdTipoNoViabilidadNavigation != null)
                            .Select(cf => cf.IdTipoNoViabilidadNavigation!.NombreTipoNoViabilidad)
                            .FirstOrDefault(),

                        // desde ConceptoFinal (si existe)
                        x.ConceptoFinals
                            .Select(cf => cf.AbogadoSustanciadorAsignado)
                            .FirstOrDefault(),
                        x.ConceptoFinals
                            .Select(cf => cf.AbogadoRevisorAsignado)
                            .FirstOrDefault(),
                        x.ConceptoFinals
                            .Select(cf => cf.FechaAsignacionReparto)
                            .FirstOrDefault(),
                        x.ConceptoFinals
                            .Select(cf => cf.FechaEntregaARevisor)
                            .FirstOrDefault(),
                        x.ConceptoFinals
                            .Select(cf => cf.FechaInforme)
                            .FirstOrDefault()
                    ))
                    .ToListAsync();

                ResultadosBusqueda.Clear();
                foreach (var r in data) ResultadosBusqueda.Add(r);

                // Actualizar estados de los comandos de paginación
                PaginaAnteriorCommand.RaiseCanExecuteChanged();
                PaginaSiguienteCommand.RaiseCanExecuteChanged();
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarPaginaAsync), "Error al cargar resultados de búsqueda", sqlEx);
                MessageBox.Show(
                    "No se pudo realizar la búsqueda.\n\n" +
                    "Verifique la conexión a la base de datos.\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error en búsqueda",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarPaginaAsync), "Error al cargar resultados de búsqueda", ex);
                MessageBox.Show(
                    "Ocurrió un error al realizar la búsqueda.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error en búsqueda",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private async Task IrAPagina(int nuevaPagina)
        {
            if (nuevaPagina < 1 || nuevaPagina > TotalPaginas)
                return;

            PaginaActual = nuevaPagina;
            await CargarPaginaAsync();
        }

        private async Task CargarPredioDesdeRegistroAsync(long idRegistroProceso)
        {
            try
            {
                using var ctx = new ViabilidadContext();

                var rp = await ctx.RegistroProcesos
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.IdRegistroProceso == idRegistroProceso);

                if (rp is null)
                {
                    MessageBox.Show("No se encontró el registro.");
                    return;
                }

                var et = await ctx.EstudioTerrenos
                    .AsNoTracking()
                    .Where(x => x.IdRegistroProceso == idRegistroProceso)
                    .OrderByDescending(x => x.IdEstudioTerreno)
                    .FirstOrDefaultAsync();

                Localizacion? loc = null;
                if (et is not null)
                {
                    loc = await ctx.Localizacions
                        .AsNoTracking()
                        .FirstOrDefaultAsync(x => x.IdLocalizacion == et.IdLocalizacion);
                }

                // === RegistroProceso -> Predio ===
                PredioActual.ID = rp.IdPostulacion;
                PredioActual.FMI = rp.FMI;
                PredioActual.NoExpediente = rp.NumeroExpediente;
                PredioActual.IdFuenteProceso = rp.IdFuenteProceso;
                PredioActual.IdTipoProceso = rp.IdTipoProceso;
                PredioActual.IdEtapaProcesal = rp.IdEtapaProcesal;
                PredioActual.RadicadoOrfeo = rp.RadicadoOrfeo;
                PredioActual.Dependencia = rp.Dependencia;

                // === EstudioTerreno -> Predio ===
                if (et is not null)
                {
                    PredioActual.AreaRegistral = et.AreaRegistral;
                    PredioActual.AreaCalculada = et.AreaCalculada;
                    PredioActual.CirculoRegistral = et.CirculoRegistral;

                    PredioActual.PersonaTitular = et.TipoPersonaTitular;
                    PredioActual.NombrePropietarios = et.NombrePropietario;
                    PredioActual.ApellidoPropietario = et.ApellidoPropietario;
                    PredioActual.NumeroIdentificacion = et.Identificacion?.ToString();
                    PredioActual.IdTipoDocumento = et.IdTipoDocumento;

                    PredioActual.TituloOriginario = et.AcreditacionPropiedad;
                    PredioActual.AnalisisNaturalezaUltimaTradicion = et.NaturalezaJuridica;

                    var medidas = await ctx.MedidaProcesals
                        .AsNoTracking()
                        .Where(m => m.IdEstudioTerreno == et.IdEstudioTerreno)
                        .ToListAsync();

                    Medidas.LoadFrom(medidas);
                }

                // === Localización en cascada ===
                if (loc is not null)
                {
                    var dep = Departamentos.FirstOrDefault(d => d.Codigo == loc.CodigoDepartamento);
                    SelectedDepartamento = dep;
                    if (dep is not null)
                    {
                        await CargarMunicipiosAsync(dep);
                        var mun = Municipios.FirstOrDefault(m => m.Codigo == loc.CodigoMunicipio);
                        SelectedMunicipio = mun;
                        if (mun is not null)
                            await ResolverIdLocalizacionAsync(dep, mun);
                    }
                }

                // === Concepto PREVIO ===
                var cp = await ctx.ConceptosPrevios
                    .AsNoTracking()
                    .FirstOrDefaultAsync(x => x.IdRegistroProceso == idRegistroProceso);

                if (cp is not null)
                {
                    PredioActual.CuentaConInformeJuridicoPrevio = true;
                    PredioActual.FechaInformePrevioReportada = cp.FechaInforme;
                    PredioActual.ConceptoAntiguo = cp.Concepto;
                }
                else
                {
                    PredioActual.CuentaConInformeJuridicoPrevio = false;
                    PredioActual.FechaInformePrevioReportada = null;
                    PredioActual.ConceptoAntiguo = null;
                }

                // === Concepto FINAL ===
                var cf = await ctx.ConceptoFinals
                    .AsNoTracking()
                    .Include(c => c.IdTipoViabilidadNavigation)
                    .Include(c => c.IdTipoNoViabilidadNavigation)
                    .FirstOrDefaultAsync(x => x.IdRegistroProceso == idRegistroProceso);

                if (cf is not null)
                {
                    PredioActual.AnalisisJuridicoFinal = cf.ConceptoActualDeViabilidadJuridica;
                    PredioActual.FechaInforme = cf.FechaInforme;
                    // Obtener Viabilidad desde la relación de navegación (el campo Viabilidad es [NotMapped])
                    PredioActual.Viabilidad = cf.IdTipoViabilidadNavigation?.NombreTipoViabilidad;

                    PredioActual.IdTipoInforme = cf.IdTipoInforme;
                    // Obtener CausalNoViabilidad desde la relación de navegación (el campo CausalNoViabilidad es [NotMapped])
                    PredioActual.CausalNoViabilidad = cf.IdTipoNoViabilidadNavigation?.NombreTipoNoViabilidad;
                    PredioActual.InsumosPendientes = cf.InsumosPendientes;

                    // Cargar los nuevos campos de catálogo
                    PredioActual.IdTipoViabilidad = cf.IdTipoViabilidad;
                    PredioActual.IdTipoNoViabilidad = cf.IdTipoNoViabilidad;

                    PredioActual.FechaEntregaARevisor = cf.FechaEntregaARevisor;
                    PredioActual.AbogadoSustanciadorAsignado = cf.AbogadoSustanciadorAsignado;
                    PredioActual.AbogadoRevisorAsignado = cf.AbogadoRevisorAsignado;

                    PredioActual.NumeroReparto = cf.NroReparto?.ToString();

                    PredioActual.FechaAsignacionReparto = cf.FechaAsignacionReparto;
                    PredioActual.FechaPlazoEntregaARevisor = cf.FechaPlazoEntregaARevisor;

                    PredioActual.IdTipoEstadoRevision = cf.IdTipoEstadoRevision;
                    PredioActual.ObservacionesRevisor = cf.ObservacionesRevisor;

                    PredioActual.EntregoCarpetaSoportes = cf.EntregoCarpetaSoportes;

                    PredioActual.FechaEnvioACoordinacion = cf.FechaEnvioACoordinacion;
                    PredioActual.EstadoAprobacionCoordinadora = cf.EstadoAprobacionCoordinadora;
                    PredioActual.FechaRemisionSoportesGestoraDocumental = cf.FechaRemisionSoportesAGestoraDocumental;
                    PredioActual.FechaRemisionInformeGestoraDocumental = cf.FechaRemisionInformeAGestoraDocumental;
                    PredioActual.FechaCargueInformeJuridicoEnExpteOrfeo = cf.FechaCargueInformeJuridicoExpOrfeo;
                    PredioActual.FechaCargueDocumentosYSoportesEnExpdteOrfeo = cf.FechaDeCargueDocsYSoportesExpOrfeo;
                    PredioActual.FechaGestionEtapaSIT = cf.FechaGestionEtapaSit;
                }

                _idRegistroActual = idRegistroProceso;
                Modo = ModoFormulario.Edicion;

                // Actualizar el estado de CausalNoViabilidad después de cargar
                ActualizarEstadoCausalNoViabilidad();
                
                ValidateAll();
                GuardarCommand.RaiseCanExecuteChanged();
                UpdateDebug();
            }
            catch (SqlException sqlEx)
            {
                LogError(nameof(CargarPredioDesdeRegistroAsync), 
                    $"Error al cargar registro {idRegistroProceso}", 
                    sqlEx);
                MessageBox.Show(
                    "No se pudo cargar el registro seleccionado.\n\n" +
                    "Verifique la conexión a la base de datos.\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar registro",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                LogError(nameof(CargarPredioDesdeRegistroAsync), 
                    $"Error al cargar registro {idRegistroProceso}", 
                    ex);
                MessageBox.Show(
                    "Ocurrió un error al cargar el registro.\n\n" +
                    "Si el problema persiste, contacte al área de soporte.",
                    "Error al cargar registro",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void LimpiarFiltros()
        {
            FiltroId = null;
            FiltroFmi = null;
            FiltroExpediente = null;
            FiltroFechaInforme = null;
            ResultadosBusqueda.Clear();
            ResultadoSeleccionado = null;
            PaginaActual = 1;
            TotalRegistros = 0;
        }

        // ===== Predio change hook =====
        private void OnPredioChanged(object? s, PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(Predio.IdTipoViabilidad):
                    ActualizarEstadoCausalNoViabilidad();
                    ValidateCausalNoViabilidad();
                    break;
                case nameof(Predio.IdTipoNoViabilidad):
                    ValidateCausalNoViabilidad();
                    break;
                case nameof(Predio.ID):
                    ValidateRequiredMaxLen(K(nameof(PredioActual.ID)), PredioActual.ID, FieldLengths.IdPostulacion);
                    break;
                case nameof(Predio.FMI):
                    ValidateRequiredMaxLen(K(nameof(PredioActual.FMI)), PredioActual.FMI, FieldLengths.FMI);
                    break;
                case nameof(Predio.NoExpediente):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.NoExpediente)), PredioActual.NoExpediente, FieldLengths.NumeroExpediente);
                    break;
                case nameof(Predio.Dependencia):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.Dependencia)), PredioActual.Dependencia, FieldLengths.Dependencia);
                    break;
                case nameof(Predio.RadicadoOrfeo):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.RadicadoOrfeo)), PredioActual.RadicadoOrfeo, FieldLengths.RadicadoOrfeo);
                    break;
                case nameof(Predio.CirculoRegistral):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.CirculoRegistral)), PredioActual.CirculoRegistral, FieldLengths.CirculoRegistral);
                    break;
                case nameof(Predio.PersonaTitular):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.PersonaTitular)), PredioActual.PersonaTitular, FieldLengths.TipoPersonaTitular);
                    break;
                case nameof(Predio.NombrePropietarios):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.NombrePropietarios)), PredioActual.NombrePropietarios, FieldLengths.NombrePropietario);
                    break;
                case nameof(Predio.ApellidoPropietario):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.ApellidoPropietario)), PredioActual.ApellidoPropietario, FieldLengths.ApellidoPropietario);
                    break;
                case nameof(Predio.AnalisisNaturalezaUltimaTradicion):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.AnalisisNaturalezaUltimaTradicion)), PredioActual.AnalisisNaturalezaUltimaTradicion, FieldLengths.NaturalezaJuridica);
                    break;
                case nameof(Predio.TituloOriginario):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.TituloOriginario)), PredioActual.TituloOriginario, FieldLengths.AcreditacionPropiedad);
                    break;
                case nameof(Predio.EntregoCarpetaSoportes):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.EntregoCarpetaSoportes)), PredioActual.EntregoCarpetaSoportes, FieldLengths.EntregoCarpetaSoportes);
                    break;
                case nameof(Predio.EstadoAprobacionCoordinadora):
                    ValidateOptionalMaxLen(K(nameof(PredioActual.EstadoAprobacionCoordinadora)), PredioActual.EstadoAprobacionCoordinadora, FieldLengths.EstadoAprobacionCoordinadora);
                    break;
                case nameof(Predio.AreaRegistral):
                    ValidateDecimalOptional(K(nameof(PredioActual.AreaRegistral)), PredioActual.AreaRegistral);
                    break;
                case nameof(Predio.AreaCalculada):
                    ValidateDecimalReq(K(nameof(PredioActual.AreaCalculada)), PredioActual.AreaCalculada);
                    break;
                case nameof(Predio.NumeroIdentificacion):
                case nameof(Predio.IdTipoDocumento):
                    // Si se limpia el Tipo de Documento (pone en null o 0), limpiar también el número
                    if (e.PropertyName == nameof(Predio.IdTipoDocumento))
                    {
                        bool tipoDocumentoVacio = !PredioActual.IdTipoDocumento.HasValue || PredioActual.IdTipoDocumento.Value == 0;
                        if (tipoDocumentoVacio && !string.IsNullOrWhiteSpace(PredioActual.NumeroIdentificacion))
                        {
                            PredioActual.NumeroIdentificacion = null;
                        }
                    }
                    ValidateIdentificacionSegunPrefijo();
                    OnPropertyChanged(nameof(PuedeEditarIdentificacion));
                    OnPropertyChanged(nameof(PrefijoTipoDocumentoSeleccionado));
                    break;
                case nameof(Predio.AbogadoSustanciadorAsignado):
                    ValidateRequiredMaxLen(
                        K(nameof(PredioActual.AbogadoSustanciadorAsignado)),
                        PredioActual.AbogadoSustanciadorAsignado,
                        FieldLengths.AbogadoSustanciadorAsignado);
                    break;
                case nameof(Predio.AbogadoRevisorAsignado):
                    ValidateRequiredMaxLen(
                        K(nameof(PredioActual.AbogadoRevisorAsignado)),
                        PredioActual.AbogadoRevisorAsignado,
                        FieldLengths.AbogadoRevisorAsignado);
                    break;
                case nameof(Predio.FechaAsignacionReparto):
                    ValidateDateReq(
                        K(nameof(PredioActual.FechaAsignacionReparto)),
                        PredioActual.FechaAsignacionReparto);
                    break;
                case nameof(Predio.NumeroReparto):
                    ValidateNumeroReparto();
                    break;
                default:
                    break;
            }

            GuardarCommand.RaiseCanExecuteChanged();
            UpdateDebug();
        }

        private void ActualizarEstadoCausalNoViabilidad()
        {
            // Buscar el TipoViabilidad seleccionado
            var tipo = TiposViabilidad.FirstOrDefault(v => v.IdTipoViabilidad == PredioActual.IdTipoViabilidad);
            if (tipo != null && tipo.NombreTipoViabilidad?.Trim().ToUpper() == "NO VIABLE")
            {
                CausalNoViabilidadEnabled = true;
                // Si el valor actual es 0 (vacío), limpiarlo para forzar selección
                if (PredioActual.IdTipoNoViabilidad.HasValue && PredioActual.IdTipoNoViabilidad.Value == 0)
                {
                    PredioActual.IdTipoNoViabilidad = null;
                }
            }
            else
            {
                CausalNoViabilidadEnabled = false;
                PredioActual.IdTipoNoViabilidad = null;
            }
            
            // Notificar cambio en la colección filtrada para que el ComboBox se actualice
            OnPropertyChanged(nameof(TiposNoViabilidadFiltrados));
        }

    }
}
