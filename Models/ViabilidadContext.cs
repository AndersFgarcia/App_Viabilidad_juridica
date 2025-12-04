using AppPrediosDemo.Models;
using AppPrediosDemo.Services;
using Microsoft.EntityFrameworkCore;
using System;

namespace AppPrediosDemo.Models
{
    public partial class ViabilidadContext : DbContext
    {
        public virtual DbSet<TipoViabilidad> TipoViabilidad { get; set; } = null!;
        public virtual DbSet<TipoNoViabilidad> TipoNoViabilidad { get; set; } = null!;

        public ViabilidadContext() { }
        public ViabilidadContext(DbContextOptions<ViabilidadContext> options) : base(options) { }

        public virtual DbSet<ConceptosPrevio> ConceptosPrevios { get; set; }
        public virtual DbSet<EstudioTerreno> EstudioTerrenos { get; set; }
        public virtual DbSet<EtapaProcesal> EtapaProcesals { get; set; }
        public virtual DbSet<FuenteProceso> FuenteProcesos { get; set; }
        public virtual DbSet<Localizacion> Localizacions { get; set; }
        public virtual DbSet<MedidaProcesal> MedidaProcesals { get; set; }
        public virtual DbSet<RegistroProceso> RegistroProcesos { get; set; }
        public virtual DbSet<TipoProceso> TipoProcesos { get; set; }

        public virtual DbSet<ConceptoFinal> ConceptoFinals { get; set; } = null!;
        public virtual DbSet<TipoEstadoRevision> TipoEstadoRevisions { get; set; } = null!;
        public virtual DbSet<TipoInforme> TipoInformes { get; set; } = null!;
        public virtual DbSet<TipoDocumento> TipoDocumentos { get; set; } = null!;

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            if (!optionsBuilder.IsConfigured)
            {
                var cs = ConnectionStringService.GetConnectionString();
                if (string.IsNullOrWhiteSpace(cs))
                    throw new InvalidOperationException("No se encontró la cadena de conexión. Verifique el archivo 'connectionstring.txt' o 'App.config'.");
                optionsBuilder.UseSqlServer(cs);
            }
        }

        protected override void OnModelCreating(ModelBuilder mb)
        {
            // ===== Catálogo: TipoViabilidad =====
            mb.Entity<TipoViabilidad>(e =>
            {
                e.ToTable("TipoViabilidad", "Catalogo");
                e.HasKey(x => x.IdTipoViabilidad);
                e.Property(x => x.IdTipoViabilidad).ValueGeneratedNever();
                e.Property(x => x.NombreTipoViabilidad)
                    .HasMaxLength(FieldLengths.NombreTipoViabilidad)
                    .IsRequired();
            });

            // ===== Catálogo: TipoNoViabilidad =====
            mb.Entity<TipoNoViabilidad>(e =>
            {
                e.ToTable("TipoNoViabilidad", "Catalogo");
                e.HasKey(x => x.IdTipoNoViabilidad);
                e.Property(x => x.IdTipoNoViabilidad).ValueGeneratedNever();

                // IMPORTANTE: en la tabla la columna se llama NombreTipoViabilidad
                e.Property(x => x.NombreTipoNoViabilidad)
                    .HasColumnName("NombreTipoViabilidad")
                    .HasMaxLength(FieldLengths.NombreTipoNoViabilidad)
                    .IsRequired();
            });

            // Permitir consultas raw con CatalogOption
            mb.Entity<CatalogOption>().HasNoKey();

            // ===== Catálogo: TipoProceso =====
            mb.Entity<TipoProceso>(e =>
            {
                e.ToTable("TipoProceso", "Postulacion");
                e.HasKey(x => x.IdTipoProceso).HasName("PK_IdTipoProceso");
                e.Property(x => x.IdTipoProceso).ValueGeneratedNever();
            });

            // ===== Catálogo: FuenteProceso =====
            mb.Entity<FuenteProceso>(e =>
            {
                e.ToTable("FuenteProceso", "Postulacion");
                e.HasKey(x => x.IdFuenteProceso).HasName("PK_IdFuenteProceso");
                e.Property(x => x.IdFuenteProceso).ValueGeneratedNever();
            });

            // ===== Catálogo: EtapaProcesal =====
            mb.Entity<EtapaProcesal>(e =>
            {
                e.ToTable("EtapaProcesal", "Postulacion");
                e.HasKey(x => x.IdEtapaProcesal).HasName("PK_IdEtapaProcesal");
                e.Property(x => x.IdEtapaProcesal).ValueGeneratedNever();
            });

            // ===== Catálogo: Localizacion =====
            mb.Entity<Localizacion>(e =>
            {
                e.ToTable("Localizacion", "Postulacion");
                e.HasKey(x => x.IdLocalizacion).HasName("PK_Localizacion");
                e.Property(x => x.IdLocalizacion).ValueGeneratedNever();
            });

            // ===== Transaccional: RegistroProceso =====
            mb.Entity<RegistroProceso>(e =>
            {
                e.ToTable("RegistroProceso", "Postulacion");
                e.HasKey(x => x.IdRegistroProceso).HasName("PK_IdRegistroProceso");
                e.Property(x => x.IdRegistroProceso)
                 .ValueGeneratedOnAdd()
                 .HasDefaultValueSql("NEXT VALUE FOR [Postulacion].[Seq_RegistroProceso]");

                e.Property(x => x.IdPostulacion).HasMaxLength(FieldLengths.IdPostulacion).IsRequired();
                e.Property(x => x.FMI).HasMaxLength(FieldLengths.FMI).IsRequired();
                e.Property(x => x.NumeroExpediente).HasMaxLength(FieldLengths.NumeroExpediente);
                e.Property(x => x.Dependencia).HasMaxLength(FieldLengths.Dependencia);
                e.Property(x => x.RadicadoOrfeo).HasMaxLength(FieldLengths.RadicadoOrfeo);

                e.HasOne(x => x.IdEtapaProcesalNavigation)
                 .WithMany(p => p.RegistroProcesos)
                 .HasForeignKey(x => x.IdEtapaProcesal)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_EtapaProcesal_IdEtapaProcesal");

                e.HasOne(x => x.IdFuenteProcesoNavigation)
                 .WithMany(p => p.RegistroProcesos)
                 .HasForeignKey(x => x.IdFuenteProceso)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_FuenteProceso_IdFuenteProceso");

                e.HasOne(x => x.IdTipoProcesoNavigation)
                 .WithMany(p => p.RegistroProcesos)
                 .HasForeignKey(x => x.IdTipoProceso)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_TipoProceso_IdTipoProceso");
            });

            // ===== Transaccional: EstudioTerreno =====
            mb.Entity<EstudioTerreno>(e =>
            {
                e.ToTable("EstudioTerreno", "Postulacion");
                e.HasKey(x => x.IdEstudioTerreno).HasName("PK_IdEstudioTerreno");
                e.Property(x => x.IdEstudioTerreno)
                 .ValueGeneratedOnAdd()
                 .HasDefaultValueSql("NEXT VALUE FOR [Postulacion].[Seq_EstudioTerreno]");

                e.Property(x => x.AreaRegistral).HasColumnType("numeric(18,4)");
                e.Property(x => x.AreaCalculada).HasColumnType("numeric(18,4)");

                e.Property(x => x.CirculoRegistral).HasMaxLength(FieldLengths.CirculoRegistral);
                e.Property(x => x.TipoPersonaTitular).HasMaxLength(FieldLengths.TipoPersonaTitular);
                e.Property(x => x.NombrePropietario).HasMaxLength(FieldLengths.NombrePropietario);
                e.Property(x => x.ApellidoPropietario).HasMaxLength(FieldLengths.ApellidoPropietario);
                e.Property(x => x.NaturalezaJuridica).HasMaxLength(FieldLengths.NaturalezaJuridica);
                e.Property(x => x.AcreditacionPropiedad).HasMaxLength(FieldLengths.AcreditacionPropiedad);

                e.HasOne(x => x.IdLocalizacionNavigation)
                 .WithMany(p => p.EstudioTerrenos)
                 .HasForeignKey(x => x.IdLocalizacion)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdLocalizacion");

                e.HasOne(x => x.IdRegistroProcesoNavigation)
                 .WithMany(p => p.EstudioTerrenos)
                 .HasForeignKey(x => x.IdRegistroProceso)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdRegistroProceso");

                e.HasOne(x => x.IdTipoDocumentoNavigation)
                 .WithMany(p => p.EstudioTerrenos)
                 .HasForeignKey(x => x.IdTipoDocumento)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_EstudioTerreno_TipoDocumento");
            });

            // ===== Transaccional: MedidaProcesal =====
            mb.Entity<MedidaProcesal>(e =>
            {
                e.ToTable("MedidaProcesal", "Postulacion");
                e.HasKey(x => x.IdMedidasProcesal).HasName("PK_IdMedidasProcesal");
                e.Property(x => x.IdMedidasProcesal)
                 .ValueGeneratedOnAdd()
                 .HasDefaultValueSql("NEXT VALUE FOR [Postulacion].[Seq_MedidaProcesal]");

                e.Property(x => x.Objeto).HasMaxLength(FieldLengths.Objeto).IsRequired();
                e.Property(x => x.Valor).HasMaxLength(FieldLengths.Valor).IsRequired();
                e.Property(x => x.Anotacion).HasMaxLength(FieldLengths.Anotacion);
                e.Property(x => x.TipoClasificacion).HasMaxLength(FieldLengths.TipoClasificacion);

                e.HasOne(x => x.IdEstudioTerrenoNavigation)
                 .WithMany(p => p.MedidaProcesals)
                 .HasForeignKey(x => x.IdEstudioTerreno)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdEstudioTerreno_Postulacion_EstudioTerreno");
            });

            // ===== Transaccional: ConceptosPrevio =====
            mb.Entity<ConceptosPrevio>(e =>
            {
                e.ToTable("ConceptosPrevio", "AnalisisJuridico");
                e.HasKey(x => x.IdGestionJuridica).HasName("PK_IdGestionJuridica");
                e.Property(x => x.IdGestionJuridica)
                 .HasColumnName("IdConceptoPrevio")
                 .ValueGeneratedOnAdd()
                 .HasDefaultValueSql("NEXT VALUE FOR [AnalisisJuridico].[Seq_ConceptosPrevio]");

                e.Property(x => x.Concepto);

                e.HasOne(x => x.IdRegistroProcesoNavigation)
                 .WithMany(p => p.ConceptosPrevios)
                 .HasForeignKey(x => x.IdRegistroProceso)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdRegistroProceso_GestionJuridica");
            });

            // ===== Transaccional: ConceptoFinal =====
            mb.Entity<ConceptoFinal>(e =>
            {
                e.ToTable("ConceptoFinal", "AnalisisJuridico");

                e.HasKey(x => x.IdConceptoFinal)
                 .HasName("PK_IdConceptoFinal");

                e.Property(x => x.IdConceptoFinal)
                 .HasDefaultValueSql("NEXT VALUE FOR [AnalisisJuridico].[Seq_ConceptoFinal]");

                // Estas dos propiedades YA NO existen en la tabla
                e.Ignore(x => x.Viabilidad);
                e.Ignore(x => x.CausalNoViabilidad);

                e.Property(x => x.AbogadoSustanciadorAsignado)
                 .HasMaxLength(FieldLengths.AbogadoSustanciadorAsignado)
                 .IsUnicode(false);

                e.Property(x => x.AbogadoRevisorAsignado)
                 .HasMaxLength(FieldLengths.AbogadoRevisorAsignado)
                 .IsUnicode(false);

                e.Property(x => x.EstadoAprobacionCoordinadora)
                 .HasMaxLength(FieldLengths.EstadoAprobacionCoordinadora)
                 .IsUnicode(false);

                e.Property(x => x.EntregoCarpetaSoportes)
                 .HasMaxLength(FieldLengths.EntregoCarpetaSoportes)
                 .IsUnicode(false);

                e.Property(x => x.FechaRemisionSoportesAGestoraDocumental)
                 .HasColumnName("FechaRemisionSoportesAGestoraDocumental");

                e.Property(x => x.FechaRemisionInformeAGestoraDocumental)
                 .HasColumnName("FechaRemisiónInformeAGestoraDocumental");

                e.Property(x => x.FechaCargueInformeJuridicoExpOrfeo)
                 .HasColumnName("FechaCargueInformeJurídicoExpOrfeo");

                e.Property(x => x.FechaDeCargueDocsYSoportesExpOrfeo)
                 .HasColumnName("FechaDeCargueDocsYSoportesExpOrfeo");

                e.Property(x => x.FechaGestionEtapaSit)
                 .HasColumnName("FechaGestionEtapaSIT");

                // FK a RegistroProceso
                e.HasOne(x => x.IdRegistroProcesoNavigation)
                 .WithMany(p => p.ConceptoFinals)
                 .HasForeignKey(x => x.IdRegistroProceso)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdRegistroProceso_GestionJuridica_ConFin");

                // FK a TipoInforme
                e.HasOne(x => x.IdTipoInformeNavigation)
                 .WithMany(p => p.ConceptoFinals)
                 .HasForeignKey(x => x.IdTipoInforme)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdTipoInforme_TipoInforme");

                // FK a TipoEstadoRevision
                e.HasOne(x => x.IdTipoEstadoRevisionNavigation)
                 .WithMany(p => p.ConceptoFinals)
                 .HasForeignKey(x => x.IdTipoEstadoRevision)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_IdTipoEstadoRevision_TipoEstadoRevision");

                // FKs nuevas: TipoViabilidad / TipoNoViabilidad
                e.HasOne(x => x.IdTipoViabilidadNavigation)
                 .WithMany()
                 .HasForeignKey(x => x.IdTipoViabilidad)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_ConceptoFinal_TipoViabilidad");

                e.HasOne(x => x.IdTipoNoViabilidadNavigation)
                 .WithMany()
                 .HasForeignKey(x => x.IdTipoNoViabilidad)
                 .OnDelete(DeleteBehavior.Restrict)
                 .HasConstraintName("FK_ConceptoFinal_TipoNoViabilidad");
            });

            // ===== Catálogo: TipoEstadoRevision =====
            mb.Entity<TipoEstadoRevision>(e =>
            {
                e.ToTable("TipoEstadoRevision", "Catalogo");

                e.HasKey(x => x.IdTipoEstadoRevision)
                 .HasName("PK_IdTipoEstadoRevision");

                e.Property(x => x.IdTipoEstadoRevision)
                 .ValueGeneratedNever();

                e.Property(x => x.NombreTipoEstadoRevision)
                 .HasMaxLength(FieldLengths.NombreTipoEstadoRevision)
                 .IsUnicode(false);
            });

            // ===== Catálogo: TipoInforme =====
            mb.Entity<TipoInforme>(e =>
            {
                e.ToTable("TipoInforme", "Catalogo");

                e.HasKey(x => x.IdTipoInforme)
                 .HasName("PK_IdTipoInforme");

                e.Property(x => x.IdTipoInforme)
                 .ValueGeneratedNever();

                e.Property(x => x.NombreTipoInforme)
                 .HasMaxLength(FieldLengths.NombreTipoInforme)
                 .IsUnicode(false);
            });

            // ===== Catálogo: TipoDocumento =====
            mb.Entity<TipoDocumento>(e =>
            {
                e.ToTable("TipoDocumento", "Catalogo");

                e.HasKey(x => x.IdTipoDocumento)
                 .HasName("PK_IdTipoDocumento");

                e.Property(x => x.IdTipoDocumento)
                 .ValueGeneratedNever();

                e.Property(x => x.NombreTipoDocumento)
                 .HasMaxLength(FieldLengths.NombreTipoDocumento)
                 .IsUnicode(false);

                e.Property(x => x.PrefijoTipoDocumento)
                 .HasMaxLength(FieldLengths.PrefijoTipoDocumento)
                 .IsUnicode(false);
            });

            OnModelCreatingPartial(mb);
        }

        partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
    }
}
