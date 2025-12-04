using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace AppPrediosDemo.Models;

[Table("MedidaProcesal", Schema = "Postulacion")]
[Index("IdEstudioTerreno", Name = "Idx_Postulacion_IdEstudioTerreno")]
public partial class MedidaProcesal
{
    [Key]
    public int IdMedidasProcesal { get; set; }

    public int IdEstudioTerreno { get; set; }

    [StringLength(FieldLengths.Objeto)]
    [Unicode(false)]
    public string Objeto { get; set; } = null!;

    [StringLength(FieldLengths.Valor)]
    [Unicode(false)]
    public string Valor { get; set; } = null!;   // "SI" | "NO" | "PENDIENTE"

    [StringLength(FieldLengths.Anotacion)]
    [Unicode(false)]
    public string? Anotacion { get; set; }

    [StringLength(FieldLengths.TipoClasificacion)]
    [Unicode(false)]
    public string? TipoClasificacion { get; set; }  // solo aplica a RUPTA

    [ForeignKey(nameof(IdEstudioTerreno))]
    [InverseProperty(nameof(Models.EstudioTerreno.MedidaProcesals))]
    public virtual EstudioTerreno IdEstudioTerrenoNavigation { get; set; } = null!;
}
