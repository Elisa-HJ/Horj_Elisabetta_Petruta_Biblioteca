using System.ComponentModel.DataAnnotations;

namespace Biblioteca.Models;

public class OrderViewModel
{
    public int ID { get; set; }

    [Required]
    public int CustomerID { get; set; }

    [Required]
    public int BookID { get; set; }

    [DataType(DataType.Date)]
    public DateTime OrderDate { get; set; } = DateTime.Today;
}