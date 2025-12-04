namespace AppPrediosDemo.Models
{
    /// <summary>
    /// Constantes de longitud máxima para campos string que mapean a columnas varchar(n) en la base de datos.
    /// Estas constantes aseguran que las validaciones del ViewModel coincidan exactamente con las longitudes configuradas en el modelo EF y el esquema SQL.
    /// </summary>
    public static class FieldLengths
    {
        // ===== Postulacion.RegistroProceso =====
        public const int IdPostulacion = 30;
        public const int FMI = 100;
        public const int NumeroExpediente = 100;
        public const int Dependencia = 500;  // Corregido: era 10, debe ser 500 según especificación
        public const int RadicadoOrfeo = 50;

        // ===== Postulacion.EstudioTerreno =====
        public const int CirculoRegistral = 100;
        public const int TipoPersonaTitular = 50;
        public const int NombrePropietario = 100;
        public const int ApellidoPropietario = 100;
        public const int NaturalezaJuridica = 100;
        public const int AcreditacionPropiedad = 100;

        // ===== Postulacion.Localizacion =====
        public const int NombreDepartamento = 100;
        public const int NombreMunicipio = 100;
        public const int Tipo = 10;

        // ===== Postulacion.MedidaProcesal =====
        public const int Objeto = 1000;
        public const int Valor = 10;
        public const int Anotacion = 4000;
        public const int TipoClasificacion = 100;

        // ===== AnalisisJuridico.ConceptoFinal =====
        // Nota: Viabilidad es varchar(50) pero está ignorado en el modelo (se usa IdTipoViabilidad)
        public const int EntregoCarpetaSoportes = 10;
        public const int EstadoAprobacionCoordinadora = 100;
        public const int AbogadoSustanciadorAsignado = 1000;
        public const int AbogadoRevisorAsignado = 1000;

        // ===== AnalisisJuridico.ConceptosPrevio =====
        // Concepto es varchar(MAX) - sin límite práctico

        // ===== Catalogo.TipoProceso =====
        public const int NombreTipoProceso = 100;

        // ===== Catalogo.FuenteProceso =====
        public const int NombreFuenteProceso = 100;

        // ===== Catalogo.EtapaProcesal =====
        public const int NombreEtapaProcesal = 100;

        // ===== Catalogo.TipoInforme =====
        public const int NombreTipoInforme = 100;

        // ===== Catalogo.TipoEstadoRevision =====
        public const int NombreTipoEstadoRevision = 100;

        // ===== Catalogo.TipoDocumento =====
        public const int NombreTipoDocumento = 100;
        public const int PrefijoTipoDocumento = 25;

        // ===== Catalogo.TipoViabilidad =====
        public const int NombreTipoViabilidad = 100;

        // ===== Catalogo.TipoNoViabilidad =====
        public const int NombreTipoNoViabilidad = 100;
    }
}

