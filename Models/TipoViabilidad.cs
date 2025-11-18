using System.ComponentModel.DataAnnotations;
namespace AppPrediosDemo.Models
{
    public class TipoViabilidad
    {
        [Key]
        public byte IdTipoViabilidad { get; set; }
        public string NombreTipoViabilidad { get; set; } = null!;
    }
}
