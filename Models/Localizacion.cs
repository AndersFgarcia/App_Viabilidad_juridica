using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace AppPrediosDemo.Models;

[Table("Localizacion", Schema = "Postulacion")]
public partial class Localizacion
{
    [Key]
    public int IdLocalizacion { get; set; }

    public int CodigoDepartamento { get; set; }

    [StringLength(FieldLengths.NombreDepartamento)]
    [Unicode(false)]
    public string NombreDepartamento { get; set; } = null!;

    public int CodigoMunicipio { get; set; }

    [StringLength(FieldLengths.NombreMunicipio)]
    [Unicode(false)]
    public string NombreMunicipio { get; set; } = null!;

    [StringLength(FieldLengths.Tipo)]
    [Unicode(false)]
    public string Tipo { get; set; } = null!;

    // Colección requerida por OnModelCreating: .WithMany(p => p.EstudioTerrenos)
    [InverseProperty(nameof(EstudioTerreno.IdLocalizacionNavigation))]
    public virtual ICollection<EstudioTerreno> EstudioTerrenos { get; set; } = new List<EstudioTerreno>();
}
