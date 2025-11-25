namespace AppPrediosDemo.Models
{
    public partial class TipoDocumento
    {
        public byte IdTipoDocumento { get; set; }
        public string? NombreTipoDocumento { get; set; }
        public string? PrefijoTipoDocumento { get; set; }
        public virtual ICollection<EstudioTerreno> EstudioTerrenos { get; set; } = new HashSet<EstudioTerreno>();
    }
}




