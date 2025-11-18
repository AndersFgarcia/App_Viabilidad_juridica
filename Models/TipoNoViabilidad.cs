using System.ComponentModel.DataAnnotations;
namespace AppPrediosDemo.Models
{
    public class TipoNoViabilidad
    {
        [Key]
        public byte IdTipoNoViabilidad { get; set; }
        public string NombreTipoNoViabilidad { get; set; } = null!;
    }
}
